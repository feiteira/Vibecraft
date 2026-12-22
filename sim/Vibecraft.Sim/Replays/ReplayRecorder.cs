using Vibecraft.Sim.Commands;

namespace Vibecraft.Sim.Replays;

/// <summary>
/// Records every submitted command at its simulation tick plus periodic hash
/// checkpoints and per-player observation snapshots. Attach it to a
/// MatchSimulation before submitting commands, then call Finish at the end.
/// </summary>
public sealed class ReplayRecorder : IReplayRecorder
{
    private ReplayMetadata _metadata;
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
        RecordSnapshot(simulation, simulation.StoryTick);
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
        var tick = simulation.StoryTick;
        if (tick % _options.CheckpointIntervalTicks == 0)
        {
            AddCheckpoint(simulation);
        }

        if (_options.RecordObservations && tick % _options.ObservationIntervalTicks == 0)
        {
            AddObservations(simulation);
        }
    }

    public ReplayDocument Finish(Match.MatchSimulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        RecordSnapshot(simulation, simulation.StoryTick);
        var outcome = simulation.Outcome switch
        {
            Match.MatchOutcome.Winner => "winner",
            Match.MatchOutcome.Draw => "draw",
            _ => "timeout"
        };
        return BuildDocument(simulation, outcome);
    }

    /// <summary>
    /// Captures the command log and state hashes up to the current tick without
    /// finishing the recording. Used as the replay prefix embedded in save games.
    /// </summary>
    public ReplayDocument Snapshot(Match.MatchSimulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        RecordSnapshot(simulation, simulation.StoryTick);
        var outcome = simulation.Outcome switch
        {
            Match.MatchOutcome.Winner => "winner",
            Match.MatchOutcome.Draw => "draw",
            _ => "ongoing"
        };
        return BuildDocument(simulation, outcome);
    }

    /// <summary>
    /// Reattaches a recorder to a simulation restored at the saved tick. Existing
    /// commands/checkpoints/observations are kept so the final replay covers the
    /// entire match across saves, and commands recorded at the saved tick before
    /// the snapshot are requeued without duplicating them in the log.
    /// </summary>
    public static ReplayRecorder Resume(
        ReplayDocument prefix,
        Match.MatchSimulation simulation,
        ReplayRecorderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(simulation);
        prefix.Validate();
        if (prefix.Metadata.FinalTick != simulation.StoryTick)
        {
            throw new FormatException(
                $"Replay prefix ends at tick {prefix.Metadata.FinalTick} but simulation is at tick {simulation.StoryTick}.");
        }

        var hash = simulation.DeterminismHash();
        if (!string.Equals(hash, prefix.Metadata.FinalHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException(
                $"Replay prefix hash {prefix.Metadata.FinalHash} does not match simulation hash {hash}.");
        }

        var setups = prefix.Players
            .OrderBy(player => player.PlayerId)
            .Select(player => player.ToPlayerSetup())
            .ToArray();
        var recorder = new ReplayRecorder(prefix.Metadata, setups, options);
        recorder._commands.AddRange(prefix.Commands);
        recorder._nextSequence = prefix.Commands.Length == 0
            ? 0
            : prefix.Commands.Max(entry => entry.Sequence) + 1;
        recorder._lastCommandTick = prefix.Commands.Length == 0
            ? -1
            : prefix.Commands[^1].Tick;
        recorder._checkpoints.AddRange(prefix.Checkpoints.OrderBy(checkpoint => checkpoint.Tick));
        foreach (var observation in prefix.Observations)
        {
            recorder._observations.Add(observation);
            recorder._observationTicks.Add(observation.Tick);
        }

        recorder._attachedSimulation = simulation;
        simulation.AttachReplayRecorder(recorder);
        if (simulation.Outcome == Match.MatchOutcome.Ongoing)
        {
            foreach (var entry in prefix.Commands.Where(entry => entry.Tick == simulation.StoryTick))
            {
                simulation.EnqueueRestoredCommand(ReplayCommandCodec.Decode(entry.Command));
            }
        }

        return recorder;
    }

    private ReplayDocument BuildDocument(Match.MatchSimulation simulation, string outcome)
    {
        var scenarioId = string.IsNullOrWhiteSpace(_metadata.ScenarioId)
            ? simulation.Scenario.Id
            : _metadata.ScenarioId;
        var scenarioName = string.IsNullOrWhiteSpace(_metadata.ScenarioName)
            ? simulation.Scenario.Name
            : _metadata.ScenarioName;
        var title = string.IsNullOrWhiteSpace(_metadata.Title)
            ? $"{scenarioName} ({_metadata.Mode})"
            : _metadata.Title;
        Dictionary<string, int>? initialLedger = _metadata.InitialLedgerFlags;
        if (initialLedger is null && simulation.InitialLedgerFlags.Count > 0)
        {
            initialLedger = simulation.InitialLedgerFlags
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        }

        Dictionary<string, string>? selectedDoctrines = _metadata.SelectedDoctrineIds;
        if (selectedDoctrines is null && simulation.DoctrineModifiers is { } doctrineSet &&
            doctrineSet.SelectedOptionIds is { Count: > 0 })
        {
            selectedDoctrines = doctrineSet.SelectedOptionIds
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        }

        Dictionary<string, float>? doctrineModifiers = _metadata.DoctrineModifiers;
        if (doctrineModifiers is null && simulation.DoctrineModifiers is { } doctrineSet2 &&
            doctrineSet2.EffectiveModifiers is { Count: > 0 })
        {
            doctrineModifiers = doctrineSet2.EffectiveModifiers
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        }

        var campaignDifficulty = _metadata.CampaignDifficulty;
        if (campaignDifficulty is null &&
            (simulation.HasV3StoryFeatures || simulation.Difficulty != Match.CampaignDifficulty.Standard))
        {
            campaignDifficulty = simulation.Difficulty.ToString().ToLowerInvariant();
        }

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
            FinalTick = simulation.StoryTick,
            FinalHash = simulation.DeterminismHash(),
            AcceptedCommands = simulation.AcceptedCommands,
            RejectedCommands = simulation.RejectedCommands,
            InitialLedgerFlags = initialLedger,
            SelectedDoctrineIds = selectedDoctrines,
            DoctrineModifiers = doctrineModifiers,
            CampaignDifficulty = campaignDifficulty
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
        var tick = simulation.StoryTick;
        if (_checkpoints.Count > 0 && _checkpoints[^1].Tick == tick)
        {
            return;
        }

        if (_checkpoints.Any(checkpoint => checkpoint.Tick == tick))
        {
            return;
        }

        _checkpoints.Add(new ReplayHashCheckpoint(tick, simulation.DeterminismHash()));
    }

    private void AddObservations(Match.MatchSimulation simulation)
    {
        var tick = simulation.StoryTick;
        if (!_observationTicks.Add(tick))
        {
            return;
        }

        foreach (var player in _players)
        {
            var observation = simulation.Observe(player.PlayerId);
            _observations.Add(ReplayObservationSnapshot.FromObservation(observation, tick));
        }
    }
}
