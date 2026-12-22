using Vibecraft.Sim.Match;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Sim.Saves;

public static class SaveFormat
{
    public const string FormatName = "vibecraft-save";
    public const int Version = 1;
    public const string GameVersion = ReplayFormat.GameVersion;
    public const string FileExtension = ".vcsave";
}

/// <summary>Top-level metadata stored in a mid-match save game.</summary>
public sealed record SaveMetadata
{
    public string Format { get; init; } = SaveFormat.FormatName;
    public int FormatVersion { get; init; } = SaveFormat.Version;
    public string GameVersion { get; init; } = SaveFormat.GameVersion;
    public string Title { get; init; } = string.Empty;
    public string Mode { get; init; } = "skirmish";
    public string ScenarioId { get; init; } = string.Empty;
    public string ScenarioName { get; init; } = string.Empty;
    public string Difficulty { get; init; } = "normal";
    public string? CampaignMissionId { get; init; }
    public bool Sandbox { get; init; }
    public int Tick { get; init; }
    public int TickRate { get; init; } = 20;
    public string DeterminismHash { get; init; } = string.Empty;
    public long AcceptedCommands { get; init; }
    public long RejectedCommands { get; init; }
    public string SavedAtUtc { get; init; } = string.Empty;
    public int? HumanPlayerId { get; init; }
    public Dictionary<string, int>? InitialLedgerFlags { get; init; }
    public Dictionary<string, string>? SelectedDoctrineIds { get; init; }
    public Dictionary<string, float>? DoctrineModifiers { get; init; }
    public string? CampaignDifficulty { get; init; }
}

/// <summary>
/// Player setup plus client/controller metadata needed to recreate bots when a
/// save is restored. The authoritative simulation setup still lives in Replay.
/// </summary>
public sealed record SaveParticipant(
    int PlayerId,
    string RaceId,
    int StartSlot,
    int TeamId,
    bool IsHuman = false,
    string? Difficulty = null,
    string[]? StartingUnits = null,
    int? StartingLoam = null,
    int? StartingLumen = null)
{
    public static SaveParticipant FromPlayerSetup(
        PlayerSetup setup,
        bool isHuman = false,
        string? difficulty = null)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new SaveParticipant(
            setup.PlayerId,
            setup.RaceId,
            setup.StartSlot,
            setup.TeamId < 0 ? setup.PlayerId : setup.TeamId,
            isHuman,
            difficulty,
            setup.StartingUnits?.ToArray(),
            setup.StartingLoam,
            setup.StartingLumen);
    }

    public PlayerSetup ToPlayerSetup() =>
        new(PlayerId, RaceId, StartSlot, TeamId, StartingUnits, StartingLoam, StartingLumen);
}

/// <summary>
/// Complete save game: setup metadata plus the deterministic command-log prefix
/// up to the saved tick. Restoring replays the prefix to reproduce the exact
/// simulation state without storing a dense world snapshot.
/// </summary>
public sealed class SaveGameDocument
{
    public SaveMetadata Metadata { get; init; } = new();
    public SaveParticipant[] Participants { get; init; } = Array.Empty<SaveParticipant>();
    public ReplayDocument Replay { get; init; } = new();
    public StoryDirectorSaveState? StoryState { get; init; }

