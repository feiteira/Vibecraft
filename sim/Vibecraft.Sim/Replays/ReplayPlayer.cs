using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Replays;

/// <summary>
/// Deterministic replay playback engine. Seeking rebuilds the simulation from
/// its recorded setup and commands, so any tick can be reached in either
/// direction without storing full world snapshots.
/// </summary>
public sealed class ReplayPlayer
{
    private readonly ReplayDocument _document;
    private readonly MatchLibrary _library;
    private readonly MovementTable _table;
    private readonly MovementSettings _settings;
    private readonly CampaignMissionDefinition? _campaignMission;
    private readonly Dictionary<int, ReplayHashCheckpoint> _checkpointsByTick;
    private readonly Dictionary<int, ReplayObservationSnapshot[]> _observationsByTick;
    private readonly List<string> _mismatchMessages = new();
    private int _nextCommandIndex;

    public ReplayPlayer(
        ReplayDocument document,
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        CampaignCatalog? campaignCatalog = null)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        document.Validate();
        if (document.Metadata.TickRate != library.Catalog.TickRate)
        {
            throw new FormatException(
                $"Replay tick rate {document.Metadata.TickRate} does not match catalog tick rate {library.Catalog.TickRate}.");
        }

        if (campaignCatalog is not null && !string.IsNullOrWhiteSpace(document.Metadata.CampaignMissionId))
        {
            _campaignMission = campaignCatalog.Missions.FirstOrDefault(mission =>
                string.Equals(mission.Id, document.Metadata.CampaignMissionId, StringComparison.Ordinal));
            if (_campaignMission is null)
            {
                throw new FormatException(
                    $"Replay references unknown campaign mission '{document.Metadata.CampaignMissionId}'.");
            }
        }

