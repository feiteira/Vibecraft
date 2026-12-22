namespace Vibecraft.Sim.Replays;

public static class ReplayFormat
{
    public const string FormatName = "vibecraft-replay";
    public const int Version = 1;
    public const string GameVersion = "0.2.2";
    public const string FileExtension = ".vcreplay";
}

/// <summary>Top-level match metadata stored in a replay file.</summary>
public sealed record ReplayMetadata
{
    public string Format { get; init; } = ReplayFormat.FormatName;
    public int FormatVersion { get; init; } = ReplayFormat.Version;
    public string GameVersion { get; init; } = ReplayFormat.GameVersion;
    public string Title { get; init; } = string.Empty;
    public string Mode { get; init; } = "skirmish";
    public string ScenarioId { get; init; } = string.Empty;
    public string ScenarioName { get; init; } = string.Empty;
    public int TickRate { get; init; } = 20;
    public bool Sandbox { get; init; }
    public string Difficulty { get; init; } = "normal";
    public string? CampaignMissionId { get; init; }
    public string? RecordedAtUtc { get; init; }
    public string Outcome { get; init; } = "ongoing";
    public int? WinnerPlayerId { get; init; }
    public int? WinnerTeamId { get; init; }
    public int FinalTick { get; init; }
    public string FinalHash { get; init; } = string.Empty;
    public long AcceptedCommands { get; init; }
    public long RejectedCommands { get; init; }
    public Dictionary<string, int>? InitialLedgerFlags { get; init; }
    public Dictionary<string, string>? SelectedDoctrineIds { get; init; }
    public Dictionary<string, float>? DoctrineModifiers { get; init; }
    public string? CampaignDifficulty { get; init; }
}

/// <summary>Serializable form of a player setup needed to rebuild a match.</summary>
public sealed record ReplayPlayerSetup(
    int PlayerId,
    string RaceId,
    int StartSlot,
    int TeamId,
    string[]? StartingUnits = null,
    int? StartingLoam = null,
    int? StartingLumen = null)
{
    public static ReplayPlayerSetup FromPlayerSetup(Match.PlayerSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new ReplayPlayerSetup(
            setup.PlayerId,
            setup.RaceId,
            setup.StartSlot,
            setup.TeamId < 0 ? setup.PlayerId : setup.TeamId,
            setup.StartingUnits?.ToArray(),
            setup.StartingLoam,
            setup.StartingLumen);
    }

    public Match.PlayerSetup ToPlayerSetup() =>
        new(PlayerId, RaceId, StartSlot, TeamId, StartingUnits, StartingLoam, StartingLumen);
}

/// <summary>Lossless JSON DTO for every PlayerCommand type.</summary>
public sealed class ReplayCommandDto
{
    public string Kind { get; set; } = string.Empty;
    public int PlayerId { get; set; }
    public int[]? UnitIds { get; set; }
    public int[]? PassengerUnitIds { get; set; }
    public int? TargetId { get; set; }
    public int? NodeId { get; set; }
    public int? BuildingId { get; set; }
    public int? UnitId { get; set; }
    public int? CasterUnitId { get; set; }
    public int? TransportUnitId { get; set; }
    public int? TargetEntityId { get; set; }
    public string? BuildingTypeId { get; set; }
    public string? AddonId { get; set; }
    public string? AbilityId { get; set; }
    public string? UpgradeId { get; set; }
    public string? MorphId { get; set; }
    public string? UnitTypeId { get; set; }
    public string? EdictId { get; set; }
    public string? BiomeId { get; set; }
    public string? OptionId { get; set; }
    public string? SequenceId { get; set; }
    public string? StorySequenceId { get; set; }
    public string? StoryOptionId { get; set; }
    public float? X { get; set; }
    public float? Y { get; set; }
    public int? Loam { get; set; }
    public int? Lumen { get; set; }
}

public sealed record ReplayCommandEntry(int Tick, int Sequence, ReplayCommandDto Command);

public sealed record ReplayHashCheckpoint(int Tick, string Hash);