    public void Validate()
    {
        var metadata = Metadata ?? throw new FormatException("Save metadata is missing.");
        if (!string.Equals(metadata.Format, SaveFormat.FormatName, StringComparison.Ordinal))
        {
            throw new FormatException($"Unsupported save format '{metadata.Format}'.");
        }

        if (metadata.FormatVersion != SaveFormat.Version)
        {
            throw new FormatException(
                $"Unsupported save format version {metadata.FormatVersion}; expected {SaveFormat.Version}.");
        }

        if (string.IsNullOrWhiteSpace(metadata.GameVersion))
        {
            throw new FormatException("Save metadata is missing gameVersion.");
        }

        if (string.IsNullOrWhiteSpace(metadata.Mode))
        {
            throw new FormatException("Save metadata is missing mode.");
        }

        if (string.IsNullOrWhiteSpace(metadata.ScenarioId))
        {
            throw new FormatException("Save metadata is missing scenarioId.");
        }

        if (metadata.Tick < 0)
        {
            throw new FormatException("Save tick must not be negative.");
        }

        if (metadata.TickRate <= 0)
        {
            throw new FormatException("Save tickRate must be positive.");
        }

        if (metadata.AcceptedCommands < 0 || metadata.RejectedCommands < 0)
        {
            throw new FormatException("Save command counters must not be negative.");
        }

        if (string.IsNullOrWhiteSpace(metadata.DeterminismHash))
        {
            throw new FormatException("Save metadata is missing determinismHash.");
        }

        if (string.IsNullOrWhiteSpace(metadata.SavedAtUtc))
        {
            throw new FormatException("Save metadata is missing savedAtUtc.");
        }

        if (Participants is null || Participants.Length == 0)
        {
            throw new FormatException("Save has no players.");
        }

        var participantIds = new HashSet<int>();
        var startSlots = new HashSet<int>();
        foreach (var participant in Participants)
        {
            if (participant is null)
            {
                throw new FormatException("Save contains a null participant entry.");
            }

            if (participant.PlayerId < 0)
            {
                throw new FormatException("Save player ids must be non-negative.");
            }

            if (!participantIds.Add(participant.PlayerId))
            {
                throw new FormatException($"Save has duplicate player id {participant.PlayerId}.");
            }

            if (participant.StartSlot < 0)
            {
                throw new FormatException($"Save player {participant.PlayerId} has a negative start slot.");
            }

            if (!startSlots.Add(participant.StartSlot))
            {
                throw new FormatException($"Save has duplicate start slot {participant.StartSlot}.");
            }

            if (string.IsNullOrWhiteSpace(participant.RaceId))
            {
                throw new FormatException($"Save player {participant.PlayerId} is missing raceId.");
            }

            if (participant.StartingLoam < 0 || participant.StartingLumen < 0)
            {
                throw new FormatException($"Save player {participant.PlayerId} has negative starting resources.");
            }

            if (!string.IsNullOrWhiteSpace(participant.Difficulty) &&
                !string.Equals(participant.Difficulty, "easy", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(participant.Difficulty, "normal", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(participant.Difficulty, "hard", StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException(
                    $"Save player {participant.PlayerId} has invalid difficulty '{participant.Difficulty}'.");
            }
        }

        if (metadata.HumanPlayerId is int humanPlayerId && !participantIds.Contains(humanPlayerId))
        {
            throw new FormatException($"Save humanPlayerId {humanPlayerId} is not a participant.");
        }

        var replay = Replay ?? throw new FormatException("Save replay history is missing.");
        replay.Validate();
        var replayMetadata = replay.Metadata;
        if (!string.Equals(replayMetadata.ScenarioId, metadata.ScenarioId, StringComparison.Ordinal))
        {
            throw new FormatException("Save scenarioId does not match its replay history.");
        }

        if (!string.Equals(replayMetadata.CampaignMissionId, metadata.CampaignMissionId, StringComparison.Ordinal))
        {
            throw new FormatException("Save campaignMissionId does not match its replay history.");
        }

        if (replayMetadata.TickRate != metadata.TickRate)
        {
            throw new FormatException("Save tickRate does not match its replay history.");
        }

        if (replayMetadata.FinalTick != metadata.Tick)
        {
            throw new FormatException(
                $"Save tick {metadata.Tick} does not match replay history tick {replayMetadata.FinalTick}.");
        }

        if (!string.Equals(replayMetadata.FinalHash, metadata.DeterminismHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("Save hash does not match its replay history.");
        }

        if (replayMetadata.AcceptedCommands != metadata.AcceptedCommands ||
            replayMetadata.RejectedCommands != metadata.RejectedCommands)
        {
            throw new FormatException("Save command counters do not match its replay history.");
        }

        if (replay.Players is null || replay.Players.Length != Participants.Length)
        {
            throw new FormatException("Save participants do not match its replay history players.");
        }

        var replayPlayers = replay.Players.ToDictionary(player => player.PlayerId);
        foreach (var participant in Participants)
        {
            if (!replayPlayers.TryGetValue(participant.PlayerId, out var replayPlayer))
            {
                throw new FormatException(
                    $"Save participant {participant.PlayerId} is missing from its replay history.");
            }

            if (!string.Equals(replayPlayer.RaceId, participant.RaceId, StringComparison.Ordinal) ||
                replayPlayer.StartSlot != participant.StartSlot ||
                replayPlayer.TeamId != participant.TeamId ||
                replayPlayer.StartingLoam != participant.StartingLoam ||
                replayPlayer.StartingLumen != participant.StartingLumen ||
                !(replayPlayer.StartingUnits ?? Array.Empty<string>())
                    .SequenceEqual(participant.StartingUnits ?? Array.Empty<string>(), StringComparer.Ordinal))
            {
                throw new FormatException(
                    $"Save participant {participant.PlayerId} setup does not match its replay history.");
            }
        }
    }
}
