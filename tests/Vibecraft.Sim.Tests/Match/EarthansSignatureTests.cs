using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class EarthansSignatureTests
{
    private static MatchSimulation CreateMatchWithBannerGuard(out MatchUnit bannerGuard)
    {
        var match = MatchTestSupport.CreateSmallMatch("earthans", "earthans");
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var production = match.Catalog.GetBuilding("earthans.drill_hall");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, production.Id, new Vec2(5f, 4f)));
        match.Step();
        var productionBuilding = match.Buildings.Single(building => building.TypeId == production.Id);
        var loamNode = match.Nodes.First(node => node.Kind == ResourceKind.Loam && node.Position.X < 5f);
        var gatherers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Id != worker.Id)
            .OrderBy(unit => unit.Id)
            .Take(2)
            .Select(unit => unit.Id)
            .ToArray();
        match.Submit(new GatherCommand(0, gatherers, loamNode.Id));
        match.Step();
        for (var i = 0; i < 1600 && !(productionBuilding.IsComplete && match.Players[0].Loam >= 100); i++)
        {
            match.Step();
        }

        Assert.True(productionBuilding.IsComplete);
        match.Submit(new TrainUnitCommand(0, productionBuilding.Id, "earthans.banner_guard"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard"),
            800);
        bannerGuard = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard");
        match.Submit(new HoldUnitsCommand(0, new[] { bannerGuard.Id }));
        match.Step();
        return match;
    }

    [Fact]
    public void PlantStandard_CreatesAuraAndSharedDamageStandardThatCanBeDestroyed()
    {
        var match = CreateMatchWithBannerGuard(out var banner);
        var worker = match.Units.First(unit => unit.OwnerId == 0 && unit.Definition.IsWorker);
        var workerArmorBefore = match.GetUnitArmorTotal(worker);
        var bannerArmorBefore = match.GetUnitArmorTotal(banner);
        var enemyWorkers = match.Units.Where(unit => unit.OwnerId == 1).Select(unit => unit.Id).ToArray();

        match.Submit(new PlantStandardCommand(0, banner.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var standard = Assert.Single(match.Standards);
        Assert.Equal(banner.Id, standard.SourceUnitId);
        Assert.True(banner.StandardCooldownTicks > 0);
        Assert.Equal(bannerArmorBefore + 1, match.GetUnitArmorTotal(banner));
        Assert.Equal(workerArmorBefore, match.GetUnitArmorTotal(worker));

        match.Submit(new PlantStandardCommand(0, banner.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        Assert.True(match.IsEntityVisibleTo(1, banner.Id));
        match.Submit(new AttackCommand(1, enemyWorkers, banner.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        var sawSharedDamage = false;
        for (var i = 0; i < 500 && banner.IsAlive; i++)
        {
            match.Step();
            if (standard.IsAlive && banner.Hp < banner.MaxHp && standard.Hp < standard.MaxHp)
            {
                sawSharedDamage = true;
                break;
            }
        }

        Assert.True(sawSharedDamage, "Standard should absorb part of damage dealt to nearby infantry.");

        if (standard.IsAlive)
        {
            Assert.True(match.IsEntityVisibleTo(1, standard.Id));
            match.Submit(new AttackCommand(1, enemyWorkers, standard.Id));
            match.Step();
            MatchTestSupport.RunUntil(match, () => !match.Standards.Any(), 1800);
        }

        Assert.DoesNotContain(match.Standards, candidate => candidate.Id == standard.Id);
        Assert.Equal(1, match.RejectedCommands);
    }

    [Fact]
    public void DecampAndEncamp_RelocateProductionAndDisableItWhileMoving()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var catalog = match.Catalog;
        Assert.True(catalog.GetBuilding("earthans.drill_hall").CanDecamp);
        Assert.True(catalog.GetBuilding("earthans.sky_dock").CanDecamp);
        Assert.False(catalog.GetBuilding("earthans.chancery").CanDecamp);
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var productionDefinition = catalog.GetBuilding("earthans.drill_hall");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, productionDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        var production = match.Buildings.Single(building => building.TypeId == productionDefinition.Id);
        MatchTestSupport.RunUntil(match, () => production.IsComplete, 900);
        Assert.True(production.IsComplete);

        var target = new Vec2(7.5f, 6f);
        match.Submit(new DecampBuildingCommand(0, production.Id, target));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(production.IsRelocating);
        match.Submit(new TrainUnitCommand(0, production.Id, "earthans.repeater_crossbow"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(0, production.QueueCount);

        MatchTestSupport.RunUntil(match, () => !production.IsRelocating, 400);
        Assert.False(production.IsRelocating);
        Assert.True(Vec2.Distance(production.Position, target) < 0.15f);
        match.Submit(new TrainUnitCommand(0, production.Id, "earthans.repeater_crossbow"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(1, production.QueueCount);

        match.Submit(new CancelTrainingCommand(0, production.Id));
        match.Step();
        match.Submit(new DecampBuildingCommand(0, production.Id, new Vec2(6.5f, 6f)));
        match.Step();
        Assert.True(production.IsRelocating);
        match.Step();
        match.Submit(new EncampBuildingCommand(0, production.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.False(production.IsRelocating);
    }

    [Fact]
    public void CensusCommand_SpawnsTemporaryWorkerAndExpires()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var initialIds = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToHashSet();
        match.Submit(new CensusCommand(0));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(150, match.Players[0].Loam);
        Assert.True(match.Players[0].CensusCooldownTicks > 0);
        var temporary = match.Units.Single(unit => unit.OwnerId == 0 && !initialIds.Contains(unit.Id));
        Assert.True(temporary.ExpiresAtTick > match.Tick);
        Assert.Equal(7, match.GetSupplyUsed(0));

        match.Submit(new CensusCommand(0));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        MatchTestSupport.RunUntil(
            match,
            () => !match.Units.Any(unit => unit.Id == temporary.Id),
            620);
        Assert.DoesNotContain(match.Units, unit => unit.Id == temporary.Id);
        Assert.Equal(6, match.GetSupplyUsed(0));
    }

    [Fact]
    public void SurveyCommand_RevealsTargetAreaTemporarily()
    {
        var match = MatchTestSupport.CreateWideMatch();
        var enemyHq = MatchTestSupport.Hq(match, 1);
        Assert.False(match.IsEntityVisibleTo(0, enemyHq.Id));
        match.Submit(new SurveyCommand(0, enemyHq.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(match.IsEntityVisibleTo(0, enemyHq.Id));
        Assert.Contains(match.GetVisibleEnemies(0), enemy => enemy.EntityId == enemyHq.Id);
        Assert.True(match.Players[0].SurveyCooldownTicks > 0);

        match.Submit(new SurveyCommand(0, enemyHq.Position));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        MatchTestSupport.RunUntil(match, () => !match.IsEntityVisibleTo(0, enemyHq.Id), 130);
        Assert.False(match.IsEntityVisibleTo(0, enemyHq.Id));
    }
}
