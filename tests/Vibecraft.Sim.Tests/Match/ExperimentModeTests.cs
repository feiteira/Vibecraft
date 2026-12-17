using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class ExperimentModeTests
{
    private static MatchSimulation CreateSoloMatch(bool sandbox = true)
    {
        var content = TestData.LoadMatchContent();
        var start = content.Scenario.Starts.OrderBy(candidate => candidate.Slot).First();
        return new MatchSimulation(
            content.Catalog,
            content.Scenario,
            new[] { new PlayerSetup(0, "earthans", start.Slot, 0) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            sandbox);
    }

    [Fact]
    public void ExperimentMode_SinglePlayerStaysOngoingAndRevealsMap()
    {
        var match = CreateSoloMatch();
        Assert.True(match.IsSandbox);
        Assert.Single(match.Players);

        for (var i = 0; i < 100; i++)
        {
            match.Step();
        }

        Assert.Equal(MatchOutcome.Ongoing, match.Outcome);
        Assert.Null(match.WinnerId);
        Assert.True(match.IsPositionVisibleTo(0, new Vec2(match.Grid.Width - 1f, match.Grid.Height - 1f)));
        Assert.False(match.Players[0].IsEliminated);
    }

    [Fact]
    public void SandboxGrant_AddsResourcesOnlyInSandboxMode()
    {
        var match = CreateSoloMatch();
        var loamBefore = match.Players[0].Loam;
        var lumenBefore = match.Players[0].Lumen;

        match.Submit(new SandboxGrantCommand(0, 1000, 500));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        Assert.Equal(loamBefore + 1000, match.Players[0].Loam);
        Assert.Equal(lumenBefore + 500, match.Players[0].Lumen);

        var normal = MatchTestSupport.CreateSmallMatch();
        Assert.False(normal.IsSandbox);
        var normalLoam = normal.Players[0].Loam;
        normal.Submit(new SandboxGrantCommand(0, 1000, 500));
        normal.Step();
        Assert.Equal(1, normal.RejectedCommands);
        Assert.Equal(normalLoam, normal.Players[0].Loam);
        Assert.Equal(MatchOutcome.Ongoing, normal.Outcome);
    }
}
