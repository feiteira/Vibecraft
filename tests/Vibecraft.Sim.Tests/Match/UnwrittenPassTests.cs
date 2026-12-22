using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class UnwrittenPassTests
{
    private static (MatchSimulation Match, MatchBuilding Hall, MatchBuilding Siphon, MatchUnit[] Workers) PrepareUnwrittenMatch()
    {
        var match = MatchTestSupport.CreateSmallMatch(
            "unwritten",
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
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.drafting_hall", new Vec2(6f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var hall = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "unwritten.drafting_hall");
        MatchTestSupport.RunUntil(
            match,
            () => hall.IsComplete && match.Players[0].Loam >= 100,
            3400);
        Assert.True(hall.IsComplete, $"Drafting Hall did not complete; loam={match.Players[0].Loam}");

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.margin_siphon", lumenNode.Position));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var siphon = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "unwritten.margin_siphon");
        MatchTestSupport.RunUntil(match, () => siphon.IsComplete, 1400);
        Assert.True(siphon.IsComplete, "Margin Siphon did not complete.");

        match.Submit(new GatherCommand(0, new[] { workers[0].Id, workers[1].Id }, lumenNode.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Players[0].Loam >= 1400 && match.Players[0].Lumen >= 600,
            7000);
        Assert.True(match.Players[0].Loam >= 1400, $"Loam={match.Players[0].Loam}");
        Assert.True(match.Players[0].Lumen >= 600, $"Lumen={match.Players[0].Lumen}");
        return (match, hall, siphon, workers);
    }

    private static MatchUnit TrainAndFindActual(MatchSimulation match, MatchBuilding building, string unitTypeId, int maxTicks)
    {
        match.Submit(new TrainUnitCommand(0, building.Id, unitTypeId));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == unitTypeId && !unit.IsEcho),
            maxTicks);
        return match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == unitTypeId && !unit.IsEcho);
    }

    [Fact]
    public void Duality_CreatesEchoMirrorsOrdersTransposesConsolidatesAndReformsInFrame()
    {
        var (match, hall, _, _) = PrepareUnwrittenMatch();
        var actual = TrainAndFindActual(match, hall, "unwritten.skirmisher", 900);
        var echo = match.GetEcho(actual);
        Assert.NotNull(echo);
        Assert.True(echo!.IsEcho);
        Assert.Equal(45, echo.MaxHp);
        Assert.Equal(90, actual.MaxHp);
        Assert.Equal(8, match.GetSupplyUsed(0));
        Assert.Single(match.Observe(0).OwnUnits, unit => unit.UnitTypeId == "unwritten.skirmisher");
        Assert.True(match.IsInOwnFrame(0, actual.Body.Position));

        var rejectedBefore = match.RejectedCommands;
        match.Submit(new MoveUnitsCommand(0, new[] { echo.Id }, new Vec2(10f, 4f)));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, actual.Body.Position + new Vec2(2.2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, actual.Body.Position) <= 3.2f,
            900);
        match.Submit(new HoldUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Step();
        match.Submit(new AttackCommand(0, new[] { actual.Id }, enemyWorker.Id));
        match.Step();
        Assert.Equal(UnitOrderKind.Attack, actual.Order);
        Assert.Equal(actual.AttackTargetId, echo.AttackTargetId);
        Assert.Equal(UnitOrderKind.Attack, echo.Order);

        match.Submit(new HoldUnitsCommand(0, new[] { actual.Id }));
        match.Step();
        var actualPosition = actual.Body.Position;
        var echoPosition = echo.Body.Position;
        match.Submit(new TransposeEchoCommand(0, actual.Id));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        Assert.True(Vec2.Distance(actual.Body.Position, echoPosition) < 0.01f);
        Assert.True(Vec2.Distance(echo.Body.Position, actualPosition) < 0.01f);
        Assert.True(actual.TransposeCooldownTicks > 0);
        match.Submit(new TransposeEchoCommand(0, actual.Id));
        match.Step();
        Assert.Equal(rejectedBefore + 2, match.RejectedCommands);

        match.Submit(new AttackCommand(1, new[] { enemyWorker.Id }, actual.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => actual.Hp < actual.MaxHp, 300);
        Assert.True(actual.Hp < actual.MaxHp);
        match.Submit(new StopUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, new Vec2(25f, 4f)));
        match.Step();
        var damagedHp = actual.Hp;
        var echoId = echo.Id;
        match.Submit(new ConsolidateEchoCommand(0, actual.Id));
        match.Step();
        Assert.Equal(rejectedBefore + 2, match.RejectedCommands);
        Assert.True(actual.Hp > damagedHp);
        Assert.Contains(actual.StatusEffects, status => status.Definition.Id == "unwritten.consolidated");
        Assert.Null(match.GetEcho(actual));
        Assert.DoesNotContain(match.Units, unit => unit.Id == echoId);
        Assert.True(actual.EchoReformTicks > 0);

        var reformStart = match.Tick;
        MatchTestSupport.RunUntil(match, () => match.GetEcho(actual) is not null, 300);
        var reformed = match.GetEcho(actual);
        Assert.NotNull(reformed);
        Assert.True(reformed!.IsEcho);
        Assert.Equal(45, reformed.MaxHp);
        Assert.True(match.Tick - reformStart <= 240,
            $"Echo should reform faster inside a Frame; elapsed={match.Tick - reformStart}");
    }

    [Fact]
    public void Duality_ActualDeathPromotesEchoWithLowHealthAndStun()
    {
        var (match, hall, _, _) = PrepareUnwrittenMatch();
        var actual = TrainAndFindActual(match, hall, "unwritten.skirmisher", 900);
        var echo = match.GetEcho(actual)!;
        match.Submit(new HoldUnitsCommand(0, new[] { actual.Id }));
        match.Step();

        var enemyWorkers = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        match.Submit(new MoveUnitsCommand(
            1,
            enemyWorkers.Select(unit => unit.Id).ToArray(),
            actual.Body.Position + new Vec2(2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => enemyWorkers.All(worker => Vec2.Distance(worker.Body.Position, actual.Body.Position) <= 4f),
            1000);
        match.Submit(new AttackCommand(1, enemyWorkers.Select(unit => unit.Id).ToArray(), actual.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => !actual.IsAlive, 600);
        Assert.False(actual.IsAlive);
        Assert.DoesNotContain(match.Units, unit => unit.Id == actual.Id);
        Assert.Contains(match.Units, unit => unit.Id == echo.Id && unit.IsAlive);
        Assert.False(echo.IsEcho);
        Assert.Equal(90, echo.MaxHp);
        Assert.True(echo.Hp <= 22, $"Promoted Echo should start at low health; hp={echo.Hp}");
        Assert.Contains(echo.StatusEffects, status => status.Definition.Id == "unwritten.stunned");
    }

    [Fact]
    public void Advance_FinishesTargetsAddsPublicDebtAndPaysOrCorrects()
    {
        var (match, hall, _, workers) = PrepareUnwrittenMatch();
        var maxBefore = match.GetMaxAdvanceDebt(0);
        Assert.True(maxBefore >= 225);

        // Advance a queued combat unit.
        match.Submit(new TrainUnitCommand(0, hall.Id, "unwritten.skirmisher"));
        match.Step();
        Assert.Equal(1, hall.QueueCount);
        var rejectedBefore = match.RejectedCommands;
        match.Submit(new AdvanceCommand(0, hall.Id));
        match.Step();
        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Equal(0, hall.QueueCount);
        Assert.Contains(match.Units, unit => unit.OwnerId == 0 && unit.TypeId == "unwritten.skirmisher" && !unit.IsEcho);
        var firstDebtLoam = match.GetAdvanceDebtLoam(0);
        Assert.True(firstDebtLoam > 0);
        Assert.InRange(match.GetAdvanceDueTicks(0), 1180, 1200);

        // Worker training cannot be Advanced.
        var hq = MatchTestSupport.Hq(match, 0);
        match.Submit(new TrainUnitCommand(0, hq.Id, "unwritten.draughtsman"));
        match.Step();
        match.Submit(new AdvanceCommand(0, hq.Id));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        match.Submit(new CancelTrainingCommand(0, hq.Id));
        match.Step();

        // Advance queued research.
        match.Submit(new ResearchUpgradeCommand(0, hall.Id, "unwritten.attack_1"));
        match.Step();
        Assert.Equal(1, hall.ResearchQueueCount);
        match.Submit(new AdvanceCommand(0, hall.Id));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        Assert.True(match.HasUpgrade(0, "unwritten.attack_1"));
        Assert.Equal(0, hall.ResearchQueueCount);
        var secondDebtLoam = match.GetAdvanceDebtLoam(0);
        var debtLumen = match.GetAdvanceDebtLumen(0);
        Assert.True(secondDebtLoam > firstDebtLoam);
        Assert.True(debtLumen > 0);

        // Advance an under-construction building.
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.folio_cache", new Vec2(8.5f, 2.5f)));
        match.Step();
        var cache = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "unwritten.folio_cache");
        Assert.False(cache.IsComplete);
        match.Submit(new AdvanceCommand(0, cache.Id));
        match.Step();
        Assert.Equal(rejectedBefore + 1, match.RejectedCommands);
        Assert.True(cache.IsComplete);
        Assert.True(match.GetAdvanceDebtLoam(0) > secondDebtLoam);

        // Paying the debt at due time deducts resources automatically.
        match.Submit(new StopUnitsCommand(0, workers.Select(worker => worker.Id).ToArray()));
        match.Step();
        var dueLoam = match.GetAdvanceDebtLoam(0);
        var dueLumen = match.GetAdvanceDebtLumen(0);
        var resourcesLoam = match.Players[0].Loam;
        var resourcesLumen = match.Players[0].Lumen;
        MatchTestSupport.RunUntil(match, () => match.AdvanceRecords.Count == 0, 1300);
        Assert.Empty(match.AdvanceRecords);
        Assert.Equal(resourcesLoam - dueLoam, match.Players[0].Loam);
        Assert.Equal(resourcesLumen - dueLumen, match.Players[0].Lumen);
        Assert.Equal(0, match.Players[0].AdvanceLockTicks);

        // Unpaid debt triggers Correction in a low-resource match.
        var poor = MatchTestSupport.CreateSmallMatch("unwritten", "earthans");
        var poorWorkers = poor.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        poor.Submit(new BuildCommand(0, new[] { poorWorkers[0].Id }, "unwritten.folio_cache", new Vec2(5f, 4f)));
        poor.Step();
        var firstCache = poor.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "unwritten.folio_cache");
        poor.Submit(new AdvanceCommand(0, firstCache.Id));
        poor.Step();
        Assert.Equal(0, poor.RejectedCommands);
        Assert.True(firstCache.IsComplete);
        poor.Submit(new BuildCommand(0, new[] { poorWorkers[1].Id }, "unwritten.folio_cache", new Vec2(7f, 4f)));
        poor.Step();
        poor.Submit(new StopUnitsCommand(0, new[] { poorWorkers[1].Id }));
        poor.Step();
        var secondCache = poor.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "unwritten.folio_cache" && building.Id != firstCache.Id);
        poor.Submit(new StopUnitsCommand(0, poorWorkers.Select(worker => worker.Id).ToArray()));
        poor.Step();
        Assert.False(secondCache.IsComplete);
        Assert.Equal(0, poor.Players[0].Loam);
        MatchTestSupport.RunUntil(poor, () => poor.AdvanceRecords.Count == 0, 1300);
        MatchTestSupport.RunUntil(poor, () => !firstCache.IsAlive, 5);
        Assert.False(firstCache.IsAlive);
        Assert.True(poor.Players[0].AdvanceLockTicks > 0);
        var rejectedAfterCorrection = poor.RejectedCommands;
        poor.Submit(new AdvanceCommand(0, secondCache.Id));
        poor.Step();
        Assert.Equal(rejectedAfterCorrection + 1, poor.RejectedCommands);
        MatchTestSupport.RunUntil(poor, () => poor.Players[0].AdvanceLockTicks == 0, 650);
        Assert.Equal(0, poor.Players[0].AdvanceLockTicks);
        poor.Submit(new AdvanceCommand(0, secondCache.Id));
        poor.Step();
        Assert.Equal(rejectedAfterCorrection + 1, poor.RejectedCommands);
        Assert.True(secondCache.IsComplete);
    }

    [Fact]
    public void ObservationInsightAndActualize_MarkObservedEnemiesAndSpendInsight()
    {
        var (match, hall, _, workers) = PrepareUnwrittenMatch();
        Assert.True(match.Players[0].Insight > 0, "Exploring the base should generate Insight.");

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.cathedral", new Vec2(7.9f, 2.0f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var cathedral = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "unwritten.cathedral");
        MatchTestSupport.RunUntil(match, () => cathedral.IsComplete, 800);
        Assert.True(cathedral.IsComplete);
        var redactor = TrainAndFindActual(match, cathedral, "unwritten.redactor", 1200);

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, redactor.Body.Position + new Vec2(2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, redactor.Body.Position) <= 3.5f &&
                  enemyWorker.StatusEffects.Any(status => status.Definition.Id == "unwritten.observed"),
            1000);
        Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "unwritten.observed");
        match.Submit(new HoldUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Step();

        MatchTestSupport.RunUntil(match, () => match.Players[0].Insight >= 5, 200);
        Assert.True(match.Players[0].Insight >= 5, $"Insight={match.Players[0].Insight}");
        var insightBefore = match.Players[0].Insight;
        var rejectedBefore = match.RejectedCommands;
        match.Submit(new CastAbilityCommand(0, redactor.Id, "unwritten.actualize", enemyWorker.Id));
        match.Step();
        Assert.Equal(rejectedBefore, match.RejectedCommands);
        Assert.Equal(insightBefore - 5, match.Players[0].Insight);
        Assert.Contains(enemyWorker.StatusEffects, status => status.Definition.Id == "unwritten.actualized");
        Assert.Equal(0f, match.ComputeUnitSpeedMultiplier(enemyWorker), 3);
        Assert.True(match.IsEntityVisibleTo(0, enemyWorker.Id));

        var insightBeforeSurveyor = match.Players[0].Insight;
        _ = TrainAndFindActual(match, cathedral, "unwritten.surveyor", 1000);
        MatchTestSupport.RunUntil(match, () => match.Players[0].Insight > insightBeforeSurveyor, 230);
        Assert.True(match.Players[0].Insight > insightBeforeSurveyor);
    }

    [Fact]
    public void PalimpsestFramesAndUpgrades_ModifyFrameRadiusInsightReformAndAdvanceDebt()
    {
        var (match, hall, _, workers) = PrepareUnwrittenMatch();
        Assert.True(match.IsInOwnFrame(0, hall.Position));
        var farPoint = new Vec2(25f, 4f);
        Assert.False(match.IsInOwnFrame(0, farPoint));
        var maxDebtBefore = match.GetMaxAdvanceDebt(0);

        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.observatory", new Vec2(7.9f, 2.0f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var observatory = match.Buildings.Single(building => building.OwnerId == 0 && building.TypeId == "unwritten.observatory");
        MatchTestSupport.RunUntil(match, () => observatory.IsComplete, 900);
        Assert.True(observatory.IsComplete);
        Assert.Equal(maxDebtBefore + 75, match.GetMaxAdvanceDebt(0));

        foreach (var upgradeId in new[]
                 {
                     "unwritten.insight_architecture",
                     "unwritten.deep_script",
                     "unwritten.frame_anchors"
                 })
        {
            var rejectedBefore = match.RejectedCommands;
            match.Submit(new ResearchUpgradeCommand(0, observatory.Id, upgradeId));
            match.Step();
            Assert.Equal(rejectedBefore, match.RejectedCommands);
            MatchTestSupport.RunUntil(match, () => match.HasUpgrade(0, upgradeId), 440);
            Assert.True(match.HasUpgrade(0, upgradeId), $"Missing {upgradeId}");
        }

        Assert.Equal(1, match.GetInsightBonus(0));
        Assert.Equal(60, match.GetEchoReformReductionTicks(0));
        Assert.Equal(180, match.GetEchoReformTicks(0));
        Assert.Equal(100, match.GetMaxDebtBonus(0));
        Assert.Equal(5, match.GetAdvanceSurchargeReductionPercent(0));
        Assert.Equal(2.0, match.GetFrameRadiusBonus(0), 3);
        var extendedPoint = hall.Position + new Vec2(5.2f, 0f);
        Assert.False(match.IsInOwnFrame(0, farPoint));
        Assert.True(match.IsInOwnFrame(0, extendedPoint));

        match.Submit(new TrainUnitCommand(0, hall.Id, "unwritten.skirmisher"));
        match.Step();
        match.Submit(new AdvanceCommand(0, hall.Id));
        match.Step();
        Assert.Contains(match.AdvanceRecords, record => record.AssetId == "unwritten.skirmisher" && record.LoamDebt == 15);
    }

    [Fact]
    public void Readings_SwapOutOfCombatChangesStatsAndEchoFollows()
    {
        var (match, hall, _, workers) = PrepareUnwrittenMatch();
        var actual = TrainAndFindActual(match, hall, "unwritten.skirmisher", 900);
        var echo = match.GetEcho(actual);
        Assert.NotNull(echo);
        Assert.Equal(UnitReading.A, actual.Reading);
        var baseAttack = match.GetUnitAttackBonus(actual);
        var baseVision = match.GetUnitVision(actual);
        var baseArmor = match.GetUnitArmorTotal(actual);

        var workerSwapRejected = match.RejectedCommands;
        match.Submit(new SwapReadingCommand(0, workers[0].Id));
        match.Step();
        Assert.Equal(workerSwapRejected + 1, match.RejectedCommands);

        match.Submit(new SwapReadingCommand(0, actual.Id));
        match.Step();
        Assert.Equal(workerSwapRejected + 1, match.RejectedCommands);
        Assert.Equal(UnitReading.B, actual.Reading);
        Assert.Equal(UnitReading.B, echo!.Reading);
        Assert.Equal(baseAttack + 2, match.GetUnitAttackBonus(actual));
        Assert.Equal(baseVision + 1.0, match.GetUnitVision(actual), 3);
        Assert.Equal(Math.Max(0, baseArmor - 1), match.GetUnitArmorTotal(actual));
        var observed = match.Observe(0).OwnUnits.Single(unit => unit.UnitId == actual.Id);
        Assert.Equal("B", observed.Reading);

        var cooldownRejected = match.RejectedCommands;
        match.Submit(new SwapReadingCommand(0, actual.Id));
        match.Step();
        Assert.Equal(cooldownRejected + 1, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => actual.ReadingSwapCooldownTicks == 0, 30);
        Assert.Equal(0, actual.ReadingSwapCooldownTicks);

        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(1, new[] { enemyWorker.Id }, actual.Body.Position + new Vec2(2f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, actual.Body.Position) <= 3.4f,
            1000);
        match.Submit(new HoldUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Step();
        match.Submit(new AttackCommand(0, new[] { actual.Id }, enemyWorker.Id));
        match.Step();
        Assert.Equal(UnitOrderKind.Attack, actual.Order);
        var combatRejected = match.RejectedCommands;
        match.Submit(new SwapReadingCommand(0, actual.Id));
        match.Step();
        Assert.Equal(combatRejected + 1, match.RejectedCommands);
        Assert.Equal(UnitReading.B, actual.Reading);

        match.Submit(new StopUnitsCommand(0, new[] { actual.Id }));
        match.Step();
        MatchTestSupport.RunUntil(match, () => match.CanSwapReading(0, actual), 180);
        Assert.True(match.CanSwapReading(0, actual), "Reading swap should unlock 4s out of combat.");
        match.Submit(new SwapReadingCommand(0, actual.Id));
        match.Step();
        Assert.Equal(combatRejected + 1, match.RejectedCommands);
        Assert.Equal(UnitReading.A, actual.Reading);
        Assert.Equal(UnitReading.A, echo.Reading);
        Assert.Equal(baseAttack, match.GetUnitAttackBonus(actual));
    }

    [Fact]
    public void Revision_RewindsNearbyUnitsWithInsightAndLongCooldown()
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
            "unwritten",
            "earthans",
            new[]
            {
                new PlayerSetup(
                    0,
                    "unwritten",
                    0,
                    0,
                    StartingUnits: new[] { "unwritten.skirmisher", "unwritten.surveyor" },
                    StartingLoam: 3000,
                    StartingLumen: 1500),
                new PlayerSetup(1, "earthans", 1, 1)
            });
        var workers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .ToArray();
        match.Submit(new BuildCommand(0, new[] { workers[0].Id }, "unwritten.palimpsest_hall", new Vec2(6.5f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var palimpsest = match.Buildings.Single(building =>
            building.OwnerId == 0 && building.TypeId == "unwritten.palimpsest_hall");
        MatchTestSupport.RunUntil(match, () => palimpsest.IsComplete, 1200);
        Assert.True(palimpsest.IsComplete, "Palimpsest Hall did not complete.");

        MatchTestSupport.RunUntil(match, () => match.Players[0].Insight >= 5, 1600);
        Assert.True(match.Players[0].Insight >= 5, $"Insight={match.Players[0].Insight}");

        var hq = MatchTestSupport.Hq(match, 0);
        var rejected = match.RejectedCommands;
        match.Submit(new RevisionCommand(0, hq.Id));
        match.Step();
        Assert.Equal(rejected + 1, match.RejectedCommands);

        var skirmisher = match.Units.Single(unit =>
            unit.OwnerId == 0 && unit.TypeId == "unwritten.skirmisher" && !unit.IsEcho);
        var openPoint = new Vec2(10f, 4f);
        match.Submit(new MoveUnitsCommand(0, new[] { skirmisher.Id }, openPoint));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(skirmisher.Body.Position, openPoint) <= 0.6f,
            300);
        Assert.True(Vec2.Distance(skirmisher.Body.Position, openPoint) <= 0.6f,
            $"Skirmisher did not reach open point: {skirmisher.Body.Position}");
        match.Submit(new HoldUnitsCommand(0, new[] { skirmisher.Id }));
        match.Step();
        var enemyWorker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(
            1,
            new[] { enemyWorker.Id },
            skirmisher.Body.Position + new Vec2(0.75f, 0f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(enemyWorker.Body.Position, skirmisher.Body.Position) <= 0.85f,
            1800);
        Assert.True(Vec2.Distance(enemyWorker.Body.Position, skirmisher.Body.Position) <= 0.85f,
            $"Enemy worker did not reach skirmisher: {enemyWorker.Body.Position} vs {skirmisher.Body.Position}");
        match.Submit(new HoldUnitsCommand(0, new[] { skirmisher.Id }));
        match.Submit(new HoldUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Step();
        MatchTestSupport.RunUntil(match, () => false, 50);
        var restPosition = skirmisher.Body.Position;
        Assert.Equal(skirmisher.MaxHp, skirmisher.Hp);

        match.Submit(new AttackCommand(1, new[] { enemyWorker.Id }, skirmisher.Id));
        match.Step();
        MatchTestSupport.RunUntil(match, () => skirmisher.Hp < skirmisher.MaxHp, 15);
        Assert.True(skirmisher.Hp < skirmisher.MaxHp, "Enemy worker did not damage the skirmisher.");
        var damagedHp = skirmisher.Hp;
        match.Submit(new StopUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Submit(new HoldUnitsCommand(1, new[] { enemyWorker.Id }));
        match.Submit(new MoveUnitsCommand(0, new[] { skirmisher.Id }, new Vec2(11f, 4f)));
        match.Step();
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(skirmisher.Body.Position, restPosition) >= 1.2f,
            15);
        Assert.True(Vec2.Distance(skirmisher.Body.Position, restPosition) >= 1.2f);

        var insightBefore = match.Players[0].Insight;
        match.Submit(new RevisionCommand(0, palimpsest.Id));
        match.Step();
        Assert.Equal(rejected + 1, match.RejectedCommands);
        Assert.Equal(insightBefore - 5, match.Players[0].Insight);
        Assert.True(match.Players[0].RevisionCooldownTicks > 0);
        Assert.Equal(
            match.Players[0].RevisionCooldownTicks,
            match.Observe(0).Economy.RevisionCooldownTicks);
        Assert.True(Vec2.Distance(skirmisher.Body.Position, restPosition) <= 0.9f,
            $"Revision should restore position; got {skirmisher.Body.Position}, expected near {restPosition}");
        Assert.True(skirmisher.Hp > damagedHp,
            $"Revision should restore HP; damaged={damagedHp}, restored={skirmisher.Hp}");

        match.Submit(new RevisionCommand(0, palimpsest.Id));
        match.Step();
        Assert.Equal(rejected + 2, match.RejectedCommands);
    }
}
