using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Matches;

public sealed record SkirmishRaceStat(
    string Race,
    int Appearances,
    int Wins,
    int Eliminations,
    int UnitsTrained,
    int UnitsLost,
    int BuildingsCompleted);

public sealed record SkirmishBatchGameResult(
    string Mode,
    int Game,
    int Seed,
    int PlayerCount,
    SkirmishResult Result);

public sealed record SkirmishBatchSummary(
    string Mode,
    int Games,
    int Completed,
    int Timeouts,
    int Draws,
    long InvalidCommands,
    int MinimumTicks,
    int AverageTicksRounded,
    int MaximumTicks,
    string AggregateHash,
    IReadOnlyList<SkirmishRaceStat> RaceStats,
    IReadOnlyList<SkirmishBatchGameResult> GameResults)
{
    public bool AllCompleted => Completed == Games;
}

/// <summary>
/// Runs deterministic 9-player FFA and 1v8 allied-AI soak batches with
/// rotating race/start assignments so CI can gate full-match completion,
/// fairness/balance stats and zero invalid commands.
/// </summary>
public static class SkirmishBatchRunner
{
    public const string Ffa9Mode = "ffa9";
    public const string OneVsEightMode = "1v8";

    public static SkirmishBatchSummary Run(
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        string mode,
        int games,
        int maxTicks,
        int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        var normalizedMode = mode.Trim().ToLowerInvariant();
        if (normalizedMode is not (Ffa9Mode or OneVsEightMode))
        {
            throw new ArgumentException("Soak mode must be 'ffa9' or '1v8'.", nameof(mode));
        }

        if (games <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(games), "games must be positive.");
        }

        if (maxTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicks), "maxTicks must be positive.");
        }

        var gameResults = new List<SkirmishBatchGameResult>(games);
        var completed = 0;
        var timeouts = 0;
        var draws = 0;
        long invalidCommands = 0;
        var minTicks = int.MaxValue;
        var maxTicksObserved = 0;
        long totalTicks = 0;
        var raceStats = new Dictionary<string, (int Appearances, int Wins, int Eliminations, int UnitsTrained, int UnitsLost, int BuildingsCompleted)>(
            StringComparer.Ordinal);

        for (var game = 0; game < games; game++)
        {
            var gameSeed = unchecked(seed + game * 7919);
            var result = normalizedMode == Ffa9Mode
                ? RunFfa9(library, table, settings, game, gameSeed, maxTicks)
                : RunOneVsEight(library, table, settings, game, gameSeed, maxTicks);
            gameResults.Add(new SkirmishBatchGameResult(normalizedMode, game, gameSeed, result.Players.Count, result));
            if (result.Outcome == "timeout")
            {
                timeouts++;
            }
            else
            {
                completed++;
                if (result.Outcome == "draw")
                {
                    draws++;
                }
            }

            invalidCommands += result.InvalidCommands;
            minTicks = Math.Min(minTicks, result.Ticks);
            maxTicksObserved = Math.Max(maxTicksObserved, result.Ticks);
            totalTicks += result.Ticks;

            var winners = new HashSet<int>();
            if (result.Outcome == "winner")
            {
                if (result.WinnerTeamId is int winningTeam)
                {
                    foreach (var player in result.Players.Where(player => player.TeamId == winningTeam))
                    {
                        winners.Add(player.PlayerId);
                    }
                }
                else if (result.WinnerPlayerId is int winnerId)
                {
                    winners.Add(winnerId);
                }
            }

            foreach (var player in result.Players)
            {
                if (!raceStats.TryGetValue(player.Race, out var stats))
                {
                    stats = default;
                }

                raceStats[player.Race] = (
                    stats.Appearances + 1,
                    stats.Wins + (winners.Contains(player.PlayerId) ? 1 : 0),
                    stats.Eliminations + (player.IsEliminated ? 1 : 0),
                    stats.UnitsTrained + player.UnitsTrained,
                    stats.UnitsLost + player.UnitsLost,
                    stats.BuildingsCompleted + player.BuildingsCompleted);
            }
        }

        var aggregateHasher = new AggregateHasher();
        foreach (var game in gameResults.OrderBy(entry => entry.Game))
        {
            aggregateHasher.AddInt(game.Game);
            aggregateHasher.AddInt(game.Seed);
            aggregateHasher.AddInt(game.PlayerCount);
            aggregateHasher.AddString(game.Result.Hash);
            aggregateHasher.AddString(game.Result.Outcome);
            aggregateHasher.AddInt(game.Result.Ticks);
            aggregateHasher.AddInt((int)game.Result.InvalidCommands);
        }

        return new SkirmishBatchSummary(
            normalizedMode,
            games,
            completed,
            timeouts,
            draws,
            invalidCommands,
            games == 0 ? 0 : minTicks,
            games == 0 ? 0 : (int)Math.Round(totalTicks / (double)games),
            maxTicksObserved,
            aggregateHasher.Finish(),
            raceStats
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new SkirmishRaceStat(
                    pair.Key,
                    pair.Value.Appearances,
                    pair.Value.Wins,
                    pair.Value.Eliminations,
                    pair.Value.UnitsTrained,
                    pair.Value.UnitsLost,
                    pair.Value.BuildingsCompleted))
                .ToArray(),
            gameResults);
    }

    private static SkirmishResult RunFfa9(
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        int game,
        int seed,
        int maxTicks)
    {
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(9).ToArray();
        var offset = PositiveMod(seed, starts.Length);
        var raceOffset = PositiveMod(seed, races.Length);
        var participants = Enumerable.Range(0, 9)
            .Select(playerId => new SkirmishParticipant(
                playerId,
                races[(playerId + raceOffset) % races.Length],
                starts[(playerId + offset) % starts.Length].Slot,
                playerId))
            .ToArray();
        return SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            table,
            settings,
            participants,
            maxTicks,
            aiFocusHuman: false);
    }

    private static SkirmishResult RunOneVsEight(
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        int game,
        int seed,
        int maxTicks)
    {
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(9).ToArray();
        var offset = PositiveMod(seed, starts.Length);
        var raceOffset = PositiveMod(seed, races.Length);
        var participants = new SkirmishParticipant[9];
        participants[0] = new SkirmishParticipant(
            0,
            races[raceOffset % races.Length],
            starts[offset % starts.Length].Slot,
            0,
            IsHuman: true);
        for (var playerId = 1; playerId <= 8; playerId++)
        {
            participants[playerId] = new SkirmishParticipant(
                playerId,
                races[(raceOffset + playerId) % races.Length],
                starts[(offset + playerId) % starts.Length].Slot,
                1);
        }

        return SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            table,
            settings,
            participants,
            maxTicks);
    }

    private static int PositiveMod(int value, int modulus)
    {
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }

    private sealed class AggregateHasher
    {
        private ulong _hash = 14695981039346656037UL;

        public void AddInt(int value)
        {
            unchecked
            {
                for (var shift = 0; shift < 32; shift += 8)
                {
                    _hash ^= (byte)(value >> shift);
                    _hash *= 1099511628211UL;
                }
            }
        }

        public void AddString(string value)
        {
            foreach (var character in value)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        public string Finish() => _hash.ToString("x16");
    }
}
