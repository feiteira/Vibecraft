using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class RosterAndDoctrineTests
{
    private static MatchScenario BuildScenario(
        string id,
        string race = "earthans",
        string enemyRace = "earthans",
        ScenarioRosterRestriction? roster = null,
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null,
        ShapeConfig? shape = null,
        StoryMissionDefinition? story = null,
        string layout = "campaign")
    {
        var width = shape?.Width ?? 24;
        var height = shape?.Height ?? 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        return new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, height * 0.5f)),
                new StartLocation(1, new Vec2(width - 2.5f, height * 0.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, height - 1.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(width - 1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(width - 2.5f, height - 1.5f), 1200)
            },
            id,
            "Roster Test",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: new[]
            {
                new ScenarioPlayerSlotDefinition(0, race, 0, ScenarioSlotController.Human, Roster: roster),
                new ScenarioPlayerSlotDefinition(1, enemyRace, 1, ScenarioSlotController.Scripted)
            },
            preplacedUnits: preplacedUnits,
            metadata: new MapMetadata(Layout: layout, Symmetry: "none"),
            story: story);
    }

    private sealed record ShapeConfig(int Width, int Height);

    private static MatchSimulation CreateMatch(
        MatchScenario scenario,
        CampaignDifficulty difficulty = CampaignDifficulty.Standard,
        CampaignDoctrineModifierSet? doctrines = null)
    {
        var content = TestData.LoadMatchContent();
        var race0 = scenario.PlayerSlots[0].DefaultRace ?? "earthans";
        var race1 = scenario.PlayerSlots[1].DefaultRace ?? "earthans";
        return new MatchSimulation(
            content.Catalog,
            scenario,
            new[]
            {
                new PlayerSetup(0, race0, 0, 0, StartingLoam: 6000, StartingLumen: 3000),
                new PlayerSetup(1, race1, 1, 1)
            },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            campaignDifficulty: difficulty,
            doctrines: doctrines);
    }

    [Fact]
    public void RosterAllowlist_RejectsAllProductionCommandsAndUnlockExpands()
    {
        var roster = new ScenarioRosterRestriction(
            Units: new[] { "earthans.banner_guard" },
            Buildings: new[] { "earthans.drill_hall" },
            Upgrades: new[] { "earthans.attack_1" },
            Addons: Array.Empty<string>());
        var scenario = BuildScenario(
            "roster_earthans",
            roster: roster,
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("guest", 0, "earthans.dragon_cannon", new Vec2(8.5f, 9.5f), "guest")
            });
        var match = CreateMatch(scenario);
        var worker = match.Units.First(unit => unit.OwnerId == 0 && unit.Definition.IsWorker);
        var hq = MatchTestSupport.Hq(match, 0);
        var drillHall = match.SpawnScriptedBuilding(0, "earthans.drill_hall", new Vec2(8.5f, 5.5f), true, null);
        Assert.NotNull(drillHall);

        // Pre-placed guest heroes spawn even when not in the buildable roster.
        var guest = match.Units.Single(unit => unit.Tag == "guest");
        Assert.Equal("earthans.dragon_cannon", guest.TypeId);

        var observation = match.Observe(0);
        Assert.Equal(new[] { "earthans.banner_guard" }, observation.AllowedUnits!);
        Assert.Equal(new[] { "earthans.drill_hall" }, observation.AllowedBuildings!);
        Assert.Equal(new[] { "earthans.attack_1" }, observation.AllowedUpgrades!);
        Assert.Empty(observation.AllowedAddons!);
        Assert.NotNull(observation.StoryObservation);
        Assert.NotNull(observation.Story);

        void SubmitAndExpectRosterRejection(PlayerCommand command, string label)
        {
            var before = match.RejectedCommands;
            match.Submit(command);
            match.Step();
            Assert.True(match.RejectedCommands == before + 1, $"{label} should be rejected");
            Assert.Equal("Not available in this mission", match.LastRejectedCommandDetail);
            Assert.Equal(command.GetType(), match.LastRejectedCommand!.GetType());
        }

        SubmitAndExpectRosterRejection(
            new BuildCommand(0, new[] { worker.Id }, "earthans.supply_depot", new Vec2(6.5f, 7.5f)),
            "Build");
        SubmitAndExpectRosterRejection(
            new TrainUnitCommand(0, hq.Id, "earthans.artisan"),
            "Train");
        SubmitAndExpectRosterRejection(
            new ResearchUpgradeCommand(0, drillHall!.Id, "earthans.armor_1"),
            "Research");
        SubmitAndExpectRosterRejection(
            new BuildAddonCommand(0, drillHall!.Id, "earthans.conscription_post"),
            "BuildAddon");

        // Allowed production still works.
        var rejectedBeforeAllowed = match.RejectedCommands;
        match.Submit(new TrainUnitCommand(0, drillHall!.Id, "earthans.banner_guard"));
        match.Step();
        Assert.Equal(rejectedBeforeAllowed, match.RejectedCommands);
        Assert.Equal(1, drillHall.QueueCount);

        match.StoryDirector.UnlockRoster("units", new[] { "earthans.artisan" }, "slot:0");
        Assert.Contains("earthans.artisan", match.GetAllowedUnits(0)!);
        Assert.Contains("earthans.artisan", match.Observe(0).AllowedUnits!);
        var rejectedBefore = match.RejectedCommands;
        match.Submit(new TrainUnitCommand(0, hq.Id, "earthans.artisan"));
        match.Step();
        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Equal(1, hq.QueueCount);

        // Choir morph rejection.
        var choirScenario = BuildScenario(
            "roster_choir",
            race: "choir",
            enemyRace: "choir",
            roster: new ScenarioRosterRestriction(Units: new[] { "choir.wolfpack" }));
        var choirMatch = CreateMatch(choirScenario);
        var wolf = choirMatch.SpawnScriptedUnitWithTag(0, "choir.wolfpack", new Vec2(6.5f, 7.5f), "wolf");
        Assert.NotNull(wolf);
        var morphBefore = choirMatch.RejectedCommands;
        choirMatch.Submit(new MorphUnitCommand(0, wolf!.Id, "choir.wolfpack_to_scythe_mantis"));
        choirMatch.Step();
        Assert.Equal(morphBefore + 1, choirMatch.RejectedCommands);
        Assert.Equal("Not available in this mission", choirMatch.LastRejectedCommandDetail);

        // Rorgh warp-in rejection.
        var rorghScenario = BuildScenario(
            "roster_rorgh",
            race: "rorgh",
            enemyRace: "rorgh",
            roster: new ScenarioRosterRestriction(Units: new[] { "rorgh.pilgrim" }));
        var rorghMatch = CreateMatch(rorghScenario);
        var warpBefore = rorghMatch.RejectedCommands;
        rorghMatch.Submit(new WarpInCommand(0, "rorgh.willbearer", new Vec2(6.5f, 7.5f)));
        rorghMatch.Step();
        Assert.Equal(warpBefore + 1, rorghMatch.RejectedCommands);
        Assert.Equal("Not available in this mission", rorghMatch.LastRejectedCommandDetail);
    }

    [Fact]
    public void Doctrines_AreDeterministicAndRejectedOnCompetitiveOrSkirmishMaps()
    {
        var doctrineA = CampaignDoctrineModifiers.Build(
            CampaignDoctrineModifiers.BuiltInDoctrines,
            new Dictionary<string, string>
            {
                ["earthans.memory.oathbound"] = "earthans.memory.oathbound_standards"
            });
        var doctrineB = CampaignDoctrineModifiers.Build(
            CampaignDoctrineModifiers.BuiltInDoctrines,
            new Dictionary<string, string>
            {
                ["earthans.memory.oathbound"] = "earthans.memory.swift_decamp"
            });
        var scenario = BuildScenario("doctrine_campaign");
        MatchSimulation Run(CampaignDoctrineModifierSet? doctrines)
        {
            var match = CreateMatch(scenario, doctrines: doctrines);
            for (var i = 0; i < 20; i++)
            {
                match.Step();
            }

            return match;
        }

        var first = Run(doctrineA);
        var second = Run(doctrineA);
        var different = Run(doctrineB);
        var none = Run(null);
        Assert.Equal(first.DeterminismHash(), second.DeterminismHash());
        Assert.NotEqual(first.DeterminismHash(), different.DeterminismHash());
        Assert.NotEqual(first.DeterminismHash(), none.DeterminismHash());
        Assert.Equal(1.25f, first.DoctrineModifiers!.GetModifier("standard_aura_radius_multiplier"));
        Assert.Equal(1.12f, different.DoctrineModifiers!.GetModifier("build_speed_multiplier"));

        var content = TestData.LoadMatchContent();
        var competitive = content.Scenario;
        Assert.Throws<InvalidOperationException>(() => new MatchSimulation(
            content.Catalog,
            competitive,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            doctrines: doctrineA));

        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var fourfold = library.GetScenario("fourfold_verge");
        var fourfoldSetups = fourfold.Starts.OrderBy(start => start.Slot)
            .Select((start, index) => new PlayerSetup(index, "earthans", start.Slot))
            .ToArray();
        Assert.Throws<InvalidOperationException>(() => new MatchSimulation(
            content.Catalog,
            fourfold,
            fourfoldSetups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            doctrines: doctrineA));

        var skirmishScenario = BuildScenario("doctrine_skirmish", layout: "skirmish");
        Assert.Throws<InvalidOperationException>(() => CreateMatch(skirmishScenario, doctrines: doctrineA));
    }

    [Fact]
    public void DifficultyScaling_ScalesEnemyStatsDeterministically()
    {
        var story = new StoryMissionDefinition(
            "difficulty_test",
            "earthans",
            "ACT I",
            1,
            "Difficulty Test",
            "Scaling",
            "earthans",
            "earthans",
            DifficultyScaling: new CampaignDifficultyScaling(
                Standard: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 1f, EnemyDamageMultiplier: 1f),
                Veteran: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 2f, EnemyDamageMultiplier: 1.5f),
                Master: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 3f, EnemyDamageMultiplier: 2f)));
        var scenario = BuildScenario(
            "difficulty_scenario",
            story: story,
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("player_unit", 0, "earthans.banner_guard", new Vec2(7.5f, 7.5f), "player_unit"),
                new PreplacedUnitDefinition("enemy_unit", 1, "earthans.banner_guard", new Vec2(17.5f, 7.5f), "enemy_unit")
            });
        var standard = CreateMatch(scenario, CampaignDifficulty.Standard);
        var veteran = CreateMatch(scenario, CampaignDifficulty.Veteran);
        var master = CreateMatch(scenario, CampaignDifficulty.Master);
        var standardEnemy = standard.Units.Single(unit => unit.Tag == "enemy_unit");
        var veteranEnemy = veteran.Units.Single(unit => unit.Tag == "enemy_unit");
        var masterEnemy = master.Units.Single(unit => unit.Tag == "enemy_unit");
        var standardPlayer = standard.Units.Single(unit => unit.Tag == "player_unit");
        var veteranPlayer = veteran.Units.Single(unit => unit.Tag == "player_unit");

        Assert.True(veteranEnemy.MaxHp > standardEnemy.MaxHp);
        Assert.Equal(2 * standardEnemy.MaxHp, veteranEnemy.MaxHp);
        Assert.Equal(3 * standardEnemy.MaxHp, masterEnemy.MaxHp);
        Assert.Equal(standardPlayer.MaxHp, veteranPlayer.MaxHp);
        Assert.Equal(2f, veteran.DifficultyScaling!.EnemyHpMultiplier);
        Assert.Equal(1.5f, veteran.DifficultyScaling.EnemyDamageMultiplier);

        standard.Step();
        veteran.Step();
        Assert.NotEqual(standard.DeterminismHash(), veteran.DeterminismHash());
    }
}
