using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotCoordinationTests
{
    private static OwnUnit Unit(
        int id,
        string typeId,
        Vec2 position,
        MovementClass movementClass = MovementClass.Terrestrial,
        bool idle = false,
        int? gatherNodeId = null) =>
        new(
            id,
            typeId,
            position,
            movementClass,
            0.24f,
            idle,
            gatherNodeId);

    private static OwnBuilding Building(
        int id,
        string typeId,
        BuildingRole role,
        Vec2 position,
        bool complete = true) =>
        new(id, typeId, role, position, 1.0f, complete, 0, complete);

    private static BattleContext CreateBase(string race, Vec2 start)
    {
        var content = AiTestData.LoadMatchContent();
        var raceDef = content.Catalog.GetRace(race);
        var workerType = raceDef.WorkerUnitId;
        return new BattleContext(content, race, raceDef, workerType, start);
    }

    private sealed record BattleContext(
        MatchContent Content,
        string Race,
        RaceDefinition RaceDef,
        string WorkerType,
        Vec2 Start)
    {
        public EconomyBot CreateBot(Vec2 enemyHint, BotDifficulty difficulty = BotDifficulty.Normal) =>
            new(Content.Catalog, Content.Scenario.Grid, enemyHint, difficulty);
    }

    [Fact]
    public void EconomyBot_ScoutsEnemyBaseWhenNoEnemyIntelExists()
    {
        var battle = CreateBase("earthans", new Vec2(5.5f, 12f));
        var enemyHint = new Vec2(34.5f, 12f);
        var units = new List<OwnUnit>();
        for (var i = 1; i <= 6; i++)
        {
            units.Add(Unit(i, battle.WorkerType, battle.Start + new Vec2(i * 0.2f, 0f), idle: false, gatherNodeId: null));
        }

        units.Add(Unit(20, "earthans.repeater_crossbow", battle.Start + new Vec2(1f, 0f), idle: true));
        var context = new BotContext(
            0,
            10,
            units,
            new BeliefState(),
            new BotEconomy(200, 0, 7, 15),
            new[] { Building(1, "earthans.chancery", BuildingRole.Headquarters, battle.Start) },
            Array.Empty<BotResourceNode>());
        var commands = battle.CreateBot(enemyHint).Decide(context);

        var scout = Assert.Single(commands.OfType<MoveUnitsCommand>());
        Assert.Equal(new[] { 20 }, scout.UnitIds);
        Assert.Equal(enemyHint, scout.Target);
    }

    [Fact]
    public void EconomyBot_ExpandsTowardDistantResourceCluster()
    {
        var battle = CreateBase("earthans", new Vec2(5.5f, 12f));
        var enemyHint = new Vec2(34.5f, 12f);
        var units = new List<OwnUnit>();
        for (var i = 1; i <= 12; i++)
        {
            var idle = i is 1 or 2;
            units.Add(Unit(i, battle.WorkerType, battle.Start + new Vec2((i % 4) * 0.3f, (i / 4) * 0.3f), idle: idle, gatherNodeId: null));
        }

        var buildings = new[]
        {
            Building(1, "earthans.chancery", BuildingRole.Headquarters, battle.Start),
            Building(2, "earthans.drill_hall", BuildingRole.Production, battle.Start + new Vec2(2.5f, 0f)),
            Building(3, "earthans.lantern_kiln", BuildingRole.Hearthtap, battle.Start + new Vec2(-1f, 2f))
        };
        var nodes = new[]
        {
            new BotResourceNode(1, ResourceKind.Loam, new Vec2(3f, 11f), 900, false),
            new BotResourceNode(2, ResourceKind.Lumen, new Vec2(3f, 14f), 1200, true),
            new BotResourceNode(3, ResourceKind.Loam, new Vec2(11.5f, 4f), 900, false),
            new BotResourceNode(4, ResourceKind.Lumen, new Vec2(12f, 5f), 1200, false)
        };
        var context = new BotContext(
            0,
            10,
            units,
            new BeliefState(),
            new BotEconomy(800, 100, 12, 25),
            buildings,
            nodes);
        var commands = battle.CreateBot(enemyHint).Decide(context);

        var expansion = commands.OfType<BuildCommand>().SingleOrDefault(command => command.BuildingTypeId == "earthans.chancery");
        Assert.True(expansion is not null, string.Join(" | ", commands.Select(command => command.ToString())));
        Assert.True(Vec2.Distance(expansion!.Target, battle.Start) >= 5f,
            $"Expansion should be away from the main base; target={expansion.Target}");
    }

    [Fact]
    public void EconomyBot_DefendsBaseThreatAndRequestsTeamDefense()
    {
        var battle = CreateBase("earthans", new Vec2(5f, 5f));
        var coordinator = new TeamCoordinator(
            new[] { new Vec2(5f, 5f) },
            new Dictionary<int, Vec2> { [1] = new Vec2(25f, 5f) });
        var belief = new BeliefState();
        belief.Update(10, new[] { new VisibleEnemy(99, "choir.wolfpack", new Vec2(6f, 5.5f)) });
        var units = new[]
        {
            Unit(20, "earthans.banner_guard", new Vec2(5.5f, 5f), idle: true),
            Unit(21, "earthans.repeater_crossbow", new Vec2(5.5f, 6f), idle: false)
        };
        for (var i = 1; i <= 6; i++)
        {
            units = units.Append(Unit(i, battle.WorkerType, new Vec2(4f + i * 0.15f, 5f), idle: false)).ToArray();
        }

        var context = new BotContext(
            0,
            10,
            units,
            belief,
            new BotEconomy(300, 0, 8, 15),
            new[] { Building(1, "earthans.chancery", BuildingRole.Headquarters, new Vec2(5f, 5f)) },
            Array.Empty<BotResourceNode>(),
            coordinator);
        var commands = battle.CreateBot(new Vec2(25f, 5f)).Decide(context);

        var attack = Assert.Single(commands.OfType<AttackCommand>());
        Assert.Equal(99, attack.TargetId);
        Assert.Contains(20, attack.UnitIds);
        Assert.Contains(21, attack.UnitIds);
        Assert.True(coordinator.TryGetDefenseRequest(2, 10, 120, out var request));
        Assert.Equal(0, request.RequesterPlayerId);
        Assert.Equal(new Vec2(6f, 5.5f), request.Position);
    }

    [Fact]
    public void EconomyBot_RespondsToTeammateDefenseRequestAndUsesSharedAttackGoal()
    {
        var battle = CreateBase("choir", new Vec2(25f, 10f));
        var coordinator = new TeamCoordinator(
            new[] { new Vec2(15f, 10f), new Vec2(25f, 10f) },
            new Dictionary<int, Vec2>
            {
                [0] = new Vec2(5f, 10f),
                [3] = new Vec2(35f, 10f)
            });
        coordinator.RequestDefense(1, new Vec2(20f, 8f), 10);
        var belief = new BeliefState();
        var units = new[]
        {
            Unit(20, "choir.wolfpack", new Vec2(24f, 10f), idle: true)
        };
        for (var i = 1; i <= 6; i++)
        {
            units = units.Append(Unit(i, battle.WorkerType, new Vec2(24f + i * 0.1f, 10f), idle: false)).ToArray();
        }

        var context = new BotContext(
            2,
            10,
            units,
            belief,
            new BotEconomy(200, 0, 7, 15),
            new[] { Building(1, "choir.hearthroot", BuildingRole.Headquarters, new Vec2(25f, 10f)) },
            Array.Empty<BotResourceNode>(),
            coordinator);
        var commands = battle.CreateBot(new Vec2(5f, 10f)).Decide(context);
        var defense = Assert.Single(commands.OfType<AttackMoveCommand>());
        Assert.Equal(new Vec2(20f, 8f), defense.Target);

        // Five idle combat units with stale building intel attack the shared team goal.
        var intelBelief = new BeliefState();
        intelBelief.Update(5, new[] { new VisibleEnemy(50, "earthans.chancery", new Vec2(5f, 10f), IsBuilding: true) });
        intelBelief.Update(10, Array.Empty<VisibleEnemy>());
        var waveUnits = new List<OwnUnit>();
        for (var i = 1; i <= 6; i++)
        {
            waveUnits.Add(Unit(i, battle.WorkerType, new Vec2(25f, 10f), idle: false));
        }

        for (var i = 0; i < 5; i++)
        {
            waveUnits.Add(Unit(20 + i, "choir.wolfpack", new Vec2(23f + i * 0.2f, 10f), idle: true));
        }

        var waveCoordinator = new TeamCoordinator(
            new[] { new Vec2(15f, 10f), new Vec2(25f, 10f) },
            new Dictionary<int, Vec2>
            {
                [0] = new Vec2(5f, 10f),
                [3] = new Vec2(35f, 10f)
            });
        var waveContext = new BotContext(
            2,
            10,
            waveUnits,
            intelBelief,
            new BotEconomy(200, 0, 11, 15),
            new[] { Building(1, "choir.hearthroot", BuildingRole.Headquarters, new Vec2(25f, 10f)) },
            Array.Empty<BotResourceNode>(),
            waveCoordinator);
        var waveCommands = battle.CreateBot(new Vec2(5f, 10f)).Decide(waveContext);
        var wave = Assert.Single(waveCommands.OfType<AttackMoveCommand>());
        Assert.Equal(waveCoordinator.DefaultAttackGoal, wave.Target);
    }
}