        _checkpointsByTick = document.Checkpoints.ToDictionary(checkpoint => checkpoint.Tick);
        _observationsByTick = document.Observations
            .GroupBy(observation => observation.Tick)
            .ToDictionary(group => group.Key, group => group.ToArray());
        Simulation = null!;
        RebuildSimulation();
    }

    public ReplayDocument Document => _document;

    public CampaignMissionDefinition? CampaignMission => _campaignMission;

    public CampaignMissionState? CampaignState { get; private set; }

    public MatchSimulation Simulation { get; private set; }

    public int TotalTicks => _document.Metadata.FinalTick;

    public int CurrentTick => Simulation.Tick;

    public bool IsAtEnd => CurrentTick >= TotalTicks || Simulation.Outcome != MatchOutcome.Ongoing;

    public int CheckpointsChecked { get; private set; }

    public int CheckpointMismatches { get; private set; }

    public int ObservationSamplesChecked { get; private set; }

    public int ObservationMismatches { get; private set; }

    public IReadOnlyList<string> MismatchMessages => _mismatchMessages;

    /// <summary>Moves the replay to the requested tick, rebuilding if seeking backwards.</summary>
    public void Seek(int targetTick)
    {
        targetTick = Math.Clamp(targetTick, 0, TotalTicks);
        if (targetTick < Simulation.Tick)
        {
            RebuildSimulation();
        }

        AdvanceTo(targetTick);
    }

    /// <summary>Advances one simulation tick for sequential spectator playback.</summary>
    public bool AdvanceOneTick()
    {
        if (IsAtEnd)
        {
            return false;
        }

        var before = Simulation.Tick;
        AdvanceTo(Simulation.Tick + 1);
        return Simulation.Tick > before;
    }

    private void AdvanceTo(int targetTick)
    {
        while (Simulation.Tick < targetTick)
        {
            ApplyDueCommands();
            var before = Simulation.Tick;
            Simulation.Step();
            CheckCurrentTick();
            if (Simulation.Tick == before)
            {
                // The simulation decided the match before the requested tick.
                break;
            }
        }
    }

    private void ApplyDueCommands()
    {
        var commands = _document.Commands;
        while (_nextCommandIndex < commands.Length && commands[_nextCommandIndex].Tick == Simulation.Tick)
        {
            var entry = commands[_nextCommandIndex];
            Simulation.Submit(ReplayCommandCodec.Decode(entry.Command));
            _nextCommandIndex++;
        }

        while (_nextCommandIndex < commands.Length && commands[_nextCommandIndex].Tick < Simulation.Tick)
        {
            throw new FormatException(
                $"Replay command at tick {commands[_nextCommandIndex].Tick} could not be applied at tick {Simulation.Tick}.");
        }
    }

    private void RebuildSimulation()
    {
        _nextCommandIndex = 0;
        CheckpointsChecked = 0;
        CheckpointMismatches = 0;
        ObservationSamplesChecked = 0;
        ObservationMismatches = 0;
        _mismatchMessages.Clear();
        MatchScenario scenario;
        try
        {
            scenario = _library.GetScenario(_document.Metadata.ScenarioId);
        }
        catch (KeyNotFoundException exception)
        {
            throw new FormatException(
                $"Replay references unknown scenario '{_document.Metadata.ScenarioId}'.", exception);
        }

        try
        {
            var setups = _document.Players
                .OrderBy(player => player.PlayerId)
                .Select(player => player.ToPlayerSetup())
                .ToArray();
            Simulation = new MatchSimulation(
                _library.Catalog,
                scenario,
                setups,
                _table,
                _settings,
                _document.Metadata.Sandbox);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            throw new FormatException($"Replay player setup is invalid: {exception.Message}", exception);
        }

        CampaignState = _campaignMission is null
            ? null
            : new CampaignMissionState(
                _campaignMission,
                Simulation,
                humanPlayerId: 0,
                alliedPlayerIds: string.Equals(
                    _campaignMission.EffectiveGroupId,
                    CoopCampaignCatalog.GroupId,
                    StringComparison.Ordinal)
                    ? new[] { 0, 1 }
                    : null);
        CheckCurrentTick();
    }

    private void CheckCurrentTick()
    {
        var tick = Simulation.Tick;
        if (_checkpointsByTick.TryGetValue(tick, out var checkpoint))
        {
            CheckpointsChecked++;
            var actual = Simulation.DeterminismHash();
            if (!string.Equals(actual, checkpoint.Hash, StringComparison.OrdinalIgnoreCase))
            {
                CheckpointMismatches++;
                if (_mismatchMessages.Count < 8)
                {
                    _mismatchMessages.Add(
                        $"Hash mismatch at tick {tick}: expected {checkpoint.Hash}, got {actual}.");
                }
            }
        }

        if (!_observationsByTick.TryGetValue(tick, out var snapshots))
        {
            return;
        }

        foreach (var expected in snapshots)
        {
            ObservationSamplesChecked++;
            var actual = ReplayObservationSnapshot.FromObservation(Simulation.Observe(expected.PlayerId));
            if (actual != expected)
            {
                ObservationMismatches++;
                if (_mismatchMessages.Count < 8)
                {
                    _mismatchMessages.Add(
                        $"Observation mismatch at tick {tick} for player {expected.PlayerId}: " +
                        $"expected {expected}, got {actual}.");
                }
            }
        }
    }
}

