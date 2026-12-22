using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class ChoirPassTests
{
    private static (MatchSimulation Match, MatchBuilding Brood, MatchBuilding Kiln, MatchUnit[] Workers) PrepareChoirMatch()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "choir",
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
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "choir.brood_grove", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var brood = match.Buildings.Single(building => building.TypeId == "choir.brood_grove");
        MatchTestSupport.RunUntil(
            match,
            () => brood.IsComplete && match.Players[0].Loam >= 100,
            3200);
        Assert.True(brood.IsComplete, $"Brood Grove did not complete; loam={match.Players[0].Loam}");

        // WorkerMutate consumes the Forager on arrival; use a fresh Forager for the tap.
        match.Submit(new BuildCommand(0, new[] { workers[1].Id }, "choir.sunwell_bloom", lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var kiln = match.Buildings.Single(building => building.TypeId == "choir.sunwell_bloom");
        MatchTestSupport.RunUntil(match, () => kiln.IsComplete, 1400);
        Assert.True(kiln.IsComplete, $"Sunwell Bloom did not complete; loam={match.Players[0].Loam}");

        var remainingWorkers = workers.Skip(2).ToArray();
        match.Submit(new GatherCommand(0, new[] { remainingWorkers[0].Id, remainingWorkers[1].Id }, lumenNode.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].Loam >= 1400 && match.Players[0].Lumen >= 600,
            7000);
        Assert.True(match.Players[0].Loam >= 1400, $"Loam={match.Players[0].Loam}");
        Assert.True(match.Players[0].Lumen >= 600, $"Lumen={match.Players[0].Lumen}");
        return (match, brood, kiln, remainingWorkers);
    }

    private static MatchBuilding BuildHearttree(MatchSimulation match, MatchUnit worker)
    {
        match.Submit(new BuildCommand(0, new[] { worker.Id }, "choir.hearttree", new Vec2(7.6f, 2.0f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var hearttree = match.Buildings.Single(building => building.TypeId == "choir.hearttree");
        MatchTestSupport.RunUntil(match, () => hearttree.IsComplete, 900);
        Assert.True(hearttree.IsComplete, "Hearttree did not complete.");
        return hearttree;
    }

    private static void WaitForBiomass(MatchSimulation match, int amount)
    {
        MatchTestSupport.RunUntil(match, () => match.Players[0].Biomass >= amount, 2500);
        Assert.True(match.Players[0].Biomass >= amount, $"Biomass={match.Players[0].Biomass}");
    }

    [Fact]
    public void SeedpodsAndChoristers_ProvideHatchLoopAndRaiseSeedCap()
    {
        var (match, brood, _, workers) = PrepareChoirMatch();
        var hearttree = BuildHearttree(match, workers[0]);
        Assert.Equal(3, match.GetSeedChargeCap(0));
        MatchTestSupport.RunUntil(match, () => match.Players[0].SeedCharges >= 3, 1200);
        Assert.Equal(3, match.Players[0].SeedCharges);

        var rejectedBefore = match.RejectedCommands;
        for (var i = 0; i < 3; i++)
        {
            match.Submit(new HatchBroodCommand(0, "choir.wolfpack"));
            match.Step();
        }

        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Equal(3, match.Units.Count(unit => unit.OwnerId == 0 && unit.TypeId == "choir.wolfpack"));
        Assert.Equal(0, match.Players[0].SeedCharges);

        match.Submit(new HatchBroodCommand(0, "choir.wolfpack"));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        Assert.Equal(3, match.Units.Count(unit => unit.OwnerId == 0 && unit.TypeId == "choir.wolfpack"));

        match.Submit(new TrainUnitCommand(0, hearttree.Id, "choir.chorister"));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.chorister"),
            450);
        Assert.Contains(match.Units, unit => unit.OwnerId == 0 && unit.TypeId == "choir.chorister");
        Assert.Equal(4, match.GetSeedChargeCap(0));

        MatchTestSupport.RunUntil(match, () => match.Players[0].SeedCharges >= 4, 1000);
        Assert.Equal(4, match.Players[0].SeedCharges);
        Assert.True(match.IsInOwnCanopy(0, brood.Position));
        Assert.False(match.IsInOwnCanopy(0, new Vec2(25f, 4f)));
    }

    [Fact]
    public void ChoirTechUpgrades_ApplyPackSeedAndSuccessionBonuses()
    {
        var (match, _, _, workers) = PrepareChoirMatch();
        var hearttree = BuildHearttree(match, workers[0]);

        foreach (var upgradeId in new[]
                 {
                     "choir.pack_instincts",
                     "choir.brood_pulse",
                     "choir.succession_mastery"
                 })
        {
            var rejectedBefore = match.RejectedCommands;
            match.Submit(new ResearchUpgradeCommand(0, hearttree.Id, upgradeId));
            match.Step();
            Assert.Equal(rejectedBefore, match.RejectedCommands);
            MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, upgradeId), 440);
            Assert.True(match.HasUpgrade(0, upgradeId), $"Missing {upgradeId}");
        }

        Assert.Equal(2, match.GetPackTacticsCapBonus(0));
        Assert.Equal(1, match.GetSeedChargeCapBonus(0));
        Assert.Equal(40, match.GetSeedRegenReductionTicks(0));
        Assert.Equal(160, match.GetSeedRegenTicks(0));
        Assert.Equal(10, match.GetSuccessionCostReduction(0));
        Assert.Equal(20, match.GetSuccessionCost(0));
        Assert.Equal(80, match.GetSuccessionTransitionTicks(0));
        Assert.Equal(4, match.GetSeedChargeCap(0));
    }

    [Fact]
    public void Succession_TransitionsThroughBloomMireEmberWithCanopyEffects()
    {
        var (match, brood, _, workers) = PrepareChoirMatch();
        var hearttree = BuildHearttree(match, workers[0]);
        WaitForBiomass(match, 30);
        var biomassBefore = match.Players[0].Biomass;

        match.Submit(new SetSuccessionCommand(0, "bloom"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(biomassBefore - 30, match.Players[0].Biomass);
        Assert.Null(match.GetActiveBiome(0));
        Assert.Equal("bloom", match.GetPendingBiome(0));
        Assert.InRange(match.GetSuccessionTransitionRemaining(0), 1, 120);

        match.Submit(new SetSuccessionCommand(0, "mire"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.GetActiveBiome(0) == "bloom", 130);
        Assert.Equal("bloom", match.GetActiveBiome(0));
        Assert.Null(match.GetPendingBiome(0));
        Assert.Equal(hearttree.Definition.Armor + 1, match.GetBuildingArmorTotal(hearttree));

        // Bloom heals a damaged Choir unit inside its canopy.
        var target = workers[3];
        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, target.Body.Position + new Vec2(1.2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, target.Body.Position) <= 2.2f,
            600);
        match.Submit(new AttackCommand(1, new[] { enemyWorker.Id }, target.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => target.Hp < target.MaxHp, 500);
        Assert.True(target.Hp < target.MaxHp);
        match.Submit(new StopUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, new Vec2(25f, 4f)));
        match.Step();
        MatchTestSupport.RunUntil(match, () => match.CanopyClearZones.Count == 0, 80);
        Assert.Empty(match.CanopyClearZones);
        var damagedHp = target.Hp;
        MatchTestSupport.RunUntil(match, () => target.Hp > damagedHp, 25);
        Assert.True(target.Hp > damagedHp, $"Bloom should regenerate HP; hp={target.Hp}, damaged={damagedHp}");

        // Mire: speed, enemy slow, and Scythe Mantis stealth in own canopy.
        match.Submit(new HatchBroodCommand(0, "choir.wolfpack"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        var wolf = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.wolfpack");
        match.Submit(new MorphUnitCommand(0, wolf.Id, "choir.wolfpack_to_scythe_mantis"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => wolf.TypeId == "choir.scythe_mantis", 240);
        var mantis = wolf;
        Assert.Equal("choir.scythe_mantis", mantis.TypeId);
        match.Submit(new HoldUnitsCommand(0, new[] { mantis.Id }));
        match.Step();
        Assert.True(match.IsInOwnCanopy(0, mantis.Body.Position), "Scythe Mantis should be inside the Brood Grove canopy.");

        WaitForBiomass(match, 30);
        match.Submit(new SetSuccessionCommand(0, "mire"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.GetActiveBiome(0) == "mire", 130);
        Assert.Equal("mire", match.GetActiveBiome(0));
        Assert.InRange(match.ComputeUnitSpeedMultiplier(mantis), 1.14f, 1.16f);

        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, mantis.Body.Position + new Vec2(1.4f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, mantis.Body.Position) <= 2.5f,
            800);
        MatchTestSupport.RunUntil(
            match,
            () => match.IsPositionVisibleTo(1, mantis.Body.Position),
            120);
        Assert.True(match.IsPositionVisibleTo(1, mantis.Body.Position));
        Assert.False(match.IsUnitVisibleTo(1, mantis));
        Assert.DoesNotContain(match.GetVisibleEnemies(1), entity => entity.EntityId == mantis.Id);

        // Ember: structure/armored damage bonus and loss of Bloom armor.
        WaitForBiomass(match, 30);
        match.Submit(new SetSuccessionCommand(0, "ember"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.GetActiveBiome(0) == "ember", 130);
        Assert.Equal("ember", match.GetActiveBiome(0));
        Assert.Equal(4, match.GetChoirBiomeDamageBonus(mantis, false, new[] { DamageTag.Armored }));
        Assert.Equal(4, match.GetChoirBiomeDamageBonus(mantis, true, Array.Empty<DamageTag>()));
        Assert.Equal(0, match.GetChoirBiomeDamageBonus(mantis, false, new[] { DamageTag.Light }));
        Assert.Equal(hearttree.Definition.Armor, match.GetBuildingArmorTotal(hearttree));
    }

    [Fact]
    public void Biomass_IsReclaimedFromBattleRemainsByForagers()
    {
        var match = MatchTestSupport.CreateSmallMatch("choir", "earthans");
        var ownWorkers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, new Vec2(4.2f, 4f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, ownWorkers[0].Body.Position) <= 3.2f,
            600);
        match.Submit(new AttackCommand(0, ownWorkers.Select(unit => unit.Id).ToArray(), enemyWorker.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => !enemyWorker.IsAlive, 300);
        Assert.False(enemyWorker.IsAlive);
        Assert.NotEmpty(match.Remains);
        var remainsBefore = match.Remains.Sum(remains => remains.Remaining);
        var biomassBefore = match.Players[0].Biomass;
        MatchTestSupport.RunUntil(match, () => match.Players[0].Biomass > biomassBefore, 60);
        Assert.True(match.Players[0].Biomass > biomassBefore);
        var remainsAfter = match.Remains.Sum(remains => remains.Remaining);
        Assert.True(remainsAfter < remainsBefore || match.Remains.Count == 0,
            $"Expected remains to be reclaimed; before={remainsBefore}, after={remainsAfter}");
    }

    [Fact]
    public void PackTactics_BonusesNearbyPackmatesAndCapsAtThree()
    {
        var (match, _, _, _) = PrepareChoirMatch();
        MatchTestSupport.RunUntil(match, () => match.Players[0].SeedCharges >= 2, 500);
        match.Submit(new HatchBroodCommand(0, "choir.wolfpack"));
        match.Step();
        match.Submit(new HatchBroodCommand(0, "choir.wolfpack"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var wolves = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.TypeId == "choir.wolfpack")
            .OrderBy(unit => unit.Id)
            .ToArray();
        Assert.Equal(2, wolves.Length);
        match.Submit(new HoldUnitsCommand(0, wolves.Select(unit => unit.Id).ToArray()));
        match.Step();

        var ownWorkers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        var rally = wolves[0].Body.Position + new Vec2(1.5f, 0f);
        match.Submit(new MoveUnitsCommand(0, ownWorkers.Select(unit => unit.Id).ToArray(), rally));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => ownWorkers.All(worker => Vec2.Distance(worker.Body.Position, wolves[0].Body.Position) <= 3.5f),
            900);
        Assert.True(ownWorkers.All(worker => Vec2.Distance(worker.Body.Position, wolves[0].Body.Position) <= 3.5f));

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, wolves[0].Body.Position + new Vec2(2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, wolves[0].Body.Position) <= 2.8f,
            900);
        Assert.True(Vec2.Distance(enemyWorker.Body.Position, wolves[0].Body.Position) <= 2.8f);

        match.Submit(new AttackCommand(0, wolves.Select(unit => unit.Id).ToArray(), enemyWorker.Id));
        match.Step();
        Assert.Equal(1, match.GetPackTacticsBonus(wolves[0], enemyWorker.Id));
        Assert.Equal(1, match.GetPackTacticsBonus(wolves[1], enemyWorker.Id));

        match.Submit(new AttackCommand(0, ownWorkers.Select(unit => unit.Id).ToArray(), enemyWorker.Id));
        match.Step();
        Assert.Equal(3, match.GetPackTacticsBonus(wolves[0], enemyWorker.Id));
        Assert.Equal(3, match.GetPackTacticsBonus(wolves[1], enemyWorker.Id));
    }

    [Fact]
    public void ChoirCasters_UseAcidRootHealStormBlastAndWardAbilities()
    {
        var (match, brood, _, workers) = PrepareChoirMatch();
        var hearttree = BuildHearttree(match, workers[0]);
        var roostWorker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker && unit.IsAlive)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new BuildCommand(0, new[] { roostWorker.Id }, "choir.cloud_roost", new Vec2(7f, 6f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var roost = match.Buildings.Single(building => building.TypeId == "choir.cloud_roost");
        MatchTestSupport.RunUntil(match, () => roost.IsComplete, 700);
        Assert.True(roost.IsComplete);

        match.Submit(new TrainUnitCommand(0, brood.Id, "choir.spitter"));
        match.Submit(new TrainUnitCommand(0, brood.Id, "choir.blastcap_beetle"));
        match.Submit(new TrainUnitCommand(0, brood.Id, "choir.rootweaver"));
        match.Submit(new TrainUnitCommand(0, roost.Id, "choir.storm_owl"));
        match.Submit(new TrainUnitCommand(0, hearttree.Id, "choir.chorister"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.spitter") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.blastcap_beetle") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.rootweaver") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.storm_owl") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.chorister"),
            1400);
        var spitter = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.spitter");
        var blastcap = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.blastcap_beetle");
        var rootweaver = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.rootweaver");
        var owl = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.storm_owl");
        var chorister = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.chorister");
        match.Submit(new HoldUnitsCommand(0, match.Units
            .Where(unit => unit.OwnerId == 0)
            .Select(unit => unit.Id)
            .ToArray()));
        match.Step();

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        foreach (var caster in new MatchUnit[] { rootweaver, spitter })
        {
            match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, caster.Body.Position + new Vec2(1.2f, 0f)));
            match.Step();
            MatchTestSupport.RunUntil(
                match,
                () => Vec2.Distance(enemyWorker.Body.Position, caster.Body.Position) <= 2.2f,
                900);
            Assert.True(Vec2.Distance(enemyWorker.Body.Position, caster.Body.Position) <= 2.2f,
                $"Enemy worker could not reach {caster.TypeId}");
            if (caster == rootweaver)
            {
                match.Submit(new CastAbilityCommand(0, rootweaver.Id, "choir.root_snare"));
                match.Submit(new CastAbilityCommand(0, rootweaver.Id, "choir.regrowth", spitter.Id));
                match.Step();
                Assert.Equal(0, match.RejectedCommands);
                Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "choir.rooted");
                Assert.InRange(match.ComputeUnitSpeedMultiplier(enemyWorker), 0.2f, 0.3f);
                Assert.True(rootweaver.GetAbilityCooldownRemaining("choir.regrowth") > 0);
            }
            else
            {
                match.Submit(new CastAbilityCommand(0, spitter.Id, "choir.acid_spit", enemyWorker.Id));
                match.Step();
                Assert.Equal(0, match.RejectedCommands);
                Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "choir.acid_burn");
                Assert.True(spitter.GetAbilityCooldownRemaining("choir.acid_spit") > 0);
            }
        }

        match.Submit(new CastAbilityCommand(0, blastcap.Id, "choir.blastcap_burst"));
        match.Submit(new CastAbilityCommand(0, owl.Id, "choir.storm_call"));
        match.Submit(new CastAbilityCommand(0, chorister.Id, "choir.brood_ward"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(blastcap.GetAbilityCooldownRemaining("choir.blastcap_burst") > 0);
        Assert.True(owl.GetAbilityCooldownRemaining("choir.storm_call") > 0);
        Assert.Contains(chorister.StatusEffects, status => status.Definition.Id == "choir.brood_ward");
    }

    [Fact]
    public void HostileAttacks_SuppressCanopyAndStallSuccessionUntilCleared()
    {
        var (match, _, _, workers) = PrepareChoirMatch();
        var hearttree = BuildHearttree(match, workers[0]);
        WaitForBiomass(match, 30);
        match.Submit(new SetSuccessionCommand(0, "bloom"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => match.GetActiveBiome(0) == "bloom", 140);
        Assert.Equal("bloom", match.GetActiveBiome(0));
        Assert.Equal(hearttree.Definition.Armor + 1, match.GetBuildingArmorTotal(hearttree));
        Assert.True(match.IsInOwnCanopy(0, hearttree.Position));

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var attackSpot = hearttree.Position + new Vec2(1.8f, 0f);
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, attackSpot));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, attackSpot) <= 0.8f,
            900);
        match.Submit(new AttackCommand(1, new[] { enemyWorker.Id }, hearttree.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => match.CanopyClearZones.Count > 0, 300);
        Assert.NotEmpty(match.CanopyClearZones);
        Assert.False(match.IsInOwnCanopy(0, hearttree.Position));
        Assert.True(match.IsInOwnCanopy(0, hearttree.Position + new Vec2(3f, 0f)));
        Assert.Equal(hearttree.Definition.Armor, match.GetBuildingArmorTotal(hearttree));

        WaitForBiomass(match, 30);
        match.Submit(new SetSuccessionCommand(0, "mire"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal("mire", match.GetPendingBiome(0));
        var stalledAt = match.GetSuccessionTransitionRemaining(0);
        Assert.True(stalledAt > 0);
        for (var i = 0; i < 4; i++)
        {
            match.Step();
        }

        Assert.Equal(stalledAt, match.GetSuccessionTransitionRemaining(0));
        Assert.Equal("mire", match.GetPendingBiome(0));

        match.Submit(new StopUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, new Vec2(25f, 4f)));
        match.Step();
        MatchTestSupport.RunUntil(match, () => match.GetActiveBiome(0) == "mire", 300);
        Assert.Equal("mire", match.GetActiveBiome(0));
        Assert.True(match.IsInOwnCanopy(0, hearttree.Position));
    }

    [Fact]
    public void LaunchTierUnits_ElderGladeTrainsMammothAndCloudRoostTrainsHornetCloud()
    {
        var (match, _, _, workers) = PrepareChoirMatch();
        BuildHearttree(match, workers[0]);
        var roostWorker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker && unit.IsAlive)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new BuildCommand(0, new[] { roostWorker.Id }, "choir.cloud_roost", new Vec2(7f, 6f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var roost = match.Buildings.Single(building => building.TypeId == "choir.cloud_roost");
        MatchTestSupport.RunUntil(match, () => roost.IsComplete, 800);
        Assert.True(roost.IsComplete, "Cloud Roost did not complete.");

        var gladeWorker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker && unit.IsAlive)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new BuildCommand(0, new[] { gladeWorker.Id }, "choir.elder_glade", new Vec2(9.4f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var glade = match.Buildings.Single(building => building.TypeId == "choir.elder_glade");
        MatchTestSupport.RunUntil(match, () => glade.IsComplete, 900);
        Assert.True(glade.IsComplete, "Elder Glade did not complete.");

        match.Submit(new TrainUnitCommand(0, roost.Id, "choir.hornet_cloud"));
        match.Submit(new TrainUnitCommand(0, glade.Id, "choir.mammoth"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.hornet_cloud") &&
                  match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "choir.mammoth"),
            1300);
        var hornets = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.hornet_cloud");
        var mammoth = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "choir.mammoth");
        Assert.Equal(5, mammoth.Definition.Supply);
        Assert.Equal(650, mammoth.MaxHp);
        Assert.True(match.IsInOwnCanopy(0, glade.Position));
        Assert.Contains(DamageTag.Massive, mammoth.Definition.Tags);
        match.Submit(new HoldUnitsCommand(0, new[] { hornets.Id, mammoth.Id }));
        match.Step();
        match.Submit(new CastAbilityCommand(0, hornets.Id, "choir.hornet_swarm"));
        match.Submit(new CastAbilityCommand(0, mammoth.Id, "choir.stampede"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(hornets.GetAbilityCooldownRemaining("choir.hornet_swarm") > 0);
        Assert.True(mammoth.GetAbilityCooldownRemaining("choir.stampede") > 0);
    }
}