/// <summary>
/// Sampled per-player observation stored in the replay log. It is compact enough
/// for long 9-slot matches while still verifying what each player could see.
/// </summary>
public sealed record ReplayObservationSnapshot(
    int Tick,
    int PlayerId,
    int Loam,
    int Lumen,
    int SupplyUsed,
    int SupplyCap,
    int UnitCount,
    int BuildingCount,
    int VisibleEnemyCount,
    int VisibleEnemyUnits,
    int VisibleEnemyBuildings,
    int Biomass,
    int SeedCharges,
    int Insight,
    int AdvanceDebtLoam,
    int AdvanceDebtLumen)
{
    public static ReplayObservationSnapshot FromObservation(
        Match.MatchObservation observation,
        int? tickOverride = null)
    {
        ArgumentNullException.ThrowIfNull(observation);
        var economy = observation.Economy;
        return new ReplayObservationSnapshot(
            tickOverride ?? observation.Tick,
            observation.PlayerId,
            economy.Loam,
            economy.Lumen,
            economy.SupplyUsed,
            economy.SupplyCap,
            observation.OwnUnits.Count,
            observation.OwnBuildings.Count,
            observation.VisibleEnemies.Count,
            observation.VisibleEnemies.Count(enemy => !enemy.IsBuilding),
            observation.VisibleEnemies.Count(enemy => enemy.IsBuilding),
            economy.Biomass,
            economy.SeedCharges,
            economy.Insight,
            economy.AdvanceDebtLoam,
            economy.AdvanceDebtLumen);
    }
}

public sealed record ReplayDocument
{
    public ReplayMetadata Metadata { get; init; } = new();
    public ReplayPlayerSetup[] Players { get; init; } = Array.Empty<ReplayPlayerSetup>();
    public ReplayCommandEntry[] Commands { get; init; } = Array.Empty<ReplayCommandEntry>();
    public ReplayHashCheckpoint[] Checkpoints { get; init; } = Array.Empty<ReplayHashCheckpoint>();
    public ReplayObservationSnapshot[] Observations { get; init; } = Array.Empty<ReplayObservationSnapshot>();

