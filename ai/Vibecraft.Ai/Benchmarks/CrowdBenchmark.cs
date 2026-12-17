using System.Diagnostics;
using Vibecraft.Sim;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Benchmarks;

public sealed record CrowdBenchmarkOptions
{
    public int UnitCount { get; init; } = 400;

    public int MapWidth { get; init; } = 64;

    public int MapHeight { get; init; } = 64;

    public int Ticks { get; init; } = 1200;

    public int WarmupTicks { get; init; } = 60;

    public int Seed { get; init; } = 1234;

    public float Dt { get; init; } = 1f / 30f;
}

public sealed record CrowdBenchmarkResult(
    int UnitCount,
    int Ticks,
    int ArrivedUnits,
    Vec2 Centroid,
    double AverageDistanceToSlot,
    double MaxDistanceToSlot,
    double SetupMs,
    double TotalMs,
    double MeanMs,
    double P50Ms,
    double P95Ms,
    double P99Ms,
    double MaxMs,
    long AllocatedBytes,
    string DeterminismHash);

public static class CrowdBenchmark
{
    private const float UnitRadius = 0.25f;
    private const float UnitMass = 1f;
    private const float UnitSpeed = 3f;
    private const float SpawnSpacing = 0.65f;
    private const float Jitter = 0.04f;

    public static CrowdBenchmarkResult Run(
        MovementTable table,
        MovementSettings settings,
        CrowdBenchmarkOptions options)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(options);

        settings.Validate();
        Validate(options);

        var grid = new TerrainGrid(
            options.MapWidth,
            options.MapHeight,
            Enumerable.Repeat(TerrainKind.Land, options.MapWidth * options.MapHeight).ToArray());

        var units = new List<UnitBody>(options.UnitCount);
        var groups = CreateGroups(options, units);
        var slotsById = new Dictionary<int, Vec2>(options.UnitCount);

        var setupStart = Stopwatch.GetTimestamp();
        foreach (var group in groups)
        {
            var slots = GroupMoveIssuer.IssueMove(group.Units, group.Target, grid, table, settings);
            foreach (var (unitId, slot) in slots)
            {
                slotsById[unitId] = slot;
            }
        }

        var setupMs = Stopwatch.GetElapsedTime(setupStart).TotalMilliseconds;

        var mover = new CrowdMover(settings);
        for (var tick = 0; tick < options.WarmupTicks; tick++)
        {
            mover.Step(units, grid, table, options.Dt);
        }

