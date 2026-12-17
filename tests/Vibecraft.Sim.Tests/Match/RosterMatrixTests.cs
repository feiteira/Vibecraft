using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class RosterMatrixTests
{
    [Fact]
    public void RosterMatrix_EnforcesSupplySizeTagsAndWorkerBands()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        Assert.Equal(4, catalog.Races.Count);
        Assert.Equal(46, catalog.Units.Count);
        Assert.Equal(32, catalog.Buildings.Count);
        Assert.Equal(35, catalog.Upgrades.Count);
        Assert.Equal(32, catalog.Abilities.Count);
        Assert.Equal(22, catalog.StatusEffects.Count);

        foreach (var race in catalog.Races.Values)
        {
            var units = race.UnitIds.Select(catalog.GetUnit).ToArray();
            Assert.Contains(units, unit => unit.IsWorker);
            foreach (var worker in units.Where(unit => unit.IsWorker))
            {
                Assert.Equal(1, worker.Supply);
                Assert.Equal(0, worker.Lumen);
                Assert.True(worker.Loam > 0);
                Assert.Equal(MovementClass.Terrestrial, worker.MovementClass);
            }

            foreach (var unit in units)
            {
                Assert.False(string.IsNullOrWhiteSpace(unit.Role));
                Assert.False(string.IsNullOrWhiteSpace(unit.Name));
                Assert.False(string.IsNullOrWhiteSpace(unit.WaterTraits.Summary));
                Assert.NotEmpty(unit.Tags);
                Assert.InRange(unit.Supply, 0, 6);
                Assert.InRange(unit.Radius, 0.18f, 0.55f);
                Assert.InRange(unit.Mass, 0.6f, 9.0f);
                if (!unit.IsWorker && unit.Supply == 0)
                {
                    Assert.Contains("Supply", unit.Role, StringComparison.OrdinalIgnoreCase);
                }

                if (unit.Tags.Contains(DamageTag.Massive))
                {
                    Assert.InRange(unit.Supply, 4, 6);
                }

                if (unit.Role.Contains("Capital", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Equal(6, unit.Supply);
                }
            }

            Assert.Contains(units, unit => unit.Tags.Contains(DamageTag.Massive));
        }

        Assert.True(catalog.Units.Values.Count(unit =>
            unit.Role.Contains("Capital", StringComparison.OrdinalIgnoreCase)) >= 2);
    }

    [Fact]
    public void RosterMatrix_EnforcesMovementWaterIdentitiesPerRace()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        foreach (var race in catalog.Races.Values)
        {
            var units = race.UnitIds.Select(catalog.GetUnit).ToArray();
            Assert.Contains(units, unit => unit.MovementClass is MovementClass.Wading or MovementClass.Aquatic or MovementClass.Hover or MovementClass.Air);
            Assert.Contains(units, unit => unit.MovementClass is MovementClass.Aquatic or MovementClass.Hover or MovementClass.Air);
            Assert.Contains(units, unit => unit.MovementClass == MovementClass.Terrestrial);
            Assert.All(units.Where(unit => unit.MovementClass == MovementClass.Air), unit =>
                Assert.Contains("water", unit.WaterTraits.Summary, StringComparison.OrdinalIgnoreCase));
            Assert.All(units.Where(unit => unit.MovementClass == MovementClass.Hover), unit =>
                Assert.Contains("water", unit.WaterTraits.Summary, StringComparison.OrdinalIgnoreCase));
        }

        var firecart = catalog.GetUnit("earthans.firecart");
        Assert.Equal(MovementClass.Wading, firecart.MovementClass);
        Assert.True(firecart.WaterTraits.DamageBonus > 0);
        var tideSerpent = catalog.GetUnit("choir.tide_serpent");
        Assert.Equal(MovementClass.Aquatic, tideSerpent.MovementClass);
        Assert.True(tideSerpent.WaterTraits.Regen > 0 && tideSerpent.WaterTraits.DamageBonus > 0);
        var chanter = catalog.GetUnit("rorgh.chanter");
        Assert.Equal(MovementClass.Hover, chanter.MovementClass);
        Assert.True(chanter.WaterTraits.DamageBonus > 0);
        var marginal = catalog.GetUnit("unwritten.marginal");
        Assert.Equal(MovementClass.Hover, marginal.MovementClass);
        Assert.True(marginal.WaterTraits.VisionBonus > 0);
    }
}
