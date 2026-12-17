using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MatchGatherSplitTests
{
    [Fact]
    public void GatherCommand_SplitsWorkerGroupAcrossNearbySameKindNodes()
    {
        var match = MatchTestSupport.CreatePocMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        var target = match.Nodes
            .Where(node => node.Kind == ResourceKind.Loam)
            .OrderBy(node => Vec2.DistanceSquared(node.Position, hq.Position))
            .ThenBy(node => node.Id)
            .First();
        var workers = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();

        match.Submit(new GatherCommand(0, workers, target.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        var assigned = match.Units
            .Where(unit => unit.OwnerId == 0)
            .Select(unit => unit.GatherNodeId)
            .ToArray();
        Assert.All(assigned, id => Assert.NotNull(id));
        var groups = assigned
            .Where(id => id is not null)
            .GroupBy(id => id!.Value)
            .ToArray();
        Assert.True(groups.Length >= 2, "A group gather order should split across nearby nodes.");
        Assert.True(groups.Length <= 3);
        Assert.All(groups, group => Assert.InRange(group.Count(), 1, 2));
        Assert.All(groups, group =>
        {
            var node = match.Nodes.Single(candidate => candidate.Id == group.Key);
            Assert.Equal(ResourceKind.Loam, node.Kind);
            Assert.True(Vec2.Distance(node.Position, target.Position) <= 6f + 0.001f);
        });
    }

    [Fact]
    public void GatherCommand_RespectsExistingWorkersWhenBalancing()
    {
        var match = MatchTestSupport.CreatePocMatch();
        var hq = MatchTestSupport.Hq(match, 0);
        var target = match.Nodes
            .Where(node => node.Kind == ResourceKind.Loam)
            .OrderBy(node => Vec2.DistanceSquared(node.Position, hq.Position))
            .ThenBy(node => node.Id)
            .First();
        var workers = match.Units.Where(unit => unit.OwnerId == 0).OrderBy(unit => unit.Id).Select(unit => unit.Id).ToArray();

        match.Submit(new GatherCommand(0, new[] { workers[0] }, target.Id));
        match.Step();
        Assert.Equal(target.Id, match.Units.Single(unit => unit.Id == workers[0]).GatherNodeId);

        match.Submit(new GatherCommand(0, workers.Skip(1).ToArray(), target.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        var perNode = match.Units
            .Where(unit => unit.OwnerId == 0)
            .Select(unit => unit.GatherNodeId!.Value)
            .GroupBy(id => id)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.All(perNode.Values, count => Assert.InRange(count, 1, 2));
        Assert.Equal(2, perNode[target.Id]);
    }

    [Fact]
    public void DepletedLoamNode_RetargetsWorkerToNextNearbyLoamNode()
    {
        const int width = 12;
        const int height = 8;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 4f)),
                new StartLocation(1, new Vec2(9.5f, 4f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 2),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(2.5f, 1.5f), 100),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(10.5f, 1.5f), 100),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(10.5f, 6.5f), 100)
            },
            "depletion_test",
            "Depletion Test");
        var match = new MatchSimulation(
            MatchTestSupport.Content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        var depleted = match.Nodes.Single(node => node.Position == new Vec2(1.5f, 1.5f));
        var next = match.Nodes.Single(node => node.Position == new Vec2(2.5f, 1.5f));
        var worker = match.Units.First(unit => unit.OwnerId == 0);

        match.Submit(new GatherCommand(0, new[] { worker.Id }, depleted.Id));
        match.Step();
        var sawRetarget = false;
        for (var i = 0; i < 1600 && match.Outcome == MatchOutcome.Ongoing; i++)
        {
            if (worker.IsAlive && worker.GatherNodeId == next.Id)
            {
                sawRetarget = true;
                if (next.Remaining < next.InitialAmount)
                {
                    break;
                }
            }

            match.Step();
        }

        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(0, depleted.Remaining);
        Assert.True(sawRetarget, "Worker should move to the next nearby Loam node after depletion.");
        Assert.True(next.Remaining < next.InitialAmount, "Worker should gather from the replacement node.");
        Assert.True(match.Players[0].Loam > 200);
    }
}
