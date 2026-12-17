using Vibecraft.Sim.Commands;

namespace Vibecraft.Sim.Replays;

/// <summary>
/// Records every submitted command at its simulation tick plus periodic hash
/// checkpoints and per-player observation snapshots. Attach it to a
/// MatchSimulation before submitting commands, then call Finish at the end.
/// </summary>
public sealed class ReplayRecorder : IReplayRecorder
{
    private readonly ReplayMetadata _metadata;
    private readonly ReplayPlayerSetup[] _players;
    private readonly ReplayRecorderOptions _options;
    private readonly List<ReplayCommandEntry> _commands = new();
    private readonly List<ReplayHashCheckpoint> _checkpoints = new();
    private readonly List<ReplayObservationSnapshot> _observations = new();
    private readonly HashSet<int> _observationTicks = new();
    private Match.MatchSimulation? _attachedSimulation;
    private int _nextSequence;
    private int _lastCommandTick = -1;

    public ReplayRecorder(
        ReplayMetadata metadata,
        IEnumerable<Match.PlayerSetup> players,
        ReplayRecorderOptions? options = null)
    {
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        ArgumentNullException.ThrowIfNull(players);
        _players = players
            .OrderBy(player => player.PlayerId)
            .Select(ReplayPlayerSetup.FromPlayerSetup)
            .ToArray();
        if (_players.Length == 0)
        {
            throw new ArgumentException("A replay needs at least one player setup.", nameof(players));
        }

        _options = options ?? new ReplayRecorderOptions();
        _options.Validate();
    }

    public int CommandCount => _commands.Count;

    public int CheckpointCount => _checkpoints.Count;

    public int ObservationSampleCount => _observations.Count;

    public void AttachTo(Match.MatchSimulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        if (_attachedSimulation is not null)
        {
            throw new InvalidOperationException("This replay recorder is already attached to a simulation.");
        }

        _attachedSimulation = simulation;
        simulation.AttachReplayRecorder(this);
        RecordSnapshot(simulation, simulation.Tick);
    }

    public void RecordCommand(int tick, PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (tick < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tick), "Command tick must be non-negative.");
        }

        if (tick < _lastCommandTick)
        {
            throw new InvalidOperationException(
                $"Commands must be recorded in non-decreasing tick order ({tick} < {_lastCommandTick}).");
        }

        _lastCommandTick = tick;
        _commands.Add(new ReplayCommandEntry(tick, _nextSequence++, ReplayCommandCodec.Encode(command)));
    }

    public void OnTickCompleted(Match.MatchSimulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        if (simulation.Tick % _options.CheckpointIntervalTicks == 0)
        {
            AddCheckpoint(simulation);
        }

        if (_options.RecordObservations && simulation.Tick % _options.ObservationIntervalTicks == 0)
        {
            AddObservations(simulation);
        }
    }

    public ReplayDocument Finish(Match.MatchSimulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        RecordSnapshot(simulation, simulation.Tick);
        var outcome = simulation.Outcome switch
        {
            Match.MatchOutcome.Winner => "winner",
            Match.MatchOutcome.Draw => "draw",
            _ => "timeout"
        };
        var scenarioId = string.IsNullOrWhiteSpace(_metadata.ScenarioId)
            ? simulation.Scenario.Id
            : _metadata.ScenarioId;
        var scenarioName = string.IsNullOrWhiteSpace(_metadata.ScenarioName)
            ? simulation.Scenario.Name
            : _metadata.ScenarioName;
        var title = string.IsNullOrWhiteSpace(_metadata.Title)
            ? $"{scenarioName} ({_metadata.Mode})"
            : _metadata.Title;
        var metadata = _metadata with
        {
            Title = title,
            ScenarioId = scenarioId,
            ScenarioName = scenarioName,
            TickRate = simulation.Catalog.TickRate,
            Sandbox = _metadata.Sandbox || simulation.IsSandbox,
            RecordedAtUtc = string.IsNullOrWhiteSpace(_metadata.RecordedAtUtc)
                ? DateTime.UtcNow.ToString("O")
                : _metadata.RecordedAtUtc,
            Outcome = outcome,
            WinnerPlayerId = simulation.Outcome == Match.MatchOutcome.Winner ? simulation.WinnerId : null,
            WinnerTeamId = simulation.Outcome == Match.MatchOutcome.Winner ? simulation.WinnerTeamId : null,
            FinalTick = simulation.Tick,
            FinalHash = simulation.DeterminismHash(),
            AcceptedCommands = simulation.AcceptedCommands,
            RejectedCommands = simulation.RejectedCommands
        };
        var document = new ReplayDocument
        {
            Metadata = metadata,
            Players = _players.ToArray(),
            Commands = _commands.ToArray(),
            Checkpoints = _checkpoints.OrderBy(checkpoint => checkpoint.Tick).ToArray(),
            Observations = _observations.ToArray()
        };
        document.Validate();
        return document;
    }

    private void RecordSnapshot(Match.MatchSimulation simulation, int tick)
    {
        AddCheckpoint(simulation);
        AddObservations(simulation);
    }

    private void AddCheckpoint(Match.MatchSimulation simulation)
    {
        if (_checkpoints.Count > 0 && _checkpoints[^1].Tick == simulation.Tick)
        {
            return;
        }

        if (_checkpoints.Any(checkpoint => checkpoint.Tick == simulation.Tick))
        {
            return;
        }

        _checkpoints.Add(new ReplayHashCheckpoint(simulation.Tick, simulation.DeterminismHash()));
    }

    private void AddObservations(Match.MatchSimulation simulation)
    {
        if (!_observationTicks.Add(simulation.Tick))
        {
            return;
        }

        foreach (var player in _players)
        {
            var observation = simulation.Observe(player.PlayerId);
            _observations.Add(ReplayObservationSnapshot.FromObservation(observation));
        }
    }
}
