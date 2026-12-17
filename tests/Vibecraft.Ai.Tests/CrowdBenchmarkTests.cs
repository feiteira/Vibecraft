using Vibecraft.Ai.Benchmarks;

namespace Vibecraft.Ai.Tests;

public class CrowdBenchmarkTests
{
    [Fact]
    public void CrowdBenchmark_IsDeterministicAndReportsTiming()
    {
        var options = new CrowdBenchmarkOptions
        {
            UnitCount = 16,
            MapWidth = 24,
            MapHeight = 24,
            Ticks = 40,
            WarmupTicks = 5,
            Seed = 7
        };

        var first = CrowdBenchmark.Run(AiTestData.LoadMovementTable(), AiTestData.LoadMovementSettings(), options);
        var second = CrowdBenchmark.Run(AiTestData.LoadMovementTable(), AiTestData.LoadMovementSettings(), options);

        Assert.Equal(16, first.UnitCount);
        Assert.Equal(40, first.Ticks);
        Assert.Equal(first.DeterminismHash, second.DeterminismHash);
        Assert.Equal(16, first.DeterminismHash.Length);
        Assert.True(first.TotalMs >= 0);
        Assert.True(first.MeanMs >= 0);
        Assert.True(first.P50Ms <= first.P95Ms);
        Assert.True(first.P95Ms <= first.P99Ms);
        Assert.True(first.P99Ms <= first.MaxMs);
        Assert.True(first.AllocatedBytes >= 0);
    }

    [Fact]
    public void CrowdBenchmark_RejectsInvalidOptions()
    {
        var options = new CrowdBenchmarkOptions { UnitCount = 0 };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CrowdBenchmark.Run(AiTestData.LoadMovementTable(), AiTestData.LoadMovementSettings(), options));
    }
}