public static class ReplayVerifier
{
    public static ReplayVerificationResult Verify(
        ReplayDocument document,
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        CampaignCatalog? campaignCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            var player = new ReplayPlayer(document, library, table, settings, campaignCatalog);
            player.Seek(player.TotalTicks);
            var simulation = player.Simulation;
            var metadata = document.Metadata;
            var actualHash = simulation.DeterminismHash();
            var expectedHash = metadata.FinalHash;
            var outcome = simulation.Outcome switch
            {
                MatchOutcome.Winner => "winner",
                MatchOutcome.Draw => "draw",
                _ => "timeout"
            };
            var hashOk = string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
            var outcomeOk = string.Equals(outcome, metadata.Outcome, StringComparison.OrdinalIgnoreCase) &&
                            (simulation.WinnerId ?? -1) == (metadata.WinnerPlayerId ?? -1) &&
                            (simulation.WinnerTeamId ?? -1) == (metadata.WinnerTeamId ?? -1);
            var reachedEnd = player.CurrentTick == metadata.FinalTick;
            var countersOk = simulation.AcceptedCommands == metadata.AcceptedCommands &&
                             simulation.RejectedCommands == metadata.RejectedCommands;
            var allCheckpoints = player.CheckpointsChecked == document.Checkpoints.Length;
            var allObservations = player.ObservationSamplesChecked == document.Observations.Length;
            var ok = hashOk && outcomeOk && reachedEnd && countersOk && allCheckpoints && allObservations &&
                     player.CheckpointMismatches == 0 && player.ObservationMismatches == 0;
            var message = ok
                ? $"Replay verified: {player.CurrentTick} ticks, {player.CheckpointsChecked} checkpoints, " +
                  $"{player.ObservationSamplesChecked} observation samples."
                : BuildFailureMessage(
                    hashOk,
                    outcomeOk,
                    reachedEnd,
                    countersOk,
                    allCheckpoints,
                    allObservations,
                    document.Checkpoints.Length,
                    document.Observations.Length,
                    player,
                    simulation,
                    metadata,
                    actualHash);
            return new ReplayVerificationResult(
                ok,
                actualHash,
                expectedHash,
                player.CurrentTick,
                metadata.FinalTick,
                outcome,
                player.CheckpointsChecked,
                player.CheckpointMismatches,
                player.ObservationSamplesChecked,
                player.ObservationMismatches,
                message);
        }
        catch (Exception exception) when (
            exception is FormatException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return new ReplayVerificationResult(
                false,
                string.Empty,
                document.Metadata?.FinalHash ?? string.Empty,
                0,
                document.Metadata?.FinalTick ?? 0,
                string.Empty,
                0,
                0,
                0,
                0,
                exception.Message);
        }
    }

    private static string BuildFailureMessage(
        bool hashOk,
        bool outcomeOk,
        bool reachedEnd,
        bool countersOk,
        bool allCheckpoints,
        bool allObservations,
        int expectedCheckpoints,
        int expectedObservations,
        ReplayPlayer player,
        MatchSimulation simulation,
        ReplayMetadata metadata,
        string actualHash)
    {
        var reasons = new List<string>();
        if (!hashOk)
        {
            reasons.Add($"final hash expected {metadata.FinalHash}, got {actualHash}");
        }

        if (!outcomeOk)
        {
            reasons.Add($"outcome expected {metadata.Outcome}/{metadata.WinnerPlayerId}, got {simulation.Outcome}/{simulation.WinnerId}");
        }

        if (!reachedEnd)
        {
            reasons.Add($"stopped at tick {player.CurrentTick}, expected {metadata.FinalTick}");
        }

        if (!countersOk)
        {
            reasons.Add(
                $"command counters expected {metadata.AcceptedCommands}/{metadata.RejectedCommands}, " +
                $"got {simulation.AcceptedCommands}/{simulation.RejectedCommands}");
        }

        if (!allCheckpoints)
        {
            reasons.Add($"checked {player.CheckpointsChecked}/{expectedCheckpoints} checkpoints");
        }

        if (!allObservations)
        {
            reasons.Add($"checked {player.ObservationSamplesChecked}/{expectedObservations} observation samples");
        }

        if (player.CheckpointMismatches > 0 || player.ObservationMismatches > 0)
        {
            reasons.Add($"{player.CheckpointMismatches} checkpoint mismatches and {player.ObservationMismatches} observation mismatches");
        }

        if (player.MismatchMessages.Count > 0)
        {
            reasons.Add(player.MismatchMessages[0]);
        }

        return "Replay verification failed: " + string.Join("; ", reasons);
    }
}
