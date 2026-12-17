using Vibecraft.Ai.Benchmarks;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Tests;

public class MatchBenchmarkTests
{
    [Fact]
    public void MatchCatalog_WithTickRatePreservesDefinitionsAndValidatesRange()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var original = library.Catalog;
        var scaled = original.WithTickRate(30);

        Assert.Equal(20, original.TickRate);
        Assert.Equal(30, scaled.TickRate);
        Assert.Equal(original.Units.Count, scaled.Units.Count);
        Assert.Equal(original.Buildings.Count, scaled.Buildings.Count);
        Assert.Equal(original.Races.Count, scaled.Races.Count);
        Assert.Equal(original.MaxSupply, scaled.MaxSupply);

        Assert.Throws<ArgumentOutOfRangeException>(() => original.WithTickRate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => original.WithTickRate(1001));
    }

    [Fact]
    public void MatchBenchmark_FullMatchIsDeterministicAt30Hz()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var table = AiTestData.LoadMovementTable();
        var settings = AiTestData.LoadMovementSettings();
        var options = new MatchBenchmarkOptions
        {
            Mode = MatchBenchmarkMode.FullMatch,
            TargetUnits = 48,
            Ticks = 12,
            WarmupTicks = 3,
            TickRate = 30,
            CommandIntervalTicks = 6,
            Seed = 7
        };

        var first = MatchBenchmark.Run(library, table, settings, options);
        var second = MatchBenchmark.Run(library, table, settings, options);

        Assert.Equal("full-match", first.Mode);
        Assert.Equal(30, first.TickRate);
        Assert.Equal(2, first.Players);
        Assert.Equal(48, first.RequestedUnits);
        Assert.True(first.SpawnedUnits >= 48, $"Spawned={first.SpawnedUnits}");
        Assert.True(first.StartLiveUnits >= first.SpawnedUnits);
        Assert.Equal(12, first.Ticks);
        Assert.Equal("timeout", first.Outcome);
        Assert.Equal(0, first.RejectedCommands);
        Assert.True(first.AcceptedCommands > 0);
        Assert.Equal(first.DeterminismHash, second.DeterminismHash);
        Assert.Equal(first.SpawnedUnits, second.SpawnedUnits);
        Assert.Equal(first.PeakLiveUnits, second.PeakLiveUnits);
        Assert.Equal(first.MinimumLiveUnits, second.MinimumLiveUnits);
        Assert.Equal(first.EndLiveUnits, second.EndLiveUnits);
        Assert.Equal(16, first.DeterminismHash.Length);
        Assert.True(first.MeanMs >= 0);
        Assert.True(first.P50Ms <= first.P95Ms);
        Assert.True(first.P95Ms <= first.P99Ms);
        Assert.True(first.P99Ms <= first.MaxMs);
        Assert.True(first.AllocatedBytes >= 0);
        Assert.True(first.Passed);
        Assert.Null(first.ThresholdFailure);
        Assert.InRange(first.MeanBudgetPercent, 0.0, 100_000.0);
    }

    [Fact]
    public void MatchBenchmark_Ffa9ReportsNinePlayersAndThresholdFailures()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var table = AiTestData.LoadMovementTable();
        var settings = AiTestData.LoadMovementSettings();
        var options = new MatchBenchmarkOptions
        {
            Mode = MatchBenchmarkMode.Ffa9,
            TargetUnits = 36,
            Ticks = 8,
            WarmupTicks = 2,
            TickRate = 30,
            Seed = 11
        };

        var result = MatchBenchmark.Run(library, table, settings, options);

        Assert.Equal("ffa9", result.Mode);
        Assert.Equal(30, result.TickRate);
        Assert.Equal(9, result.Players);
        Assert.True(result.SpawnedUnits >= 36, $"Spawned={result.SpawnedUnits}");
        Assert.True(result.AcceptedCommands > 0);
        Assert.True(result.Passed);

        var failing = MatchBenchmark.Run(
            library,
            table,
            settings,
            options with { MinLiveUnits = 10_000 });
        Assert.False(failing.Passed);
        Assert.Contains("min live units", failing.ThresholdFailure, StringComparison.Ordinal);
        Assert.Equal(result.DeterminismHash, failing.DeterminismHash);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MatchBenchmark.Run(library, table, settings, options with { TickRate = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MatchBenchmark.Run(library, table, settings, options with { Ticks = 0 }));
    }

    [Fact]
    public void MatchBenchmark_FullMatchAndFfa9Reach400PlusUnits()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var table = AiTestData.LoadMovementTable();
        var settings = AiTestData.LoadMovementSettings();

        var fullMatch = MatchBenchmark.Run(
            library,
            table,
            settings,
            new MatchBenchmarkOptions
            {
                Mode = MatchBenchmarkMode.FullMatch,
                TargetUnits = 400,
                Ticks = 4,
                WarmupTicks = 0,
                TickRate = 30,
                Seed = 99
            });
        Assert.Equal(2, fullMatch.Players);
        Assert.True(fullMatch.SpawnedUnits >= 400, $"Spawned={fullMatch.SpawnedUnits}");
        Assert.True(fullMatch.PeakLiveUnits >= 400, $"Peak={fullMatch.PeakLiveUnits}");

        var ffa = MatchBenchmark.Run(
            library,
            table,
            settings,
            new MatchBenchmarkOptions
            {
                Mode = MatchBenchmarkMode.Ffa9,
                TargetUnits = 400,
                Ticks = 4,
                WarmupTicks = 0,
                TickRate = 30,
                Seed = 99
            });
        Assert.Equal(9, ffa.Players);
        Assert.True(ffa.SpawnedUnits >= 400, $"Spawned={ffa.SpawnedUnits}");
        Assert.True(ffa.PeakLiveUnits >= 400, $"Peak={ffa.PeakLiveUnits}");
    }
}
