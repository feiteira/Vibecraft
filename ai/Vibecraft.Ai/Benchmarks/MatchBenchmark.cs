using System.Diagnostics;
using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Benchmarks;

public enum MatchBenchmarkMode
{
    FullMatch,
    Ffa9
}

public sealed record MatchBenchmarkOptions
{
    public MatchBenchmarkMode Mode { get; init; } = MatchBenchmarkMode.FullMatch;

    /// <summary>Number of extra combat units to spawn (the benchmark enforces 30 Hz full-match scale by default).</summary>
    public int TargetUnits { get; init; } = 420;

    public int Ticks { get; init; } = 240;

    public int WarmupTicks { get; init; } = 30;

    public int TickRate { get; init; } = 30;

    public int Seed { get; init; } = 1234;

    public int CommandIntervalTicks { get; init; } = 60;

    public double? MaxMeanMs { get; init; }

    public double? MaxP99Ms { get; init; }

    public long? MaxAllocatedBytes { get; init; }

    public int MinLiveUnits { get; init; }
}

public sealed record MatchBenchmarkResult(
    string Mode,
    int TickRate,
    int Players,
    int RequestedUnits,
    int SpawnedUnits,
    int StartLiveUnits,
    int PeakLiveUnits,
    int MinimumLiveUnits,
    int EndLiveUnits,
    int Ticks,
    string Outcome,
    long AcceptedCommands,
    long RejectedCommands,
    double SetupMs,
    double TotalMs,
    double MeanMs,
    double P50Ms,
    double P95Ms,
    double P99Ms,
    double MaxMs,
    double BudgetMs,
    double MeanBudgetPercent,
    long AllocatedBytes,
    bool Passed,
    string? ThresholdFailure,
    string DeterminismHash);

/// <summary>
/// Deterministic performance benchmark for the full MatchSimulation at a
/// configurable tick rate (default 30 Hz), including 400+ unit armies, bots,
/// projectiles, economy commands and 9-player FFA configurations.
/// </summary>
public static class MatchBenchmark
{
    public static MatchBenchmarkResult Run(
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        MatchBenchmarkOptions options)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(options);

        settings.Validate();
        Validate(options);

