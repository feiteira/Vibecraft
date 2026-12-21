using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Matches;

public sealed record SkirmishParticipant(
    int PlayerId,
    string RaceId,
    int StartSlot,
    int TeamId,
    bool IsHuman = false,
    IReadOnlyList<string>? StartingUnits = null,
    int? StartingLoam = null,
    int? StartingLumen = null,
    BotDifficulty? Difficulty = null);

public sealed record SkirmishPlayerSummary(
    int PlayerId,
    string Race,
    int TeamId,
    bool IsEliminated,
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

public sealed record SkirmishResult(
    string ScenarioId,
    string Outcome,
    int? WinnerTeamId,
    int? WinnerPlayerId,
    int Ticks,
    int TickRate,
    long AcceptedCommands,
    long InvalidCommands,
    string Hash,
    IReadOnlyList<SkirmishPlayerSummary> Players,
    string? LastRejectedCommandType = null,
    int? LastRejectedCommandTick = null,
    IReadOnlyDictionary<string, int>? RejectedCommandTypes = null,
    string? LastRejectedCommandDetail = null);

public static class SkirmishRunner
{
    public static SkirmishResult RunAiOnly(
        MatchCatalog catalog,
        MatchScenario scenario,
        MovementTable table,
        MovementSettings settings,
        IReadOnlyList<SkirmishParticipant> participants,
        int maxTicks,
        bool aiFocusHuman = true)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(participants);

        if (participants.Count == 0)
        {
            throw new ArgumentException("A skirmish requires at least one participant.", nameof(participants));
        }

        if (maxTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicks), "maxTicks must be positive.");
        }

        var setups = participants
            .Select(participant => new PlayerSetup(
                participant.PlayerId,
                participant.RaceId,
                participant.StartSlot,
                participant.TeamId,
                participant.StartingUnits,
                participant.StartingLoam,
                participant.StartingLumen))
            .ToArray();
        var match = new MatchSimulation(catalog, scenario, setups, table, settings);
        var startsByPlayer = participants.ToDictionary(
            participant => participant.PlayerId,
            participant => scenario.GetStart(participant.StartSlot).Center);
        var bots = new Dictionary<int, EconomyBot>();
        var beliefs = new Dictionary<int, BeliefState>();
        var coordinators = new Dictionary<int, TeamCoordinator>();
        foreach (var teamId in participants.Select(participant => participant.TeamId).Distinct())
        {
            var teamParticipants = participants
                .Where(participant => participant.TeamId == teamId)
                .ToArray();
            var teamStarts = teamParticipants
                .Select(participant => startsByPlayer[participant.PlayerId])
                .ToArray();
            var teamStartsByPlayer = teamParticipants.ToDictionary(
                participant => participant.PlayerId,
                participant => startsByPlayer[participant.PlayerId]);
            var hostileStarts = participants
                .Where(participant => participant.TeamId != teamId)
                .ToDictionary(
                    participant => participant.PlayerId,
                    participant => startsByPlayer[participant.PlayerId]);
            coordinators.Add(teamId, new TeamCoordinator(teamStarts, hostileStarts, teamStartsByPlayer));
        }

        var human = participants.FirstOrDefault(participant => participant.IsHuman);

        foreach (var participant in participants)
        {
            var ownStart = startsByPlayer[participant.PlayerId];
            IEnumerable<SkirmishParticipant> hostileCandidates = participants.Where(other =>
                other.TeamId != participant.TeamId);
            if (aiFocusHuman && human is not null && human.TeamId != participant.TeamId)
            {
                hostileCandidates = hostileCandidates.OrderBy(other => other.PlayerId == human.PlayerId ? 0 : 1);
            }

            var target = hostileCandidates
                .OrderBy(other => Vec2.DistanceSquared(startsByPlayer[other.PlayerId], ownStart))
                .ThenBy(other => other.PlayerId)
                .FirstOrDefault();
            var hint = target is not null ? startsByPlayer[target.PlayerId] : ownStart;
            var hostileHints = participants
                .Where(other => other.TeamId != participant.TeamId)
                .Select(other => startsByPlayer[other.PlayerId])
                .ToArray();
            bots.Add(
                participant.PlayerId,
                new EconomyBot(
                    catalog,
                    scenario.Grid,
                    hint,
                    participant.Difficulty ?? BotDifficulty.Normal,
                    hostileBaseHints: hostileHints,
                    ffaOwnershipSlot: participant.StartSlot));
            beliefs.Add(participant.PlayerId, new BeliefState());
        }

        var rejectedTypes = new Dictionary<string, int>(StringComparer.Ordinal);
        while (match.Outcome == MatchOutcome.Ongoing && match.Tick < maxTicks)
        {
            foreach (var participant in participants)
            {
                var observation = match.Observe(participant.PlayerId);
                var belief = beliefs[participant.PlayerId];
                BotObservationAdapter.UpdateBelief(belief, observation);
                var context = BotObservationAdapter.CreateContext(
                    observation,
                    belief,
                    coordinators[participant.TeamId]);
                foreach (var command in bots[participant.PlayerId].Decide(context))
                {
                    match.Submit(command);
                }
            }

            var rejectedBefore = match.RejectedCommands;
            match.Step();
            if (match.RejectedCommands > rejectedBefore && match.LastRejectedCommand is not null)
            {
                var typeName = match.LastRejectedCommand.GetType().Name;
                if (match.LastRejectedCommand is BuildCommand build)
                {
                    typeName += ":" + build.BuildingTypeId + ":" + (match.LastRejectedCommandDetail ?? "unknown");
                }
                else if (match.LastRejectedCommand is TrainUnitCommand train)
                {
                    typeName += ":" + train.UnitTypeId;
                }
                else if (match.LastRejectedCommandDetail is not null)
                {
                    typeName += ":" + match.LastRejectedCommandDetail;
                }

                rejectedTypes[typeName] = rejectedTypes.TryGetValue(typeName, out var count) ? count + 1 : 1;
            }
        }

        var outcome = match.Outcome switch
        {
            MatchOutcome.Winner => "winner",
            MatchOutcome.Draw => "draw",
            _ => "timeout"
        };
        var summaries = participants
            .OrderBy(participant => participant.PlayerId)
            .Select(participant => Summarize(match, participant, catalog))
            .ToArray();

        return new SkirmishResult(
            scenario.Id,
            outcome,
            match.WinnerTeamId,
            match.WinnerId,
            match.Tick,
            catalog.TickRate,
            match.AcceptedCommands,
            match.RejectedCommands,
            match.DeterminismHash(),
            summaries,
            match.LastRejectedCommand?.GetType().Name,
            match.LastRejectedCommand is null ? null : match.LastRejectedCommandTick,
            rejectedTypes,
            match.LastRejectedCommandDetail);
    }

    private static SkirmishPlayerSummary Summarize(
        MatchSimulation match,
        SkirmishParticipant participant,
        MatchCatalog catalog)
    {
        var player = match.Players.Single(candidate => candidate.Id == participant.PlayerId);
        var workerId = catalog.GetRace(participant.RaceId).WorkerUnitId;
        var units = match.Units.Where(unit => unit.IsAlive && unit.OwnerId == participant.PlayerId).ToArray();
        return new SkirmishPlayerSummary(
            participant.PlayerId,
            participant.RaceId,
            player.TeamId,
            player.IsEliminated,
            units.Length,
            units.Count(unit => unit.TypeId == workerId),
            match.Buildings.Count(building => building.IsAlive && building.OwnerId == participant.PlayerId),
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
