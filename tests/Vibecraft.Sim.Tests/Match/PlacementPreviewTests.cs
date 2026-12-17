using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class PlacementPreviewTests
{
    [Fact]
    public void CheckBuildingPlacement_ValidLandAndRejectionsMirrorBuildRules()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var valid = match.CheckBuildingPlacement(0, "earthans.supply_depot", new Vec2(5.5f, 4f));
        Assert.True(valid.Valid);
        Assert.Null(valid.Reason);
        Assert.Equal(new Vec2(5.5f, 4f), valid.Target);

        var terrain = match.CheckBuildingPlacement(0, "earthans.supply_depot", new Vec2(-2f, 4f));
        Assert.False(terrain.Valid);
        Assert.Equal("Needs clear land", terrain.Reason);

        var buildingOverlap = match.CheckBuildingPlacement(0, "earthans.supply_depot", new Vec2(2.5f, 4f));
        Assert.False(buildingOverlap.Valid);
        Assert.Equal("Too close to a building", buildingOverlap.Reason);

        var nodeOverlap = match.CheckBuildingPlacement(0, "earthans.supply_depot", new Vec2(1.5f, 1.5f));
        Assert.False(nodeOverlap.Valid);
        Assert.Equal("Too close to a resource node", nodeOverlap.Reason);

        var expensive = match.CheckBuildingPlacement(0, "earthans.chancery", new Vec2(5.5f, 4f));
        Assert.False(expensive.Valid);
        Assert.Contains("Loam", expensive.Reason);

        var wrongRace = match.CheckBuildingPlacement(0, "choir.hearthroot", new Vec2(5.5f, 4f));
        Assert.False(wrongRace.Valid);
        Assert.Equal("Building unavailable", wrongRace.Reason);

        var inactive = match.CheckBuildingPlacement(99, "earthans.supply_depot", new Vec2(5.5f, 4f));
        Assert.False(inactive.Valid);
        Assert.Equal("Player is inactive", inactive.Reason);
    }

    [Fact]
    public void CheckBuildingPlacement_SnapsHearthtapToNearbyFreeHearthwell()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var snapped = match.CheckBuildingPlacement(0, "earthans.lantern_kiln", new Vec2(2.9f, 6.4f));
        Assert.True(snapped.Valid, snapped.Reason);
        Assert.Equal(new Vec2(2.5f, 6.5f), snapped.Target);

        var far = match.CheckBuildingPlacement(0, "earthans.lantern_kiln", new Vec2(6f, 2f));
        Assert.False(far.Valid);
        Assert.Equal("Place on a free Hearthwell", far.Reason);

        var worker = match.Units.First(unit => unit.IsAlive && unit.OwnerId == 0 && unit.Definition.IsWorker);
        var valid = match.CheckBuildingPlacement(0, "earthans.supply_depot", new Vec2(5.5f, 4f));
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "earthans.supply_depot", valid.Target));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
        Assert.Equal(0, match.RejectedCommands);
        Assert.Contains(match.Buildings, building =>
            building.IsAlive &&
            building.OwnerId == 0 &&
            building.TypeId == "earthans.supply_depot" &&
            Vec2.DistanceSquared(building.Position, new Vec2(5.5f, 4f)) < 0.0001f);
    }

    [Fact]
    public void Observation_ExposesTrainingAndResearchQueuesForClientDisplay()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        match.Submit(new TrainUnitCommand(0, hq.Id, "earthans.artisan"));
        match.Submit(new TrainUnitCommand(0, hq.Id, "earthans.artisan"));
        match.Step();
        var observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hq.Id);
        Assert.Equal(2, observed.QueueCount);
        Assert.Equal(new[] { "earthans.artisan", "earthans.artisan" }, observed.QueueUnitTypeIds);
        Assert.Equal(2, observed.QueueRemainingTicks!.Count);
        Assert.All(observed.QueueRemainingTicks, remaining => Assert.True(remaining > 0));
        Assert.Empty(observed.ResearchQueueUpgradeIds!);
        Assert.Empty(observed.ResearchQueueRemainingTicks!);
        Assert.Equal(0, observed.ResearchQueueCount);

        match.Submit(new ResearchUpgradeCommand(0, hq.Id, "earthans.vision_1"));
        match.Step();
        observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hq.Id);
        Assert.Equal(new[] { "earthans.vision_1" }, observed.ResearchQueueUpgradeIds);
        Assert.Equal(1, observed.ResearchQueueCount);
        Assert.Single(observed.ResearchQueueRemainingTicks!);
        Assert.True(observed.ResearchQueueRemainingTicks![0] > 0);

        match.Submit(new CancelTrainingCommand(0, hq.Id));
        match.Step();
        observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hq.Id);
        Assert.Single(observed.QueueUnitTypeIds!);
        Assert.Equal(1, observed.QueueCount);
    }
}
