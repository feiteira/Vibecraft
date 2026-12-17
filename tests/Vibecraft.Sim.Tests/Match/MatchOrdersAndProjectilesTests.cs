using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MatchOrdersAndProjectilesTests
{
    [Fact]
    public void RangedAttack_FiresProjectileAndAppliesDamageOnImpact()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var catalog = match.Catalog;
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var productionDefinition = catalog.GetBuilding("earthans.drill_hall");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, productionDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var production = match.Buildings.Single(building => building.TypeId == productionDefinition.Id);
        MatchTestSupport.RunUntil(match, () => production.IsComplete, 1200);
        Assert.True(production.IsComplete);

        match.Submit(new TrainUnitCommand(0, production.Id, "earthans.repeater_crossbow"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.repeater_crossbow"),
            800);
        var shooter = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.repeater_crossbow");
        var enemyHq = MatchTestSupport.Hq(match, 1);
        Assert.True(match.IsEntityVisibleTo(0, enemyHq.Id));

        match.Submit(new AttackCommand(0, new[] { shooter.Id }, enemyHq.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Contains(match.Projectiles, projectile =>
            projectile.OwnerId == 0 && projectile.SourceUnitId == shooter.Id && projectile.TargetEntityId == enemyHq.Id);

        var initialHp = enemyHq.Hp;
        MatchTestSupport.RunUntil(match, () => enemyHq.Hp < initialHp, 60);
        Assert.True(enemyHq.Hp < initialHp, "Projectile impact should damage the target.");
        Assert.DoesNotContain(match.Projectiles, projectile => projectile.TargetEntityId == enemyHq.Id);
    }

    [Fact]
    public void HoldCommand_StopsUnitAndKeepsItInPlace()
    {
        var match = MatchTestSupport.CreateWideMatch();
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        match.Submit(new MoveUnitsCommand(0, new[] { worker.Id }, new Vec2(12f, 4f)));
        match.Step();
        match.Step();
        match.Submit(new HoldUnitsCommand(0, new[] { worker.Id }));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Hold, worker.Order);
        var held = worker.Body.Position;
        for (var i = 0; i < 25; i++)
        {
            match.Step();
        }

        Assert.Equal(UnitOrderKind.Hold, worker.Order);
        Assert.True(Vec2.Distance(worker.Body.Position, held) < 0.08f);
    }

    [Fact]
    public void PatrolCommand_MovesBetweenOriginAndTarget()
    {
        const int width = 30;
        const int height = 8;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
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
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(28.5f, 6.5f), 900)
            },
            "patrol_test",
            "Patrol Test");
        var match = new MatchSimulation(
            MatchTestSupport.Content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var origin = worker.Body.Position;
        var target = new Vec2(6f, 4f);
        match.Submit(new PatrolUnitsCommand(0, new[] { worker.Id }, target));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Patrol, worker.Order);

        var visitedTarget = false;
        var returnedNearOrigin = false;
        for (var i = 0; i < 400; i++)
        {
            match.Step();
            if (Vec2.Distance(worker.Body.Position, target) <= 1.0f)
            {
                visitedTarget = true;
            }

            if (visitedTarget && Vec2.Distance(worker.Body.Position, origin) <= 1.2f)
            {
                returnedNearOrigin = true;
                break;
            }
        }

        Assert.True(visitedTarget, "Patrol should reach its target point.");
        Assert.True(returnedNearOrigin, "Patrol should return toward its origin after reaching the target.");
        Assert.Equal(UnitOrderKind.Patrol, worker.Order);
    }

    [Fact]
    public void RallyPoint_SendsNewlyTrainedWorkersToTheRallyLocation()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        var rally = new Vec2(4f, 2f);
        match.Submit(new RallyPointCommand(0, hq.Id, rally));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(rally, hq.RallyPoint);

        var existingIds = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToHashSet();
        match.Submit(new TrainUnitCommand(0, hq.Id, "earthans.artisan"));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && !existingIds.Contains(unit.Id)),
            500);
        var newWorker = match.Units.Single(unit => unit.OwnerId == 0 && !existingIds.Contains(unit.Id));

        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(newWorker.Body.Position, rally) <= 0.7f,
            300);
        Assert.True(Vec2.Distance(newWorker.Body.Position, rally) <= 0.7f, "Trained unit should move to the rally point.");
    }

    [Fact]
    public void RallyPoint_ValidationObservationAndHashCoverRallyState()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        var enemyHq = MatchTestSupport.Hq(match, 1);
        var rally = new Vec2(4f, 2f);

        match.Submit(new RallyPointCommand(0, hq.Id, new Vec2(-1f, 2f)));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Null(hq.RallyPoint);

        match.Submit(new RallyPointCommand(0, enemyHq.Id, rally));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);
        Assert.Null(enemyHq.RallyPoint);

        match.Submit(new RallyPointCommand(0, hq.Id, rally));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);
        Assert.Equal(rally, hq.RallyPoint);
        var observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hq.Id);
        Assert.Equal(rally, observed.RallyPoint);

        var baseline = MatchTestSupport.CreateSmallMatch();
        var baselineHq = MatchTestSupport.Hq(baseline, 0);
        Assert.NotNull(baselineHq);
        baseline.Step();
        Assert.NotEqual(baseline.DeterminismHash(), match.DeterminismHash());
    }
}
