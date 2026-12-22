using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Matches;

public sealed record CampaignPlaytestObjectiveResult(
    string Id,
    string Kind,
    bool Primary,
    bool Completed,
    int Progress,
    int Goal,
    string? Status);

public sealed record CampaignPlaytestResult(
    string MissionId,
    string Name,
    string RaceId,
    string EnemyRace,
    string Difficulty,
    int EnemyAiCount,
    string Outcome,
    bool Victory,
    bool Defeat,
    string? ResolvedOutcomeId,
    int Ticks,
    int TickRate,
    long AcceptedCommands,
    long InvalidCommands,
    string Hash,
    IReadOnlyList<CampaignPlaytestObjectiveResult> Objectives,
    int PlayerUnits,
    int PlayerWorkers,
    int PlayerBuildings,
    int EnemyUnits,
    int EnemyBuildings,
    string? LastRejectedCommandType,
    string? LastRejectedCommandDetail,
    int? LastRejectedCommandTick,
    IReadOnlyDictionary<string, int>? RejectedCommandTypes);

public sealed record CampaignPlaytestSummary(
    int Missions,
    int Victories,
    int Defeats,
    int MatchEnded,
    int Timeouts,
    long InvalidCommands,
    int MinimumTicks,
    int AverageTicksRounded,
    int MaximumTicks,
    string AggregateHash,
    IReadOnlyList<CampaignPlaytestResult> Results)
{
    public bool AllCompleted => Missions > 0 && Victories == Missions && InvalidCommands == 0;
}

