using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class EarthansPassTests
{
    [Fact]
    public void EarthansRoster_HasExpandedUnitsBuildingsAndRequirements()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var race = catalog.GetRace("earthans");
        Assert.Equal(11, race.UnitIds.Count);
        Assert.Equal(8, race.BuildingIds.Count);
        var censorate = catalog.GetBuilding("earthans.censorate");
        Assert.Equal(BuildingRole.Production, censorate.Role);
        Assert.True(censorate.CanDecamp);
        Assert.Contains("earthans.censor", censorate.Trains);
        Assert.Contains("earthans.censor_doctrine", censorate.Researches);
        var skyDock = catalog.GetBuilding("earthans.sky_dock");
        Assert.Equal(BuildingRole.Production, skyDock.Role);
        Assert.Contains("earthans.sky_kite", skyDock.Trains);
        Assert.Contains("earthans.augur", skyDock.Trains);
        Assert.Contains("earthans.dragon_junk", skyDock.Trains);
        var standardsHall = catalog.GetBuilding("earthans.standards_hall");
        Assert.Equal(BuildingRole.Tech, standardsHall.Role);
        Assert.True(standardsHall.AuraRadius > 0f);
        Assert.True(standardsHall.AuraAttackBonus > 0);
        Assert.True(catalog.GetUnit("earthans.augur").IsDetector);
        Assert.Equal("earthans.armor_1", catalog.GetUnit("earthans.jade_ox").RequiresUpgradeId);
        Assert.Equal("earthans.attack_1", catalog.GetUnit("earthans.dragon_junk").RequiresUpgradeId);
        Assert.True(catalog.GetUnit("earthans.jade_ox").MaxHp >= 350);
        Assert.Equal(6, catalog.GetUnit("earthans.dragon_junk").Supply);
    }

    [Fact]
    public void EarthanEdicts_ApplyBonusesAndRespectSwitchCooldown()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var player = match.Players[0];
        var worker = match.Units.First(unit => unit.OwnerId == 0);
        var baseArmor = match.GetUnitArmorTotal(worker);

        match.Submit(new SetEdictCommand(0, "mountain"));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal("mountain", player.EdictId);
        Assert.Equal(baseArmor + 1, match.GetUnitArmorTotal(worker));

        match.Submit(new SetEdictCommand(0, "river"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("mountain", player.EdictId);

        for (var i = 0; i < 201; i++)
        {
            match.Step();
        }

        match.Submit(new SetEdictCommand(0, "river"));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("river", player.EdictId);
        Assert.InRange(match.ComputeUnitSpeedMultiplier(worker), 1.14f, 1.16f);

        match.Submit(new SetEdictCommand(0, "bogus"));
        match.Step();
        Assert.Equal(2, match.RejectedCommands);
    }

    [Fact]
    public void CallTheBanners_TurnsWorkersIntoMilitiaTemporarily()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var workers = match.Units.Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker).ToArray();
        Assert.Equal(6, workers.Length);
        var worker = workers[0];

        match.Submit(new CallBannersCommand(0));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.True(match.Players[0].CallBannersCooldownTicks > 0);
        Assert.All(workers, unit => Assert.Contains(unit.StatusEffects, status => status.Definition.Id == "earthans.militia"));
        Assert.Equal(8, match.GetUnitAttackBonus(worker));
        Assert.InRange(match.ComputeUnitSpeedMultiplier(worker), 1.14f, 1.16f);

        match.Submit(new CallBannersCommand(0));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);

        MatchTestSupport.RunUntil(match, () => workers.All(unit => unit.StatusEffects.Count == 0), 520);
        Assert.All(workers, unit => Assert.Empty(unit.StatusEffects));
        Assert.Equal(0, match.GetUnitAttackBonus(worker));
    }
}
