using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MatchAdvancedOrdersTests
{
    [Fact]
    public void MorphCommand_MorphsWolfpackIntoAScytheMantis()
    {
        var match = MatchTestSupport.CreateSmallMatch("choir", "earthans");
        var catalog = match.Catalog;
        Assert.True(catalog.Morphs.ContainsKey("choir.wolfpack_to_scythe_mantis"));
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var productionDefinition = catalog.GetBuilding("choir.brood_grove");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, productionDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var production = match.Buildings.Single(building => building.TypeId == productionDefinition.Id);
        var loamNode = match.Nodes.First(node => node.Kind == ResourceKind.Loam && node.Position.X < 5f);
        var gatherers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Id != worker.Id)
            .Select(unit => unit.Id)
            .ToArray();
        match.Submit(new GatherCommand(0, gatherers, loamNode.Id));
        match.Step();

        for (var i = 0; i < 1600 && !(production.IsComplete && match.Players[0].Loam >= 100); i++)
        {
            match.Step();
        }

        Assert.True(production.IsComplete);
        Assert.True(match.Players[0].Loam >= 100);
        match.Submit(new TrainUnitCommand(0, production.Id, "choir.wolfpack"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.wolfpack"),
            600);
        var wolf = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.wolfpack");
        var beforeLoam = match.Players[0].Loam;
        match.Submit(new MorphUnitCommand(0, wolf.Id, "choir.wolfpack_to_scythe_mantis"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Morph, wolf.Order);
        Assert.True(match.Players[0].Loam < beforeLoam);

        MatchTestSupport.RunUntil(match, () => wolf.TypeId == "choir.scythe_mantis", 260);
        Assert.Equal("choir.scythe_mantis", wolf.TypeId);
        Assert.Equal(MovementClass.Wading, wolf.Definition.MovementClass);
        Assert.Equal(wolf.Definition.MaxHp, wolf.Hp);
        Assert.Equal(UnitOrderKind.Idle, wolf.Order);

        Assert.True(match.IsEntityVisibleTo(1, wolf.Id));
        match.Submit(new CastAbilityCommand(0, wolf.Id, "choir.mire_cloak"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(wolf.IsStealthed);
        Assert.False(match.IsEntityVisibleTo(1, wolf.Id));
        Assert.DoesNotContain(match.GetVisibleEnemies(1), enemy => enemy.EntityId == wolf.Id);
        MatchTestSupport.RunUntil(match, () => !wolf.IsStealthed, 180);
        Assert.False(wolf.IsStealthed);
        Assert.True(match.IsEntityVisibleTo(1, wolf.Id));
    }

    [Fact]
    public void LoadAndUnloadTransport_RemovesAndRestoresPassengerAndSupply()
    {
        var match = MatchTestSupport.CreateSmallMatch("choir", "earthans");
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var productionDefinition = match.Catalog.GetBuilding("choir.brood_grove");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, productionDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        var production = match.Buildings.Single(building => building.TypeId == productionDefinition.Id);
        var loamNode = match.Nodes.First(node => node.Kind == ResourceKind.Loam && node.Position.X < 5f);
        var gatherers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Id != worker.Id)
            .Select(unit => unit.Id)
            .ToArray();
        match.Submit(new GatherCommand(0, gatherers, loamNode.Id));
        match.Step();
        for (var i = 0; i < 1600 && !(production.IsComplete && match.Players[0].Loam >= 100); i++)
        {
            match.Step();
        }

        Assert.True(production.IsComplete);
        match.Submit(new TrainUnitCommand(0, production.Id, "choir.skyherd"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.skyherd"),
            800);
        var transport = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.skyherd");
        Assert.True(transport.TransportCapacity > 0);
        var passenger = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Id != transport.Id && unit.Definition.IsWorker)
            .OrderBy(unit => Vec2.DistanceSquared(unit.Body.Position, transport.Body.Position))
            .First();
        var supplyBefore = match.GetSupplyUsed(0);
        var passengerId = passenger.Id;

        match.Submit(new LoadTransportCommand(0, transport.Id, new[] { passengerId }));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Single(transport.Cargo);
        Assert.True(passenger.IsCarried);
        Assert.DoesNotContain(match.Units, unit => unit.Id == passengerId);
        Assert.Equal(supplyBefore, match.GetSupplyUsed(0));

        match.Submit(new UnloadTransportCommand(0, transport.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Empty(transport.Cargo);
        Assert.False(passenger.IsCarried);
        Assert.Contains(match.Units, unit => unit.Id == passengerId && unit.IsAlive);
        Assert.Equal(supplyBefore, match.GetSupplyUsed(0));
        Assert.Equal(UnitOrderKind.Idle, passenger.Order);
    }

    [Fact]
    public void CancelCommands_RemoveQueuedTrainingAndResearchAndRefund()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        match.Submit(new TrainUnitCommand(0, hq.Id, "earthans.artisan"));
        match.Submit(new TrainUnitCommand(0, hq.Id, "earthans.artisan"));
        match.Step();
        Assert.Equal(100, match.Players[0].Loam);
        Assert.Equal(2, hq.QueueCount);

        match.Submit(new CancelTrainingCommand(0, hq.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(1, hq.QueueCount);
        Assert.Equal(150, match.Players[0].Loam);

        match.Submit(new CancelTrainingCommand(0, hq.Id));
        match.Step();
        Assert.Equal(0, hq.QueueCount);
        Assert.Equal(200, match.Players[0].Loam);
        match.Submit(new CancelTrainingCommand(0, hq.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.vision_1"));
        match.Step();
        Assert.Equal(125, match.Players[0].Loam);
        Assert.Equal(1, hq.ResearchQueueCount);
        match.Submit(new CancelResearchCommand(0, hq.Id));
        match.Step();
        Assert.Equal(0, hq.ResearchQueueCount);
        Assert.Equal(200, match.Players[0].Loam);
        Assert.False(match.HasUpgrade(0, "earthans.vision_1"));
    }

    [Fact]
    public void BuildAddonCommand_AttachesAndCompletesProductionAddon()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var catalog = match.Catalog;
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var productionDefinition = catalog.GetBuilding("earthans.drill_hall");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, productionDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        var production = match.Buildings.Single(building => building.TypeId == productionDefinition.Id);
        MatchTestSupport.RunUntil(match, () => production.IsComplete, 900);
        Assert.True(production.IsComplete);
        Assert.Equal(50, match.Players[0].Loam);
        Assert.Contains("earthans.conscription_post", production.Definition.Addons);

        match.Submit(new BuildAddonCommand(0, production.Id, "earthans.conscription_post"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal("earthans.conscription_post", production.AddonId);
        Assert.False(production.AddonComplete);
        Assert.Equal(0, match.Players[0].Loam);

        match.Submit(new BuildAddonCommand(0, production.Id, "earthans.conscription_post"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        MatchTestSupport.RunUntil(match, () => production.AddonComplete, 180);
        Assert.True(production.AddonComplete);
        Assert.Equal(match.Catalog.GetAddon("earthans.conscription_post").BuildTicks, production.AddonProgressTicks);
    }

    [Fact]
    public void HeadquartersAura_GrantsArmorToNearbyFriendlyUnits()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        Assert.True(Vec2.Distance(worker.Body.Position, MatchTestSupport.Hq(match, 0).Position) <= 6f);
        Assert.Equal(worker.Definition.Armor + 1, match.GetUnitArmorTotal(worker));
    }
}
