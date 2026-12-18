using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Saves;

public sealed record RestoredMatch(
    SaveGameDocument Document,
    MatchSimulation Simulation,
    CampaignMissionState? CampaignState,
    ReplayRecorder Recorder);

/// <summary>
/// Captures and restores mid-match save games. Saves embed a deterministic
/// replay prefix; restoring replays that prefix to the saved tick, verifies its
/// hashes/observations, and resumes recording for the continuation.
/// </summary>
public static class SaveGameService
{
    public static SaveGameDocument Capture(
        ReplayRecorder recorder,
        MatchSimulation simulation,
        IEnumerable<SaveParticipant> participants,
        int? humanPlayerId = null,
        string? savedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(participants);
        var participantArray = participants.ToArray();
        if (participantArray.Length == 0)
        {
            throw new ArgumentException("A save needs at least one participant.", nameof(participants));
        }

        var prefix = recorder.Snapshot(simulation);
        var metadata = new SaveMetadata
        {
            Title = prefix.Metadata.Title,
            Mode = prefix.Metadata.Mode,
            ScenarioId = prefix.Metadata.ScenarioId,
            ScenarioName = prefix.Metadata.ScenarioName,
            Difficulty = prefix.Metadata.Difficulty,
            CampaignMissionId = prefix.Metadata.CampaignMissionId,
            Sandbox = prefix.Metadata.Sandbox || simulation.IsSandbox,
            Tick = simulation.Tick,
            TickRate = simulation.Catalog.TickRate,
            DeterminismHash = prefix.Metadata.FinalHash,
            AcceptedCommands = simulation.AcceptedCommands,
            RejectedCommands = simulation.RejectedCommands,
            SavedAtUtc = string.IsNullOrWhiteSpace(savedAtUtc)
                ? DateTime.UtcNow.ToString("O")
                : savedAtUtc,
            HumanPlayerId = humanPlayerId
        };
        var document = new SaveGameDocument
        {
            Metadata = metadata,
            Participants = participantArray,
            Replay = prefix
        };
        document.Validate();
        return document;
    }

    public static RestoredMatch Restore(
        SaveGameDocument document,
        MatchLibrary library,
        MovementTable table,
        MovementSettings settings,
        CampaignCatalog? campaignCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        document.Validate();
        if (!string.IsNullOrWhiteSpace(document.Metadata.CampaignMissionId) && campaignCatalog is null)
        {
            throw new FormatException(
                $"Save references campaign mission '{document.Metadata.CampaignMissionId}' but no campaign catalog was provided.");
        }

        ReplayPlayer player;
        try
        {
            player = new ReplayPlayer(document.Replay, library, table, settings, campaignCatalog);
        }
        catch (FormatException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            throw new FormatException($"Save replay history is invalid: {exception.Message}", exception);
        }

        player.Seek(document.Metadata.Tick);
        if (player.CurrentTick != document.Metadata.Tick)
        {
            throw new FormatException(
                $"Save ended at tick {player.CurrentTick} before saved tick {document.Metadata.Tick}.");
        }

        if (player.CheckpointMismatches > 0 || player.ObservationMismatches > 0)
        {
            var detail = player.MismatchMessages.FirstOrDefault() ?? "state hash mismatch";
            throw new FormatException($"Save verification failed: {detail}");
        }

        var hash = player.Simulation.DeterminismHash();
        if (!string.Equals(hash, document.Metadata.DeterminismHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException(
                $"Save verification failed: expected hash {document.Metadata.DeterminismHash}, got {hash}.");
        }

        if (!string.IsNullOrWhiteSpace(document.Metadata.CampaignMissionId) && player.CampaignState is null)
        {
            throw new FormatException(
                $"Save campaign mission '{document.Metadata.CampaignMissionId}' could not be restored.");
        }

        var recorder = ReplayRecorder.Resume(document.Replay, player.Simulation);
        return new RestoredMatch(document, player.Simulation, player.CampaignState, recorder);
    }
}
