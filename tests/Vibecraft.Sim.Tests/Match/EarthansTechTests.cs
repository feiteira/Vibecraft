using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class EarthansTechTests
{
    private static (MatchSimulation Match, MatchBuilding DrillHall, MatchBuilding Kiln, MatchUnit[] Workers) PrepareEarthansMatch()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            width: 30,
            height: 8,
            nodes: new[]
            {
                (1.5, 1.5),
                (2.5, 6.5),
                (3.5, 1.5),
                (4.5, 6.5)
            });
        var workers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        Assert.Equal(6, workers.Length);
        var loamNode = match.Nodes
            .Where(node => node.Kind == ResourceKind.Loam)
            .OrderBy(node => node.Id)
            .First();
        var lumenNode = match.Nodes
            .Where(node => node.Kind == ResourceKind.Lumen)
            .OrderBy(node => node.Id)
            .First();

        match.Submit(new GatherCommand(0, workers.Skip(1).Select(unit => unit.Id).ToArray(), loamNode.Id));
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "earthans.drill_hall", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var drillHall = match.Buildings.Single(building => building.TypeId == "earthans.drill_hall");
        MatchTestSupport.RunUntil(
            match,
            () => drillHall.IsComplete && match.Players[0].Loam >= 100,
            3200);
        Assert.True(drillHall.IsComplete);

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "earthans.lantern_kiln", lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var kiln = match.Buildings.Single(building => building.TypeId == "earthans.lantern_kiln");
        MatchTestSupport.RunUntil(match, () => kiln.IsComplete, 1200);
        Assert.True(kiln.IsComplete);

        match.Submit(new GatherCommand(0, new[] { workers[0].Id, workers[1].Id }, lumenNode.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].Loam >= 1400 && match.Players[0].Lumen >= 600,
            6000);
        Assert.True(match.Players[0].Loam >= 1400, $"Loam={match.Players[0].Loam}");
        Assert.True(match.Players[0].Lumen >= 600, $"Lumen={match.Players[0].Lumen}");
        return (match, drillHall, kiln, workers);
    }

    [Fact]
    public void BuildingPrerequisite_BlocksPlacementUntilRequiredBuildingCompletes()
    {
        var match = MatchTestSupport.CreateSmallMatch("earthans", "earthans");
        var worker = match.Units.First(unit => unit.OwnerId == 0 && unit.Definition.IsWorker);
        var target = new Vec2(5f, 4f);
        var placement = match.CheckBuildingPlacement(0, "earthans.sky_dock", target);
        Assert.False(placement.Valid);
        Assert.Contains("Requires completed Drill Hall", placement.Reason);

        match.Submit(new BuildCommand(0, new[] { worker.Id }, "earthans.sky_dock", target));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("missing prerequisite", match.LastRejectedCommandDetail);
        Assert.DoesNotContain(match.Buildings, building => building.TypeId == "earthans.sky_dock");
    }

    [Fact]
    public void DrillYard_IsRequiredForTierTwoResearchAndGivesAlternateToConscriptionPost()
    {
        var (match, drillHall, _, _) = PrepareEarthansMatch();
        Assert.Contains("earthans.drill_yard", drillHall.Definition.Addons);
        Assert.Contains("earthans.conscription_post", drillHall.Definition.Addons);

        match.Submit(new ResearchUpgradeCommand(0, drillHall.Id, "earthans.attack_1"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.attack_1"), 360);
        Assert.True(match.HasUpgrade(0, "earthans.attack_1"));
        Assert.Equal(2, match.GetAttackBonus(0));

        match.Submit(new ResearchUpgradeCommand(0, drillHall.Id, "earthans.attack_2"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.False(match.HasUpgrade(0, "earthans.attack_2"));

        match.Submit(new BuildAddonCommand(0, drillHall.Id, "earthans.drill_yard"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("earthans.drill_yard", drillHall.AddonId);
        MatchTestSupport.RunUntil(match, () => drillHall.AddonComplete, 220);
        Assert.True(drillHall.AddonComplete);

        match.Submit(new BuildAddonCommand(0, drillHall.Id, "earthans.conscription_post"));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);

        match.Submit(new ResearchUpgradeCommand(0, drillHall.Id, "earthans.attack_2"));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.attack_2"), 460);
        Assert.True(match.HasUpgrade(0, "earthans.attack_2"));
        Assert.Equal(4, match.GetAttackBonus(0));
    }

    [Fact]
    public void BannerDoctrine_ImprovesPlantedStandardHpAndAuraRadius()
    {
        var (match, drillHall, _, workers) = PrepareEarthansMatch();
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "earthans.standards_hall", new Vec2(6.5f, 1.6f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var standardsHall = match.Buildings.Single(building => building.TypeId == "earthans.standards_hall");
        MatchTestSupport.RunUntil(match, () => standardsHall.IsComplete, 500);
        Assert.True(standardsHall.IsComplete);

        match.Submit(new TrainUnitCommand(0, drillHall.Id, "earthans.banner_guard"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard"),
            360);
        var guard = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard");
        match.Submit(new HoldUnitsCommand(0, new[] { guard.Id }));
        match.Step();

        match.Submit(new ResearchUpgradeCommand(0, standardsHall.Id, "earthans.standard_doctrine"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.standard_doctrine"), 400);
        Assert.True(match.HasUpgrade(0, "earthans.standard_doctrine"));
        Assert.Equal(150, match.GetStandardHpBonus(0));
        Assert.Equal(2, match.GetStandardAuraRadiusBonus(0));

        match.Submit(new PlantStandardCommand(0, guard.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var standard = Assert.Single(match.Standards);
        Assert.Equal(300, standard.MaxHp);
        Assert.Equal(300, standard.Hp);
        Assert.Equal(6f, standard.AuraRadius, 3);
    }

    [Fact]
    public void CourtMandateAndQuartermaster_ReduceCooldownsAndSpeedProduction()
    {
        var (match, drillHall, _, workers) = PrepareEarthansMatch();
        var hq = MatchTestSupport.Hq(match, 0);

        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.edict_mastery"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.edict_mastery"), 340);
        Assert.True(match.HasUpgrade(0, "earthans.edict_mastery"));
        Assert.Equal(100, match.GetEdictCooldownReductionTicks(0));
        Assert.Equal(200, match.GetCensusSurveyCooldownReductionTicks(0));

        match.Submit(new SetEdictCommand(0, "mountain"));
        match.Submit(new SurveyCommand(0, new Vec2(20f, 4f)));
        match.Submit(new CensusCommand(0));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(99, match.Players[0].EdictCooldownTicks);
        Assert.Equal(199, match.Players[0].SurveyCooldownTicks);
        Assert.Equal(599, match.Players[0].CensusCooldownTicks);

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "earthans.standards_hall", new Vec2(6.5f, 1.6f)));
        match.Step();
        var standardsHall = match.Buildings.Single(building => building.TypeId == "earthans.standards_hall");
        MatchTestSupport.RunUntil(match, () => standardsHall.IsComplete, 500);
        Assert.True(standardsHall.IsComplete);
        match.Submit(new ResearchUpgradeCommand(0, standardsHall.Id, "earthans.standard_doctrine"));
        match.Step();
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.standard_doctrine"), 400);
        match.Submit(new ResearchUpgradeCommand(0, standardsHall.Id, "earthans.quartermaster"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.quartermaster"), 460);
        Assert.True(match.HasUpgrade(0, "earthans.quartermaster"));
        Assert.Equal(10, match.GetProductionSpeedBonusPercent(0));

        var before = match.Units.Count(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.repeater_crossbow");
        match.Submit(new TrainUnitCommand(0, drillHall.Id, "earthans.repeater_crossbow"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var queuedAt = match.Tick;
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Count(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.repeater_crossbow") > before,
            300);
        var elapsed = match.Tick - queuedAt;
        Assert.InRange(elapsed, 230, 272);
        Assert.True(elapsed < 280, $"Production should be faster than base 280 ticks, was {elapsed}.");
    }

    [Fact]
    public void AugurAndFirecartAbilities_RevealMarkAndDamage()
    {
        var (match, drillHall, _, workers) = PrepareEarthansMatch();
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "earthans.sky_dock", new Vec2(7f, 6f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var skyDock = match.Buildings.Single(building => building.TypeId == "earthans.sky_dock");
        MatchTestSupport.RunUntil(match, () => skyDock.IsComplete, 2000);
        Assert.True(skyDock.IsComplete);

        match.Submit(new TrainUnitCommand(0, skyDock.Id, "earthans.augur"));
        match.Submit(new TrainUnitCommand(0, drillHall.Id, "earthans.firecart"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.augur") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.firecart"),
            600);
        var augur = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.augur");
        var firecart = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.firecart");
        match.Submit(new HoldUnitsCommand(0, new[] { augur.Id, firecart.Id }));
        match.Step();

        match.Submit(new CastAbilityCommand(0, augur.Id, "earthans.augur_farsight"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(augur.GetAbilityCooldownRemaining("earthans.augur_farsight") > 0);

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var nearPoint = augur.Body.Position + new Vec2(3f, 0f);
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, nearPoint));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, augur.Body.Position) <= 5.5f,
            400);
        Assert.True(Vec2.Distance(enemyWorker.Body.Position, augur.Body.Position) <= 5.5f);

        var speedBefore = match.ComputeUnitSpeedMultiplier(enemyWorker);
        match.Submit(new CastAbilityCommand(0, augur.Id, "earthans.augur_oathmark", enemyWorker.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "earthans.oathmarked");
        Assert.InRange(match.ComputeUnitSpeedMultiplier(enemyWorker), speedBefore * 0.79f, speedBefore * 0.81f);

        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, firecart.Body.Position + new Vec2(1f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, firecart.Body.Position) <= 2f,
            400);
        var hpBefore = enemyWorker.Hp;
        match.Submit(new CastAbilityCommand(0, firecart.Id, "earthans.fireburst"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(firecart.GetAbilityCooldownRemaining("earthans.fireburst") > 0);
        Assert.True(enemyWorker.Hp <= hpBefore - 18 || !enemyWorker.IsAlive,
            $"Expected Fireburst damage, hpBefore={hpBefore}, hpAfter={enemyWorker.Hp}, alive={enemyWorker.IsAlive}");
    }
}
