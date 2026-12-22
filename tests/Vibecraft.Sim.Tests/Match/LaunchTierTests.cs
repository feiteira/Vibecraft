using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class LaunchTierTests
{
    private static MatchSimulation CreateRichMatch(string race, string enemyRace = "earthans")
    {
        const int width = 24;
        const int height = 8;
        var grid = new TerrainGrid(
            width,
            height,
            Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(3f, 4f)),
                new StartLocation(1, new Vec2(20f, 4f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 6.5f), 1200)
            });
        var setups = new[]
        {
            new PlayerSetup(0, race, 0, 0, StartingLoam: 3000, StartingLumen: 1500),
            new PlayerSetup(1, enemyRace, 1, 1)
        };
        return new MatchSimulation(
            TestData.LoadMatchContent().Catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
    }

    private static MatchBuilding Build(MatchSimulation match, MatchUnit worker, string buildingTypeId, Vec2 position)
    {
        match.Submit(new BuildCommand(0, new[] { worker.Id }, buildingTypeId, position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var building = match.Buildings.Single(candidate =>
            candidate.OwnerId == 0 && candidate.TypeId == buildingTypeId);
        MatchTestSupport.RunUntil(match, () => building.IsComplete, 1400);
        Assert.True(building.IsComplete, $"{buildingTypeId} did not complete.");
        return building;
    }

    private static MatchUnit Train(MatchSimulation match, MatchBuilding building, string unitTypeId, bool actualOnly = true)
    {
        match.Submit(new TrainUnitCommand(0, building.Id, unitTypeId));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit =>
                unit.OwnerId == 0 &&
                unit.TypeId == unitTypeId &&
                (!actualOnly || !unit.IsEcho)),
            2500);
        return match.Units.First(unit =>
            unit.OwnerId == 0 &&
            unit.TypeId == unitTypeId &&
            (!actualOnly || !unit.IsEcho));
    }

    private static MatchUnit MoveEnemyWorkerNear(MatchSimulation match, MatchUnit origin, Vec2 target)
    {
        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, target));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, target) <= 1.0f,
            1400);
        return enemyWorker;
    }

    [Fact]
    public void EarthansCensor_StealthVeilAppliesStealthAndDamageBoostAndDoctrineResearchWorks()
    {
        var match = CreateRichMatch("earthans");
        var worker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var censorate = Build(match, worker, "earthans.censorate", new Vec2(6.5f, 4f));
        Assert.True(censorate.Definition.CanDecamp);

        var censor = Train(match, censorate, "earthans.censor");
        Assert.Contains("earthans.censor_veil", censor.Definition.Abilities);
        Assert.Equal(11.0, censor.Definition.Vision);
        Assert.Equal(6.2f, censor.Definition.AttackRange, 3);

        var visionBefore = match.GetUnitVision(censor);
        match.Submit(new CastAbilityCommand(0, censor.Id, "earthans.censor_veil"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(censor.IsStealthed);
        Assert.True(match.GetUnitAttackBonus(censor) >= 4);
        Assert.True(match.ComputeUnitSpeedMultiplier(censor) < 0.9f);
        Assert.True(censor.GetAbilityCooldownRemaining("earthans.censor_veil") > 0);

        match.Submit(new ResearchUpgradeCommand(0, censorate.Id, "earthans.censor_doctrine"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.censor_doctrine"), 420);
        Assert.True(match.HasUpgrade(0, "earthans.censor_doctrine"));
        Assert.True(match.GetAttackBonus(0) >= 2);
        Assert.True(match.GetUnitVision(censor) >= visionBefore + 1.0);
    }

    [Fact]
    public void RorghHymn_RadianceSpireProjectsFieldAndHymnBarrageDamagesVisibleEnemy()
    {
        var match = CreateRichMatch("rorgh");
        var worker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var spire = Build(match, worker, "rorgh.radiance_spire", new Vec2(6.5f, 4f));
        Assert.Equal(9f, spire.Definition.ProcessionRadius, 3);
        Assert.True(match.IsInProcessionField(0, new Vec2(10f, 4f)));

        var hymn = Train(match, spire, "rorgh.hymn");
        Assert.True(hymn.Definition.Warpable);
        Assert.Equal(7.4f, hymn.Definition.AttackRange, 3);
        Assert.Contains("rorgh.hymn_barrage", hymn.Definition.Abilities);

        var enemy = MoveEnemyWorkerNear(match, hymn, hymn.Body.Position + new Vec2(4f, 0f));
        var hpBefore = enemy.Hp;
        match.Submit(new CastAbilityCommand(0, hymn.Id, "rorgh.hymn_barrage", enemy.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(hymn.GetAbilityCooldownRemaining("rorgh.hymn_barrage") > 0);
        Assert.True(!enemy.IsAlive || enemy.Hp < hpBefore, $"enemy hp={enemy.Hp} before={hpBefore}");

        match.Submit(new ResearchUpgradeCommand(0, spire.Id, "rorgh.radiance_doctrine"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "rorgh.radiance_doctrine"), 420);
        Assert.True(match.HasUpgrade(0, "rorgh.radiance_doctrine"));
        Assert.True(match.GetAttackBonus(0) >= 2);
        Assert.True(match.GetVisionBonus(0) >= 1.0);
    }

    [Fact]
    public void UnwrittenTreatise_PalimpsestHallFieldsEchoAndRedlineBarrageDebuffs()
    {
        var match = CreateRichMatch("unwritten");
        var worker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var hall = Build(match, worker, "unwritten.palimpsest_hall", new Vec2(6.5f, 4f));
        Assert.Equal(7f, hall.Definition.FrameRadius, 3);
        Assert.True(match.IsInOwnFrame(0, hall.Position + new Vec2(7.1f, 0f)) == false);
        Assert.True(match.IsInOwnFrame(0, new Vec2(13.6f, 4f)) == false);

        var treatise = Train(match, hall, "unwritten.treatise");
        var echo = match.GetEcho(treatise);
        Assert.NotNull(echo);
        Assert.True(echo!.IsEcho);
        Assert.Equal(12, match.GetSupplyUsed(0));

        var reformBefore = match.GetEchoReformTicks(0);
        match.Submit(new ResearchUpgradeCommand(0, hall.Id, "unwritten.editorial_cycle"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "unwritten.editorial_cycle"), 420);
        Assert.True(match.HasUpgrade(0, "unwritten.editorial_cycle"));
        Assert.True(match.GetEchoReformTicks(0) <= reformBefore - 60);
        Assert.True(match.IsInOwnFrame(0, new Vec2(13.6f, 4f)));

        var enemy = MoveEnemyWorkerNear(match, treatise, treatise.Body.Position + new Vec2(4f, 0f));
        match.Submit(new CastAbilityCommand(0, treatise.Id, "unwritten.redline_barrage", enemy.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(treatise.GetAbilityCooldownRemaining("unwritten.redline_barrage") > 0);
        Assert.Contains(enemy.StatusEffects, status => status.Definition.Id == "unwritten.redlined");
        Assert.True(match.ComputeUnitSpeedMultiplier(enemy) < 0.9f);
    }
}
