using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Replays;

/// <summary>
/// Derives a lightweight event timeline from the recorded observation log.
/// The timeline drives spectator markers and optional audio cues.
/// </summary>
public static class ReplayAnalyzer
{
    public static IReadOnlyList<ReplayEvent> BuildEvents(ReplayDocument document, MatchLibrary library)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(library);
        document.Validate();
        var events = new List<ReplayEvent>();
        var metadata = document.Metadata;
        var raceNames = RaceNames(library.Catalog, document.Players.Select(player => player.RaceId));
        var scenarioName = string.IsNullOrWhiteSpace(metadata.ScenarioName)
            ? metadata.ScenarioId
            : metadata.ScenarioName;
        var startText = document.Players.Length <= 2
            ? $"{string.Join(" vs ", raceNames)} on {scenarioName}"
            : $"{document.Players.Length}-player match on {scenarioName}";
        events.Add(new ReplayEvent(0, "match_start", null, startText));

        foreach (var entry in document.Commands.OrderBy(command => command.Tick).ThenBy(command => command.Sequence))
        {
            var command = ReplayCommandCodec.Decode(entry.Command);
            var player = command.PlayerId;
            var race = RaceName(library.Catalog, player, document.Players);
            switch (command)
            {
                case Sim.Commands.CastAbilityCommand cast:
                {
                    var abilityName = library.Catalog.Abilities.TryGetValue(cast.AbilityId, out var ability)
                        ? ability.Name
                        : cast.AbilityId;
                    events.Add(new ReplayEvent(
                        entry.Tick,
                        "ability_cast",
                        player,
                        $"{race} (P{player}) cast {abilityName}",
                        cast.AbilityId));
                    break;
                }
                case Sim.Commands.ResearchUpgradeCommand research:
                {
                    var upgradeName = library.Catalog.Upgrades.TryGetValue(research.UpgradeId, out var upgrade)
                        ? upgrade.Name
                        : research.UpgradeId;
                    events.Add(new ReplayEvent(
                        entry.Tick,
                        "research_started",
                        player,
                        $"{race} (P{player}) started research {upgradeName}",
                        research.UpgradeId));
                    break;
                }
                case Sim.Commands.WarpInCommand warp:
                {
                    var unitName = library.Catalog.Units.TryGetValue(warp.UnitTypeId, out var unit)
                        ? unit.Name
                        : warp.UnitTypeId;
                    events.Add(new ReplayEvent(
                        entry.Tick,
                        "warp_in",
                        player,
                        $"{race} (P{player}) warped in {unitName}",
                        warp.UnitTypeId));
                    break;
                }
                case Sim.Commands.RevisionCommand:
                    events.Add(new ReplayEvent(entry.Tick, "revision", player, $"{race} (P{player}) invoked Revision"));
                    break;
                case Sim.Commands.SwapReadingCommand swap:
                    events.Add(new ReplayEvent(entry.Tick, "reading_swap", player, $"{race} (P{player}) swapped Reading", swap.UnitId.ToString()));
                    break;
                case Sim.Commands.AdvanceCommand advance:
                    events.Add(new ReplayEvent(entry.Tick, "advance", player, $"{race} (P{player}) used Advance", advance.BuildingId.ToString()));
                    break;
                case Sim.Commands.PlantStandardCommand:
                    events.Add(new ReplayEvent(entry.Tick, "standard_planted", player, $"{race} (P{player}) planted a Standard"));
                    break;
                case Sim.Commands.SetEdictCommand edict:
                    events.Add(new ReplayEvent(entry.Tick, "edict_changed", player, $"{race} (P{player}) set Edict {edict.EdictId}", edict.EdictId));
                    break;
                case Sim.Commands.RallyPointCommand:
                    events.Add(new ReplayEvent(entry.Tick, "rally_point", player, $"{race} (P{player}) set a rally point"));
                    break;
                case Sim.Commands.MorphUnitCommand morph:
                    events.Add(new ReplayEvent(entry.Tick, "morph_started", player, $"{race} (P{player}) started morph {morph.MorphId}", morph.MorphId));
                    break;
                case Sim.Commands.SetSuccessionCommand succession:
                    events.Add(new ReplayEvent(entry.Tick, "succession_changed", player, $"{race} (P{player}) chose {succession.BiomeId} Succession", succession.BiomeId));
                    break;
            }
        }