public static class CampaignPlaytestRunner
{
    public static CampaignPlaytestSummary RunAll(
        MatchLibrary library,
        CampaignCatalog campaignCatalog,
        MovementTable table,
        MovementSettings settings,
        int maxTicks,
        string? missionId = null,
        bool pursueBonus = false,
        Action<string>? trace = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(campaignCatalog);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        if (maxTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicks), "maxTicks must be positive.");
        }

        var missions = string.IsNullOrWhiteSpace(missionId)
            ? campaignCatalog.Missions
            : campaignCatalog.Missions
                .Where(mission => string.Equals(mission.Id, missionId, StringComparison.Ordinal))
                .ToArray();
        if (missions.Count == 0)
        {
            throw new ArgumentException($"Unknown campaign mission '{missionId}'.", nameof(missionId));
        }

        var results = new List<CampaignPlaytestResult>(missions.Count);
        var victories = 0;
        var defeats = 0;
        var matchEnded = 0;
        var timeouts = 0;
        long invalidCommands = 0;
        var minTicks = int.MaxValue;
        var maxTicksObserved = 0;
        long totalTicks = 0;

        // Deterministic FNV-1a aggregate over mission results.
        var aggregate = 14695981039346656037UL;
        void AddInt(int value)
        {
            unchecked
            {
                for (var shift = 0; shift < 32; shift += 8)
                {
                    aggregate ^= (byte)(value >> shift);
                    aggregate *= 1099511628211UL;
                }
            }
        }

        void AddString(string? value)
        {
            foreach (var character in value ?? string.Empty)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        foreach (var mission in missions)
        {
            var result = RunMission(library, mission, table, settings, maxTicks, pursueBonus, trace);
            results.Add(result);
            invalidCommands += result.InvalidCommands;
            minTicks = Math.Min(minTicks, result.Ticks);
            maxTicksObserved = Math.Max(maxTicksObserved, result.Ticks);
            totalTicks += result.Ticks;
            switch (result.Outcome)
            {
                case "victory":
                    victories++;
                    break;
                case "defeat":
                    defeats++;
                    break;
                case "match-ended":
                    matchEnded++;
                    break;
                default:
                    timeouts++;
                    break;
            }

            AddString(result.MissionId);
            AddString(result.Outcome);
            AddString(result.ResolvedOutcomeId);
            AddInt(result.Ticks);
            AddInt((int)Math.Min(int.MaxValue, result.InvalidCommands));
            AddString(result.Hash);
        }

        return new CampaignPlaytestSummary(
            missions.Count,
            victories,
            defeats,
            matchEnded,
            timeouts,
            invalidCommands,
            missions.Count == 0 ? 0 : minTicks,
            missions.Count == 0 ? 0 : (int)Math.Round(totalTicks / (double)missions.Count),
            maxTicksObserved,
            aggregate.ToString("x16"),
            results);
    }

    public static CampaignPlaytestResult RunMission(
        MatchLibrary library,
        CampaignMissionDefinition mission,
        MovementTable table,
        MovementSettings settings,
        int maxTicks,
        bool pursueBonus = false,
        Action<string>? trace = null,
        CampaignDifficulty difficulty = CampaignDifficulty.Standard,
        IReadOnlyDictionary<string, int>? ledgerFlags = null,
        CuratorsTrialSet? trials = null,
        CampaignDoctrineModifierSet? doctrines = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(settings);
        if (maxTicks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicks), "maxTicks must be positive.");
        }

        var catalog = library.Catalog;
        var scenario = library.GetScenario(mission.ScenarioId);
        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(
            catalog,
            scenario,
            setups,
            table,
            settings,
            campaignDifficulty: difficulty,
            doctrines: doctrines,
            initialLedgerFlags: ledgerFlags,
            launchMode: "campaign",
            activeTrials: trials);
        var alliedPlayerIds = match.Players
            .Where(player => player.TeamId == match.Players.OrderBy(candidate => candidate.Id).First().TeamId)
            .Select(player => player.Id)
            .OrderBy(id => id)
            .ToArray();
        var state = new CampaignMissionState(mission, match, humanPlayerId: 0, alliedPlayerIds: alliedPlayerIds);
        var startsByPlayer = setups.ToDictionary(
            setup => setup.PlayerId,
            setup => ResolveStartPoint(scenario, setup.StartSlot));

        var enemyDifficulty = mission.AiDifficulty switch
        {
            "easy" => BotDifficulty.Easy,
            "hard" => BotDifficulty.Hard,
            _ => BotDifficulty.Normal
        };
        var playerStart = startsByPlayer[0];
        var coordinators = new Dictionary<int, TeamCoordinator>();
        foreach (var teamId in match.Players.Select(player => player.TeamId).Distinct().OrderBy(id => id))
        {
            var teamPlayers = match.Players
                .Where(player => player.TeamId == teamId)
                .ToArray();
            var teamStarts = teamPlayers
                .Select(player => startsByPlayer[player.Id])
                .ToArray();
            var teamStartsByPlayer = teamPlayers.ToDictionary(
                player => player.Id,
                player => startsByPlayer[player.Id]);
            var hostileStarts = match.Players
                .Where(player => player.TeamId != teamId)
                .ToDictionary(player => player.Id, player => startsByPlayer[player.Id]);
            coordinators[teamId] = new TeamCoordinator(teamStarts, hostileStarts, teamStartsByPlayer);
        }

        var useStoryObjectives = match.ObjectiveTracker is not null &&
                                 (scenario.Objectives.Count > 0 || scenario.Story is not null);
        var humanTeamId = match.Players.OrderBy(player => player.Id).First().TeamId;
        var playerBotDifficulty = BotDifficulty.Normal;
        var campaignBots = new Dictionary<int, CampaignBot>
        {
            [0] = new CampaignBot(
                catalog,
                scenario,
                mission,
                playerBotDifficulty,
                pursueBonus,
                playerId: 0)
        };
        var enemyBots = new Dictionary<int, EconomyBot>();
        foreach (var setup in setups.Where(setup => setup.PlayerId != 0))
        {
            var matchPlayer = match.Players.First(player => player.Id == setup.PlayerId);
            if (matchPlayer.TeamId == humanTeamId)
            {
                campaignBots[setup.PlayerId] = new CampaignBot(
                    catalog,
                    scenario,
                    mission,
                    playerBotDifficulty,
                    pursueBonus,
                    playerId: setup.PlayerId);
                continue;
            }

            enemyBots[setup.PlayerId] = new EconomyBot(
                catalog,
                scenario.Grid,
                playerStart,
                enemyDifficulty,
                hostileBaseHints: new[] { playerStart },
                enableFocusFire: false,
                enableRetreat: false,
                enableAbilities: false,
                enableOpeningTemplates: false,
                enableResearch: false);
        }

        var beliefs = setups.ToDictionary(setup => setup.PlayerId, _ => new BeliefState());
        var rejectedTypes = new Dictionary<string, int>(StringComparer.Ordinal);
        while (!state.IsDecided && match.Outcome == MatchOutcome.Ongoing && match.Tick < maxTicks)
        {
            if (match.StoryDirector.ActiveChoice is { Options.Count: > 0 } activeChoice)
            {
                match.Submit(new ChooseStoryOptionCommand(0, activeChoice.Options[0].Id));
            }

            foreach (var player in match.Players.OrderBy(player => player.Id))
            {
                var observation = match.Observe(player.Id);
                var belief = beliefs[player.Id];
                BotObservationAdapter.UpdateBelief(belief, observation);
                var context = BotObservationAdapter.CreateContext(
                    observation,
                    belief,
                    coordinators[player.TeamId]);
                IReadOnlyList<PlayerCommand> commands;
                if (campaignBots.TryGetValue(player.Id, out var campaignBot))
                {
                    commands = useStoryObjectives
                        ? campaignBot.Decide(context, observation.StoryObservation)
                        : campaignBot.Decide(context, state);
                }
                else
                {
                    commands = enemyBots[player.Id].Decide(context);
                }

                foreach (var command in commands)
                {
                    match.Submit(command);
                }
            }

            if (trace is not null && match.Tick % 200 == 0)
            {
                var pPlayer = match.Players.First(player => player.Id == 0);
                var playerWorkerId = catalog.GetRace(mission.RaceId).WorkerUnitId;
                var playerWorkerCount = match.Units.Count(unit =>
                    unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == playerWorkerId);
                var playerBuildingsList = match.Buildings
                    .Where(building => building.IsAlive && building.OwnerId == 0)
                    .GroupBy(building => building.TypeId.Split('.')[1])
                    .OrderBy(group => group.Key, StringComparer.Ordinal)
                    .Select(group => $"{group.Key}x{group.Count()}");
                var incompleteBuildings = string.Join(",", match.Buildings
                    .Where(building => building.IsAlive && building.OwnerId == 0 && !building.IsComplete)
                    .Select(building => $"{building.TypeId}@{building.Position}:{building.BuildProgressTicks}/{building.BuildTicksRequired}:a{building.ActiveAssistWorkers}:i{building.InitChannelTicksRemaining}:p{building.IsPowerStalled}"));
                var builderInfo = string.Join(",", match.Observe(0).OwnUnits
                    .Where(unit => unit.BuildTargetBuildingId is not null)
                    .Select(unit => $"{unit.UnitTypeId}#{unit.UnitId}@{unit.Position}->{unit.BuildTargetBuildingId}"));
                trace(
                    $"campaign-trace id={mission.Id} tick={match.Tick} " +
                    $"player[units={match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 0)},workers={playerWorkerCount}," +
                    $"buildings={match.Buildings.Count(building => building.IsAlive && building.OwnerId == 0)},wip={incompleteBuildings},builders={builderInfo}] " +
                    $"econ[loam={pPlayer.Loam},lumen={pPlayer.Lumen},supply={match.GetSupplyUsed(0)}/{match.GetSupplyCap(0)}] " +
                    $"pBld=[{string.Join(",", playerBuildingsList)}] " +
                    $"enemy[units={match.Units.Count(unit => unit.IsAlive && unit.OwnerId != 0)}," +
                    $"buildings={match.Buildings.Count(building => building.IsAlive && building.OwnerId != 0)}] " +
                    $"enemyBld=[{string.Join(",", match.Buildings.Where(building => building.IsAlive && building.OwnerId != 0).Select(building => $"{building.TypeId}@{building.Position}"))}] " +
                    $"objectives=[{string.Join(",", state.Objectives.Select(objective => $"{objective.Definition.Id}:{(objective.Completed ? 1 : 0)}:{objective.Progress}/{objective.Goal}"))}]");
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

        var outcome = state.IsVictory
            ? "victory"
            : state.IsDefeat
                ? "defeat"
                : match.Outcome != MatchOutcome.Ongoing
                    ? "match-ended"
                    : "timeout";
        var workerId = catalog.GetRace(mission.RaceId).WorkerUnitId;
        var playerUnits = match.Units.Where(unit => unit.IsAlive && unit.OwnerId == 0).ToArray();
        var enemyUnits = match.Units.Count(unit => unit.IsAlive && unit.OwnerId != 0);
        var objectives = state.Objectives
            .Select(objective => new CampaignPlaytestObjectiveResult(
                objective.Definition.Id,
                objective.Definition.Kind.ToString(),
                objective.Definition.Primary,
                objective.Completed,
                objective.Progress,
                objective.Goal,
                objective.Status))
            .ToArray();

        return new CampaignPlaytestResult(
            mission.Id,
            mission.Name,
            mission.RaceId,
            mission.EnemyRace,
            mission.AiDifficulty,
            mission.EnemyAiCount,
            outcome,
            state.IsVictory,
            state.IsDefeat,
            state.ResolvedOutcome?.Id,
            match.Tick,
            catalog.TickRate,
            match.AcceptedCommands,
            match.RejectedCommands,
            match.DeterminismHash(),
            objectives,
            playerUnits.Length,
            playerUnits.Count(unit => unit.TypeId == workerId),
            match.Buildings.Count(building => building.IsAlive && building.OwnerId == 0),
            enemyUnits,
            match.Buildings.Count(building => building.IsAlive && building.OwnerId != 0),
            match.LastRejectedCommand?.GetType().Name,
            match.LastRejectedCommandDetail,
            match.LastRejectedCommand is null ? null : match.LastRejectedCommandTick,
            rejectedTypes.Count == 0
                ? null
                : rejectedTypes.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
    }

    private static Vec2 ResolveStartPoint(MatchScenario scenario, int slot)
    {
        var start = scenario.Starts.FirstOrDefault(candidate => candidate.Slot == slot);
        if (start is not null)
        {
            return start.Center;
        }

        var ownedUnits = scenario.PreplacedUnits
            .Where(unit => unit.OwnerSlot == slot)
            .OrderBy(unit => unit.Id, StringComparer.Ordinal)
            .ToArray();
        if (ownedUnits.Length > 0)
        {
            return new Vec2(
                ownedUnits.Average(unit => unit.Position.X),
                ownedUnits.Average(unit => unit.Position.Y));
        }

        var ownedBuildings = scenario.PreplacedBuildings
            .Where(building => building.OwnerSlot == slot)
            .OrderBy(building => building.Id, StringComparer.Ordinal)
            .ToArray();
        if (ownedBuildings.Length > 0)
        {
            return new Vec2(
                ownedBuildings.Average(building => building.Position.X),
                ownedBuildings.Average(building => building.Position.Y));
        }

        if (scenario.Starts.Count > 0)
        {
            return scenario.Starts.OrderBy(candidate => candidate.Slot).First().Center;
        }

        var anyUnit = scenario.PreplacedUnits.OrderBy(unit => unit.Id, StringComparer.Ordinal).FirstOrDefault();
        if (anyUnit is not null)
        {
            return anyUnit.Position;
        }

        return new Vec2(scenario.Grid.Width * 0.5f, scenario.Grid.Height * 0.5f);
    }

}