    public void Validate()
    {
        var metadata = Metadata ?? throw new FormatException("Replay metadata is missing.");
        if (!string.Equals(metadata.Format, ReplayFormat.FormatName, StringComparison.Ordinal))
        {
            throw new FormatException($"Unsupported replay format '{metadata.Format}'.");
        }

        if (metadata.FormatVersion != ReplayFormat.Version)
        {
            throw new FormatException(
                $"Unsupported replay format version {metadata.FormatVersion}; expected {ReplayFormat.Version}.");
        }

        if (string.IsNullOrWhiteSpace(metadata.ScenarioId))
        {
            throw new FormatException("Replay metadata is missing scenarioId.");
        }

        if (metadata.TickRate <= 0)
        {
            throw new FormatException("Replay tickRate must be positive.");
        }

        if (metadata.FinalTick < 0)
        {
            throw new FormatException("Replay finalTick must not be negative.");
        }

        if (string.IsNullOrWhiteSpace(metadata.FinalHash))
        {
            throw new FormatException("Replay metadata is missing finalHash.");
        }

        if (Players is null || Players.Length == 0)
        {
            throw new FormatException("Replay has no players.");
        }

        var playerIds = new HashSet<int>();
        var startSlots = new HashSet<int>();
        foreach (var player in Players)
        {
            if (player is null)
            {
                throw new FormatException("Replay contains a null player entry.");
            }

            if (player.PlayerId < 0)
            {
                throw new FormatException("Replay player ids must be non-negative.");
            }

            if (!playerIds.Add(player.PlayerId))
            {
                throw new FormatException($"Replay has duplicate player id {player.PlayerId}.");
            }

            if (!startSlots.Add(player.StartSlot))
            {
                throw new FormatException($"Replay has duplicate start slot {player.StartSlot}.");
            }

            if (string.IsNullOrWhiteSpace(player.RaceId))
            {
                throw new FormatException($"Replay player {player.PlayerId} is missing raceId.");
            }

            if (player.StartingLoam < 0 || player.StartingLumen < 0)
            {
                throw new FormatException($"Replay player {player.PlayerId} has negative starting resources.");
            }
        }

        if (Commands is null)
        {
            throw new FormatException("Replay commands are missing.");
        }

        var lastTick = -1;
        var lastSequence = -1;
        foreach (var entry in Commands)
        {
            if (entry is null || entry.Command is null)
            {
                throw new FormatException("Replay contains a null command entry.");
            }

            if (entry.Tick < 0 || entry.Tick < lastTick)
            {
                throw new FormatException("Replay commands must have non-negative, non-decreasing ticks.");
            }

            if (entry.Sequence <= lastSequence)
            {
                throw new FormatException("Replay command sequence numbers must be strictly increasing.");
            }

            lastTick = entry.Tick;
            lastSequence = entry.Sequence;
            if (entry.Tick > metadata.FinalTick)
            {
                throw new FormatException($"Replay command at tick {entry.Tick} is after finalTick {metadata.FinalTick}.");
            }

            var command = ReplayCommandCodec.Decode(entry.Command);
            if (!playerIds.Contains(command.PlayerId))
            {
                throw new FormatException(
                    $"Replay command #{entry.Sequence} references unknown player {command.PlayerId}.");
            }
        }

        if (Checkpoints is null || Checkpoints.Length == 0)
        {
            throw new FormatException("Replay has no hash checkpoints.");
        }

        var checkpointTicks = new HashSet<int>();
        var lastCheckpointTick = -1;
        foreach (var checkpoint in Checkpoints)
        {
            if (checkpoint is null || string.IsNullOrWhiteSpace(checkpoint.Hash))
            {
                throw new FormatException("Replay contains an invalid hash checkpoint.");
            }

            if (checkpoint.Tick < 0 || checkpoint.Tick < lastCheckpointTick)
            {
                throw new FormatException("Replay checkpoints must have non-negative, non-decreasing ticks.");
            }

            if (!checkpointTicks.Add(checkpoint.Tick))
            {
                throw new FormatException($"Replay has duplicate checkpoint at tick {checkpoint.Tick}.");
            }

            if (checkpoint.Tick > metadata.FinalTick)
            {
                throw new FormatException(
                    $"Replay checkpoint at tick {checkpoint.Tick} is after finalTick {metadata.FinalTick}.");
            }

            lastCheckpointTick = checkpoint.Tick;
        }

        if (!checkpointTicks.Contains(metadata.FinalTick))
        {
            throw new FormatException("Replay is missing its final-tick checkpoint.");
        }

        if (Observations is null)
        {
            throw new FormatException("Replay observations are missing.");
        }

        var lastObservationTick = -1;
        foreach (var observation in Observations)
        {
            if (observation is null)
            {
                throw new FormatException("Replay contains a null observation entry.");
            }

            if (observation.Tick < 0 || observation.Tick < lastObservationTick)
            {
                throw new FormatException("Replay observations must have non-negative, non-decreasing ticks.");
            }

            if (observation.Tick > metadata.FinalTick)
            {
                throw new FormatException(
                    $"Replay observation at tick {observation.Tick} is after finalTick {metadata.FinalTick}.");
            }

            if (!playerIds.Contains(observation.PlayerId))
            {
                throw new FormatException(
                    $"Replay observation references unknown player {observation.PlayerId}.");
            }

            lastObservationTick = observation.Tick;
        }
    }
}

public sealed record ReplayRecorderOptions(
    int CheckpointIntervalTicks = 100,
    int ObservationIntervalTicks = 20,
    bool RecordObservations = true)
{
    public void Validate()
    {
        if (CheckpointIntervalTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(CheckpointIntervalTicks), "Checkpoint interval must be positive.");
        }

        if (ObservationIntervalTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ObservationIntervalTicks), "Observation interval must be positive.");
        }
    }
}

public sealed record ReplayVerificationResult(
    bool Ok,
    string ActualHash,
    string ExpectedHash,
    int Ticks,
    int ExpectedTicks,
    string Outcome,
    int CheckpointsChecked,
    int CheckpointMismatches,
    int ObservationSamplesChecked,
    int ObservationMismatches,
    string Message);

public sealed record ReplayEvent(int Tick, string Kind, int? PlayerId, string Message, string? Detail = null);

/// <summary>Optional sink attached to MatchSimulation to record commands and post-step state.</summary>
public interface IReplayRecorder
{
    void RecordCommand(int tick, Commands.PlayerCommand command);

    void OnTickCompleted(Match.MatchSimulation simulation);
}