        var setupStart = Stopwatch.GetTimestamp();
        var isFfa = options.Mode == MatchBenchmarkMode.Ffa9;
        var scenario = library.GetScenario(isFfa ? "ninefold_basin" : "hearthline_crossing");
        var catalog = library.Catalog.WithTickRate(options.TickRate);
        var raceOrder = new[] { "earthans", "choir", "rorgh", "unwritten" }
            .Where(library.Catalog.Races.ContainsKey)
            .ToArray();
        if (raceOrder.Length == 0)
        {
            raceOrder = library.Catalog.Races.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        var playerCount = isFfa ? 9 : 2;
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(playerCount).ToArray();
        if (starts.Length < playerCount)
        {
            throw new InvalidOperationException(
                $"Scenario '{scenario.Id}' has {starts.Length} starts; benchmark requires {playerCount}.");
        }

        var setups = new PlayerSetup[playerCount];
        for (var i = 0; i < playerCount; i++)
        {
            var raceId = raceOrder[i % raceOrder.Length];
            setups[i] = new PlayerSetup(
                i,
                raceId,
                starts[i].Slot,
                isFfa ? i : i == 0 ? 0 : 1);
        }

        var match = new MatchSimulation(catalog, scenario, setups, table, settings);
        var initialIds = match.Units.Select(unit => unit.Id).ToHashSet();
        var basePerPlayer = options.TargetUnits / playerCount;
        var remainder = options.TargetUnits % playerCount;
        var requestedSpawned = 0;
        for (var i = 0; i < playerCount; i++)
        {
            var target = basePerPlayer + (i < remainder ? 1 : 0);
            requestedSpawned += target;
            BenchmarkArmySpawner.SpawnArmy(match, i, target, options.Seed + i * 101);
        }

        var benchmarkUnitIds = match.Units
            .Where(unit => unit.IsAlive && !initialIds.Contains(unit.Id))
            .Select(unit => unit.Id)
            .ToHashSet();
        var spawnedUnits = benchmarkUnitIds.Count;
        var startLiveUnits = match.Units.Count(unit => unit.IsAlive);

        var startsByPlayer = setups.ToDictionary(
            setup => setup.PlayerId,
            setup => scenario.GetStart(setup.StartSlot).Center);
        var bots = new Dictionary<int, EconomyBot>();
        var beliefs = new Dictionary<int, BeliefState>();
        var coordinators = new Dictionary<int, TeamCoordinator>();
        foreach (var teamId in match.Players.Select(player => player.TeamId).Distinct().OrderBy(id => id))
        {
            var teamPlayerIds = match.Players
                .Where(player => player.TeamId == teamId)
                .Select(player => player.Id)
                .ToHashSet();
            var teamStarts = teamPlayerIds.Select(id => startsByPlayer[id]).ToArray();
            var teamStartsByPlayer = teamPlayerIds.ToDictionary(id => id, id => startsByPlayer[id]);
            var hostileStarts = match.Players
                .Where(player => player.TeamId != teamId)
                .ToDictionary(player => player.Id, player => startsByPlayer[player.Id]);
            coordinators[teamId] = new TeamCoordinator(teamStarts, hostileStarts, teamStartsByPlayer);
        }

        foreach (var player in match.Players)
        {
            var ownStart = startsByPlayer[player.Id];
            var target = match.Players
                .Where(other => other.TeamId != player.TeamId)
                .OrderBy(other => Vec2.DistanceSquared(startsByPlayer[other.Id], ownStart))
                .ThenBy(other => other.Id)
                .FirstOrDefault();
            var hint = target is null ? ownStart : startsByPlayer[target.Id];
            var hostileHints = match.Players
                .Where(other => other.TeamId != player.TeamId)
                .Select(other => startsByPlayer[other.Id])
                .ToArray();
            bots[player.Id] = new EconomyBot(catalog, scenario.Grid, hint, BotDifficulty.Normal, hostileHints);
            beliefs[player.Id] = new BeliefState();
        }

        var center = new Vec2(scenario.Grid.Width * 0.5f, scenario.Grid.Height * 0.5f);
        var setupMs = Stopwatch.GetElapsedTime(setupStart).TotalMilliseconds;

        var peakLiveUnits = startLiveUnits;
        for (var tick = 0; tick < options.WarmupTicks; tick++)
        {
            SubmitBenchmarkCommands(match, bots, beliefs, coordinators, benchmarkUnitIds, options, center);
            match.Step();
            var live = match.Units.Count(unit => unit.IsAlive);
            if (live > peakLiveUnits)
            {
                peakLiveUnits = live;
            }

            if (match.Outcome != MatchOutcome.Ongoing)
            {
                break;
            }
        }

        var timings = new double[options.Ticks];
        var measuredTicks = 0;
        var minimumLiveUnits = int.MaxValue;
        long allocatedBytes = 0;
        for (var i = 0; i < options.Ticks; i++)
        {
            SubmitBenchmarkCommands(match, bots, beliefs, coordinators, benchmarkUnitIds, options, center);
            var allocBefore = GC.GetTotalAllocatedBytes(precise: false);
            var tickStart = Stopwatch.GetTimestamp();
            match.Step();
            var elapsedMs = Stopwatch.GetElapsedTime(tickStart).TotalMilliseconds;
            var allocAfter = GC.GetTotalAllocatedBytes(precise: false);
            timings[measuredTicks++] = elapsedMs;
            allocatedBytes += Math.Max(0L, allocAfter - allocBefore);
            var live = match.Units.Count(unit => unit.IsAlive);
            if (live > peakLiveUnits)
            {
                peakLiveUnits = live;
            }

            if (live < minimumLiveUnits)
            {
                minimumLiveUnits = live;
            }

            if (match.Outcome != MatchOutcome.Ongoing)
            {
                break;
            }
        }

        if (minimumLiveUnits == int.MaxValue)
        {
            minimumLiveUnits = startLiveUnits;
        }

        var measuredArray = timings.Take(measuredTicks).ToArray();
        Array.Sort(measuredArray);
        var totalMs = measuredArray.Sum();
        var meanMs = measuredTicks == 0 ? 0.0 : totalMs / measuredTicks;
        var p50 = Percentile(measuredArray, 0.50);
        var p95 = Percentile(measuredArray, 0.95);
        var p99 = Percentile(measuredArray, 0.99);
        var max = measuredArray.Length == 0 ? 0.0 : measuredArray[^1];
        var budgetMs = 1000.0 / options.TickRate;
        var thresholdFailure = EvaluateThresholds(options, meanMs, p99, allocatedBytes, minimumLiveUnits);
        var outcome = match.Outcome switch
        {
            MatchOutcome.Winner => "winner",
            MatchOutcome.Draw => "draw",
            MatchOutcome.Ongoing => "timeout",
            _ => match.Outcome.ToString().ToLowerInvariant()
        };

        return new MatchBenchmarkResult(
            isFfa ? "ffa9" : "full-match",
            options.TickRate,
            match.Players.Count,
            requestedSpawned,
            spawnedUnits,
            startLiveUnits,
            peakLiveUnits,
            minimumLiveUnits,
            match.Units.Count(unit => unit.IsAlive),
            measuredTicks,
            outcome,
            match.AcceptedCommands,
            match.RejectedCommands,
            setupMs,
            totalMs,
            meanMs,
            p50,
            p95,
            p99,
            max,
            budgetMs,
            budgetMs <= 0.0 ? 0.0 : meanMs / budgetMs * 100.0,
            allocatedBytes,
            thresholdFailure is null,
            thresholdFailure,
            match.DeterminismHash());
    }

