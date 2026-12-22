using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MatchTeamTests
{
    [Fact]
    public void Allies_ShareVisionAndCannotAttackEachOther()
    {
        const int width = 50;
        const int height = 8;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 4f)),
                new StartLocation(1, new Vec2(38.5f, 4f)),
                new StartLocation(2, new Vec2(47.5f, 4f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(38.5f, 6.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(48.5f, 6.5f), 900)
            },
            "team_test",
            "Team Test");
        var match = new MatchSimulation(
            MatchTestSupport.Content.Catalog,
            scenario,
            new[]
            {
                new PlayerSetup(0, "earthans", 0, 0),
                new PlayerSetup(1, "earthans", 1, 0),
                new PlayerSetup(2, "choir", 2, 1)
            },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());

        Assert.False(match.ArePlayersHostile(0, 1));
        Assert.True(match.ArePlayersHostile(0, 2));
        Assert.True(match.ArePlayersHostile(1, 2));
        Assert.Equal(new[] { 0, 1 }, match.GetAlliedPlayerIds(0));

        var p1Hq = MatchTestSupport.Hq(match, 1);
        var p2Hq = MatchTestSupport.Hq(match, 2);
        Assert.True(match.IsEntityVisibleTo(1, p2Hq.Id), "P1 should see P2 across the short gap.");
        Assert.True(match.IsEntityVisibleTo(0, p2Hq.Id), "Shared vision should reveal P2 to P0 through P1.");
        Assert.DoesNotContain(match.GetVisibleEnemies(0), enemy => enemy.EntityId == p1Hq.Id);
        Assert.Contains(match.GetVisibleEnemies(0), enemy => enemy.EntityId == p2Hq.Id);

        var soloMatch = new MatchSimulation(
            MatchTestSupport.Content.Catalog,
            scenario,
            new[]
            {
                new PlayerSetup(0, "earthans", 0),
                new PlayerSetup(1, "earthans", 1),
                new PlayerSetup(2, "choir", 2)
            },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        Assert.False(soloMatch.IsEntityVisibleTo(0, MatchTestSupport.Hq(soloMatch, 2).Id));

        var p0Worker = match.Units.First(unit => unit.OwnerId == 0);
        match.Submit(new AttackCommand(0, new[] { p0Worker.Id }, p1Hq.Id));
        match.Step();
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal(0, match.AcceptedCommands);

        match.Submit(new AttackCommand(0, new[] { p0Worker.Id }, p2Hq.Id));
        match.Step();
        Assert.Equal(1, match.AcceptedCommands);
    }

    [Fact]
    public void TeamElimination_WinsWhenOnlyTheAlliedTeamRemains()
    {
        const int width = 24;
        const int height = 8;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 4f)),
                new StartLocation(1, new Vec2(10f, 4f)),
                new StartLocation(2, new Vec2(17.5f, 4f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(10f, 6.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(18.5f, 1.5f), 900)
            },
            "team_win",
            "Team Win");
        var match = new MatchSimulation(
            MatchTestSupport.Content.Catalog,
            scenario,
            new[]
            {
                new PlayerSetup(0, "earthans", 0, 0),
                new PlayerSetup(1, "earthans", 1, 0),
                new PlayerSetup(2, "choir", 2, 1)
            },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());

        var enemyHq = MatchTestSupport.Hq(match, 2);
        var attackers = match.Units
            .Where(unit => unit.OwnerId is 0 or 1)
            .Select(unit => (Owner: unit.OwnerId, Id: unit.Id))
            .ToArray();
        foreach (var group in attackers.GroupBy(unit => unit.Owner))
        {
            match.Submit(new AttackCommand(group.Key, group.Select(unit => unit.Id), enemyHq.Id));
        }

        MatchTestSupport.RunUntil(match, () => match.Outcome != MatchOutcome.Ongoing, 3500);

        Assert.Equal(MatchOutcome.Winner, match.Outcome);
        Assert.Equal(0, match.WinnerTeamId);
        Assert.Equal(0, match.WinnerId);
        Assert.False(match.Players[0].IsEliminated);
        Assert.False(match.Players[1].IsEliminated);
        Assert.True(match.Players[2].IsEliminated);
        Assert.Equal(0, match.RejectedCommands);
    }

    [Fact]
    public void PerPlayerCommandCounters_TrackAcceptedAndRejectedCommands()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var p0Worker = match.Units.First(unit => unit.OwnerId == 0);
        var p1Worker = match.Units.First(unit => unit.OwnerId == 1);
        var p0Hq = MatchTestSupport.Hq(match, 0);

        match.Submit(new AttackCommand(0, new[] { p0Worker.Id }, p0Hq.Id));
        match.Submit(new MoveUnitsCommand(1, new[] { p1Worker.Id }, new Vec2(4f, 4f)));
        match.Step();

        Assert.Equal(0, match.Players[0].CommandsAccepted);
        Assert.Equal(1, match.Players[0].CommandsRejected);
        Assert.Equal(1, match.Players[1].CommandsAccepted);
        Assert.Equal(0, match.Players[1].CommandsRejected);
    }

    [Fact]
    public void NinefoldBasin_SupportsNinePlayerFfaSetup()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        Assert.Equal("Ninefold Basin", scenario.Name);
        Assert.Equal(9, scenario.MaxPlayers);
        Assert.Equal(9, scenario.Starts.Count);
        Assert.Equal(315, scenario.Nodes.Count);

        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var setups = Enumerable.Range(0, 9)
            .Select(slot => new PlayerSetup(slot, races[slot % races.Length], scenario.Starts[slot].Slot))
            .ToArray();
        var match = new MatchSimulation(
            library.Catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());

        Assert.Equal(9, match.Players.Count);
        Assert.Equal(9, match.Buildings.Count);
        Assert.Equal(54, match.Units.Count);
        Assert.Equal(9, match.Players.Select(player => player.TeamId).Distinct().Count());
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.Equal(20, match.Tick);
        Assert.Equal(MatchOutcome.Ongoing, match.Outcome);
    }
}