        var previousByPlayer = new Dictionary<int, ReplayObservationSnapshot>();
        foreach (var tickGroup in document.Observations.GroupBy(observation => observation.Tick).OrderBy(group => group.Key))
        {
            foreach (var observation in tickGroup.OrderBy(observation => observation.PlayerId))
            {
                if (!previousByPlayer.TryGetValue(observation.PlayerId, out var previous))
                {
                    previousByPlayer[observation.PlayerId] = observation;
                    continue;
                }

                var race = RaceName(library.Catalog, observation.PlayerId, document.Players);
                if (observation.BuildingCount > previous.BuildingCount)
                {
                    var gained = observation.BuildingCount - previous.BuildingCount;
                    events.Add(new ReplayEvent(
                        observation.Tick,
                        "building_constructed",
                        observation.PlayerId,
                        $"{race} (P{observation.PlayerId}) completed {gained} building{(gained == 1 ? string.Empty : "s")}"));
                }
                else if (observation.BuildingCount < previous.BuildingCount)
                {
                    var lost = previous.BuildingCount - observation.BuildingCount;
                    events.Add(new ReplayEvent(
                        observation.Tick,
                        "building_lost",
                        observation.PlayerId,
                        $"{race} (P{observation.PlayerId}) lost {lost} building{(lost == 1 ? string.Empty : "s")}"));
                }

                if ((previous.UnitCount > 0 || previous.BuildingCount > 0) &&
                    observation.UnitCount == 0 &&
                    observation.BuildingCount == 0)
                {
                    events.Add(new ReplayEvent(
                        observation.Tick,
                        "player_eliminated",
                        observation.PlayerId,
                        $"{race} (P{observation.PlayerId}) eliminated"));
                }

                previousByPlayer[observation.PlayerId] = observation;
            }
        }

        var endMessage = metadata.Outcome.ToLowerInvariant() switch
        {
            "winner" => WinnerText(library.Catalog, document, metadata),
            "draw" => "Match ended in a draw",
            _ => "Recording ended"
        };
        events.Add(new ReplayEvent(metadata.FinalTick, "match_end", metadata.WinnerPlayerId, endMessage));
        return events.OrderBy(item => item.Tick).ToArray();
    }

    private static string WinnerText(MatchCatalog catalog, ReplayDocument document, ReplayMetadata metadata)
    {
        if (metadata.WinnerTeamId is int teamId)
        {
            var teamPlayers = document.Players.Where(player => player.TeamId == teamId).ToArray();
            if (teamPlayers.Length > 0)
            {
                var names = teamPlayers
                    .OrderBy(player => player.PlayerId)
                    .Select(player => $"{catalog.GetRace(player.RaceId).Name} (P{player.PlayerId})")
                    .ToArray();
                return $"{string.Join(" + ", names)} wins";
            }
        }

        if (metadata.WinnerPlayerId is int playerId)
        {
            var player = document.Players.FirstOrDefault(candidate => candidate.PlayerId == playerId);
            if (player is not null)
            {
                return $"{catalog.GetRace(player.RaceId).Name} (P{playerId}) wins";
            }
        }

        return "Match ended with a winner";
    }

    private static string[] RaceNames(MatchCatalog catalog, IEnumerable<string> raceIds) =>
        raceIds.Distinct().Select(raceId => catalog.GetRace(raceId).Name).ToArray();

    private static string RaceName(MatchCatalog catalog, int playerId, IEnumerable<ReplayPlayerSetup> players)
    {
        var player = players.FirstOrDefault(candidate => candidate.PlayerId == playerId);
        return player is null ? $"Player {playerId}" : catalog.GetRace(player.RaceId).Name;
    }
}
