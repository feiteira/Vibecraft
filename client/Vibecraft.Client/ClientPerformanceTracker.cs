using System.Diagnostics;

namespace Vibecraft.Client;

public sealed record ClientPerformanceThresholds(
    double MinFps = 50.0,
    double MaxAverageFrameMs = 20.0,
    double MaxP99FrameMs = 100.0,
    double MaxLogicAverageMs = 20.0,
    double MaxLogicP99Ms = 100.0)
{
    public static ClientPerformanceThresholds Default { get; } = new();
}

public sealed record ClientPerformanceSnapshot(
    int Samples,
    double AverageFps,
    double AverageFrameMs,
    double P95FrameMs,
    double P99FrameMs,
    double MaxFrameMs,
    double AverageLogicMs,
    double P95LogicMs,
    double P99LogicMs,
    double MaxLogicMs,
    bool Passed,
    string? ThresholdFailure);

/// <summary>
/// Sliding-window client frame/CPU tracker. The client records actual Godot
/// frame deltas and measured battle logic time; the headless performance
/// selftest also feeds synthetic frames to verify threshold enforcement.
/// </summary>
public sealed class ClientPerformanceTracker
{
    private const int MaxSamples = 300;
    private readonly List<double> _frameMs = new();
    private readonly List<double> _logicMs = new();

    public void Reset()
    {
        _frameMs.Clear();
        _logicMs.Clear();
    }

    public void AddFrame(double deltaSeconds, double logicMs)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        if (!double.IsFinite(logicMs) || logicMs < 0.0)
        {
            logicMs = 0.0;
        }

        _frameMs.Add(deltaSeconds * 1000.0);
        _logicMs.Add(logicMs);
        if (_frameMs.Count > MaxSamples)
        {
            _frameMs.RemoveAt(0);
            _logicMs.RemoveAt(0);
        }
    }

    public ClientPerformanceSnapshot Snapshot(ClientPerformanceThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        if (_frameMs.Count == 0)
        {
            return new ClientPerformanceSnapshot(
                0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, "no frame samples");
        }

        var averageFrameMs = _frameMs.Average();
        var averageFps = averageFrameMs <= 0.0 ? 0.0 : 1000.0 / averageFrameMs;
        var frameP95 = Percentile(_frameMs, 0.95);
        var frameP99 = Percentile(_frameMs, 0.99);
        var frameMax = _frameMs.Max();
        var averageLogicMs = _logicMs.Average();
        var logicP95 = Percentile(_logicMs, 0.95);
        var logicP99 = Percentile(_logicMs, 0.99);
        var logicMax = _logicMs.Max();

        var failures = new List<string>();
        if (averageFps < thresholds.MinFps)
        {
            failures.Add($"fps {averageFps:0.0} < {thresholds.MinFps:0.0}");
        }

        if (averageFrameMs > thresholds.MaxAverageFrameMs)
        {
            failures.Add($"frame avg {averageFrameMs:0.00}ms > {thresholds.MaxAverageFrameMs:0.00}ms");
        }

        if (frameP99 > thresholds.MaxP99FrameMs)
        {
            failures.Add($"frame p99 {frameP99:0.00}ms > {thresholds.MaxP99FrameMs:0.00}ms");
        }

        if (averageLogicMs > thresholds.MaxLogicAverageMs)
        {
            failures.Add($"logic avg {averageLogicMs:0.00}ms > {thresholds.MaxLogicAverageMs:0.00}ms");
        }

        if (logicP99 > thresholds.MaxLogicP99Ms)
        {
            failures.Add($"logic p99 {logicP99:0.00}ms > {thresholds.MaxLogicP99Ms:0.00}ms");
        }

        return new ClientPerformanceSnapshot(
            _frameMs.Count,
            averageFps,
            averageFrameMs,
            frameP95,
            frameP99,
            frameMax,
            averageLogicMs,
            logicP95,
            logicP99,
            logicMax,
            failures.Count == 0,
            failures.Count == 0 ? null : string.Join("; ", failures));
    }

    private static double Percentile(IReadOnlyList<double> values, double percentile)
    {
        if (values.Count == 0)
        {
            return 0.0;
        }

        var sorted = values.OrderBy(value => value).ToArray();
        var index = (int)Math.Ceiling(percentile * sorted.Length) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }
}

/// <summary>Small helper for measuring a section of client frame logic.</summary>
public readonly struct ClientTimingScope
{
    private readonly long _start;

    private ClientTimingScope(long start)
    {
        _start = start;
    }

    public static ClientTimingScope Start() => new(Stopwatch.GetTimestamp());

    public double ElapsedMs => Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
}
