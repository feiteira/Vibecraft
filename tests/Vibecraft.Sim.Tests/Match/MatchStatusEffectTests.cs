using Vibecraft.Sim.Terrain;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class MatchStatusEffectTests
{
    [Fact]
    public void RallyingCry_AppliesTimedAlliedBuffAndExpires()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var productionDefinition = match.Catalog.GetBuilding("earthans.drill_hall");
        match.Submit(new BuildCommand(0, new[] { worker.Id }, productionDefinition.Id, new Vec2(5f, 4f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        var production = match.Buildings.Single(building => building.TypeId == productionDefinition.Id);

        var loamNode = match.Nodes
            .Where(node => node.Kind == ResourceKind.Loam && node.Position.X < 5f)
            .OrderBy(node => node.Id)
            .First();
        var gatherers = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Id != worker.Id)
            .OrderBy(unit => unit.Id)
            .Take(2)
            .Select(unit => unit.Id)
            .ToArray();
        match.Submit(new GatherCommand(0, gatherers, loamNode.Id));
        match.Step();

        for (var i = 0; i < 1500 && !(production.IsComplete && match.Players[0].Loam >= 100); i++)
        {
            match.Step();
        }

        Assert.True(production.IsComplete);
        Assert.True(match.Players[0].Loam >= 100);
        match.Submit(new TrainUnitCommand(0, production.Id, "earthans.banner_guard"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => match.Units.Any(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard"),
            700);
        var banner = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard");
        match.Submit(new HoldUnitsCommand(0, new[] { banner.Id }));
        match.Step();

        var baseArmor = match.GetUnitArmorTotal(banner);
        var baseAttack = match.GetUnitAttackBonus(banner);
        var baseVision = match.GetUnitVision(banner);
        match.Submit(new CastAbilityCommand(0, banner.Id, "earthans.rallying_cry"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Contains(banner.StatusEffects, status => status.Definition.Id == "earthans.rallying_cry");
        Assert.True(banner.GetAbilityCooldownRemaining("earthans.rallying_cry") > 0);
        Assert.Equal(baseAttack + 2, match.GetUnitAttackBonus(banner));
        Assert.Equal(baseArmor + 1, match.GetUnitArmorTotal(banner));
        Assert.Equal(baseVision + 1.0, match.GetUnitVision(banner), 3);
        Assert.InRange(match.ComputeUnitSpeedMultiplier(banner), 1.14f, 1.16f);

        MatchTestSupport.RunUntil(match, () => banner.StatusEffects.Count == 0, 200);
        Assert.Empty(banner.StatusEffects);
        Assert.Equal(baseAttack, match.GetUnitAttackBonus(banner));
        Assert.Equal(baseArmor, match.GetUnitArmorTotal(banner));
        Assert.Equal(1f, match.ComputeUnitSpeedMultiplier(banner), 3);
    }

    [Fact]
    public void ChanneledBrace_CompletesAfterDelayGrantsArmorAndCancelsOnNewOrders()
    {
        static (MatchSimulation Match, MatchUnit Dragon) CreateDragonMatch()
        {
            var grid = new TerrainGrid(20, 8, Enumerable.Repeat(TerrainKind.Land, 20 * 8).ToArray());
            var scenario = new MatchScenario(
                grid,
                new[] { new StartLocation(0, new Vec2(3f, 4f)), new StartLocation(1, new Vec2(17f, 4f)) },
                new[]
                {
                    new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                    new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 6.5f), 1200)
                });
            var match = MatchTestSupport.CreateMatch(
                TestData.LoadMatchContent().Catalog,
                scenario,
                "earthans",
                "earthans",
                new[]
                {
                    new PlayerSetup(0, "earthans", 0, 0, StartingUnits: new[] { "earthans.dragon_cannon" }),
                    new PlayerSetup(1, "earthans", 1, 1)
                });
            var dragon = match.Units.Single(unit =>
                unit.OwnerId == 0 && unit.TypeId == "earthans.dragon_cannon" && !unit.IsEcho);
            match.Submit(new StopUnitsCommand(0, new[] { dragon.Id }));
            match.Step();
            return (match, dragon);
        }

        var (match, dragon) = CreateDragonMatch();
        var baseArmor = match.GetUnitArmorTotal(dragon);
        match.Submit(new CastAbilityCommand(0, dragon.Id, "earthans.brace"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(UnitOrderKind.Channel, dragon.Order);
        Assert.Equal("earthans.brace", dragon.ChannelAbilityId);
        Assert.DoesNotContain(dragon.StatusEffects, status => status.Definition.Id == "earthans.braced");
        Assert.True(dragon.GetAbilityCooldownRemaining("earthans.brace") > 0);

        MatchTestSupport.RunUntil(
            match,
            () => dragon.StatusEffects.Any(status => status.Definition.Id == "earthans.braced"),
            60);
        Assert.Equal(UnitOrderKind.Idle, dragon.Order);
        Assert.Contains(dragon.StatusEffects, status => status.Definition.Id == "earthans.braced");
        Assert.Equal(baseArmor + 2, match.GetUnitArmorTotal(dragon));

        var (interruptedMatch, interruptedDragon) = CreateDragonMatch();
        interruptedMatch.Submit(new CastAbilityCommand(0, interruptedDragon.Id, "earthans.brace"));
        interruptedMatch.Step();
        Assert.Equal(UnitOrderKind.Channel, interruptedDragon.Order);
        interruptedMatch.Submit(new MoveUnitsCommand(0, new[] { interruptedDragon.Id }, new Vec2(8f, 4f)));
        interruptedMatch.Step();
        Assert.NotEqual(UnitOrderKind.Channel, interruptedDragon.Order);
        MatchTestSupport.RunUntil(interruptedMatch, () => interruptedMatch.Tick > 45, 60);
        Assert.DoesNotContain(interruptedDragon.StatusEffects, status => status.Definition.Id == "earthans.braced");
    }
}
