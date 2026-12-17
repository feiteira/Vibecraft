using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class MatchCombatVisibilityTests
{
    [Fact]
    public void HiddenEnemies_CannotBeAttackedUntilVisible()
    {
        var match = MatchTestSupport.CreateWideMatch();
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var enemyHq = MatchTestSupport.Hq(match, 1);

        Assert.False(match.IsEntityVisibleTo(0, enemyHq.Id));
        Assert.DoesNotContain(match.GetVisibleEnemies(0), enemy => enemy.EntityId == enemyHq.Id);

        match.Submit(new AttackCommand(0, new[] { worker.Id }, enemyHq.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(0, match.AcceptedCommands);

        match.Submit(new MoveUnitsCommand(0, new[] { worker.Id }, new Vec2(25f, 4f)));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);

        MatchTestSupport.RunUntil(
            match,
            () => match.IsEntityVisibleTo(0, enemyHq.Id) &&
                  Vec2.Distance(worker.Body.Position, new Vec2(25f, 4f)) < 1.0f,
            700);

        Assert.True(match.IsEntityVisibleTo(0, enemyHq.Id));
        Assert.Contains(match.GetVisibleEnemies(0), enemy => enemy.EntityId == enemyHq.Id);

        match.Submit(new AttackCommand(0, new[] { worker.Id }, enemyHq.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(2, match.AcceptedCommands);
        Assert.Equal(UnitOrderKind.Attack, worker.Order);
    }

    [Fact]
    public void AttackCommand_DamagesAndEliminatesEnemyHeadquarters()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var attackers = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();
        var enemyHq = MatchTestSupport.Hq(match, 1);

        Assert.True(match.IsEntityVisibleTo(0, enemyHq.Id));

        match.Submit(new AttackCommand(0, attackers, enemyHq.Id));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
        Assert.Equal(0, match.RejectedCommands);

        var initialHp = enemyHq.Hp;
        MatchTestSupport.RunUntil(match, () => enemyHq.Hp < initialHp, 500);
        Assert.True(enemyHq.Hp < initialHp);
        Assert.True(match.Buildings.Single(building => building.Id == enemyHq.Id).IsAlive);

        MatchTestSupport.RunUntil(match, () => match.Outcome != MatchOutcome.Ongoing, 3000);

        Assert.Equal(MatchOutcome.Winner, match.Outcome);
        Assert.Equal(0, match.WinnerId);
        Assert.True(match.Players[1].IsEliminated);
        Assert.DoesNotContain(match.Buildings, building => building.OwnerId == 1);
        Assert.True(match.Players[1].BuildingsLost >= 1);
        Assert.Equal(0, match.RejectedCommands);
    }

    [Fact]
    public void DeterministicCommandScript_ReplaysToSameHash()
    {
        var first = MatchTestSupport.CreatePocMatch("earthans", "choir");
        var second = MatchTestSupport.CreatePocMatch("earthans", "choir");

        void Script(MatchSimulation match)
        {
            var workers = match.Units.Where(unit => unit.OwnerId == 0).OrderBy(unit => unit.Id).Select(unit => unit.Id).ToArray();
            var hq = MatchTestSupport.Hq(match, 0);
            var node = match.Nodes
                .Where(candidate => candidate.Kind == ResourceKind.Loam)
                .OrderBy(candidate => Vec2.DistanceSquared(candidate.Position, hq.Position))
                .ThenBy(candidate => candidate.Id)
                .First();
            match.Submit(new GatherCommand(0, workers, node.Id));
            var workerTypeId = match.Catalog.GetRace("earthans").WorkerUnitId;
            match.Submit(new TrainUnitCommand(0, hq.Id, workerTypeId));

            var starts = match.Players.OrderBy(player => player.Id).Select(player => match.Scenario.GetStart(player.StartSlot)).ToArray();
            var enemyWorkers = match.Units.Where(unit => unit.OwnerId == 1).Select(unit => unit.Id).ToArray();
            match.Submit(new MoveUnitsCommand(1, enemyWorkers, starts[0].Center + new Vec2(2f, 0f)));
        }

        Script(first);
        Script(second);
        for (var i = 0; i < 600; i++)
        {
            first.Step();
            second.Step();
        }

        Assert.Equal(first.DeterminismHash(), second.DeterminismHash());
        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(first.Players[0].Loam, second.Players[0].Loam);
        Assert.Equal(first.Players[0].LoamGathered, second.Players[0].LoamGathered);

        var third = MatchTestSupport.CreatePocMatch("earthans", "choir");
        for (var i = 0; i < 600; i++)
        {
            third.Step();
        }

        Assert.NotEqual(first.DeterminismHash(), third.DeterminismHash());
    }

    [Fact]
    public void RorghShields_AbsorbDamageBeforeHealth()
    {
        var match = MatchTestSupport.CreateSmallMatch("earthans", "rorgh");
        var attacker = match.Units.First(unit => unit.OwnerId == 0);
        var target = match.Units.First(unit => unit.OwnerId == 1);
        Assert.True(target.MaxShield > 0);
        Assert.Equal(target.MaxShield, target.Shield);
        Assert.True(match.IsEntityVisibleTo(0, target.Id));

        match.Submit(new AttackCommand(0, new[] { attacker.Id }, target.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        var sawShieldAbsorb = false;
        for (var i = 0; i < 1500 && match.Outcome == MatchOutcome.Ongoing && target.IsAlive; i++)
        {
            match.Step();
            if (target.IsAlive && target.Shield == 0 && target.Hp == target.MaxHp)
            {
                sawShieldAbsorb = true;
            }
        }

        Assert.True(sawShieldAbsorb, "Shield should deplete before health is damaged.");
        Assert.True(target.Shield < target.MaxShield || !target.IsAlive);
    }
}
