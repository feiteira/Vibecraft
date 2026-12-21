using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Matches;

public sealed record PlayerMatchSummary(
    int Side,
    string Race,
    int Units,
    int Workers,
    int Buildings,
    int Loam,
    int Lumen,
    int UnitsTrained,
    int UnitsLost,
    int BuildingsCompleted,
    int BuildingsLost,
    int LoamGathered,
    int LumenGathered);

public sealed record BotMatchResult(
    string Race0,
    string Race1,
    string Outcome,
    int? WinnerSide,
    string? WinnerRace,
    int Ticks,
    int TickRate,
    long AcceptedCommands,
    long InvalidCommands,
    string Hash,
    PlayerMatchSummary Player0,
    PlayerMatchSummary Player1,
    string? LastRejectedCommandType = null,
    int? LastRejectedCommandTick = null,
    string? LastRejectedCommandDetail = null);

public static class BotMatchRunner
{
    public static BotMatchResult Run(
        MatchCatalog catalog,
        MatchScenario scenario,
        MovementTable table,
        MovementSettings settings,
        string race0,
        string race1,
        int maxTicks) =>
        RunCore(catalog, scenario, table, settings, race0, race1, maxTicks, captureReplay: false, out _);

    /// <summary>Runs a fair bot match while recording a deterministic replay document.</summary>
    public static BotMatchResult RunWithReplay(
        MatchCatalog catalog,
        MatchScenario scenario,
        MovementTable table,
        MovementSettings settings,
        string race0,
        string race1,
        int maxTicks,
        out ReplayDocument replay) =>
        RunCore(catalog, scenario, table, settings, race0, race1, maxTicks, captureReplay: true, out replay);

    private static BotMatchResult RunCore(
        MatchCatalog catalog,
        MatchScenario scenario,
        MovementTable table,
        MovementSettings settings,
        string race0,
        string race1,
        int maxTicks,
        bool captureReplay,
        out ReplayDocument replay)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(race0);
        ArgumentException.ThrowIfNullOrWhiteSpace(race1);

        if (maxTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicks), "maxTicks must be positive.");
        }

        if (!catalog.Races.ContainsKey(race0))
        {
            throw new ArgumentException($"Unknown race '{race0}'.", nameof(race0));
        }

        if (!catalog.Races.ContainsKey(race1))
        {
            throw new ArgumentException($"Unknown race '{race1}'.", nameof(race1));
        }

        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(2).ToArray();
        if (starts.Length < 2)
        {
            throw new ArgumentException("A 1v1 match requires a scenario with at least two start slots.", nameof(scenario));
        }

        var setups = new[]
        {
            new PlayerSetup(0, race0, starts[0].Slot),
            new PlayerSetup(1, race1, starts[1].Slot)
        };
        var match = new MatchSimulation(catalog, scenario, setups, table, settings);
        ReplayRecorder? recorder = null;
        if (captureReplay)
        {
            var metadata = new ReplayMetadata
            {
                Title = $"{catalog.GetRace(race0).Name} vs {catalog.GetRace(race1).Name}",
                Mode = "ai",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name,
                Difficulty = "normal"
            };
            recorder = new ReplayRecorder(metadata, setups);
            recorder.AttachTo(match);
        }

        var bots = new IBot[]
        {
            new EconomyBot(catalog, scenario.Grid, starts[1].Center, hostileBaseHints: new[] { starts[0].Center }),
            new EconomyBot(catalog, scenario.Grid, starts[0].Center, hostileBaseHints: new[] { starts[1].Center })
        };
        var beliefs = new IBeliefState[]
        {
            new BeliefState(),
            new BeliefState()
        };

        while (match.Outcome == MatchOutcome.Ongoing && match.Tick < maxTicks)
        {
            var observations = new[]
            {
                match.Observe(0),
                match.Observe(1)
            };

            for (var side = 0; side < 2; side++)
            {
                var observation = observations[side];
                var belief = (BeliefState)beliefs[side];
                BotObservationAdapter.UpdateBelief(belief, observation);
                var context = BotObservationAdapter.CreateContext(observation, belief);
                foreach (var command in bots[side].Decide(context))
                {
                    match.Submit(command);
                }
            }

            match.Step();
        }

        var outcome = match.Outcome switch
        {
            MatchOutcome.Winner => "winner",
            MatchOutcome.Draw => "draw",
            _ => "timeout"
        };
        var winnerSide = match.Outcome == MatchOutcome.Winner ? match.WinnerId : null;
        var winnerRace = winnerSide is 0 ? race0 : winnerSide is 1 ? race1 : null;

        var summaries = new[]
        {
            SummarizeMatch(match, 0, race0, catalog),
            SummarizeMatch(match, 1, race1, catalog)
        };

        replay = recorder?.Finish(match)!;
        return new BotMatchResult(
            race0,
            race1,
            outcome,
            winnerSide,
            winnerRace,
            match.Tick,
            catalog.TickRate,
            match.AcceptedCommands,
            match.RejectedCommands,
            match.DeterminismHash(),
            summaries[0],
            summaries[1],
            match.LastRejectedCommand?.GetType().Name,
            match.LastRejectedCommand is null ? null : match.LastRejectedCommandTick,
            match.LastRejectedCommandDetail);
    }

    private static PlayerMatchSummary SummarizeMatch(
        MatchSimulation match,
        int side,
        string race,
        MatchCatalog catalog)
    {
        var player = match.Players.Single(candidate => candidate.Id == side);
        var workerId = catalog.GetRace(race).WorkerUnitId;
        var units = match.Units.Where(unit => unit.IsAlive && unit.OwnerId == side).ToArray();
        return new PlayerMatchSummary(
            side,
            race,
            units.Length,
            units.Count(unit => unit.TypeId == workerId),
            match.Buildings.Count(building => building.IsAlive && building.OwnerId == side),
            player.Loam,
            player.Lumen,
            player.UnitsTrained,
            player.UnitsLost,
            player.BuildingsCompleted,
            player.BuildingsLost,
            player.LoamGathered,
            player.LumenGathered);
    }
}
