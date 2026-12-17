using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class RorghPassTests
{
    private static (MatchSimulation Match, MatchBuilding ChorusHall, MatchBuilding Lens, MatchUnit[] Workers) PrepareRorghTwoPlayer()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "rorgh",
            "earthans",
            width: 30,
            height: 8,
            nodes: new[]
            {
                (1.5, 1.5),
                (2.5, 6.5),
                (3.5, 1.5),
                (4.5, 6.5)
            });
        return PrepareRorghEconomy(match);
    }

    private static (MatchSimulation Match, MatchBuilding ChorusHall, MatchBuilding Lens, MatchUnit[] Workers) PrepareRorghFourPlayer()
    {
        var grid = new TerrainGrid(
            40,
            8,
            Enumerable.Repeat(TerrainKind.Land, 40 * 8).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 4f)),
                new StartLocation(1, new Vec2(10f, 4f)),
                new StartLocation(2, new Vec2(18f, 4f)),
                new StartLocation(3, new Vec2(34f, 4f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 6.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(3.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(4.5f, 6.5f), 1200)
            });
        var catalog = TestData.LoadMatchContent().Catalog;
        var match = MatchTestSupport.CreateMatch(
            catalog,
            scenario,
            "rorgh",
            "earthans",
            new[]
            {
                new PlayerSetup(0, "rorgh", 0),
                new PlayerSetup(1, "earthans", 1),
                new PlayerSetup(2, "choir", 2),
                new PlayerSetup(3, "unwritten", 3)
            });
        return PrepareRorghEconomy(match);
    }

    private static (MatchSimulation Match, MatchBuilding ChorusHall, MatchBuilding Lens, MatchUnit[] Workers) PrepareRorghEconomy(MatchSimulation match)
    {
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
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "rorgh.chorus_hall", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var chorusHall = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.chorus_hall");
        MatchTestSupport.RunUntil(
            match,
            () => chorusHall.IsComplete && match.Players[0].Loam >= 100,
            3400);
        Assert.True(chorusHall.IsComplete, $"Chorus Hall did not complete; loam={match.Players[0].Loam}");

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "rorgh.chorus_lens", lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var lens = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.chorus_lens");
        MatchTestSupport.RunUntil(match, () => lens.IsComplete, 1400);
        Assert.True(lens.IsComplete, $"Chorus Lens did not complete; loam={match.Players[0].Loam}");

        match.Submit(new GatherCommand(0, new[] { workers[0].Id, workers[1].Id }, lumenNode.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].Loam >= 1400 && match.Players[0].Lumen >= 600,
            7000);
        Assert.True(match.Players[0].Loam >= 1400, $"Loam={match.Players[0].Loam}");
        Assert.True(match.Players[0].Lumen >= 600, $"Lumen={match.Players[0].Lumen}");
        return (match, chorusHall, lens, workers);
    }

    private static MatchBuilding BuildStructure(MatchSimulation match, MatchUnit worker, string buildingTypeId, Vec2 position, int maxTicks)
    {
        match.Submit(new BuildCommand(0, new[] { worker.Id }, buildingTypeId, position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var building = match.Buildings.Single(candidate => candidate.OwnerId == 0 && candidate.TypeId == buildingTypeId);
        MatchTestSupport.RunUntil(match, () => building.IsComplete, maxTicks);
        Assert.True(building.IsComplete, $"{buildingTypeId} did not complete.");
        return building;
    }

    [Fact]
    public void Lattice_LinksNearbyRorghUnitsRegeneratesShieldsAndSeversIsolatedOnes()
    {
        var match = MatchTestSupport.CreateSmallMatch("rorgh", "earthans");
        var workers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        Assert.True(match.IsLatticeLinked(workers[0]));
        Assert.True(match.GetLatticeLinkCount(workers[0]) > 0);
        Assert.Equal(workers[0].Definition.Armor + 1, match.GetUnitArmorTotal(workers[0]));

        var isolated = workers[0];
        var farPoint = new Vec2(11.2f, 1.6f);
        match.Submit(new MoveUnitsCommand(0, new[] { isolated.Id }, farPoint));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => !match.IsLatticeLinked(isolated) &&
                  Vec2.Distance(isolated.Body.Position, farPoint) <= 0.8f,
            900);
        Assert.True(Vec2.Distance(isolated.Body.Position, farPoint) <= 0.8f,
            $"Isolated unit did not reach far point: {isolated.Body.Position}");
        Assert.False(match.IsLatticeLinked(isolated));
        Assert.Equal(0, match.GetLatticeLinkCount(isolated));
        Assert.Equal(isolated.Definition.Armor, match.GetUnitArmorTotal(isolated));
        Assert.True(match.IsLatticeLinked(workers[1]));
        Assert.Equal(workers[1].Definition.Armor + 1, match.GetUnitArmorTotal(workers[1]));

        var linked = workers[1];
        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, linked.Body.Position + new Vec2(1.2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, linked.Body.Position) <= 2.2f,
            900);
        match.Submit(new AttackCommand(1, new[] { enemyWorker.Id }, linked.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => linked.Shield < linked.MaxShield, 300);
        Assert.True(linked.Shield < linked.MaxShield);
        match.Submit(new StopUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, new Vec2(25f, 4f)));
        match.Step();
        var damagedShield = linked.Shield;
        Assert.True(match.IsLatticeLinked(linked));
        MatchTestSupport.RunUntil(match, () => linked.Shield > damagedShield, 75);
        Assert.True(linked.Shield > damagedShield,
            $"Linked Lattice regeneration should begin within 60 ticks; shield={linked.Shield}, damaged={damagedShield}");
    }

    [Fact]
    public void WelcomeTestimony_UnlocksAllThreePerspectivesFromMarkedKills()
    {
        var (match, _, _, workers) = PrepareRorghFourPlayer();
        var gate = BuildStructure(match, workers[0], "rorgh.procession_gate", new Vec2(7.9f, 2.0f), 1000);
        match.Submit(new TrainUnitCommand(0, gate.Id, "rorgh.cantor"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.cantor"),
            550);
        var cantor = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.cantor");
        var pilgrims = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        match.Submit(new HoldUnitsCommand(0, match.Units
            .Where(unit => unit.OwnerId == 0)
            .Select(unit => unit.Id)
            .ToArray()));
        match.Step();
        var armorBeforeEarthans = match.GetUnitArmorTotal(cantor);

        foreach (var enemyRace in new[] { "earthans", "choir", "unwritten" })
        {
            var enemyWorker = match.Units
                .Where(unit => unit.OwnerId != 0 &&
                               match.Catalog.GetRace(match.Players.Single(player => player.Id == unit.OwnerId).RaceId).Id == enemyRace &&
                               unit.Definition.IsWorker)
                .OrderBy(unit => unit.Id)
                .First();
            var stagePoint = cantor.Body.Position + new Vec2(1.8f, 0f);
            match.Submit(new MoveUnitsCommand(enemyWorker.OwnerId, new[] { enemyWorker.Id }, stagePoint));
            match.Step();
            MatchTestSupport.RunUntil(
                match,
                () => Vec2.Distance(enemyWorker.Body.Position, cantor.Body.Position) <= 2.8f,
                1600);
            Assert.True(Vec2.Distance(enemyWorker.Body.Position, cantor.Body.Position) <= 2.8f,
                $"{enemyRace} worker could not reach the Cantor.");
            match.Submit(new HoldUnitsCommand(enemyWorker.OwnerId, new[] { enemyWorker.Id }));
            MatchTestSupport.RunUntil(match, () => cantor.GetAbilityCooldownRemaining("rorgh.welcome") == 0, 120);
            var rejectedBefore = match.RejectedCommands;
            match.Submit(new CastAbilityCommand(0, cantor.Id, "rorgh.welcome", enemyWorker.Id));
            match.Step();
            Assert.Equal(rejectedBefore, match.RejectedCommands);
            Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "rorgh.welcomed");
            match.Submit(new AttackCommand(0, pilgrims.Select(unit => unit.Id).ToArray(), enemyWorker.Id));
            match.Step();
            MatchTestSupport.RunUntil(match, () => !enemyWorker.IsAlive, 350);
            Assert.False(enemyWorker.IsAlive, $"Marked {enemyRace} worker should die.");
            match.Submit(new HoldUnitsCommand(0, pilgrims.Select(unit => unit.Id).ToArray()));
            match.Step();
        }

        Assert.Equal(1, match.Players[0].TestimonyEarthans);
        Assert.Equal(1, match.Players[0].TestimonyChoir);
        Assert.Equal(1, match.Players[0].TestimonyUnwritten);
        Assert.True(match.Players[0].PerspectiveEarthans);
        Assert.True(match.Players[0].PerspectiveChoir);
        Assert.True(match.Players[0].PerspectiveUnwritten);
        Assert.True(match.IsLatticeLinked(cantor));
        Assert.True(match.GetUnitArmorTotal(cantor) >= armorBeforeEarthans,
            "Earthans Perspective should preserve or add armor.");
        Assert.True(cantor.DecoyAvailable,
            "Unwritten Perspective should grant existing Rorgh combat units a decoy.");
    }

    [Fact]
    public void Integration_ChannelsOnWeakenedWelcomedWorkerAndRejectsRepeatedType()
    {
        var (match, _, _, workers) = PrepareRorghTwoPlayer();
        var gate = BuildStructure(match, workers[0], "rorgh.procession_gate", new Vec2(7.9f, 2.0f), 1000);
        match.Submit(new TrainUnitCommand(0, gate.Id, "rorgh.cantor"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.cantor"),
            550);
        var cantor = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.cantor");
        match.Submit(new HoldUnitsCommand(0, match.Units
            .Where(unit => unit.OwnerId == 0)
            .Select(unit => unit.Id)
            .ToArray()));
        match.Step();

        var enemies = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        var first = enemies[0];
        match.Submit(new MoveUnitsCommand(1, new[] { first.Id }, cantor.Body.Position + new Vec2(1.8f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(first.Body.Position, cantor.Body.Position) <= 2.6f,
            900);
        match.Submit(new HoldUnitsCommand(1, new[] { first.Id }));
        match.Step();

        match.Submit(new AttackCommand(0, new[] { cantor.Id }, first.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => first.Hp <= 20 || !first.IsAlive, 500);
        match.Submit(new StopUnitsCommand(0, new[] { cantor.Id }));
        match.Step();
        Assert.True(first.IsAlive, "Target must survive to be integrated.");
        Assert.True(first.Hp * 100 <= first.MaxHp * 35);

        var rejectedBefore = match.RejectedCommands;
        match.Submit(new CastAbilityCommand(0, cantor.Id, "rorgh.welcome", first.Id));
        match.Submit(new IntegrateUnitCommand(0, cantor.Id, first.Id));
        match.Step();
        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Integrate, cantor.Order);
        Assert.Equal(1, first.OwnerId);

        // A new order interrupts the channel.
        match.Submit(new StopUnitsCommand(0, new[] { cantor.Id }));
        match.Step();
        Assert.NotEqual(UnitOrderKind.Integrate, cantor.Order);
        Assert.Equal(1, first.OwnerId);

        match.Submit(new IntegrateUnitCommand(0, cantor.Id, first.Id));
        match.Step();
        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Integrate, cantor.Order);
        MatchTestSupport.RunUntil(match, () => first.OwnerId == 0, 80);
        Assert.Equal(0, first.OwnerId);
        Assert.True(first.IsWilling);
        Assert.True(match.Players[0].HasIntegratedType("earthans.artisan"));
        Assert.True(match.GetUnitArmorTotal(first) >= first.Definition.Armor + 1);

        // Each type can only be integrated once per player.
        var second = enemies[1];
        match.Submit(new HoldUnitsCommand(0, new[] { cantor.Id }));
        match.Step();
        match.Submit(new MoveUnitsCommand(1, new[] { second.Id }, cantor.Body.Position + new Vec2(1.8f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(second.Body.Position, cantor.Body.Position) <= 2.6f,
            900);
        match.Submit(new HoldUnitsCommand(1, new[] { second.Id }));
        match.Step();
        match.Submit(new AttackCommand(0, new[] { cantor.Id }, second.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => second.Hp <= 20 || !second.IsAlive, 500);
        match.Submit(new StopUnitsCommand(0, new[] { cantor.Id }));
        match.Step();
        Assert.True(second.IsAlive);
        MatchTestSupport.RunUntil(match, () => cantor.GetAbilityCooldownRemaining("rorgh.welcome") == 0, 120);
        match.Submit(new CastAbilityCommand(0, cantor.Id, "rorgh.welcome", second.Id));
        match.Step();
        Assert.Contains(second.StatusEffects, status => status.Definition.Id == "rorgh.welcomed");
        var rejectsBeforeSecond = match.RejectedCommands;
        match.Submit(new IntegrateUnitCommand(0, cantor.Id, second.Id));
        match.Step();
        Assert.Equal(rejectsBeforeSecond + 1, match.RejectedCommands);
        Assert.Equal(1, second.OwnerId);
    }

    [Fact]
    public void RorghTechAndProcessionWarpIn_ApplyBonusesAndRespectFieldCooldown()
    {
        var (match, _, _, workers) = PrepareRorghTwoPlayer();
        var sanctum = BuildStructure(match, workers[0], "rorgh.sanctum", new Vec2(7.9f, 2.0f), 900);
        var gate = BuildStructure(match, workers[1], "rorgh.procession_gate", new Vec2(9.8f, 4.0f), 1100);
        Assert.True(match.IsInProcessionField(0, new Vec2(4.5f, 2.5f)));
        Assert.False(match.IsInProcessionField(0, new Vec2(25f, 4f)));

        foreach (var upgradeId in new[]
                 {
                     "rorgh.lattice_communion",
                     "rorgh.welcome_doctrine",
                     "rorgh.processional_industry"
                 })
        {
            var rejectedBefore = match.RejectedCommands;
            match.Submit(new ResearchUpgradeCommand(0, sanctum.Id, upgradeId));
            match.Step();
            Assert.Equal(rejectedBefore, match.RejectedCommands);
            MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, upgradeId), 440);
            Assert.True(match.HasUpgrade(0, upgradeId), $"Missing {upgradeId}");
        }

        Assert.Equal(1, match.GetLatticeArmorBonus(0));
        Assert.Equal(1.5, match.GetLatticeRadiusBonus(0), 3);
        Assert.Equal(6.0, match.GetLatticeRadius(0), 3);
        Assert.Equal(100, match.GetWelcomeDurationBonusTicks(0));
        Assert.Equal(1, match.GetTestimonyBonus(0));
        Assert.Equal(10, match.GetProductionSpeedBonusPercent(0));

        var rejectedAtStart = match.RejectedCommands;
        match.Submit(new WarpInCommand(0, "rorgh.willbearer", new Vec2(4.5f, 2.5f)));
        match.Step();
        Assert.Equal(rejectedAtStart, match.RejectedCommands);
        Assert.Contains(match.Units, unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.willbearer");
        Assert.True(match.Players[0].WarpCooldownTicks > 0);
        var loamAfterWarp = match.Players[0].Loam;

        match.Submit(new WarpInCommand(0, "rorgh.willbearer", new Vec2(4.5f, 2.5f)));
        match.Step();
        Assert.Equal(rejectedAtStart + 1, match.RejectedCommands);
        Assert.Equal(loamAfterWarp, match.Players[0].Loam);

        MatchTestSupport.RunUntil(match, () => match.Players[0].WarpCooldownTicks == 0, 50);
        Assert.Equal(rejectedAtStart + 1, match.RejectedCommands);
        match.Submit(new WarpInCommand(0, "rorgh.willbearer", new Vec2(25f, 4f)));
        match.Submit(new WarpInCommand(0, "rorgh.seraph", new Vec2(4.5f, 2.5f)));
        match.Step();
        Assert.Equal(rejectedAtStart + 3, match.RejectedCommands);

        match.Submit(new WarpInCommand(0, "rorgh.herald", new Vec2(4.5f, 2.5f)));
        match.Step();
        Assert.Equal(rejectedAtStart + 3, match.RejectedCommands);
        Assert.Contains(match.Units, unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.herald");
        Assert.True(gate.IsComplete);
    }

    [Fact]
    public void NewRorghUnits_CanBeTrainedAndCastAbilities()
    {
        var (match, _, _, workers) = PrepareRorghTwoPlayer();
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "rorgh.relay", new Vec2(8.2f, 6.2f)));
        match.Submit(new BuildCommand(0, new[] { workers[1].Id }, "rorgh.procession_gate", new Vec2(7.9f, 2.0f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var relay = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.relay");
        var gate = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "rorgh.procession_gate");
        MatchTestSupport.RunUntil(match, () => relay.IsComplete && gate.IsComplete, 1200);
        Assert.True(relay.IsComplete && gate.IsComplete);

        match.Submit(new TrainUnitCommand(0, gate.Id, "rorgh.cantor"));
        match.Submit(new TrainUnitCommand(0, gate.Id, "rorgh.censer"));
        match.Submit(new TrainUnitCommand(0, gate.Id, "rorgh.herald"));
        match.Submit(new TrainUnitCommand(0, gate.Id, "rorgh.seraph"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.cantor") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.censer") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.herald") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.seraph"),
            2300);
        var cantor = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.cantor");
        var censer = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.censer");
        var herald = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.herald");
        var seraph = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.seraph");
        match.Submit(new HoldUnitsCommand(0, new[] { cantor.Id, censer.Id, herald.Id, seraph.Id }));
        match.Step();

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var casters = new MatchUnit[] { cantor, censer, herald, seraph };
        foreach (var caster in casters)
        {
            match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, caster.Body.Position + new Vec2(1.3f, 0f)));
            match.Step();
            MatchTestSupport.RunUntil(
                match,
                () => Vec2.Distance(enemyWorker.Body.Position, caster.Body.Position) <= 2.2f || !enemyWorker.IsAlive,
                1000);
            if (!enemyWorker.IsAlive)
            {
                break;
            }

            if (caster == cantor)
            {
                match.Submit(new CastAbilityCommand(0, cantor.Id, "rorgh.welcome", enemyWorker.Id));
                match.Step();
                Assert.Equal(0, match.RejectedCommands);
                Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "rorgh.welcomed");
            }
            else if (caster == censer)
            {
                match.Submit(new CastAbilityCommand(0, censer.Id, "rorgh.censure_beam", enemyWorker.Id));
                match.Step();
                Assert.Equal(0, match.RejectedCommands);
                Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "rorgh.seared");
            }
            else if (caster == herald)
            {
                match.Submit(new CastAbilityCommand(0, herald.Id, "rorgh.herald_orb"));
                match.Step();
                Assert.Equal(0, match.RejectedCommands);
                Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "rorgh.slowed");
            }
            else if (caster == seraph)
            {
                var hpBefore = enemyWorker.Hp;
                match.Submit(new CastAbilityCommand(0, seraph.Id, "rorgh.seraph_lance", enemyWorker.Id));
                match.Step();
                Assert.Equal(0, match.RejectedCommands);
                Assert.True(enemyWorker.Hp <= hpBefore - 30 || !enemyWorker.IsAlive);
                Assert.True(seraph.GetAbilityCooldownRemaining("rorgh.seraph_lance") > 0);
            }
        }

        Assert.True(cantor.GetAbilityCooldownRemaining("rorgh.welcome") > 0);
        Assert.True(censer.GetAbilityCooldownRemaining("rorgh.censure_beam") > 0);
        Assert.True(herald.GetAbilityCooldownRemaining("rorgh.herald_orb") > 0);
    }

    [Fact]
    public void ShepherdForwardProcession_DeploysTemporaryFieldForForwardWarpIn()
    {
        var (match, chorusHall, _, workers) = PrepareRorghTwoPlayer();
        BuildStructure(match, workers[0], "rorgh.procession_gate", new Vec2(7.9f, 2.0f), 1000);
        match.Submit(new TrainUnitCommand(0, chorusHall.Id, "rorgh.shepherd"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.shepherd"),
            700);
        var shepherd = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "rorgh.shepherd");
        Assert.Contains("rorgh.forward_procession", shepherd.Definition.Abilities);

        var farPoint = new Vec2(24f, 4f);
        match.Submit(new MoveUnitsCommand(0, new[] { shepherd.Id }, farPoint));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(shepherd.Body.Position, farPoint) <= 1.0f,
            900);
        Assert.True(Vec2.Distance(shepherd.Body.Position, farPoint) <= 1.0f,
            $"Shepherd did not reach far point: {shepherd.Body.Position}");
        var warpPoint = shepherd.Body.Position + new Vec2(0f, 1.4f);
        Assert.False(match.IsInProcessionField(0, warpPoint));
        var rejectedBeforeWarp = match.RejectedCommands;
        match.Submit(new WarpInCommand(0, "rorgh.willbearer", warpPoint));
        match.Step();
        Assert.Equal(rejectedBeforeWarp + 1, match.RejectedCommands);

        match.Submit(new CastAbilityCommand(0, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(rejectedBeforeWarp + 1, match.RejectedCommands);
        var field = Assert.Single(match.ProcessionFields);
        Assert.Equal(0, field.OwnerId);
        Assert.Equal(shepherd.Id, field.SourceUnitId);
        Assert.Equal(6f, field.Radius, 3);
        Assert.True(field.RemainingTicks > 0);
        Assert.True(match.IsInProcessionField(0, warpPoint));
        Assert.True(shepherd.GetAbilityCooldownRemaining("rorgh.forward_procession") > 0);

        match.Submit(new CastAbilityCommand(0, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(rejectedBeforeWarp + 2, match.RejectedCommands);

        match.Submit(new WarpInCommand(0, "rorgh.willbearer", warpPoint));
        match.Step();
        Assert.Equal(rejectedBeforeWarp + 2, match.RejectedCommands);
        Assert.Contains(match.Units, unit =>
            unit.OwnerId == 0 && unit.TypeId == "rorgh.willbearer" && unit.IsAlive);
        Assert.True(match.Players[0].WarpCooldownTicks > 0);

        MatchTestSupport.RunUntil(match, () => match.ProcessionFields.Count == 0, 450);
        Assert.Empty(match.ProcessionFields);
        Assert.False(match.IsInProcessionField(0, warpPoint));
    }

    [Fact]
    public void EarthansEmpPulse_JamsRorghAbilitiesAndBreaksLatticeLinks()
    {
        const int width = 24;
        const int height = 8;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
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
        var catalog = TestData.LoadMatchContent().Catalog;
        var match = MatchTestSupport.CreateMatch(
            catalog,
            scenario,
            "earthans",
            "rorgh",
            new[]
            {
                new PlayerSetup(
                    0,
                    "earthans",
                    0,
                    0,
                    StartingUnits: new[] { "earthans.censor" },
                    StartingLoam: 1000,
                    StartingLumen: 500),
                new PlayerSetup(
                    1,
                    "rorgh",
                    1,
                    1,
                    StartingUnits: new[] { "rorgh.shepherd", "rorgh.cantor" })
            });
        var censor = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.censor");
        Assert.Contains("earthans.emp_pulse", censor.Definition.Abilities);
        var shepherd = match.Units.Single(unit => unit.OwnerId == 1 && unit.TypeId == "rorgh.shepherd");
        var rorghWorkers = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        Assert.NotEmpty(rorghWorkers);
        Assert.True(match.IsLatticeLinked(shepherd), "Starting Rorgh cluster should be Lattice-linked.");
        var armorBefore = match.GetUnitArmorTotal(shepherd);

        var target = shepherd.Body.Position + new Vec2(-3.5f, 0f);
        match.Submit(new MoveUnitsCommand(0, new[] { censor.Id }, target));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(censor.Body.Position, shepherd.Body.Position) <= 4.0f,
            1600);
        Assert.True(Vec2.Distance(censor.Body.Position, shepherd.Body.Position) <= 4.0f,
            $"Censor did not approach Rorgh cluster: censor={censor.Body.Position}, shepherd={shepherd.Body.Position}");
        match.Submit(new HoldUnitsCommand(0, new[] { censor.Id }));
        match.Step();

        var rejectedBefore = match.RejectedCommands;
        match.Submit(new CastAbilityCommand(0, censor.Id, "earthans.emp_pulse"));
        match.Step();
        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Contains(shepherd.StatusEffects, status => status.Definition.Id == "earthans.emp_jammed");
        Assert.True(match.IsUnitSilenced(shepherd));
        Assert.True(match.IsLatticeSevered(shepherd));
        Assert.False(match.IsLatticeLinked(shepherd));
        Assert.Equal(0, match.GetLatticeLinkCount(shepherd));
        Assert.True(match.GetUnitArmorTotal(shepherd) <= armorBefore - 1,
            $"EMP should strip Lattice armor; before={armorBefore}, after={match.GetUnitArmorTotal(shepherd)}");

        match.Submit(new CastAbilityCommand(1, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        Assert.Empty(match.ProcessionFields);

        MatchTestSupport.RunUntil(
            match,
            () => shepherd.StatusEffects.All(status => status.Definition.Id != "earthans.emp_jammed"),
            150);
        Assert.False(match.IsUnitSilenced(shepherd));
        Assert.True(match.IsLatticeLinked(shepherd));
        match.Submit(new CastAbilityCommand(1, shepherd.Id, "rorgh.forward_procession"));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        Assert.Contains(match.ProcessionFields, field => field.OwnerId == 1 && field.SourceUnitId == shepherd.Id);
    }
}
