using Vibecraft.Ai.Matches;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Tests;

public class SkirmishBatchTests
{
    [Fact]
    public void SkirmishBatchRunner_OneVsEightBatchCompletesWithZeroInvalidCommands()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var summary = SkirmishBatchRunner.Run(
            library,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            SkirmishBatchRunner.OneVsEightMode,
            games: 2,
            maxTicks: 24_000,
            seed: 1234);

        Assert.Equal("1v8", summary.Mode);
        Assert.Equal(2, summary.Games);
        Assert.Equal(2, summary.Completed);
        Assert.Equal(0, summary.Timeouts);
        Assert.Equal(0, summary.InvalidCommands);
        Assert.True(summary.AllCompleted);
        Assert.Equal(2, summary.GameResults.Count);
        Assert.All(summary.GameResults, game =>
        {
            Assert.Equal(9, game.PlayerCount);
            Assert.Equal("winner", game.Result.Outcome);
            Assert.Equal(0, game.Result.InvalidCommands);
            Assert.Equal(16, game.Result.Hash.Length);
            Assert.Equal(1, game.Result.Players.Count(player => player.TeamId == 0));
            Assert.Equal(8, game.Result.Players.Count(player => player.TeamId == 1));
        });
        Assert.NotEqual(summary.GameResults[0].Result.Hash, summary.GameResults[1].Result.Hash);
        Assert.Equal(4, summary.RaceStats.Count);
        Assert.Equal(18, summary.RaceStats.Sum(stat => stat.Appearances));
        Assert.Equal(16, summary.AggregateHash.Length);
    }

    [Fact]
    public void SkirmishBatchRunner_Ffa9FullCompletionIsDeterministicWithZeroInvalidCommands()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var summary = SkirmishBatchRunner.Run(
            library,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            SkirmishBatchRunner.Ffa9Mode,
            games: 1,
            maxTicks: 24_000,
            seed: 1234);

        Assert.Equal("ffa9", summary.Mode);
        Assert.Equal(1, summary.Games);
        Assert.Equal(1, summary.Completed);
        Assert.Equal(0, summary.Timeouts);
        Assert.Equal(0, summary.InvalidCommands);
        Assert.True(summary.AllCompleted);
        Assert.InRange(summary.MinimumTicks, 1, 24_000);
        Assert.InRange(summary.MaximumTicks, 1, 24_000);
        var game = Assert.Single(summary.GameResults);
        Assert.Equal("winner", game.Result.Outcome);
        Assert.Equal(9, game.PlayerCount);
        Assert.Equal(9, game.Result.Players.Count);
        Assert.All(game.Result.Players, player => Assert.True(player.BuildingsCompleted >= 1));
        Assert.Equal(0, game.Result.InvalidCommands);
        Assert.Equal(16, summary.AggregateHash.Length);
        Assert.Equal(4, summary.RaceStats.Count);
        Assert.Equal(9, summary.RaceStats.Sum(stat => stat.Appearances));
        Assert.True(summary.RaceStats.Sum(stat => stat.Wins) >= 1);
    }

    [Fact]
    public void SkirmishBatchRunner_RejectsInvalidArguments()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var table = AiTestData.LoadMovementTable();
        var settings = AiTestData.LoadMovementSettings();

        Assert.Throws<ArgumentException>(() =>
            SkirmishBatchRunner.Run(library, table, settings, "unknown", 1, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SkirmishBatchRunner.Run(library, table, settings, SkirmishBatchRunner.Ffa9Mode, 0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SkirmishBatchRunner.Run(library, table, settings, SkirmishBatchRunner.OneVsEightMode, 1, 0));
    }
}
