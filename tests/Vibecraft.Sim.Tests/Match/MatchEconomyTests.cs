using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class MatchEconomyTests
{
    [Fact]
    public void NewMatch_InitializesHeadquartersWorkersSupplyAndNodes()
    {
        var match = MatchTestSupport.CreatePocMatch("earthans", "choir");

        Assert.Equal(MatchOutcome.Ongoing, match.Outcome);
        Assert.Equal(0, match.Tick);
        Assert.Equal(2, match.Players.Count);
        Assert.Equal(2, match.Buildings.Count);
        Assert.Equal(12, match.Units.Count);
        Assert.Equal(130, match.Nodes.Count);
        Assert.Equal(200, match.Players[0].Loam);
        Assert.Equal(0, match.Players[0].Lumen);
        Assert.Equal(6, match.GetSupplyUsed(0));
        Assert.Equal(15, match.GetSupplyCap(0));

        foreach (var player in match.Players)
        {
            var hq = Assert.Single(match.Buildings.Where(building => building.OwnerId == player.Id));
            Assert.True(hq.IsComplete);
            Assert.Equal(BuildingRole.Headquarters, hq.Definition.Role);
            Assert.Equal(hq.MaxHp, hq.Hp);
            var workerId = match.Catalog.GetRace(player.RaceId).WorkerUnitId;
            Assert.Equal(6, match.Units.Count(unit => unit.OwnerId == player.Id && unit.TypeId == workerId));
        }

        var allIds = match.Units.Select(unit => unit.Id)
            .Concat(match.Buildings.Select(building => building.Id))
            .Concat(match.Nodes.Select(node => node.Id))
            .ToArray();
        Assert.Equal(allIds.Length, allIds.Distinct().Count());
    }

    [Fact]
    public void GatherCommand_MovesWorkerHarvestsAndDepositsLoam()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var node = match.Nodes.First(candidate => candidate.Kind == ResourceKind.Loam);
        var workers = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();
        var initialAmount = node.Remaining;

        match.Submit(new GatherCommand(0, workers, node.Id));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
        Assert.Equal(0, match.RejectedCommands);

        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].LoamGathered > 0 && node.Remaining < initialAmount,
            1200);

        Assert.True(match.Players[0].Loam > 200, $"Expected gathered Loam, bank was {match.Players[0].Loam}.");
        Assert.True(match.Players[0].LoamGathered > 0);
        Assert.True(node.Remaining < initialAmount, "The Loam bed should be finite and deplete as it is gathered.");
        Assert.All(
            match.Units.Where(unit => unit.OwnerId == 0),
            unit => Assert.Equal(UnitOrderKind.Gather, unit.Order));
    }

    [Fact]
    public void LumenGathering_RequiresCompletedOwnedHearthtap()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var player = match.Players[0];
        var lumenNode = match.Nodes.Single(node => node.Kind == ResourceKind.Lumen && node.Position.X < 5f);
        var workerIds = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();
        var tapDefinition = match.Catalog.GetBuildingsForRace(player.RaceId)
            .Single(building => building.Role == BuildingRole.Hearthtap);

        match.Submit(new GatherCommand(0, workerIds, lumenNode.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(0, match.Players[0].Lumen);

        match.Submit(new BuildCommand(0, new[] { workerIds[0] }, tapDefinition.Id, lumenNode.Position));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);

        match.Step();
        Assert.False(match.Buildings.Single(building => building.Definition.Role == BuildingRole.Hearthtap).IsComplete);
        match.Submit(new GatherCommand(0, workerIds, lumenNode.Id));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);

        var tap = match.Buildings.Single(building => building.Definition.Role == BuildingRole.Hearthtap);
        MatchTestSupport.RunUntil(match, () => tap.IsComplete, 1000);
        Assert.True(tap.IsComplete);
        Assert.Equal(tap.Id, lumenNode.ExtractorBuildingId);

        match.Submit(new GatherCommand(0, workerIds, lumenNode.Id));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].LumenGathered > 0 && lumenNode.Remaining < lumenNode.InitialAmount,
            1500);

        Assert.True(match.Players[0].Lumen > 0);
        Assert.True(match.Players[0].LumenGathered > 0);
        Assert.True(lumenNode.Remaining < lumenNode.InitialAmount);
    }

    [Fact]
    public void FinishingHearthtap_AutomaticallyStartsBuilderMiningLumen()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var lumenNode = match.Nodes.Single(node => node.Kind == ResourceKind.Lumen && node.Position.X < 5f);
        var builder = match.Units.First(unit => unit.OwnerId == 0);
        var tapDefinition = match.Catalog.GetBuildingsForRace("earthans")
            .Single(building => building.Role == BuildingRole.Hearthtap);

        match.Submit(new BuildCommand(0, new[] { builder.Id }, tapDefinition.Id, lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        var tap = match.Buildings.Single(building => building.Definition.Role == BuildingRole.Hearthtap);
        MatchTestSupport.RunUntil(match, () => tap.IsComplete, 1000);
        Assert.True(tap.IsComplete);

        match.Step();
        Assert.Equal(UnitOrderKind.Gather, builder.Order);
        Assert.Equal(lumenNode.Id, builder.GatherNodeId);

        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].LumenGathered > 0 && lumenNode.Remaining < lumenNode.InitialAmount,
            1500);
        Assert.True(match.Players[0].LumenGathered > 0);
        Assert.True(lumenNode.Remaining < lumenNode.InitialAmount);
    }

    [Fact]
    public void DestroyedHearthtap_FreesTheWellAndBlocksFurtherLumenGathering()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var lumenNode = match.Nodes.Single(node => node.Kind == ResourceKind.Lumen && node.Position.X < 5f);
        var p0Worker = match.Units.First(unit => unit.OwnerId == 0);
        var tapDefinition = match.Catalog.GetBuildingsForRace("earthans")
            .Single(building => building.Role == BuildingRole.Hearthtap);

        match.Submit(new BuildCommand(0, new[] { p0Worker.Id }, tapDefinition.Id, lumenNode.Position));
        match.Step();
        var tap = match.Buildings.Single(building => building.Definition.Role == BuildingRole.Hearthtap);
        MatchTestSupport.RunUntil(match, () => tap.IsComplete, 1000);
        Assert.True(tap.IsComplete);
        Assert.Equal(tap.Id, lumenNode.ExtractorBuildingId);
        Assert.True(match.IsEntityVisibleTo(1, tap.Id));

        var enemyWorkers = match.Units.Where(unit => unit.OwnerId == 1).Select(unit => unit.Id).ToArray();
        match.Submit(new AttackCommand(1, enemyWorkers, tap.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        MatchTestSupport.RunUntil(match, () => !match.Buildings.Any(building => building.Id == tap.Id), 2500);
        Assert.DoesNotContain(match.Buildings, building => building.Id == tap.Id);
        Assert.Null(lumenNode.ExtractorBuildingId);

        var p0Workers = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();
        match.Submit(new GatherCommand(0, p0Workers, lumenNode.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
    }

    [Fact]
    public void BuildingsAndTraining_SpendResourcesIncreaseSupplyAndSpawnUnits()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var player = match.Players[0];
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var hq = MatchTestSupport.Hq(match, 0);
        var supplyDefinition = match.Catalog.GetBuildingsForRace(player.RaceId)
            .Single(building => building.Role == BuildingRole.Supply);
        var workerDefinition = match.Catalog.GetUnit(worker.TypeId);
        var combatDefinition = match.Catalog.Units.Values.First(unit => unit.RaceId == player.RaceId && !unit.IsWorker);

        Assert.Equal(15, match.GetSupplyCap(0));
        match.Submit(new BuildCommand(0, new[] { worker.Id }, supplyDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
        Assert.Equal(100, player.Loam);

        var supply = match.Buildings.Single(building => building.TypeId == supplyDefinition.Id);
        MatchTestSupport.RunUntil(match, () => supply.IsComplete, 900);
        Assert.True(supply.IsComplete);
        Assert.Equal(23, match.GetSupplyCap(0));
        Assert.Equal(100, player.Loam);

        match.Submit(new TrainUnitCommand(0, hq.Id, combatDefinition.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        match.Submit(new TrainUnitCommand(0, hq.Id, worker.TypeId));
        match.Step();
        Assert.Equal(50, player.Loam);
        Assert.Equal(7, match.GetSupplyUsed(0));
        Assert.Equal(1, hq.QueueCount);

        MatchTestSupport.RunUntil(match, () => hq.QueueCount == 0, 400);
        Assert.Equal(0, hq.QueueCount);
        Assert.Equal(7, match.Units.Count(unit => unit.OwnerId == 0 && unit.TypeId == worker.TypeId));
        Assert.Equal(1, player.UnitsTrained);
        Assert.Equal(1, player.WorkersTrained);
        Assert.True(workerDefinition.TrainTicks > 0);

        match.Submit(new BuildCommand(
            0,
            new[] { worker.Id },
            match.Catalog.GetBuildingsForRace(player.RaceId)
                .Single(building => building.Role == BuildingRole.Headquarters).Id,
            new Vec2(8f, 1f)));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);
        Assert.Equal(50, player.Loam);
    }

    [Fact]
    public void ExpansionHeadquarters_CanBeBuiltAndTrainsWorkers()
    {
        var match = MatchTestSupport.CreateSmallMatch(startingLoam: 1000);
        var player = match.Players[0];
        var worker = match.Units.First(unit => unit.IsAlive && unit.OwnerId == 0 && unit.Definition.IsWorker);
        var hqDefinition = match.Catalog.GetBuildingsForRace("earthans")
            .Single(building => building.Role == BuildingRole.Headquarters);

        Assert.Equal(15, match.GetSupplyCap(0));
        Assert.Equal(1000, player.Loam);

        var placement = match.CheckBuildingPlacement(0, hqDefinition.Id, new Vec2(5.5f, 4f));
        Assert.True(placement.Valid, placement.Reason);

        match.Submit(new BuildCommand(0, new[] { worker.Id }, hqDefinition.Id, placement.Target));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(600, player.Loam);

        var expansion = match.Buildings.Single(building =>
            building.OwnerId == 0 &&
            building.TypeId == hqDefinition.Id &&
            Vec2.DistanceSquared(building.Position, placement.Target) < 0.0001f);
        Assert.False(expansion.IsComplete);
        Assert.Equal(15, match.GetSupplyCap(0));

        MatchTestSupport.RunUntil(match, () => expansion.IsComplete, 1500);
        Assert.True(
            expansion.IsComplete,
            $"Expansion headquarters did not complete; progress={expansion.BuildProgressTicks}.");
        Assert.Equal(30, match.GetSupplyCap(0));

        match.Submit(new TrainUnitCommand(0, expansion.Id, worker.TypeId));
        match.Step();
        Assert.Equal(2, match.AcceptedCommands);
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(1, expansion.QueueCount);
        Assert.Equal(7, match.GetSupplyUsed(0));
        var observed = match.Observe(0).OwnBuildings
            .Single(building => building.BuildingId == expansion.Id);
        Assert.Equal(new[] { worker.TypeId }, observed.QueueUnitTypeIds);
    }

    [Fact]
    public void Commands_ValidateOwnershipResourcesAndWorkers()
    {
        var match = MatchTestSupport.CreateSmallMatch("earthans", "choir");
        var enemyWorker = match.Units.First(unit => unit.OwnerId == 1);
        var ownWorker = match.Units.First(unit => unit.OwnerId == 0);
        var enemyHq = MatchTestSupport.Hq(match, 1);
        var ownHq = MatchTestSupport.Hq(match, 0);
        var ownLoam = match.Nodes.First(node => node.Kind == ResourceKind.Loam);

        match.Submit(new MoveUnitsCommand(0, new[] { enemyWorker.Id }, new Vec2(4f, 4f)));
        match.Submit(new GatherCommand(0, new[] { enemyWorker.Id }, ownLoam.Id));
        match.Submit(new TrainUnitCommand(0, enemyHq.Id, ownWorker.TypeId));
        match.Submit(new GatherCommand(0, new[] { ownWorker.Id }, ownHq.Id));
        match.Submit(new AttackCommand(0, new[] { ownWorker.Id }, ownHq.Id));
        match.Submit(new CastAbilityCommand(0, ownWorker.Id, "earthans.lantern_mend"));
        match.Step();

        Assert.Equal(6, match.RejectedCommands);
        Assert.Equal(0, match.AcceptedCommands);
        Assert.Equal(200, match.Players[0].Loam);
        Assert.Equal(6, match.Units.Count(unit => unit.OwnerId == 0));
    }

    [Fact]
    public void ResumeBuildCommand_ContinuesPausedProgressWithoutChargingResources()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var player = match.Players[0];
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var supplyDefinition = match.Catalog.GetBuildingsForRace(player.RaceId)
            .Single(building => building.Role == BuildingRole.Supply);

        match.Submit(new BuildCommand(0, new[] { worker.Id }, supplyDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(100, player.Loam);

        var supply = match.Buildings.Single(building => building.TypeId == supplyDefinition.Id);
        MatchTestSupport.RunUntil(match, () => supply.BuildProgressTicks >= 40, 900);
        Assert.False(supply.IsComplete);
        Assert.True(supply.BuildProgressTicks >= 40);

        match.Submit(new StopUnitsCommand(0, new[] { worker.Id }));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Idle, worker.Order);
        var pausedProgress = supply.BuildProgressTicks;
        Assert.True(pausedProgress > 0 && pausedProgress < supply.BuildTicksRequired);

        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.Equal(pausedProgress, supply.BuildProgressTicks);
        Assert.False(supply.IsComplete);

        var loamBeforeResume = player.Loam;
        match.Submit(new ResumeBuildCommand(0, new[] { worker.Id }, supply.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(loamBeforeResume, player.Loam);
        Assert.Equal(UnitOrderKind.Build, worker.Order);
        Assert.Equal(supply.Id, worker.BuildTargetBuildingId);
        Assert.True(supply.BuildProgressTicks >= pausedProgress);

        MatchTestSupport.RunUntil(match, () => supply.IsComplete, 900);
        Assert.True(supply.IsComplete);
        Assert.Equal(loamBeforeResume, player.Loam);
    }

    [Fact]
    public void ResumeBuildCommand_HearthtapAutoGathersLumenAfterCompletion()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var lumenNode = match.Nodes.Single(node => node.Kind == ResourceKind.Lumen && node.Position.X < 5f);
        var builder = match.Units.First(unit => unit.OwnerId == 0);
        var tapDefinition = match.Catalog.GetBuildingsForRace("earthans")
            .Single(building => building.Role == BuildingRole.Hearthtap);

        match.Submit(new BuildCommand(0, new[] { builder.Id }, tapDefinition.Id, lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        var tap = match.Buildings.Single(building => building.Definition.Role == BuildingRole.Hearthtap);
        MatchTestSupport.RunUntil(match, () => tap.BuildProgressTicks >= 30, 900);
        Assert.False(tap.IsComplete);

        match.Submit(new StopUnitsCommand(0, new[] { builder.Id }));
        match.Step();
        Assert.Equal(UnitOrderKind.Idle, builder.Order);
        var pausedProgress = tap.BuildProgressTicks;
        Assert.True(pausedProgress > 0 && pausedProgress < tap.BuildTicksRequired);

        match.Submit(new ResumeBuildCommand(0, new[] { builder.Id }, tap.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Build, builder.Order);
        Assert.True(tap.BuildProgressTicks >= pausedProgress);

        MatchTestSupport.RunUntil(match, () => tap.IsComplete, 900);
        Assert.True(tap.IsComplete);
        match.Step();
        Assert.Equal(UnitOrderKind.Gather, builder.Order);
        Assert.Equal(lumenNode.Id, builder.GatherNodeId);

        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].LumenGathered > 0 && lumenNode.Remaining < lumenNode.InitialAmount,
            1500);
        Assert.True(match.Players[0].LumenGathered > 0);
    }

    [Fact]
    public void ResumeBuildCommand_MultipleWorkersAccelerateConstruction()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var player = match.Players[0];
        var workers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .Take(2)
            .ToArray();
        var supplyDefinition = match.Catalog.GetBuildingsForRace(player.RaceId)
            .Single(building => building.Role == BuildingRole.Supply);

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, supplyDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        var supply = match.Buildings.Single(building => building.TypeId == supplyDefinition.Id);
        MatchTestSupport.RunUntil(match, () => supply.BuildProgressTicks >= 1, 900);
        Assert.False(supply.IsComplete);

        match.Submit(new StopUnitsCommand(0, new[] { workers[0].Id }));
        match.Step();
        var pausedProgress = supply.BuildProgressTicks;
        Assert.True(pausedProgress > 0 && pausedProgress < supply.BuildTicksRequired);

        match.Submit(new ResumeBuildCommand(0, new[] { workers[0].Id }, supply.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(pausedProgress + 1, supply.BuildProgressTicks);

        match.Submit(new ResumeBuildCommand(0, new[] { workers[0].Id, workers[1].Id }, supply.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var sawTwoWorkerTick = false;
        for (var i = 0; i < 120 && !sawTwoWorkerTick && !supply.IsComplete; i++)
        {
            var before = supply.BuildProgressTicks;
            match.Step();
            if (supply.BuildProgressTicks - before >= 2)
            {
                sawTwoWorkerTick = true;
            }
        }

        Assert.True(sawTwoWorkerTick, "Two workers resuming construction should advance progress faster than one.");
    }

    [Fact]
    public void ResumeBuildCommand_RejectsCompletedEnemyAndNonWorkerTargets()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var ownWorker = match.Units.First(unit => unit.OwnerId == 0 && unit.Definition.IsWorker);
        var ownHq = MatchTestSupport.Hq(match, 0);
        var supplyDefinition = match.Catalog.GetBuildingsForRace("earthans")
            .Single(building => building.Role == BuildingRole.Supply);

        var enemyIncomplete = match.SpawnScriptedBuilding(
            1,
            supplyDefinition.Id,
            new Vec2(7f, 4f),
            isComplete: false,
            tag: null);
        Assert.NotNull(enemyIncomplete);
        var ownIncomplete = match.SpawnScriptedBuilding(
            0,
            supplyDefinition.Id,
            new Vec2(5f, 4f),
            isComplete: false,
            tag: null);
        Assert.NotNull(ownIncomplete);
        Assert.Equal(1, match.SpawnScriptedUnits(0, "earthans.banner_guard", 1, new Vec2(4f, 2f)));
        var nonWorker = match.Units.Single(unit =>
            unit.OwnerId == 0 && !unit.Definition.IsWorker);

        match.Submit(new ResumeBuildCommand(0, new[] { ownWorker.Id }, ownHq.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(0, match.AcceptedCommands);
        Assert.Equal("already complete", match.LastRejectedCommandDetail);

        match.Submit(new ResumeBuildCommand(0, new[] { ownWorker.Id }, enemyIncomplete!.Id));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);
        Assert.Equal(0, match.AcceptedCommands);
        Assert.Equal("invalid building", match.LastRejectedCommandDetail);

        match.Submit(new ResumeBuildCommand(0, new[] { nonWorker.Id }, ownIncomplete!.Id));
        match.Step();
        Assert.Equal(3, match.RejectedCommands);
        Assert.Equal(0, match.AcceptedCommands);
        Assert.Equal("not worker", match.LastRejectedCommandDetail);
    }

    [Fact]
    public void Upgrades_ResearchAtHeadquartersSpendResourcesAndApplyEffects()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        Assert.True(match.Catalog.Upgrades.Count >= 12);
        Assert.Contains("earthans.vision_1", hq.Definition.Researches);

        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.vision_1"));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
        Assert.Equal(125, match.Players[0].Loam);
        Assert.Equal(1, hq.ResearchQueueCount);
        Assert.False(match.HasUpgrade(0, "earthans.vision_1"));

        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.vision_1"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, "earthans.vision_1"), 400);
        Assert.True(match.HasUpgrade(0, "earthans.vision_1"));
        Assert.Equal(2.0, match.GetVisionBonus(0));
        Assert.Equal(0, hq.ResearchQueueCount);

        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.vision_1"));
        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.attack_1"));
        match.Step();
        Assert.Equal(3, match.RejectedCommands);
    }
}
