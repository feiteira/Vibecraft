using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotMicroTests
{
    private static OwnUnit Unit(
        int id,
        string typeId,
        Vec2 position,
        bool idle = false,
        int hp = 0,
        int maxHp = 0,
        bool silenced = false,
        bool observed = false) =>
        new(
            id,
            typeId,
            position,
            MovementClass.Terrestrial,
            0.24f,
            idle,
            null,
            0,
            false,
            hp,
            maxHp,
            IsSilenced: silenced,
            IsObserved: observed);

    private static OwnBuilding Hq(string typeId, Vec2 position) =>
        new(1, typeId, BuildingRole.Headquarters, position, 1.35f, true, 0, true);

    private static BotContext BaseContext(
        string race,
        Vec2 start,
        IEnumerable<OwnUnit> units,
        BeliefState? belief = null,
        int loam = 0,
        int lumen = 0,
        TeamCoordinator? team = null)
    {
        var content = AiTestData.LoadMatchContent();
        var raceDef = content.Catalog.GetRace(race);
        var hqId = content.Catalog.GetBuildingsForRace(race)
            .First(building => building.Role == BuildingRole.Headquarters)
            .Id;
        var allUnits = units.ToArray();
        var workers = Enumerable.Range(1, 6)
            .Select(i => Unit(
                i,
                raceDef.WorkerUnitId,
                start + new Vec2(i * 0.1f, 0f),
                idle: false))
            .ToArray();
        return new BotContext(
            0,
            10,
            workers.Concat(allUnits).ToArray(),
            belief ?? new BeliefState(),
            new BotEconomy(loam, lumen, 7, 20),
            new[] { Hq(hqId, start) },
            Array.Empty<BotResourceNode>(),
            team);
    }

    private static EconomyBot CreateBot(string race, Vec2 start, Vec2? enemyHint = null)
    {
        var content = AiTestData.LoadMatchContent();
        return new EconomyBot(
            content.Catalog,
            content.Scenario.Grid,
            enemyHint ?? new Vec2(35f, 12f));
    }

    [Fact]
    public void Bot_SchedulesFriendlyHealAndSkipsSilencedCasters()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var healer = Unit(20, "earthans.sky_lantern", start + new Vec2(1f, 0f), hp: 80, maxHp: 80);
        var wounded = Unit(21, "earthans.banner_guard", start + new Vec2(2f, 0f), hp: 20, maxHp: 100);
        var context = BaseContext("earthans", start, new[] { healer, wounded });
        var bot = CreateBot("earthans", start);
        var commands = bot.Decide(context);

        var cast = Assert.Single(commands.OfType<CastAbilityCommand>());
        Assert.Equal("earthans.lantern_mend", cast.AbilityId);
        Assert.Equal(21, cast.TargetEntityId);
        Assert.Equal(20, cast.CasterUnitId);

        var silencedHealer = healer with { IsSilenced = true };
        var silencedContext = BaseContext("earthans", start, new[] { silencedHealer, wounded });
        var silencedCommands = CreateBot("earthans", start).Decide(silencedContext);
        Assert.DoesNotContain(silencedCommands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "earthans.lantern_mend");
    }

    [Fact]
    public void Bot_SchedulesRorghNonLethalDirectDamageOnlyOnHealthyTargets()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var seraph = Unit(20, "rorgh.seraph", start + new Vec2(1f, 0f), hp: 120, maxHp: 120);
        var belief = new BeliefState();
        belief.Update(10, new[]
        {
            new VisibleEnemy(90, "choir.wolfpack", start + new Vec2(3f, 0f), Hp: 100, MaxHp: 100)
        });
        var context = BaseContext("rorgh", start, new[] { seraph }, belief);
        var commands = CreateBot("rorgh", start).Decide(context);

        var cast = Assert.Single(commands.OfType<CastAbilityCommand>());
        Assert.Equal("rorgh.seraph_lance", cast.AbilityId);
        Assert.Equal(90, cast.TargetEntityId);

        var fragileBelief = new BeliefState();
        fragileBelief.Update(10, new[]
        {
            new VisibleEnemy(90, "choir.wolfpack", start + new Vec2(3f, 0f), Hp: 20, MaxHp: 100)
        });
        var fragileContext = BaseContext("rorgh", start, new[] { seraph }, fragileBelief);
        var fragileCommands = CreateBot("rorgh", start).Decide(fragileContext);
        Assert.DoesNotContain(fragileCommands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "rorgh.seraph_lance");
    }

    [Fact]
    public void Bot_SchedulesEnemyStatusAbilitiesAndObservedBlocking()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var spitter = Unit(20, "choir.spitter", start + new Vec2(1f, 0f), hp: 60, maxHp: 60);
        var belief = new BeliefState();
        belief.Update(10, new[]
        {
            new VisibleEnemy(90, "earthans.banner_guard", start + new Vec2(3f, 0f), Hp: 80, MaxHp: 100)
        });
        var commands = CreateBot("choir", start).Decide(
            BaseContext("choir", start, new[] { spitter }, belief));
        var cast = Assert.Single(commands.OfType<CastAbilityCommand>());
        Assert.Equal("choir.acid_spit", cast.AbilityId);
        Assert.Equal(90, cast.TargetEntityId);

        var mantis = Unit(21, "choir.scythe_mantis", start + new Vec2(1f, 1f), hp: 80, maxHp: 80, observed: true);
        var cloakBelief = new BeliefState();
        cloakBelief.Update(10, new[]
        {
            new VisibleEnemy(90, "earthans.banner_guard", start + new Vec2(3f, 0f), Hp: 80, MaxHp: 100)
        });
        var observedCommands = CreateBot("choir", start).Decide(
            BaseContext("choir", start, new[] { mantis }, cloakBelief));
        Assert.DoesNotContain(observedCommands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "choir.mire_cloak");
    }

    [Fact]
    public void Bot_DoesNotScheduleEmpOrStealthAndRespectsCooldowns()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var censor = Unit(20, "earthans.censor", start + new Vec2(1f, 0f), hp: 60, maxHp: 60);
        var belief = new BeliefState();
        belief.Update(10, new[]
        {
            new VisibleEnemy(90, "choir.wolfpack", start + new Vec2(3f, 0f), Hp: 80, MaxHp: 100)
        });
        var commands = CreateBot("earthans", start).Decide(
            BaseContext("earthans", start, new[] { censor }, belief));
        Assert.DoesNotContain(commands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "earthans.emp_pulse");
        Assert.DoesNotContain(commands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "earthans.censor_veil");

        var augur = Unit(21, "earthans.augur", start + new Vec2(1f, 0f), hp: 70, maxHp: 70);
        var castCommands = CreateBot("earthans", start).Decide(
            BaseContext("earthans", start, new[] { augur }, belief));
        Assert.Contains(castCommands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "earthans.augur_oathmark");

        var cooling = augur with
        {
            AbilityCooldowns = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["earthans.augur_oathmark"] = 30
            }
        };
        var coolingCommands = CreateBot("earthans", start).Decide(
            BaseContext("earthans", start, new[] { cooling }, belief));
        Assert.DoesNotContain(coolingCommands.OfType<CastAbilityCommand>(),
            command => command.AbilityId == "earthans.augur_oathmark");
    }

    [Fact]
    public void Bot_RetreatsBadlyDamagedCombatUnitToBaseAndExcludesItFromWaves()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var far = start + new Vec2(18f, 0f);
        var damaged = Unit(20, "earthans.banner_guard", far, idle: true, hp: 20, maxHp: 100);
        var context = BaseContext("earthans", start, new[] { damaged });
        var commands = CreateBot("earthans", start).Decide(context);

        var retreat = Assert.Single(commands.OfType<MoveUnitsCommand>());
        Assert.Equal(new[] { 20 }, retreat.UnitIds);
        Assert.Equal(start, retreat.Target);

        // A recovered unit is removed from the retreat roster on later decisions.
        var healthy = damaged with { Hp = 90, MaxHp = 100 };
        var recoveredCommands = CreateBot("earthans", start).Decide(
            BaseContext("earthans", start, new[] { healthy }));
        Assert.DoesNotContain(recoveredCommands.OfType<MoveUnitsCommand>(),
            command => command.UnitIds.Contains(20) && command.Target == start);
    }

    [Fact]
    public void Bot_FocusFiresWeakestVisibleEnemyWithNearbyAttackers()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var fight = start + new Vec2(18f, 0f);
        var guards = new[]
        {
            Unit(20, "earthans.banner_guard", fight, idle: false, hp: 100, maxHp: 100),
            Unit(21, "earthans.repeater_crossbow", fight + new Vec2(0.5f, 0f), idle: false, hp: 80, maxHp: 80)
        };
        var belief = new BeliefState();
        belief.Update(10, new[]
        {
            new VisibleEnemy(90, "choir.wolfpack", fight + new Vec2(3f, 0f), Hp: 90, MaxHp: 100),
            new VisibleEnemy(91, "choir.spitter", fight + new Vec2(2f, 1f), Hp: 15, MaxHp: 60)
        });
        var context = BaseContext("earthans", start, guards, belief);
        var commands = CreateBot("earthans", start).Decide(context);

        var focus = Assert.Single(commands.OfType<AttackCommand>());
        Assert.Equal(91, focus.TargetId);
        Assert.Contains(20, focus.UnitIds);
        Assert.Contains(21, focus.UnitIds);
    }

    [Fact]
    public void Bot_ScoutCyclesAroundEnemyBaseAfterReachingFirstWaypoint()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var enemyHint = new Vec2(34.5f, 12f);
        var scout = Unit(20, "earthans.repeater_crossbow", start + new Vec2(1f, 0f), idle: true);
        var bot = CreateBot("earthans", start, enemyHint);
        var firstContext = BaseContext("earthans", start, new[] { scout });
        var first = Assert.Single(bot.Decide(firstContext).OfType<MoveUnitsCommand>());
        Assert.Equal(enemyHint, first.Target);

        // Arrival at the base waypoint advances the scout route without re-issuing the same goal.
        var arrivedScout = scout with { Position = enemyHint, IsIdle = true };
        var arrivedContext = BaseContext("earthans", start, new[] { arrivedScout }) with { Tick = 20 };
        Assert.Empty(bot.Decide(arrivedContext).OfType<MoveUnitsCommand>());

        var orbitContext = BaseContext("earthans", start, new[] { arrivedScout }) with { Tick = 30 };
        var orbit = Assert.Single(bot.Decide(orbitContext).OfType<MoveUnitsCommand>());
        Assert.NotEqual(enemyHint, orbit.Target);
        Assert.InRange(Vec2.Distance(orbit.Target, enemyHint), 3.5f, 7f);
    }

    [Fact]
    public void OpeningTemplates_CoverAllFourRacesInOrder()
    {
        var expected = new Dictionary<string, string[]>
        {
            ["earthans"] = new[] { "earthans.supply_depot", "earthans.drill_hall", "earthans.censorate" },
            ["choir"] = new[] { "choir.seedpod", "choir.brood_grove", "choir.hearttree" },
            ["rorgh"] = new[] { "rorgh.relay", "rorgh.chorus_hall", "rorgh.procession_gate" },
            ["unwritten"] = new[] { "unwritten.folio_cache", "unwritten.drafting_hall", "unwritten.cathedral" }
        };

        foreach (var pair in expected)
        {
            var order = EconomyBot.OpeningBuildOrder(pair.Key);
            Assert.NotEmpty(order);
            Assert.Equal(order.Count, order.Distinct(StringComparer.Ordinal).Count());
            foreach (var buildingId in pair.Value)
            {
                Assert.Contains(buildingId, order);
            }
        }

        Assert.Empty(EconomyBot.OpeningBuildOrder("unknown"));
    }

    [Fact]
    public void OpeningTemplates_ShiftEarlyHearthtapTimingForEarthans()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;

        static OwnUnit[] SevenWorkers(string workerType, Vec2 start) =>
            Enumerable.Range(1, 7)
                .Select(id => new OwnUnit(
                    id,
                    workerType,
                    start + new Vec2(id * 0.1f, 0f),
                    MovementClass.Terrestrial,
                    0.22f,
                    id == 1))
                .ToArray();

        OwnBuilding HqFor(string raceId) =>
            new(
                1,
                content.Catalog.GetBuildingsForRace(raceId)
                    .First(building => building.Role == BuildingRole.Headquarters).Id,
                BuildingRole.Headquarters,
                start,
                1.35f,
                true,
                0,
                true);

        var earthansContext = new BotContext(
            0,
            10,
            SevenWorkers("earthans.artisan", start),
            new BeliefState(),
            new BotEconomy(200, 0, 7, 20),
            new[] { HqFor("earthans") },
            new[] { new BotResourceNode(1, ResourceKind.Lumen, start + new Vec2(2f, 1f), 1200, false) });
        var earthansCommands = CreateBot("earthans", start).Decide(earthansContext);
        Assert.Contains(earthansCommands.OfType<BuildCommand>(),
            command => command.BuildingTypeId == "earthans.lantern_kiln");

        var choirContext = new BotContext(
            0,
            10,
            SevenWorkers("choir.forager", start),
            new BeliefState(),
            new BotEconomy(200, 0, 7, 20),
            new[] { HqFor("choir") },
            new[] { new BotResourceNode(1, ResourceKind.Lumen, start + new Vec2(2f, 1f), 1200, false) });
        var choirCommands = CreateBot("choir", start).Decide(choirContext);
        Assert.DoesNotContain(choirCommands.OfType<BuildCommand>(),
            command => command.BuildingTypeId == "choir.sunwell_bloom");
    }
}