    private static void SubmitBenchmarkCommands(
        MatchSimulation match,
        IReadOnlyDictionary<int, EconomyBot> bots,
        IReadOnlyDictionary<int, BeliefState> beliefs,
        IReadOnlyDictionary<int, TeamCoordinator> coordinators,
        IReadOnlySet<int> benchmarkUnitIds,
        MatchBenchmarkOptions options,
        Vec2 center)
    {
        if (match.Tick % 10 == 0)
        {
            foreach (var player in match.Players.OrderBy(player => player.Id))
            {
                var observation = match.Observe(player.Id);
                var belief = beliefs[player.Id];
                BotObservationAdapter.UpdateBelief(belief, observation);
                var context = BotObservationAdapter.CreateContext(observation, belief, coordinators[player.TeamId]);
                foreach (var command in bots[player.Id].Decide(context))
                {
                    match.Submit(command);
                }
            }
        }

        if (options.CommandIntervalTicks <= 0 || match.Tick % options.CommandIntervalTicks != 0)
        {
            return;
        }

        foreach (var player in match.Players.OrderBy(player => player.Id))
        {
            var unitIds = match.Units
                .Where(unit => unit.IsAlive &&
                               unit.OwnerId == player.Id &&
                               !unit.Definition.IsWorker &&
                               benchmarkUnitIds.Contains(unit.Id))
                .OrderBy(unit => unit.Id)
                .Select(unit => unit.Id)
                .ToArray();
            for (var offset = 0; offset < unitIds.Length; offset += 36)
            {
                var group = unitIds.Skip(offset).Take(36).ToArray();
                match.Submit(new AttackMoveCommand(player.Id, group, center));
            }
        }
    }

    private static string? EvaluateThresholds(
        MatchBenchmarkOptions options,
        double meanMs,
        double p99Ms,
        long allocatedBytes,
        int minimumLiveUnits)
    {
        var failures = new List<string>();
        if (options.MinLiveUnits > 0 && minimumLiveUnits < options.MinLiveUnits)
        {
            failures.Add($"min live units {minimumLiveUnits} < {options.MinLiveUnits}");
        }
        if (options.MaxMeanMs is double maxMeanMs && meanMs > maxMeanMs)
        {
            failures.Add($"mean {meanMs.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}ms > {maxMeanMs.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}ms");
        }

        if (options.MaxP99Ms is double maxP99Ms && p99Ms > maxP99Ms)
        {
            failures.Add($"p99 {p99Ms.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}ms > {maxP99Ms.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}ms");
        }

        if (options.MaxAllocatedBytes is long maxAllocatedBytes && allocatedBytes > maxAllocatedBytes)
        {
            failures.Add($"alloc {allocatedBytes} bytes > {maxAllocatedBytes} bytes");
        }

        return failures.Count == 0 ? null : string.Join("; ", failures);
    }

    private static double Percentile(IReadOnlyList<double> sortedValues, double percentile)
    {
        if (sortedValues.Count == 0)
        {
            return 0.0;
        }

        var index = (int)Math.Ceiling(percentile * sortedValues.Count) - 1;
        return sortedValues[Math.Clamp(index, 0, sortedValues.Count - 1)];
    }

    private static void Validate(MatchBenchmarkOptions options)
    {
        if (!Enum.IsDefined(options.Mode))
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Unknown match benchmark mode.");
        }

        if (options.TickRate <= 0 || options.TickRate > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "TickRate must be in 1..1000.");
        }

        if (options.TargetUnits < 0 || options.TargetUnits > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "TargetUnits must be in 0..4096.");
        }

        if (options.Ticks <= 0 || options.Ticks > 100_000)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Ticks must be in 1..100000.");
        }

        if (options.WarmupTicks < 0 || options.WarmupTicks > 100_000)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "WarmupTicks must be in 0..100000.");
        }

        if (options.CommandIntervalTicks < 0 || options.CommandIntervalTicks > 100_000)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "CommandIntervalTicks must be in 0..100000.");
        }

        if (options.MaxMeanMs is < 0 || options.MaxP99Ms is < 0 || options.MaxAllocatedBytes is < 0 ||
            options.MinLiveUnits < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Benchmark thresholds must be non-negative.");
        }
    }
}
