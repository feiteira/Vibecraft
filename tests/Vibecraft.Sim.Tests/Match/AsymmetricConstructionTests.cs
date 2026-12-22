using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class AsymmetricConstructionTests
{
    private static MatchUnit[] OwnWorkers(MatchSimulation match, int ownerId) =>
        match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == ownerId && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();

    private static MatchBuilding BuildingAt(MatchSimulation match, string typeId, Vec2 position) =>
        match.Buildings.Single(building =>
            building.OwnerId == 0 &&
            building.TypeId == typeId &&
            Vec2.DistanceSquared(building.Position, position) < 0.01f);

    private static MatchBuilding? BuildingNear(MatchSimulation match, string typeId, Vec2 position, float radius = 2f)
    {
        return match.Buildings
            .Where(building =>
                building.OwnerId == 0 &&
                building.TypeId == typeId &&
                Vec2.DistanceSquared(building.Position, position) <= radius * radius)
            .OrderBy(building => Vec2.DistanceSquared(building.Position, position))
            .ThenBy(building => building.Id)
            .FirstOrDefault();
    }

    [Fact]
    public void Catalog_AllFourRacesHaveExpectedConstructionModesAndFields()
    {
        var catalog = MatchTestSupport.Content.Catalog;
        Assert.Equal(32, catalog.Buildings.Count);
        Assert.Equal(8, catalog.Buildings.Values.Count(building =>
            building.ConstructionMode == ConstructionMode.WorkerChannel));
        Assert.Equal(8, catalog.Buildings.Values.Count(building =>
            building.ConstructionMode == ConstructionMode.WorkerMutate));
        Assert.Equal(8, catalog.Buildings.Values.Count(building =>
            building.ConstructionMode == ConstructionMode.AutonomousWarp));
        Assert.Equal(8, catalog.Buildings.Values.Count(building =>
            building.ConstructionMode == ConstructionMode.EchoDraft));

        foreach (var building in catalog.Buildings.Values.Where(building => building.RaceId == "earthans"))
        {
            Assert.Equal(ConstructionMode.WorkerChannel, building.ConstructionMode);
            Assert.True(building.AllowMultiWorkerAssist);
            Assert.False(building.RequiresCanopy);
            Assert.False(building.RequiresProcessionPower);
        }

        foreach (var building in catalog.Buildings.Values.Where(building => building.RaceId == "choir"))
        {
            Assert.Equal(ConstructionMode.WorkerMutate, building.ConstructionMode);
            var exempt = building.Id is "choir.hearthroot" or "choir.sunwell_bloom";
            Assert.Equal(!exempt, building.RequiresCanopy);
        }

        foreach (var building in catalog.Buildings.Values.Where(building => building.RaceId == "rorgh"))
        {
            Assert.Equal(ConstructionMode.AutonomousWarp, building.ConstructionMode);
            Assert.Equal(15, building.InitChannelTicks);
            var exempt = building.Id is "rorgh.reliquary" or "rorgh.relay" or "rorgh.chorus_lens";
            Assert.Equal(!exempt, building.RequiresProcessionPower);
        }

        foreach (var building in catalog.Buildings.Values.Where(building => building.RaceId == "unwritten"))
        {
            Assert.Equal(ConstructionMode.EchoDraft, building.ConstructionMode);
            Assert.Equal(18, building.InitChannelTicks);
            Assert.Equal(20, building.FrameSpeedBonusPercent);
            Assert.Equal(25, building.DraftingEchoMaxHp);
            Assert.False(building.RequiresCanopy);
            Assert.False(building.RequiresProcessionPower);
        }
    }

    private static int MeasureEarthanAssistDelta(int workersAssigned)
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "earthans",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 4000);
        var workers = OwnWorkers(match, 0).Take(workersAssigned).ToArray();
        Assert.Equal(workersAssigned, workers.Length);
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "earthans.chancery", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var chancery = match.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "earthans.chancery" && !building.IsComplete);
        MatchTestSupport.RunUntil(
            match,
            () => chancery.ActiveAssistWorkers >= 1 && chancery.BuildProgressTicks >= 1,
            500);
        Assert.True(chancery.ActiveAssistWorkers >= 1);

        if (workersAssigned > 1)
        {
            match.Submit(new ResumeBuildCommand(
                0,
                workers.Skip(1).Select(worker => worker.Id),
                chancery.Id));
            match.Step();
            Assert.Equal(0, match.RejectedCommands);
            MatchTestSupport.RunUntil(match, () => chancery.ActiveAssistWorkers >= workersAssigned, 700);
            Assert.True(
                chancery.ActiveAssistWorkers >= workersAssigned,
                $"Expected {workersAssigned} active workers, got {chancery.ActiveAssistWorkers}.");
        }

        var before = chancery.BuildProgressTicks;
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        return chancery.BuildProgressTicks - before;
    }

    [Fact]
    public void EarthansWorkerChannel_DiminishingAssistCurveCapsAtTwoX()
    {
        var one = MeasureEarthanAssistDelta(1);
        var two = MeasureEarthanAssistDelta(2);
        var three = MeasureEarthanAssistDelta(3);
        var four = MeasureEarthanAssistDelta(4);
        var six = MeasureEarthanAssistDelta(6);

        Assert.Equal(20, one);
        Assert.Equal(30, two);
        Assert.Equal(37, three);
        Assert.Equal(40, four);
        Assert.Equal(40, six);
        Assert.True(two > one && three > two && four > three);
        Assert.Equal(four, six);
    }

    [Fact]
    public void ChoirWorkerMutate_RequiresLivingCanopyButHearthtapIsExempt()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            nodes: new[]
            {
                (1.5, 1.5),
                (16.0, 1.5),
                (3.5, 6.5)
            },
            startingLoam: 3000);
        var workers = OwnWorkers(match, 0);
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "choir.brood_grove", new Vec2(18f, 4f)));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("requires living canopy", match.LastRejectedCommandDetail);
        Assert.DoesNotContain(match.Buildings, building => building.TypeId == "choir.brood_grove");

        // Sunwell Bloom is exempt from Living Canopy and can root on bare land at a far Hearthwell.
        var lumenNode = match.Nodes.Single(node => node.Kind == ResourceKind.Lumen);
        match.Submit(new BuildCommand(0, new[] { workers[1].Id }, "choir.sunwell_bloom", lumenNode.Position));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        var tap = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "choir.sunwell_bloom");
        Assert.Equal(ConstructionMode.WorkerMutate, tap.ConstructionMode);
        Assert.False(tap.Definition.RequiresCanopy);
        MatchTestSupport.RunUntil(match, () => tap.ForagerConsumed, 800);
        Assert.True(tap.ForagerConsumed);
        MatchTestSupport.RunUntil(match, () => tap.IsComplete, 800);
        Assert.True(tap.IsComplete, "Sunwell Bloom should grow autonomously after consuming its Forager.");

        var nextWorker = OwnWorkers(match, 0).First();
        match.Submit(new BuildCommand(0, new[] { nextWorker.Id }, "choir.brood_grove", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        var brood = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "choir.brood_grove");
        Assert.True(match.IsInOwnCanopy(0, brood.Position));
    }

    [Fact]
    public void ChoirWorkerMutate_ForagerConsumedOnArrivalAndGrowsAutonomously()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var worker = OwnWorkers(match, 0)[0];
        var supplyBefore = match.GetSupplyUsed(0);
        var unitsLostBefore = match.Players[0].UnitsLost;
        var remainsBefore = match.Remains.Count;
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "choir.brood_grove", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var brood = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "choir.brood_grove");
        Assert.Equal(ConstructionMode.WorkerMutate, brood.ConstructionMode);
        Assert.False(brood.ForagerConsumed);
        Assert.Equal(2880, match.Players[0].Loam); // 3000 - (150 - 30 rebate)

        MatchTestSupport.RunUntil(match, () => brood.ForagerConsumed, 500);
        Assert.True(brood.ForagerConsumed);
        Assert.False(worker.IsAlive);
        Assert.Equal(supplyBefore - 1, match.GetSupplyUsed(0));
        Assert.Equal(unitsLostBefore, match.Players[0].UnitsLost);
        Assert.Equal(remainsBefore, match.Remains.Count);
        Assert.DoesNotContain(match.Units, unit => unit.IsAlive && unit.OwnerId == 0 && unit.Order == UnitOrderKind.Build);

        var observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == brood.Id);
        Assert.Equal(ConstructionMode.WorkerMutate, observed.ConstructionMode);
        Assert.True(observed.ForagerConsumed);

        var progressBefore = brood.BuildProgressTicks;
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.True(brood.BuildProgressTicks >= progressBefore + 20);
        Assert.False(brood.IsComplete);
        MatchTestSupport.RunUntil(match, () => brood.IsComplete, 1000);
        Assert.True(brood.IsComplete);
    }

    [Fact]
    public void ChoirWorkerMutate_CancelRestoresForagerAndRefundsListedCost()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var worker = OwnWorkers(match, 0)[0];
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "choir.brood_grove", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var brood = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "choir.brood_grove");
        MatchTestSupport.RunUntil(match, () => brood.ForagerConsumed, 500);
        Assert.True(brood.ForagerConsumed);
        var workersAfterConsumption = OwnWorkers(match, 0).Length;
        var loamBeforeCancel = match.Players[0].Loam;
        var buildingsLostBefore = match.Players[0].BuildingsLost;
        var unitsLostBefore = match.Players[0].UnitsLost;
        var remainsBefore = match.Remains.Count;
        var supplyUsedBefore = match.GetSupplyUsed(0);

        match.Submit(new CancelBuildCommand(0, brood.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.DoesNotContain(match.Buildings, building => building.Id == brood.Id);
        Assert.Equal(loamBeforeCancel + 112, match.Players[0].Loam);
        Assert.Equal(workersAfterConsumption + 1, OwnWorkers(match, 0).Length);
        Assert.Equal(supplyUsedBefore + 1, match.GetSupplyUsed(0));
        Assert.Equal(buildingsLostBefore, match.Players[0].BuildingsLost);
        Assert.Equal(unitsLostBefore, match.Players[0].UnitsLost);
        Assert.Equal(remainsBefore, match.Remains.Count);
        Assert.Contains(match.Units, unit =>
            unit.IsAlive &&
            unit.OwnerId == 0 &&
            unit.TypeId == "choir.forager" &&
            Vec2.DistanceSquared(unit.Body.Position, new Vec2(6f, 4f)) < 4f);

        // Cancel while the Forager is still en route: no replacement spawn, worker goes idle.
        var secondMatch = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var enRouteWorker = OwnWorkers(secondMatch, 0)[0];
        secondMatch.Submit(new BuildCommand(
            0,
            new[] { enRouteWorker.Id },
            "choir.brood_grove",
            new Vec2(7.5f, 4f)));
        secondMatch.Step();
        Assert.Equal(0, secondMatch.RejectedCommands);
        var enRouteBrood = secondMatch.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "choir.brood_grove");
        Assert.False(enRouteBrood.ForagerConsumed);
        var aliveWorkersBeforeCancel = OwnWorkers(secondMatch, 0).Length;
        secondMatch.Submit(new CancelBuildCommand(0, enRouteBrood.Id));
        secondMatch.Step();
        Assert.Equal(0, secondMatch.RejectedCommands);
        Assert.True(enRouteWorker.IsAlive);
        Assert.Equal(UnitOrderKind.Idle, enRouteWorker.Order);
        Assert.Equal(aliveWorkersBeforeCancel, OwnWorkers(secondMatch, 0).Length);
        Assert.Equal(2992, secondMatch.Players[0].Loam);
    }

    [Fact]
    public void ChoirWorkerMutate_BloomCanopyGrowsFaster()
    {
        var bloomMatch = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 5000);
        BuildChoirBloomSetup(bloomMatch);
        var bloomWorker = OwnWorkers(bloomMatch, 0)[0];
        bloomMatch.Submit(new BuildCommand(0, new[] { bloomWorker.Id }, "choir.seedpod", new Vec2(4.5f, 5.5f)));
        bloomMatch.Step();
        Assert.Equal(0, bloomMatch.RejectedCommands);
        var bloomSeedpod = bloomMatch.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "choir.seedpod");
        MatchTestSupport.RunUntil(bloomMatch, () => bloomSeedpod.ForagerConsumed, 400);
        Assert.True(bloomSeedpod.ForagerConsumed);
        var bloomBefore = bloomSeedpod.BuildProgressTicks;
        for (var i = 0; i < 100; i++)
        {
            bloomMatch.Step();
        }

        var bloomDelta = bloomSeedpod.BuildProgressTicks - bloomBefore;
        Assert.InRange(bloomDelta, 114, 116);

        var neutralMatch = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var neutralWorker = OwnWorkers(neutralMatch, 0)[0];
        neutralMatch.Submit(new BuildCommand(0, new[] { neutralWorker.Id }, "choir.seedpod", new Vec2(4.5f, 5.5f)));
        neutralMatch.Step();
        Assert.Equal(0, neutralMatch.RejectedCommands);
        var neutralSeedpod = neutralMatch.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "choir.seedpod");
        MatchTestSupport.RunUntil(neutralMatch, () => neutralSeedpod.ForagerConsumed, 400);
        var neutralBefore = neutralSeedpod.BuildProgressTicks;
        for (var i = 0; i < 100; i++)
        {
            neutralMatch.Step();
        }

        var neutralDelta = neutralSeedpod.BuildProgressTicks - neutralBefore;
        Assert.Equal(100, neutralDelta);
        Assert.True(bloomDelta > neutralDelta);
    }

    private static void BuildChoirBloomSetup(MatchSimulation match)
    {
        var workers = OwnWorkers(match, 0);
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "choir.brood_grove", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var brood = match.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "choir.brood_grove");
        MatchTestSupport.RunUntil(match, () => brood.IsComplete, 1200);
        Assert.True(brood.IsComplete);

        var hearttreeWorker = OwnWorkers(match, 0)[0];
        match.Submit(new BuildCommand(0, new[] { hearttreeWorker.Id }, "choir.hearttree", new Vec2(7.5f, 2f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var hearttree = match.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "choir.hearttree");
        MatchTestSupport.RunUntil(match, () => hearttree.IsComplete, 900);
        Assert.True(hearttree.IsComplete);

        MatchTestSupport.RunUntil(match, () => match.Players[0].Biomass >= 30, 2500);
        Assert.True(match.Players[0].Biomass >= 30);
        match.Submit(new SetSuccessionCommand(0, "bloom"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.GetActiveBiome(0) == "bloom", 200);
        Assert.Equal("bloom", match.GetActiveBiome(0));
    }

    [Fact]
    public void RorghAutonomousWarp_RequiresProcessionPowerAndPilgrimReleasesAfterInitiation()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "rorgh",
            "earthans",
            width: 30,
            height: 8,
            nodes: new[]
            {
                (1.5, 1.5),
                (16.0, 1.5),
                (3.5, 6.5)
            },
            startingLoam: 3000);
        var workers = OwnWorkers(match, 0);
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "rorgh.chorus_hall", new Vec2(18f, 4f)));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("requires procession power", match.LastRejectedCommandDetail);

        // Chorus Lens is the Hearthtap exemption; it can warp outside procession fields.
        var lumenNode = match.Nodes.Single(node => node.Kind == ResourceKind.Lumen);
        match.Submit(new BuildCommand(0, new[] { workers[1].Id }, "rorgh.chorus_lens", lumenNode.Position));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        var lens = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.chorus_lens");
        Assert.False(lens.Definition.RequiresProcessionPower);

        // Chorus Hall inside the Reliquary's procession field.
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "rorgh.chorus_hall", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        var hall = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.chorus_hall");
        Assert.Equal(ConstructionMode.AutonomousWarp, hall.ConstructionMode);
        Assert.Equal(15, hall.InitChannelTicksRemaining);
        var pilgrim = workers[0];
        Assert.Equal(UnitOrderKind.Build, pilgrim.Order);
        Assert.Equal(hall.Id, pilgrim.BuildTargetBuildingId);
        var observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hall.Id);
        Assert.True(observed.IsPowered);
        Assert.Equal(ConstructionMode.AutonomousWarp, observed.ConstructionMode);

        MatchTestSupport.RunUntil(
            match,
            () => hall.InitChannelTicksRemaining == 0 && pilgrim.Order != UnitOrderKind.Build,
            600);
        Assert.Equal(0, hall.InitChannelTicksRemaining);
        Assert.True(pilgrim.IsAlive);
        Assert.Null(pilgrim.BuildTargetBuildingId);
        Assert.NotEqual(UnitOrderKind.Build, pilgrim.Order);

        var progressBefore = hall.BuildProgressTicks;
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.True(hall.BuildProgressTicks >= progressBefore + 20);
        Assert.False(hall.IsComplete);
        MatchTestSupport.RunUntil(match, () => hall.IsComplete, 900);
        Assert.True(hall.IsComplete);
        Assert.False(hall.IsPowerStalled);
    }

    [Fact]
    public void RorghAutonomousWarp_ShepherdFieldPowersWarpStallsOnPowerLossAndResumes()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "rorgh",
            "earthans",
            width: 40,
            height: 8,
            startingLoam: 3000);
        Assert.Equal(1, match.SpawnScriptedUnits(0, "rorgh.shepherd", 1, new Vec2(14f, 4f)));
        var shepherd = match.Units.Single(unit =>
            unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "rorgh.shepherd");
        match.Submit(new CastAbilityCommand(0, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.NotEmpty(match.ProcessionFields);
        var site = shepherd.Body.Position + new Vec2(3f, 0f);
        Assert.True(match.IsInProcessionField(0, site));

        var pilgrim = OwnWorkers(match, 0)[0];
        match.Submit(new BuildCommand(0, new[] { pilgrim.Id }, "rorgh.chorus_hall", site));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var hall = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.chorus_hall");
        Assert.False(hall.IsPowerStalled);

        MatchTestSupport.RunUntil(
            match,
            () => hall.InitChannelTicksRemaining == 0 && hall.BuildProgressTicks >= 150 && !hall.IsPowerStalled,
            500);
        Assert.True(hall.BuildProgressTicks >= 150);
        Assert.False(hall.IsPowerStalled);

        MatchTestSupport.RunUntil(match, () => hall.IsPowerStalled, 300);
        Assert.True(hall.IsPowerStalled);
        var stalledProgress = hall.BuildProgressTicks;
        var stalledHp = hall.Hp;
        var stalledObserved = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hall.Id);
        Assert.True(stalledObserved.IsPowerStalled);
        Assert.False(stalledObserved.IsPowered);
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.Equal(stalledProgress, hall.BuildProgressTicks);
        Assert.Equal(stalledHp, hall.Hp);
        Assert.False(hall.IsComplete);

        MatchTestSupport.RunUntil(
            match,
            () => shepherd.GetAbilityCooldownRemaining("rorgh.forward_procession") == 0,
            250);
        match.Submit(new CastAbilityCommand(0, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        match.Step();
        Assert.False(hall.IsPowerStalled);
        var resumedProgress = hall.BuildProgressTicks;
        MatchTestSupport.RunUntil(match, () => hall.IsComplete, 500);
        Assert.True(hall.IsComplete);
        Assert.True(hall.BuildProgressTicks >= resumedProgress);
        Assert.False(hall.IsPowerStalled);
    }

    [Fact]
    public void RorghAutonomousWarp_UnpoweredCompletedProductionPausesQueueUntilPowerReturns()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "rorgh",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var hall = match.SpawnScriptedBuilding(0, "rorgh.chorus_hall", new Vec2(18f, 4f), isComplete: true, tag: null);
        Assert.NotNull(hall);
        match.Submit(new TrainUnitCommand(0, hall!.Id, "rorgh.willbearer"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hall.Id);
        Assert.False(observed.IsPowered);
        var remainingBefore = observed.QueueRemainingTicks![0];
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hall.Id);
        Assert.Equal(remainingBefore, observed.QueueRemainingTicks![0]);
        Assert.DoesNotContain(match.Units, unit =>
            unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "rorgh.willbearer");

        Assert.Equal(1, match.SpawnScriptedUnits(0, "rorgh.shepherd", 1, hall.Position + new Vec2(2f, 0f)));
        var shepherd = match.Units.Single(unit =>
            unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "rorgh.shepherd");
        match.Submit(new CastAbilityCommand(0, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hall.Id);
        Assert.True(observed.IsPowered);
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        observed = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == hall.Id);
        Assert.True(observed.QueueRemainingTicks![0] < remainingBefore);
    }

    [Fact]
    public void UnwrittenEchoDraft_ChannelsAnchorsEchoAndGetsFrameSpeedBonus()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "unwritten",
            "earthans",
            width: 40,
            height: 8,
            startingLoam: 3000);
        var workers = OwnWorkers(match, 0);
        var insideSite = new Vec2(6f, 4f);
        var outsideSite = new Vec2(16f, 4f);
        Assert.True(match.IsInOwnFrame(0, insideSite));
        Assert.False(match.IsInOwnFrame(0, outsideSite));
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.drafting_hall", insideSite));
        match.Submit(new BuildCommand(0, new[] { workers[1].Id }, "unwritten.drafting_hall", outsideSite));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var inside = BuildingAt(match, "unwritten.drafting_hall", insideSite);
        var outside = BuildingAt(match, "unwritten.drafting_hall", outsideSite);
        Assert.Equal(18, inside.InitChannelTicksRemaining);
        Assert.Equal(0, inside.DraftingEchoHp);

        MatchTestSupport.RunUntil(
            match,
            () => inside.DraftingEchoHp > 0 && outside.DraftingEchoHp > 0,
            900);
        Assert.True(
            inside.DraftingEchoHp > 0 && outside.DraftingEchoHp > 0,
            $"inside echo={inside.DraftingEchoHp} init={inside.InitChannelTicksRemaining} " +
            $"w0Order={workers[0].Order} w0Target={workers[0].BuildTargetBuildingId} w0Pos={workers[0].Body.Position}; " +
            $"outside echo={outside.DraftingEchoHp} init={outside.InitChannelTicksRemaining} " +
            $"w1Order={workers[1].Order} w1Target={workers[1].BuildTargetBuildingId} w1Pos={workers[1].Body.Position} " +
            $"w1Alive={workers[1].IsAlive}");
        Assert.Equal(25, inside.DraftingEchoHp);
        Assert.Equal(25, outside.DraftingEchoHp);
        Assert.Equal(25, inside.DraftingEchoMaxHp);
        Assert.False(inside.IsDraftStalled);
        Assert.True(workers[0].IsAlive && workers[1].IsAlive);
        Assert.NotEqual(UnitOrderKind.Build, workers[0].Order);
        Assert.NotEqual(UnitOrderKind.Build, workers[1].Order);
        Assert.DoesNotContain(match.Units, unit =>
            unit.IsAlive && unit.OwnerId == 0 && unit.Order == UnitOrderKind.Build);

        var insideObserved = match.Observe(0).OwnBuildings.Single(building => building.BuildingId == inside.Id);
        Assert.Equal(ConstructionMode.EchoDraft, insideObserved.ConstructionMode);
        Assert.Equal(25, insideObserved.DraftingEchoHp);
        Assert.Equal(25, insideObserved.DraftingEchoMaxHp);
        Assert.False(insideObserved.IsDraftStalled);

        MatchTestSupport.RunUntil(
            match,
            () => inside.BuildProgressTicks >= 5 && outside.BuildProgressTicks >= 5,
            200);
        var insideBefore = inside.BuildProgressTicks;
        var outsideBefore = outside.BuildProgressTicks;
        for (var i = 0; i < 50; i++)
        {
            match.Step();
        }

        var insideDelta = inside.BuildProgressTicks - insideBefore;
        var outsideDelta = outside.BuildProgressTicks - outsideBefore;
        Assert.InRange(insideDelta, 59, 61);
        Assert.InRange(outsideDelta, 49, 51);
        Assert.True(insideDelta > outsideDelta);
        MatchTestSupport.RunUntil(match, () => inside.IsComplete, 700);
        Assert.True(inside.IsComplete);
        Assert.Equal(0, inside.DraftingEchoHp);
    }

    private static MatchUnit SpawnEchoKiller(MatchSimulation match, MatchBuilding building)
    {
        Assert.Equal(
            1,
            match.SpawnScriptedUnits(1, "earthans.artisan", 1, building.Position + new Vec2(1.5f, 0f)));
        var attacker = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 1 && unit.TypeId == "earthans.artisan")
            .OrderByDescending(unit => unit.Id)
            .First();
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        return attacker;
    }

    private static void KillEchoAndStopAttacker(MatchSimulation match, MatchBuilding building)
    {
        var attacker = SpawnEchoKiller(match, building);
        match.Submit(new AttackCommand(1, new[] { attacker.Id }, building.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => building.DraftingEchoHp == 0, 600);
        Assert.Equal(0, building.DraftingEchoHp);
        Assert.True(building.IsDraftStalled);
        match.Submit(new StopUnitsCommand(1, new[] { attacker.Id }));
        match.Submit(new MoveUnitsCommand(1, new[] { attacker.Id }, new Vec2(35f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
    }

    [Fact]
    public void UnwrittenEchoDraft_EchoKillStallsDraftAndResumeBuildReanchors()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "unwritten",
            "earthans",
            width: 40,
            height: 8,
            startingLoam: 3000);
        var worker = OwnWorkers(match, 0)[0];
        var site = new Vec2(6f, 4f);
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "unwritten.drafting_hall", site));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var hall = BuildingAt(match, "unwritten.drafting_hall", site);
        MatchTestSupport.RunUntil(match, () => hall.DraftingEchoHp > 0 && hall.BuildProgressTicks >= 10, 400);
        Assert.Equal(25, hall.DraftingEchoHp);
        Assert.True(worker.IsAlive);

        KillEchoAndStopAttacker(match, hall);
        Assert.True(hall.IsDraftStalled);
        var stalledProgress = hall.BuildProgressTicks;
        var stalledHp = hall.Hp;
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.Equal(stalledProgress, hall.BuildProgressTicks);
        Assert.Equal(stalledHp, hall.Hp);
        Assert.False(hall.IsComplete);
        Assert.True(hall.IsDraftStalled);

        match.Submit(new ResumeBuildCommand(0, new[] { worker.Id }, hall.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(hall.InitChannelTicksRemaining > 0);
        MatchTestSupport.RunUntil(match, () => hall.DraftingEchoHp > 0, 400);
        Assert.Equal(25, hall.DraftingEchoHp);
        Assert.False(hall.IsDraftStalled);
        MatchTestSupport.RunUntil(match, () => hall.BuildProgressTicks > stalledProgress, 200);
        Assert.True(hall.BuildProgressTicks > stalledProgress);
        MatchTestSupport.RunUntil(match, () => hall.IsComplete, 800);
        Assert.True(hall.IsComplete);
    }

    [Fact]
    public void UnwrittenEchoDraft_AdvanceSnapsStalledDraftAndCancelAfterAdvanceRejects()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "unwritten",
            "earthans",
            width: 40,
            height: 8,
            startingLoam: 3000);
        var worker = OwnWorkers(match, 0)[0];
        var site = new Vec2(6f, 4f);
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "unwritten.drafting_hall", site));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var hall = BuildingAt(match, "unwritten.drafting_hall", site);
        MatchTestSupport.RunUntil(match, () => hall.DraftingEchoHp > 0 && hall.BuildProgressTicks >= 5, 400);
        KillEchoAndStopAttacker(match, hall);
        Assert.True(hall.IsDraftStalled);

        match.Submit(new AdvanceCommand(0, hall.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(hall.IsComplete);
        Assert.Equal(0, hall.DraftingEchoHp);
        Assert.False(hall.IsDraftStalled);
        Assert.Equal(hall.BuildTicksRequired, hall.BuildProgressTicks);
        Assert.Equal(hall.MaxHp, hall.Hp);
        Assert.Contains(match.AdvanceRecords, record =>
            record.OwnerId == 0 &&
            record.Kind == AdvanceAssetKind.Building &&
            record.TargetBuildingId == hall.Id);

        match.Submit(new CancelBuildCommand(0, hall.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Contains(match.Buildings, building => building.Id == hall.Id);
    }

    [Fact]
    public void ResumeBuildCommand_RejectsAutonomousConstructionModes()
    {
        var choirMatch = MatchTestSupport.CreateSmallMatch(
            "choir",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var choirWorker = OwnWorkers(choirMatch, 0)[0];
        choirMatch.Submit(new BuildCommand(0, new[] { choirWorker.Id }, "choir.brood_grove", new Vec2(6f, 4f)));
        choirMatch.Step();
        Assert.Equal(0, choirMatch.RejectedCommands);
        var brood = choirMatch.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "choir.brood_grove");
        choirMatch.Submit(new ResumeBuildCommand(0, new[] { choirWorker.Id }, brood.Id));
        choirMatch.Step();
        Assert.Equal(1, choirMatch.RejectedCommands);
        Assert.Equal("construction is autonomous", choirMatch.LastRejectedCommandDetail);

        var rorghMatch = MatchTestSupport.CreateSmallMatch(
            "rorgh",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 3000);
        var rorghWorker = OwnWorkers(rorghMatch, 0)[0];
        rorghMatch.Submit(new BuildCommand(0, new[] { rorghWorker.Id }, "rorgh.chorus_hall", new Vec2(6f, 4f)));
        rorghMatch.Step();
        Assert.Equal(0, rorghMatch.RejectedCommands);
        var hall = rorghMatch.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "rorgh.chorus_hall");
        rorghMatch.Submit(new ResumeBuildCommand(0, new[] { rorghWorker.Id }, hall.Id));
        rorghMatch.Step();
        Assert.Equal(1, rorghMatch.RejectedCommands);
        Assert.Equal("construction is autonomous", rorghMatch.LastRejectedCommandDetail);
    }

    [Fact]
    public void CancelBuildCommand_RefundsFloorFreesHearthwellAndRejectsCompleted()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "earthans",
            "earthans",
            width: 30,
            height: 8,
            startingLoam: 1000);
        var lumenNode = match.Nodes.First(node => node.Kind == ResourceKind.Lumen);
        var worker = OwnWorkers(match, 0)[0];
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "earthans.lantern_kiln", lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var kiln = match.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "earthans.lantern_kiln");
        Assert.Equal(kiln.Id, lumenNode.ExtractorBuildingId);
        var loamBeforeCancel = match.Players[0].Loam;
        var buildingsLostBefore = match.Players[0].BuildingsLost;
        var remainsBefore = match.Remains.Count;

        match.Submit(new CancelBuildCommand(0, kiln.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(loamBeforeCancel + 75, match.Players[0].Loam);
        Assert.Null(lumenNode.ExtractorBuildingId);
        Assert.DoesNotContain(match.Buildings, building => building.Id == kiln.Id);
        Assert.Equal(buildingsLostBefore, match.Players[0].BuildingsLost);
        Assert.Equal(remainsBefore, match.Remains.Count);
        Assert.Equal(UnitOrderKind.Idle, worker.Order);

        var secondWorker = OwnWorkers(match, 0)[1];
        match.Submit(new BuildCommand(0, new[] { secondWorker.Id }, "earthans.lantern_kiln", lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Contains(match.Buildings, building =>
            building.OwnerId == 0 && building.TypeId == "earthans.lantern_kiln");

        var lumenCostBuilding = match.SpawnScriptedBuilding(
            0,
            "earthans.sky_dock",
            new Vec2(16f, 2f),
            isComplete: false,
            tag: null);
        Assert.NotNull(lumenCostBuilding);
        var loamBeforeScriptedCancel = match.Players[0].Loam;
        var lumenBeforeScriptedCancel = match.Players[0].Lumen;
        match.Submit(new CancelBuildCommand(0, lumenCostBuilding!.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(loamBeforeScriptedCancel + 112, match.Players[0].Loam);
        Assert.Equal(lumenBeforeScriptedCancel + 37, match.Players[0].Lumen);

        var hq = MatchTestSupport.Hq(match, 0);
        match.Submit(new CancelBuildCommand(0, hq.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Contains(match.Buildings, building => building.Id == hq.Id);
    }

    [Fact]
    public void CancelBuildCommand_ReplayCodecRoundTrips()
    {
        var command = new CancelBuildCommand(2, 37);
        var dto = ReplayCommandCodec.Encode(command);
        Assert.Equal("cancel_build", dto.Kind);
        Assert.Equal(2, dto.PlayerId);
        Assert.Equal(37, dto.BuildingId);
        var decoded = ReplayCommandCodec.Decode(dto);
        var typed = Assert.IsType<CancelBuildCommand>(decoded);
        Assert.Equal(2, typed.PlayerId);
        Assert.Equal(37, typed.BuildingId);
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "cancel_build",
            PlayerId = 0
        }));
    }
}
