using System.Globalization;
using System.Text.Json;
using Vibecraft.Ai.Benchmarks;
using Vibecraft.Ai.Matches;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Runner;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            var options = RunnerOptions.Parse(args);
            if (options.ShowHelp)
            {
                PrintUsage();
                return 0;
            }

            var dataRoot = ResolveDataRoot(options.DataRoot);
            var table = MovementTable.LoadFromFile(Path.Combine(dataRoot, "terrain", "movement_classes.json"));
            var settings = MovementSettings.LoadFromFile(Path.Combine(dataRoot, "movement", "crowd_settings.json"));
            if (options.PlayReplayPath is not null)
            {
                return RunPlayReplayMode(options, dataRoot, table, settings);
            }

            if (options.CampaignPlaytest)
            {
                if (options.Matchup is not null || options.SoakMode is not null ||
                    !string.Equals(options.BenchmarkMode, "crowd", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("--campaign-playtest cannot be combined with --matchup, --soak, or --benchmark.");
                }

                return RunCampaignPlaytestMode(options, dataRoot, table, settings);
            }

            if (options.SoakMode is not null)
            {
                if (options.Matchup is not null || !string.Equals(options.BenchmarkMode, "crowd", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("--soak cannot be combined with --matchup or --benchmark.");
                }

                return RunSoakMode(options, dataRoot, table, settings);
            }

            if (options.Matchup is not null && !string.Equals(options.BenchmarkMode, "crowd", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("--matchup cannot be combined with --benchmark.");
            }

            if (options.Matchup is not null)
            {
                return RunMatchMode(options, dataRoot, table, settings);
            }

            if (!string.Equals(options.BenchmarkMode, "crowd", StringComparison.OrdinalIgnoreCase))
            {
                return RunMatchBenchmarkMode(options, dataRoot, table, settings);
            }

            var benchmarkOptions = new CrowdBenchmarkOptions
            {
                UnitCount = options.UnitCount,
                MapWidth = options.MapWidth,
                MapHeight = options.MapHeight,
                Ticks = options.Ticks,
                WarmupTicks = options.WarmupTicks,
                Seed = options.Seed
            };

            var result = CrowdBenchmark.Run(table, settings, benchmarkOptions);
            PrintResult(result);

            if (options.Verify)
            {
                var replay = CrowdBenchmark.Run(table, settings, benchmarkOptions);
                if (replay.DeterminismHash != result.DeterminismHash)
                {
                    Console.Error.WriteLine(
                        $"verify failed: {result.DeterminismHash} != {replay.DeterminismHash}");
                    return 1;
                }

                Console.WriteLine("verify: ok");
            }

            if (options.OutPath is not null)
            {
                WriteJsonLine(options.OutPath, result);
            }

            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 2;
        }
    }

    private static int RunMatchBenchmarkMode(
        RunnerOptions options,
        string dataRoot,
        MovementTable table,
        MovementSettings settings)
    {
        var library = MatchLibrary.LoadFromDataRoot(dataRoot);
        var mode = options.BenchmarkMode.ToLowerInvariant() switch
        {
            "full-match" or "fullmatch" or "full" => MatchBenchmarkMode.FullMatch,
            "ffa9" or "ffa-9" or "ffa" => MatchBenchmarkMode.Ffa9,
            _ => throw new ArgumentException("--benchmark expects crowd, full-match, or ffa9.")
        };
        var benchmarkOptions = new MatchBenchmarkOptions
        {
            Mode = mode,
            TargetUnits = options.UnitCount,
            Ticks = options.Ticks,
            WarmupTicks = options.WarmupTicks,
            TickRate = options.MatchTickRate,
            Seed = options.Seed,
            CommandIntervalTicks = options.CommandIntervalTicks,
            MaxMeanMs = options.MaxMeanMs,
            MaxP99Ms = options.MaxP99Ms,
            MaxAllocatedBytes = options.MaxAllocatedBytes,
            MinLiveUnits = options.MinLiveUnits
        };

        var result = MatchBenchmark.Run(library, table, settings, benchmarkOptions);
        PrintMatchBenchmarkResult(result);
        if (options.OutPath is not null)
        {
            WriteJsonLine(options.OutPath, result);
        }

        if (options.Verify)
        {
            var replay = MatchBenchmark.Run(library, table, settings, benchmarkOptions);
            if (replay.DeterminismHash != result.DeterminismHash ||
                replay.Mode != result.Mode ||
                replay.TickRate != result.TickRate ||
                replay.Players != result.Players ||
                replay.SpawnedUnits != result.SpawnedUnits ||
                replay.Ticks != result.Ticks ||
                replay.Outcome != result.Outcome ||
                replay.AcceptedCommands != result.AcceptedCommands ||
                replay.RejectedCommands != result.RejectedCommands ||
                replay.PeakLiveUnits != result.PeakLiveUnits ||
                replay.MinimumLiveUnits != result.MinimumLiveUnits ||
                replay.EndLiveUnits != result.EndLiveUnits)
            {
                Console.Error.WriteLine(
                    $"verify failed: {result.DeterminismHash} != {replay.DeterminismHash}");
                return 1;
            }

            Console.WriteLine("verify: ok");
        }

        if (!result.Passed)
        {
            Console.Error.WriteLine($"threshold failed: {result.ThresholdFailure}");
            return 1;
        }

        return 0;
    }

    private static void PrintMatchBenchmarkResult(MatchBenchmarkResult result)
    {
        var culture = CultureInfo.InvariantCulture;
        Console.WriteLine(
            $"match-benchmark mode={result.Mode} tickRate={result.TickRate} players={result.Players} " +
            $"requestedUnits={result.RequestedUnits} spawnedUnits={result.SpawnedUnits} " +
            $"liveUnits[start={result.StartLiveUnits} peak={result.PeakLiveUnits} min={result.MinimumLiveUnits} end={result.EndLiveUnits}] " +
            $"ticks={result.Ticks} outcome={result.Outcome} accepted={result.AcceptedCommands} rejected={result.RejectedCommands} " +
            $"setup={result.SetupMs.ToString("0.###", culture)}ms " +
            $"total={result.TotalMs.ToString("0.###", culture)}ms " +
            $"mean={result.MeanMs.ToString("0.####", culture)}ms " +
            $"p50={result.P50Ms.ToString("0.####", culture)}ms " +
            $"p95={result.P95Ms.ToString("0.####", culture)}ms " +
            $"p99={result.P99Ms.ToString("0.####", culture)}ms " +
            $"max={result.MaxMs.ToString("0.####", culture)}ms " +
            $"budget={result.BudgetMs.ToString("0.###", culture)}ms " +
            $"meanBudget={result.MeanBudgetPercent.ToString("0.##", culture)}% " +
            $"alloc={result.AllocatedBytes} bytes passed={result.Passed} hash={result.DeterminismHash}");
    }

    private static int RunSoakMode(
        RunnerOptions options,
        string dataRoot,
        MovementTable table,
        MovementSettings settings)
    {
        var library = MatchLibrary.LoadFromDataRoot(dataRoot);
        var summary = SkirmishBatchRunner.Run(
            library,
            table,
            settings,
            options.SoakMode!,
            options.Games,
            options.MaxTicks,
            options.Seed);
        PrintSoakSummary(summary);
        foreach (var game in summary.GameResults)
        {
            var result = game.Result;
            Console.WriteLine(
                $"soak-game mode={game.Mode} game={game.Game} seed={game.Seed} outcome={result.Outcome} " +
                $"ticks={result.Ticks} invalid={result.InvalidCommands} " +
                $"winnerTeam={(result.WinnerTeamId?.ToString(CultureInfo.InvariantCulture) ?? "none")} " +
                $"winnerPlayer={(result.WinnerPlayerId?.ToString(CultureInfo.InvariantCulture) ?? "none")} " +
                $"accepted={result.AcceptedCommands} " +
                $"lastRejected={(result.LastRejectedCommandType ?? "none")}@{result.LastRejectedCommandTick?.ToString(CultureInfo.InvariantCulture) ?? "none"}{(result.LastRejectedCommandDetail is null ? string.Empty : ":" + result.LastRejectedCommandDetail)} " +
                $"rejectedTypes={(result.RejectedCommandTypes is null || result.RejectedCommandTypes.Count == 0 ? "none" : string.Join(",", result.RejectedCommandTypes.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}:{pair.Value}"))) } " +
                $"hash={result.Hash}");
            if (result.Outcome == "timeout")
            {
                foreach (var player in result.Players)
                {
                    Console.WriteLine(
                        $"soak-player game={game.Game} id={player.PlayerId} race={player.Race} team={player.TeamId} " +
                        $"elim={player.IsEliminated} units={player.Units} workers={player.Workers} " +
                        $"buildings={player.Buildings} loam={player.Loam} lumen={player.Lumen} " +
                        $"trained={player.UnitsTrained} lost={player.UnitsLost}");
                }
            }
        }

        if (options.OutPath is not null)
        {
            foreach (var game in summary.GameResults)
            {
                WriteJsonLine(options.OutPath, game);
            }
        }

        if (options.Verify)
        {
            var replay = SkirmishBatchRunner.Run(
                library,
                table,
                settings,
                options.SoakMode!,
                options.Games,
                options.MaxTicks,
                options.Seed);
            if (replay.AggregateHash != summary.AggregateHash ||
                replay.Completed != summary.Completed ||
                replay.Timeouts != summary.Timeouts ||
                replay.Draws != summary.Draws ||
                replay.InvalidCommands != summary.InvalidCommands ||
                replay.MinimumTicks != summary.MinimumTicks ||
                replay.MaximumTicks != summary.MaximumTicks ||
                replay.GameResults.Count != summary.GameResults.Count)
            {
                Console.Error.WriteLine(
                    $"verify failed: aggregate {summary.AggregateHash} != {replay.AggregateHash}");
                return 1;
            }

            Console.WriteLine("verify: ok");
        }

        if (summary.InvalidCommands > 0)
        {
            Console.Error.WriteLine($"soak failed: {summary.InvalidCommands} invalid command(s)");
            return 1;
        }

        if (options.RequireComplete && !summary.AllCompleted)
        {
            Console.Error.WriteLine(
                $"soak failed: only {summary.Completed}/{summary.Games} games completed within {options.MaxTicks} ticks");
            return 1;
        }

        return 0;
    }

    private static void PrintSoakSummary(SkirmishBatchSummary summary)
    {
        var raceStats = string.Join(
            ",",
            summary.RaceStats.Select(stat =>
                $"{stat.Race}:apps={stat.Appearances},wins={stat.Wins},elim={stat.Eliminations}," +
                $"trained={stat.UnitsTrained},lost={stat.UnitsLost},built={stat.BuildingsCompleted}"));
        Console.WriteLine(
            $"soak-batch mode={summary.Mode} games={summary.Games} completed={summary.Completed} " +
            $"timeouts={summary.Timeouts} draws={summary.Draws} invalid={summary.InvalidCommands} " +
            $"ticks[min={summary.MinimumTicks} avg={summary.AverageTicksRounded} max={summary.MaximumTicks}] " +
            $"aggregate={summary.AggregateHash} raceStats=[{raceStats}]");
    }

    private static int RunMatchMode(
        RunnerOptions options,
        string dataRoot,
        MovementTable table,
        MovementSettings settings)
    {
        if (options.Games <= 0)
        {
            throw new ArgumentException("--games expects a positive integer.");
        }

        if (options.MaxTicks <= 0)
        {
            throw new ArgumentException("--max-ticks expects a positive integer.");
        }

        var content = MatchContent.LoadFromDataRoot(dataRoot);
        var matchup = ParseMatchup(options.Matchup!, content.Catalog);
        var firstResult = (BotMatchResult?)null;

        for (var game = 1; game <= options.Games; game++)
        {
            BotMatchResult result;
            ReplayDocument? recordedReplay = null;
            string? replayPath = null;
            if (options.ReplayOutPath is not null)
            {
                result = BotMatchRunner.RunWithReplay(
                    content.Catalog,
                    content.Scenario,
                    table,
                    settings,
                    matchup.Race0,
                    matchup.Race1,
                    options.MaxTicks,
                    out recordedReplay);
                replayPath = ReplayPathForGame(options.ReplayOutPath, game, options.Games);
                ReplayFile.Save(replayPath, recordedReplay);
                Console.WriteLine(
                    $"replay saved: {replayPath} commands={recordedReplay.Commands.Length} " +
                    $"checkpoints={recordedReplay.Checkpoints.Length} observations={recordedReplay.Observations.Length}");
            }
            else
            {
                result = BotMatchRunner.Run(
                    content.Catalog,
                    content.Scenario,
                    table,
                    settings,
                    matchup.Race0,
                    matchup.Race1,
                    options.MaxTicks);
            }

            firstResult ??= result;
            PrintMatchResult(game, options.Games, result);
            if (options.OutPath is not null)
            {
                WriteJsonLine(options.OutPath, result);
            }

            if (options.Verify)
            {
                if (replayPath is not null && recordedReplay is not null)
                {
                    var library = MatchLibrary.LoadFromDataRoot(dataRoot);
                    var loadedReplay = ReplayFile.Load(replayPath);
                    var verification = ReplayVerifier.Verify(loadedReplay, library, table, settings);
                    if (!verification.Ok ||
                        verification.ActualHash != result.Hash ||
                        loadedReplay.Metadata.FinalTick != result.Ticks)
                    {
                        Console.Error.WriteLine(
                            $"replay verify failed: {verification.Message} (hash {result.Hash})");
                        return 1;
                    }
                }
                else
                {
                    var replay = BotMatchRunner.Run(
                        content.Catalog,
                        content.Scenario,
                        table,
                        settings,
                        matchup.Race0,
                        matchup.Race1,
                        options.MaxTicks);
                    if (replay.Hash != result.Hash ||
                        replay.Outcome != result.Outcome ||
                        replay.WinnerSide != result.WinnerSide ||
                        replay.Ticks != result.Ticks)
                    {
                        Console.Error.WriteLine(
                            $"verify failed: {result.Hash} != {replay.Hash}");
                        return 1;
                    }
                }
            }
        }

        if (options.Verify)
        {
            Console.WriteLine("verify: ok");
        }

        return 0;
    }

    private static int RunCampaignPlaytestMode(
        RunnerOptions options,
        string dataRoot,
        MovementTable table,
        MovementSettings settings)
    {
        var library = MatchLibrary.LoadFromDataRoot(dataRoot);
        var campaign = CampaignCatalog.LoadFromDataRoot(dataRoot, library.Catalog, library);
        var summary = CampaignPlaytestRunner.RunAll(
            library,
            campaign,
            table,
            settings,
            options.MaxTicks,
            options.CampaignMissionId,
            options.PursueBonus,
            options.CampaignTrace ? message => Console.WriteLine(message) : null);
        PrintCampaignPlaytestSummary(summary);
        foreach (var result in summary.Results)
        {
            var objectives = string.Join(
                ",",
                result.Objectives.Select(objective =>
                    $"{objective.Id}:{(objective.Completed ? "1" : "0")}:{objective.Progress}/{objective.Goal}"));
            var rejectedTypes = result.RejectedCommandTypes is null || result.RejectedCommandTypes.Count == 0
                ? "none"
                : string.Join(
                    ",",
                    result.RejectedCommandTypes
                        .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                        .Select(pair => $"{pair.Key}:{pair.Value}"));
            Console.WriteLine(
                $"campaign-mission id={result.MissionId} outcome={result.Outcome} resolved={result.ResolvedOutcomeId ?? "none"} " +
                $"ticks={result.Ticks} invalid={result.InvalidCommands} " +
                $"primary={result.Objectives.Count(objective => objective.Primary && objective.Completed)}/{result.Objectives.Count(objective => objective.Primary)} " +
                $"bonus={result.Objectives.Count(objective => !objective.Primary && objective.Completed)}/{result.Objectives.Count(objective => !objective.Primary)} " +
                $"player[units={result.PlayerUnits},workers={result.PlayerWorkers},buildings={result.PlayerBuildings}] " +
                $"enemy[units={result.EnemyUnits},buildings={result.EnemyBuildings}] " +
                $"lastRejected={(result.LastRejectedCommandType ?? "none")}@{result.LastRejectedCommandTick?.ToString(CultureInfo.InvariantCulture) ?? "none"}{(result.LastRejectedCommandDetail is null ? string.Empty : ":" + result.LastRejectedCommandDetail)} " +
                $"rejectedTypes={rejectedTypes} objectives=[{objectives}] hash={result.Hash}");
            if (!result.Victory)
            {
                foreach (var objective in result.Objectives)
                {
                    Console.WriteLine(
                        $"campaign-objective id={result.MissionId} objective={objective.Id} kind={objective.Kind} " +
                        $"primary={objective.Primary} completed={objective.Completed} progress={objective.Progress}/{objective.Goal} " +
                        $"status=\"{objective.Status ?? string.Empty}\"");
                }
            }

            if (options.OutPath is not null)
            {
                WriteJsonLine(options.OutPath, result);
            }
        }

        if (options.Verify)
        {
            var replay = CampaignPlaytestRunner.RunAll(
                library,
                campaign,
                table,
                settings,
                options.MaxTicks,
                options.CampaignMissionId,
                options.PursueBonus);
            var sameResults = replay.AggregateHash == summary.AggregateHash &&
                              replay.Missions == summary.Missions &&
                              replay.Victories == summary.Victories &&
                              replay.Defeats == summary.Defeats &&
                              replay.MatchEnded == summary.MatchEnded &&
                              replay.Timeouts == summary.Timeouts &&
                              replay.InvalidCommands == summary.InvalidCommands &&
                              replay.Results.Count == summary.Results.Count &&
                              replay.Results.Zip(summary.Results).All(pair =>
                                  pair.First.MissionId == pair.Second.MissionId &&
                                  pair.First.Outcome == pair.Second.Outcome &&
                                  pair.First.ResolvedOutcomeId == pair.Second.ResolvedOutcomeId &&
                                  pair.First.Ticks == pair.Second.Ticks &&
                                  pair.First.Hash == pair.Second.Hash);
            if (!sameResults)
            {
                Console.Error.WriteLine(
                    $"verify failed: aggregate {summary.AggregateHash} != {replay.AggregateHash}");
                return 1;
            }

            Console.WriteLine("verify: ok");
        }

        if (summary.InvalidCommands > 0)
        {
            Console.Error.WriteLine($"campaign playtest failed: {summary.InvalidCommands} invalid command(s)");
            return 1;
        }

        if (options.RequireComplete && !summary.AllCompleted)
        {
            Console.Error.WriteLine(
                $"campaign playtest failed: {summary.Victories}/{summary.Missions} victories " +
                $"(defeats={summary.Defeats}, matchEnded={summary.MatchEnded}, timeouts={summary.Timeouts})");
            return 1;
        }

        return 0;
    }

    private static void PrintCampaignPlaytestSummary(CampaignPlaytestSummary summary)
    {
        Console.WriteLine(
            $"campaign-batch missions={summary.Missions} victories={summary.Victories} defeats={summary.Defeats} " +
            $"matchEnded={summary.MatchEnded} timeouts={summary.Timeouts} invalid={summary.InvalidCommands} " +
            $"ticks[min={summary.MinimumTicks} avg={summary.AverageTicksRounded} max={summary.MaximumTicks}] " +
            $"aggregate={summary.AggregateHash}");
    }

    private static int RunPlayReplayMode(
        RunnerOptions options,
        string dataRoot,
        MovementTable table,
        MovementSettings settings)
    {
        var library = MatchLibrary.LoadFromDataRoot(dataRoot);
        var campaign = CampaignCatalog.LoadFromDataRoot(dataRoot, library.Catalog, library);
        var document = ReplayFile.Load(options.PlayReplayPath!);
        var verification = ReplayVerifier.Verify(document, library, table, settings, campaign);
        var events = ReplayAnalyzer.BuildEvents(document, library);
        Console.WriteLine(
            $"replay={document.Metadata.Title} scenario={document.Metadata.ScenarioId} " +
            $"mode={document.Metadata.Mode} ticks={verification.Ticks}/{verification.ExpectedTicks} " +
            $"outcome={document.Metadata.Outcome} commands={document.Commands.Length} " +
            $"checkpoints={verification.CheckpointsChecked} observations={verification.ObservationSamplesChecked} " +
            $"events={events.Count} verified={verification.Ok} hash={verification.ActualHash}");
        if (!verification.Ok)
        {
            Console.Error.WriteLine(verification.Message);
            return 1;
        }

        return 0;
    }

    private static string ReplayPathForGame(string path, int game, int games)
    {
        if (games <= 1)
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var extension = Path.GetExtension(path);
        if (string.IsNullOrEmpty(extension))
        {
            extension = ReplayFormat.FileExtension;
        }

        var name = Path.GetFileNameWithoutExtension(path);
        return Path.Combine(directory, $"{name}-g{game}{extension}");
    }

    private static void PrintMatchResult(int game, int games, BotMatchResult result)
    {
        Console.WriteLine(
            $"match={result.Race0}-vs-{result.Race1} game={game}/{games} " +
            $"outcome={result.Outcome} winner={result.WinnerRace ?? "none"} " +
            $"side={(result.WinnerSide?.ToString(CultureInfo.InvariantCulture) ?? "none")} " +
            $"ticks={result.Ticks} accepted={result.AcceptedCommands} invalid={result.InvalidCommands} " +
            $"p0[units={result.Player0.Units} workers={result.Player0.Workers} " +
            $"buildings={result.Player0.Buildings} loam={result.Player0.Loam} lumen={result.Player0.Lumen}] " +
            $"p1[units={result.Player1.Units} workers={result.Player1.Workers} " +
            $"buildings={result.Player1.Buildings} loam={result.Player1.Loam} lumen={result.Player1.Lumen}] " +
            $"lastRejected={(result.LastRejectedCommandType ?? "none")}@{result.LastRejectedCommandTick?.ToString(CultureInfo.InvariantCulture) ?? "none"}" +
            $"{(result.LastRejectedCommandDetail is null ? string.Empty : ":" + result.LastRejectedCommandDetail)} " +
            $"hash={result.Hash}");
    }

    private static (string Race0, string Race1) ParseMatchup(string matchup, MatchCatalog catalog)
    {
        var parts = matchup.Split("-vs-", StringSplitOptions.None);
        if (parts.Length != 2)
        {
            throw new ArgumentException("--matchup must look like earthans-vs-rorgh.");
        }

        var race0 = parts[0].Trim().ToLowerInvariant();
        var race1 = parts[1].Trim().ToLowerInvariant();
        if (!catalog.Races.ContainsKey(race0))
        {
            throw new ArgumentException($"Unknown race '{race0}' in --matchup.");
        }

        if (!catalog.Races.ContainsKey(race1))
        {
            throw new ArgumentException($"Unknown race '{race1}' in --matchup.");
        }

        return (race0, race1);
    }

    private static void PrintResult(CrowdBenchmarkResult result)
    {
        Console.WriteLine(
            $"units={result.UnitCount} ticks={result.Ticks} arrived={result.ArrivedUnits} " +
            $"centroid={result.Centroid} avgSlot={result.AverageDistanceToSlot.ToString("0.###", CultureInfo.InvariantCulture)} " +
            $"maxSlot={result.MaxDistanceToSlot.ToString("0.###", CultureInfo.InvariantCulture)} " +
            $"setup={result.SetupMs.ToString("0.###", CultureInfo.InvariantCulture)}ms " +
            $"tick mean={result.MeanMs.ToString("0.####", CultureInfo.InvariantCulture)}ms " +
            $"p50={result.P50Ms.ToString("0.####", CultureInfo.InvariantCulture)}ms " +
            $"p95={result.P95Ms.ToString("0.####", CultureInfo.InvariantCulture)}ms " +
            $"p99={result.P99Ms.ToString("0.####", CultureInfo.InvariantCulture)}ms " +
            $"max={result.MaxMs.ToString("0.####", CultureInfo.InvariantCulture)}ms " +
            $"alloc={result.AllocatedBytes} bytes hash={result.DeterminismHash}");
    }

    private static void WriteJsonLine<T>(string path, T result)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        File.AppendAllText(fullPath, json + Environment.NewLine);
    }

    private static string ResolveDataRoot(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return explicitPath;
        }

        var candidate = Path.Combine(AppContext.BaseDirectory, "data");
        if (File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
        {
            return candidate;
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            candidate = Path.Combine(directory.FullName, "data");
            if (File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the data directory. Pass --data <path>.");
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            "Vibecraft.Ai.Runner — AI-0 headless scaffold and crowd benchmark\n" +
            "\n" +
            "Usage:\n" +
            "  dotnet run --project ai/Vibecraft.Ai.Runner -- [options]\n" +
            "\n" +
            "Options:\n" +
            "  --units <n>      Unit count (default 400, max 4096)\n" +
            "  --ticks <n>      Measured simulation ticks (crowd default 1200, match default 240)\n" +
            "  --warmup <n>     Warmup ticks before measurement (crowd default 60, match default 30)\n" +
            "  --seed <n>       Spawn jitter seed (default 1234)\n" +
            "  --width <n>      Open crowd benchmark map width (default 64)\n" +
            "  --height <n>     Open crowd benchmark map height (default 64)\n" +
            "  --benchmark <mode>  crowd (default), full-match (30 Hz 400+ unit 1v1), or ffa9 (9-player FFA)\n" +
            "  --tick-rate <n>  Match benchmark tick rate (default 30)\n" +
            "  --command-interval <n>  Match benchmark scripted order cadence (default 60)\n" +
            "  --max-mean-ms <ms>      Fail benchmark if mean tick time exceeds this\n" +
            "  --max-p99-ms <ms>       Fail benchmark if p99 tick time exceeds this\n" +
            "  --max-alloc-bytes <n>   Fail benchmark if measured tick allocations exceed this\n" +
            "  --min-live-units <n>    Fail benchmark if minimum live units during measured ticks is below this\n" +
            "  --out <path>     Append one JSON result line to this file\n" +
            "  --verify         Run twice and compare deterministic hashes/results\n" +
            "  --data <path>    Data root (default: copied data next to the runner)\n" +
            "  --matchup <a-vs-b>  Run a fair AI-1 bot match (race ids, e.g. earthans-vs-rorgh)\n" +
            "  --soak <ffa9|1v8>   Run deterministic full-completion 9-player FFA or 1v8 soak batch\n" +
            "  --campaign-playtest Run all 31 campaign missions with the campaign-aware bot\n" +
            "  --campaign-mission <id>  Run only one campaign mission id in campaign playtest\n" +
            "  --pursue-bonus    Campaign bot also attempts optional capture bonus objectives\n" +
            "  --campaign-trace  Print periodic campaign playtest trace state\n" +
            "  --require-complete  Fail soak/campaign batch unless every game completes before max ticks\n" +
            "  --games <n>      Match/soak repetitions (default 1)\n" +
            "  --max-ticks <n>  Match/soak tick limit before timeout (default 24000)\n" +
            "  --replay-out <path>  Save each bot match as a deterministic .vcreplay file\n" +
            "  --play-replay <path> Load, verify, and summarize a saved replay file\n" +
            "  --help           Show this help\n" +
            "\n" +
            "Without --matchup/--benchmark the runner runs the 400-unit crowd benchmark.\n" +
            "With --matchup it runs the fixed-tick match simulation with fair utility bots.\n" +
            "With --benchmark full-match|ffa9 it runs the 30 Hz 400+ unit full-match stress benchmark.\n" +
            "With --soak ffa9|1v8 it runs a deterministic multi-game soak/balance batch.\n" +
            "With --campaign-playtest it runs a headless campaign playtest/balance batch.");
    }

    private sealed class RunnerOptions
    {
        public int UnitCount { get; private set; } = 400;

        public int MapWidth { get; private set; } = 64;

        public int MapHeight { get; private set; } = 64;

        public int Ticks { get; private set; } = 1200;

        public int WarmupTicks { get; private set; } = 60;

        public int Seed { get; private set; } = 1234;

        public string BenchmarkMode { get; private set; } = "crowd";

        public int MatchTickRate { get; private set; } = 30;

        public int CommandIntervalTicks { get; private set; } = 60;

        public double? MaxMeanMs { get; private set; }

        public double? MaxP99Ms { get; private set; }

        public long? MaxAllocatedBytes { get; private set; }

        public int MinLiveUnits { get; private set; }

        public string? OutPath { get; private set; }

        public string? DataRoot { get; private set; }

        public bool Verify { get; private set; }

        public string? Matchup { get; private set; }

        public int Games { get; private set; } = 1;

        public int MaxTicks { get; private set; } = 24000;

        public string? ReplayOutPath { get; private set; }

        public string? PlayReplayPath { get; private set; }

        public string? SoakMode { get; private set; }

        public bool CampaignPlaytest { get; private set; }

        public string? CampaignMissionId { get; private set; }

        public bool PursueBonus { get; private set; }

        public bool CampaignTrace { get; private set; }

        public bool RequireComplete { get; private set; }

        public bool ShowHelp { get; private set; }

        public static RunnerOptions Parse(string[] args)
        {
            var options = new RunnerOptions();
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--units":
                        options.UnitCount = ReadInt(args, ref i, "--units");
                        break;
                    case "--ticks":
                        options.Ticks = ReadInt(args, ref i, "--ticks");
                        break;
                    case "--warmup":
                        options.WarmupTicks = ReadInt(args, ref i, "--warmup");
                        break;
                    case "--seed":
                        options.Seed = ReadInt(args, ref i, "--seed");
                        break;
                    case "--width":
                        options.MapWidth = ReadInt(args, ref i, "--width");
                        break;
                    case "--height":
                        options.MapHeight = ReadInt(args, ref i, "--height");
                        break;
                    case "--benchmark":
                        options.BenchmarkMode = ReadValue(args, ref i, "--benchmark");
                        break;
                    case "--tick-rate":
                        options.MatchTickRate = ReadInt(args, ref i, "--tick-rate");
                        break;
                    case "--command-interval":
                        options.CommandIntervalTicks = ReadInt(args, ref i, "--command-interval");
                        break;
                    case "--max-mean-ms":
                        options.MaxMeanMs = ReadDouble(args, ref i, "--max-mean-ms");
                        break;
                    case "--max-p99-ms":
                        options.MaxP99Ms = ReadDouble(args, ref i, "--max-p99-ms");
                        break;
                    case "--max-alloc-bytes":
                        options.MaxAllocatedBytes = ReadLong(args, ref i, "--max-alloc-bytes");
                        break;
                    case "--min-live-units":
                        options.MinLiveUnits = ReadInt(args, ref i, "--min-live-units");
                        break;
                    case "--out":
                        options.OutPath = ReadValue(args, ref i, "--out");
                        break;
                    case "--matchup":
                        options.Matchup = ReadValue(args, ref i, "--matchup");
                        break;
                    case "--soak":
                        options.SoakMode = ReadValue(args, ref i, "--soak");
                        break;
                    case "--campaign-playtest":
                        options.CampaignPlaytest = true;
                        break;
                    case "--campaign-mission":
                        options.CampaignMissionId = ReadValue(args, ref i, "--campaign-mission");
                        break;
                    case "--pursue-bonus":
                        options.PursueBonus = true;
                        break;
                    case "--campaign-trace":
                        options.CampaignTrace = true;
                        break;
                    case "--require-complete":
                        options.RequireComplete = true;
                        break;
                    case "--games":
                        options.Games = ReadInt(args, ref i, "--games");
                        break;
                    case "--max-ticks":
                        options.MaxTicks = ReadInt(args, ref i, "--max-ticks");
                        break;
                    case "--replay-out":
                        options.ReplayOutPath = ReadValue(args, ref i, "--replay-out");
                        break;
                    case "--play-replay":
                        options.PlayReplayPath = ReadValue(args, ref i, "--play-replay");
                        break;
                    case "--data":
                        options.DataRoot = ReadValue(args, ref i, "--data");
                        break;
                    case "--verify":
                        options.Verify = true;
                        break;
                    case "--help":
                    case "-h":
                        options.ShowHelp = true;
                        break;
                    default:
                        throw new ArgumentException($"Unknown argument '{args[i]}'.");
                }
            }

            return options;
        }

        private static int ReadInt(string[] args, ref int index, string name)
        {
            var value = ReadValue(args, ref index, name);
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
            {
                throw new ArgumentException($"{name} expects an integer.");
            }

            return result;
        }

        private static double ReadDouble(string[] args, ref int index, string name)
        {
            var value = ReadValue(args, ref index, name);
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ||
                !double.IsFinite(result))
            {
                throw new ArgumentException($"{name} expects a finite number.");
            }

            return result;
        }

        private static long ReadLong(string[] args, ref int index, string name)
        {
            var value = ReadValue(args, ref index, name);
            if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
            {
                throw new ArgumentException($"{name} expects an integer.");
            }

            return result;
        }

        private static string ReadValue(string[] args, ref int index, string name)
        {
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"{name} expects a value.");
            }

            index++;
            return args[index];
        }
    }
}