        var timings = new double[options.Ticks];
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: false);

        for (var tick = 0; tick < options.Ticks; tick++)
        {
            var start = Stopwatch.GetTimestamp();
            mover.Step(units, grid, table, options.Dt);
            timings[tick] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        var allocatedBytes = Math.Max(0L, GC.GetTotalAllocatedBytes(precise: false) - allocatedBefore);

        Array.Sort(timings);
        var totalMs = timings.Sum();
        var arrivalTolerance = MathF.Max(0.12f, settings.HoldArrivalRadius * 2f);
        var slotDistances = new List<double>(units.Count);
        foreach (var unit in units)
        {
            if (slotsById.TryGetValue(unit.Id, out var slot))
            {
                slotDistances.Add(Vec2.Distance(unit.Position, slot));
            }
        }

        var arrived = slotDistances.Count(distance => distance <= arrivalTolerance);
        var centroid = new Vec2(
            units.Average(unit => unit.Position.X),
            units.Average(unit => unit.Position.Y));

        return new CrowdBenchmarkResult(
            options.UnitCount,
            options.Ticks,
            arrived,
            centroid,
            slotDistances.Count == 0 ? 0.0 : slotDistances.Average(),
            slotDistances.Count == 0 ? 0.0 : slotDistances.Max(),
            setupMs,
            totalMs,
            totalMs / options.Ticks,
            Percentile(timings, 0.50),
            Percentile(timings, 0.95),
            Percentile(timings, 0.99),
            timings[^1],
            allocatedBytes,
            ComputeHash(units));
    }

    private static List<(List<UnitBody> Units, Vec2 Target)> CreateGroups(
        CrowdBenchmarkOptions options,
        List<UnitBody> allUnits)
    {
        var groupCounts = new int[4];
        for (var i = 0; i < options.UnitCount; i++)
        {
            groupCounts[i % groupCounts.Length]++;
        }

        var margin = MathF.Max(5f, MathF.Min(options.MapWidth, options.MapHeight) * 0.12f);
        var groups = new List<(List<UnitBody> Units, Vec2 Target)>(4);
        var nextId = 0;
        var random = new Random(options.Seed);

        for (var groupIndex = 0; groupIndex < groupCounts.Length; groupIndex++)
        {
            var count = groupCounts[groupIndex];
            if (count == 0)
            {
                continue;
            }

            var laneY = options.MapHeight * (groupIndex + 1f) / (groupCounts.Length + 1f);
            var start = new Vec2(margin, laneY);
            var target = new Vec2(options.MapWidth - margin, laneY);
            var group = CreateGroup(nextId, count, start, random);
            nextId += count;
            groups.Add((group, target));
            allUnits.AddRange(group);
        }

        return groups;
    }

    private static List<UnitBody> CreateGroup(int firstId, int count, Vec2 center, Random random)
    {
        var columns = (int)Math.Ceiling(Math.Sqrt(count));
        var rows = (int)Math.Ceiling(count / (double)columns);
        var origin = center - new Vec2((columns - 1) * SpawnSpacing / 2f, (rows - 1) * SpawnSpacing / 2f);
        var units = new List<UnitBody>(count);

        for (var i = 0; i < count; i++)
        {
            var column = i % columns;
            var row = i / columns;
            var jitter = new Vec2(
                ((float)random.NextDouble() - 0.5f) * Jitter,
                ((float)random.NextDouble() - 0.5f) * Jitter);
            var position = origin + new Vec2(column * SpawnSpacing, row * SpawnSpacing) + jitter;
            units.Add(new UnitBody(firstId + i, position, UnitRadius, UnitMass, UnitSpeed, MovementClass.Terrestrial));
        }

        return units;
    }

    private static double Percentile(IReadOnlyList<double> sortedValues, double percentile)
    {
        var index = (int)Math.Ceiling(percentile * sortedValues.Count) - 1;
        return sortedValues[Math.Clamp(index, 0, sortedValues.Count - 1)];
    }

    private static string ComputeHash(IReadOnlyList<UnitBody> units)
    {
        var hash = 14695981039346656037UL;
        foreach (var unit in units.OrderBy(unit => unit.Id))
        {
            hash = Mix(hash, unit.Id);
            hash = Mix(hash, BitConverter.SingleToInt32Bits(unit.Position.X));
            hash = Mix(hash, BitConverter.SingleToInt32Bits(unit.Position.Y));
        }

        return hash.ToString("x16");
    }

    private static ulong Mix(ulong hash, int value)
    {
        unchecked
        {
            for (var shift = 0; shift < 32; shift += 8)
            {
                hash ^= (byte)(value >> shift);
                hash *= 1099511628211UL;
            }
        }

        return hash;
    }

    private static void Validate(CrowdBenchmarkOptions options)
    {
        if (options.UnitCount <= 0 || options.UnitCount > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "UnitCount must be in 1..4096.");
        }

        if (options.MapWidth < 16 || options.MapWidth > 512 ||
            options.MapHeight < 16 || options.MapHeight > 512)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Map dimensions must be in 16..512.");
        }

        if (options.Ticks <= 0 || options.Ticks > 100_000)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Ticks must be in 1..100000.");
        }

        if (options.WarmupTicks < 0 || options.WarmupTicks > 100_000)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "WarmupTicks must be in 0..100000.");
        }

        if (!float.IsFinite(options.Dt) || options.Dt <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Dt must be finite and positive.");
        }
    }
}
