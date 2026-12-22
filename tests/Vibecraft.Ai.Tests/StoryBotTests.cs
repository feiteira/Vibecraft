using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class StoryBotTests
{
    private static MatchScenario BuildScenario(
        ScenarioRosterRestriction? roster = null,
        bool noEconomy = false,
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null,
        IEnumerable<StoryObjectiveDefinition>? objectives = null,
        IEnumerable<MapAreaDefinition>? areas = null,
        IEnumerable<MapTriggerDefinition>? triggers = null)
    {
        const int width = 24;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var starts = noEconomy
            ? Array.Empty<StartLocation>()
            : new[]
            {
                new StartLocation(0, new Vec2(2.5f, 7f)),
                new StartLocation(1, new Vec2(21.5f, 7f))
            };
        var nodes = noEconomy
            ? Array.Empty<ResourceNodeDefinition>()
            : new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 12.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(21.5f, 12.5f), 1200)
            };
        return new MatchScenario(
            grid,
            starts,
            nodes,
            noEconomy ? "bot_squad" : "bot_roster",
            "Bot Story Test",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: new[]
            {
                new ScenarioPlayerSlotDefinition(
                    0,
                    "earthans",
                    0,
                    ScenarioSlotController.Human,
                    SpawnDefaultHeadquarters: !noEconomy,
                    Roster: roster),
                new ScenarioPlayerSlotDefinition(
                    1,
                    "earthans",
                    1,
                    ScenarioSlotController.Scripted,
                    SpawnDefaultHeadquarters: !noEconomy)
            },
            preplacedUnits: preplacedUnits,
            areas: areas,
            triggers: triggers,
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            objectives: objectives);
    }

    private static CampaignMissionDefinition Mission() =>
        new(
            "bot.mission",
            "earthans",
            "Bot Mission",
            "bot_squad",
            "earthans",
            1,
            "easy",
            "Test mission.",
            new[]
            {
                new CampaignObjectiveDefinition("primary", "Win", CampaignObjectiveKind.DestroyEnemyHeadquarters, 0, true)
            },
            Array.Empty<CampaignDialogueLine>());

    private static MatchSimulation CreateMatch(MatchScenario scenario, bool noEconomy = false)
    {
        var content = AiTestData.LoadMatchContent();
        return new MatchSimulation(
            content.Catalog,
            scenario,
            new[]
            {
                new PlayerSetup(0, "earthans", 0, 0, StartingLoam: noEconomy ? 0 : 6000, StartingLumen: noEconomy ? 0 : 3000),
                new PlayerSetup(1, "earthans", 1, 1)
            },
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings());
    }

    [Fact]
    public void EconomyBot_NeverIssuesDisallowedRosterCommandsAndHonorsPause()
    {
        var content = AiTestData.LoadMatchContent();
        var catalog = content.Catalog;
        var start = content.Scenario.Starts[0].Center;
        var bot = new EconomyBot(catalog, content.Scenario.Grid, new Vec2(1f, 1f));
        var belief = new BeliefState();
        BotContext MakeContext(int tick, bool paused = false) => new(
            0,
            tick,
            new[]
            {
                new OwnUnit(1, "earthans.artisan", start, MovementClass.Terrestrial, 0.22f, true),
                new OwnUnit(2, "earthans.banner_guard", start + new Vec2(1f, 0f), MovementClass.Terrestrial, 0.24f, true)
            },
            belief,
            new BotEconomy(2000, 500, 15, 15, "hearth", 0, 0, 0, 0, UpgradeIds: Array.Empty<string>()),
            new[]
            {
                new OwnBuilding(10, "earthans.chancery", BuildingRole.Headquarters, start, 1.25f, true, 0, true),
                new OwnBuilding(11, "earthans.drill_hall", BuildingRole.Production, start + new Vec2(2f, 0f), 1f, true, 0, true)
            },
            new[]
            {
                new BotResourceNode(1, ResourceKind.Lumen, start + new Vec2(1f, 1f), 1000, false)
            },
            AllowedUnits: new[] { "earthans.banner_guard" },
            AllowedBuildings: new[] { "earthans.chancery", "earthans.drill_hall" },
            AllowedUpgrades: Array.Empty<string>(),
            AllowedAddons: Array.Empty<string>(),
            AiPaused: paused);
        Assert.Empty(bot.Decide(MakeContext(10, paused: true)));

        var commands = new List<PlayerCommand>();
        for (var tick = 0; tick <= 40; tick += 10)
        {
            commands.AddRange(bot.Decide(MakeContext(tick)));
        }

        Assert.NotEmpty(commands);
        Assert.DoesNotContain(commands, command => command switch
        {
            TrainUnitCommand train => train.UnitTypeId != "earthans.banner_guard",
            BuildCommand build => !new[] { "earthans.chancery", "earthans.drill_hall" }.Contains(build.BuildingTypeId),
            ResearchUpgradeCommand => true,
            BuildAddonCommand => true,
            MorphUnitCommand => true,
            WarpInCommand => true,
            _ => false
        });

        // Integrated match observation allowlists gate the bot and produce zero rejections.
        var scenario = BuildScenario(
            roster: new ScenarioRosterRestriction(
                Units: new[] { "earthans.banner_guard" },
                Buildings: new[] { "earthans.drill_hall" },
                Upgrades: Array.Empty<string>(),
                Addons: Array.Empty<string>()));
        var match = CreateMatch(scenario);
        var matchBot = new EconomyBot(catalog, scenario.Grid, scenario.Starts[1].Center);
        var matchBelief = new BeliefState();
        for (var tick = 0; tick < 80; tick++)
        {
            var observation = match.Observe(0);
            BotObservationAdapter.UpdateBelief(matchBelief, observation);
            var context = BotObservationAdapter.CreateContext(observation, matchBelief);
            foreach (var command in matchBot.Decide(context))
            {
                match.Submit(command);
            }

            match.Step();
            Assert.Equal(0, match.RejectedCommands);
        }
    }

    [Fact]
    public void CampaignBot_PlaysSquadModeWithoutEconomyAndHonorsPause()
    {
        var scenario = BuildScenario(
            noEconomy: true,
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("squad", 0, "earthans.banner_guard", new Vec2(8f, 7f), "squad"),
                new PreplacedUnitDefinition("enemy", 1, "earthans.banner_guard", new Vec2(18f, 7f), "enemy")
            },
            objectives: new[]
            {
                new StoryObjectiveDefinition(
                    "reach",
                    "Reach the courtyard",
                    StoryObjectiveKind.ReachArea,
                    true,
                    TargetCount: 1,
                    AreaId: "courtyard")
            },
            areas: new[]
            {
                new MapAreaDefinition("courtyard", "Courtyard", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(18f, 7f), 2f)
            });
        var content = AiTestData.LoadMatchContent();
        var match = CreateMatch(scenario, noEconomy: true);
        var observation = match.Observe(0);
        Assert.NotNull(observation.StoryObservation);
        var belief = new BeliefState();
        BotObservationAdapter.UpdateBelief(belief, observation);
        var context = BotObservationAdapter.CreateContext(observation, belief);
        var bot = new CampaignBot(content.Catalog, scenario, Mission());
        Assert.True(bot.PlaysInSquadMode);
        var commands = bot.Decide(context, observation.StoryObservation);
        Assert.Contains(commands, command => command is MoveUnitsCommand);

        // Combat focus when an enemy becomes visible near the objective.
        belief.Update(
            context.Tick,
            new[] { new VisibleEnemy(99, "earthans.banner_guard", new Vec2(16f, 7f)) });
        var attackContext = context with { Tick = 5 };
        var attackCommands = bot.Decide(attackContext, observation.StoryObservation);
        Assert.Contains(attackCommands, command => command is AttackCommand);

        // Paused AI idles cleanly.
        var pausedContext = context with { AiPaused = true, Tick = 10 };
        Assert.Empty(bot.Decide(pausedContext, observation.StoryObservation));
        Assert.Empty(bot.Decide(pausedContext, new CampaignMissionState(Mission(), match)));
    }

    [Fact]
    public void Bots_HonorCampaignDifficultyTier()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(1f, 1f));
        var belief = new BeliefState();
        BotContext MakeContext(CampaignDifficulty difficulty) => new(
            0,
            10,
            new[]
            {
                new OwnUnit(1, "earthans.artisan", start, MovementClass.Terrestrial, 0.22f, true),
                new OwnUnit(2, "earthans.banner_guard", start + new Vec2(0f, 1.5f), MovementClass.Terrestrial, 0.24f, true)
            },
            belief,
            new BotEconomy(500, 0, 3, 15, "hearth", 0, 0, 0, 0),
            new[]
            {
                new OwnBuilding(10, "earthans.chancery", BuildingRole.Headquarters, start, 1.25f, true, 0, true)
            },
            Array.Empty<BotResourceNode>(),
            Difficulty: difficulty);

        var standardCommands = bot.Decide(MakeContext(CampaignDifficulty.Standard));
        var storyCommands = bot.Decide(MakeContext(CampaignDifficulty.Story));
        var masterCommands = bot.Decide(MakeContext(CampaignDifficulty.Master));
        Assert.NotEmpty(standardCommands);
        Assert.Empty(storyCommands);
        Assert.NotEmpty(masterCommands);
    }
}
