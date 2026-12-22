using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>Immutable unit snapshot consumed by <see cref="ObjectiveTracker"/>.</summary>
public sealed record ObjectiveUnitSnapshot(
    int UnitId,
    int OwnerId,
    string TypeId,
    Vec2 Position,
    int Hp,
    int MaxHp,
    string? Tag = null,
    bool IsHero = false,
    bool IsEscort = false,
    bool IsEcho = false,
    bool IsAlive = true,
    bool Invulnerable = false,
    bool IsBoss = false);

/// <summary>Immutable building snapshot consumed by <see cref="ObjectiveTracker"/>.</summary>
public sealed record ObjectiveBuildingSnapshot(
    int BuildingId,
    int OwnerId,
    string TypeId,
    Vec2 Position,
    int Hp,
    int MaxHp,
    string? Tag = null,
    bool IsComplete = true,
    bool IsAlive = true,
    BuildingRole? Role = null);

/// <summary>
/// Host abstraction letting both <see cref="MatchSimulation"/> and campaign/editor
/// playtest hosts drive a shared deterministic <see cref="ObjectiveTracker"/>.
/// </summary>
public interface IObjectiveWorldView
{
    int CurrentTick { get; }

    int HumanPlayerId { get; }

    IReadOnlyList<int> AlliedPlayerIds { get; }

    IReadOnlyList<int> HostilePlayerIds { get; }

    IReadOnlyList<ObjectiveUnitSnapshot> Units { get; }

    IReadOnlyList<ObjectiveBuildingSnapshot> Buildings { get; }

    IReadOnlyList<MapAreaDefinition> Areas { get; }

    int HostileUnitLosses { get; }

    bool ArePlayersHostile(int playerA, int playerB);

    int GetVariable(string name);

    int GetUnitsTrained(int playerId, string? unitTypeId);

    int GetBuildingsCompleted(int playerId, string? buildingTypeId);

    bool HasUpgrade(int playerId, string upgradeId);

    bool IsUpgradePending(int playerId, string upgradeId);
}

/// <summary>Mutable snapshot world useful for tests, editor playtests and synthetic hosts.</summary>
public sealed class MutableObjectiveWorldView : IObjectiveWorldView
{
    private readonly Dictionary<string, int> _variables = new(StringComparer.Ordinal);
    private readonly Dictionary<int, int> _totalUnitsTrained = new();
    private readonly Dictionary<(int PlayerId, string TypeId), int> _unitsTrainedByType = new();
    private readonly Dictionary<int, int> _totalBuildingsCompleted = new();
    private readonly Dictionary<(int PlayerId, string TypeId), int> _buildingsCompletedByType = new();
    private readonly Dictionary<(int PlayerId, string UpgradeId), bool> _upgrades = new();
    private readonly Dictionary<(int PlayerId, string UpgradeId), bool> _pendingUpgrades = new();

    public int CurrentTick { get; set; }

    public int HumanPlayerId { get; set; }

    public List<int> AlliedPlayerIdList { get; } = new();

    public List<int> HostilePlayerIdList { get; } = new();

    public List<ObjectiveUnitSnapshot> UnitList { get; } = new();

    public List<ObjectiveBuildingSnapshot> BuildingList { get; } = new();

    public List<MapAreaDefinition> AreaList { get; } = new();

    public int HostileLosses { get; set; }

    public IReadOnlyList<int> AlliedPlayerIds => AlliedPlayerIdList;

    public IReadOnlyList<int> HostilePlayerIds => HostilePlayerIdList;

    public IReadOnlyList<ObjectiveUnitSnapshot> Units => UnitList;

    public IReadOnlyList<ObjectiveBuildingSnapshot> Buildings => BuildingList;

    public IReadOnlyList<MapAreaDefinition> Areas => AreaList;

    public int HostileUnitLosses => HostileLosses;

    public IReadOnlyDictionary<string, int> Variables => _variables;

    public bool ArePlayersHostile(int playerA, int playerB) =>
        playerA != playerB &&
        (HostilePlayerIdList.Contains(playerB) || HostilePlayerIdList.Contains(playerA));

    public int GetVariable(string name) =>
        _variables.TryGetValue(name, out var value) ? value : 0;

    public void SetVariable(string name, int value) => _variables[name] = value;

    public void AddVariable(string name, int delta) =>
        _variables[name] = GetVariable(name) + delta;

    public int GetUnitsTrained(int playerId, string? unitTypeId)
    {
        if (!string.IsNullOrEmpty(unitTypeId) &&
            _unitsTrainedByType.TryGetValue((playerId, unitTypeId), out var byType))
        {
            return byType;
        }

        return _totalUnitsTrained.TryGetValue(playerId, out var total) ? total : 0;
    }

    public int GetBuildingsCompleted(int playerId, string? buildingTypeId)
    {
        if (!string.IsNullOrEmpty(buildingTypeId) &&
            _buildingsCompletedByType.TryGetValue((playerId, buildingTypeId), out var byType))
        {
            return byType;
        }

        return _totalBuildingsCompleted.TryGetValue(playerId, out var total) ? total : 0;
    }

    public bool HasUpgrade(int playerId, string upgradeId) =>
        _upgrades.TryGetValue((playerId, upgradeId), out var has) && has;

    public bool IsUpgradePending(int playerId, string upgradeId) =>
        _pendingUpgrades.TryGetValue((playerId, upgradeId), out var pending) && pending;

    public void RecordUnitTrained(int playerId, string? unitTypeId = null, int count = 1)
    {
        _totalUnitsTrained[playerId] = (_totalUnitsTrained.TryGetValue(playerId, out var total) ? total : 0) + count;
        if (!string.IsNullOrEmpty(unitTypeId))
        {
            var key = (playerId, unitTypeId);
            _unitsTrainedByType[key] = (_unitsTrainedByType.TryGetValue(key, out var byType) ? byType : 0) + count;
        }
    }

    public void RecordBuildingCompleted(int playerId, string? buildingTypeId = null, int count = 1)
    {
        _totalBuildingsCompleted[playerId] =
            (_totalBuildingsCompleted.TryGetValue(playerId, out var total) ? total : 0) + count;
        if (!string.IsNullOrEmpty(buildingTypeId))
        {
            var key = (playerId, buildingTypeId);
            _buildingsCompletedByType[key] =
                (_buildingsCompletedByType.TryGetValue(key, out var byType) ? byType : 0) + count;
        }
    }

    public void RecordUpgrade(int playerId, string upgradeId, bool pending = false)
    {
        if (pending)
        {
            _pendingUpgrades[(playerId, upgradeId)] = true;
        }
        else
        {
            _pendingUpgrades[(playerId, upgradeId)] = false;
            _upgrades[(playerId, upgradeId)] = true;
        }
    }

    public ObjectiveUnitSnapshot? FindUnit(int unitId) =>
        UnitList.FirstOrDefault(unit => unit.UnitId == unitId);
}

/// <summary>Live host adapter over the existing deterministic <see cref="MatchSimulation"/>.</summary>
public sealed class MatchSimulationObjectiveWorldView : IObjectiveWorldView
{
    private readonly MatchSimulation _match;
    private readonly HashSet<int> _seenUnitIds = new();
    private readonly HashSet<int> _seenBuildingIds = new();
    private readonly HashSet<int> _seenCompletedBuildingIds = new();
    private readonly HashSet<int> _announcedCompletedBuildingIds = new();
    private readonly Dictionary<(int PlayerId, string TypeId), int> _unitsTrainedByType = new();
    private readonly Dictionary<(int PlayerId, string TypeId), int> _buildingsCompletedByType = new();
    private readonly Dictionary<int, int> _lastUnitsTrained = new();
    private bool _initialized;
    private readonly HashSet<int> _hostileAliveIds = new();
    private int _hostileTrackedDeaths;

    public MatchSimulationObjectiveWorldView(MatchSimulation match)
    {
        _match = match ?? throw new ArgumentNullException(nameof(match));
    }

    public MatchSimulation Match => _match;

    private void EnsureFresh(bool isUnitQuery = false, int trackedPlayerId = -1, string? trackedType = null)
    {
        if (!_initialized)
        {
            _initialized = true;
            foreach (var unit in _match.Units)
            {
                if (unit.IsAlive)
                {
                    _seenUnitIds.Add(unit.Id);
                }
            }

            foreach (var building in _match.Buildings)
            {
                if (building.IsAlive)
                {
                    _seenBuildingIds.Add(building.Id);
                    if (building.IsComplete)
                    {
                        _seenCompletedBuildingIds.Add(building.Id);
                        _announcedCompletedBuildingIds.Add(building.Id);
                    }
                }
            }

            foreach (var player in _match.Players)
            {
                _lastUnitsTrained[player.Id] = player.UnitsTrained;
            }

            foreach (var unit in _match.Units)
            {
                if (unit.IsAlive && AreHostileToHuman(unit.OwnerId))
                {
                    _hostileAliveIds.Add(unit.Id);
                }
            }

            return;
        }

        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var isNew = _seenUnitIds.Add(unit.Id);
            if (isNew && !unit.IsEcho)
            {
                if (!_seenCompletedBuildingIds.Contains(-1))
                {
                    // No-op guard; training attribution happens below.
                }

                AddCounter(_unitsTrainedByType, (unit.OwnerId, unit.TypeId));
            }

            if (isNew && AreHostileToHuman(unit.OwnerId))
            {
                _hostileAliveIds.Add(unit.Id);
            }
        }

        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive)
            {
                continue;
            }

            _seenBuildingIds.Add(building.Id);
            if (building.IsComplete)
            {
                _seenCompletedBuildingIds.Add(building.Id);
                if (_announcedCompletedBuildingIds.Add(building.Id))
                {
                    AddCounter(_buildingsCompletedByType, (building.OwnerId, building.TypeId));
                }
            }
        }

        foreach (var player in _match.Players)
        {
            if (_lastUnitsTrained.TryGetValue(player.Id, out var previous))
            {
                _lastUnitsTrained[player.Id] = player.UnitsTrained;
                if (player.UnitsTrained < previous)
                {
                    _lastUnitsTrained[player.Id] = player.UnitsTrained;
                }
            }
            else
            {
                _lastUnitsTrained[player.Id] = player.UnitsTrained;
            }
        }

        if (isUnitQuery && trackedPlayerId >= 0 && !string.IsNullOrEmpty(trackedType))
        {
            // Counter was already incremented when the new unit id appeared.
        }

        _hostileTrackedDeaths = _match.Players
            .Where(player => player.Id != HumanPlayerId && _match.ArePlayersHostile(HumanPlayerId, player.Id))
            .Sum(player => player.UnitsLost);
    }

    private static void AddCounter(Dictionary<(int PlayerId, string TypeId), int> counters, (int PlayerId, string TypeId) key)
    {
        counters[key] = (counters.TryGetValue(key, out var value) ? value : 0) + 1;
    }

    private bool AreHostileToHuman(int ownerId) =>
        ownerId != HumanPlayerId && _match.ArePlayersHostile(HumanPlayerId, ownerId);

    public int CurrentTick => _match.Tick;

    public int HumanPlayerId { get; set; }

    public IReadOnlyList<int> AlliedPlayerIds
    {
        get
        {
            if (!_match.Players.Any(player => player.Id == HumanPlayerId))
            {
                return Array.Empty<int>();
            }

            return _match.GetAlliedPlayerIds(HumanPlayerId);
        }
    }

    public IReadOnlyList<int> HostilePlayerIds =>
        _match.Players
            .Where(player => player.Id != HumanPlayerId && _match.ArePlayersHostile(HumanPlayerId, player.Id))
            .Select(player => player.Id)
            .OrderBy(id => id)
            .ToArray();

    public IReadOnlyList<ObjectiveUnitSnapshot> Units
    {
        get
        {
            EnsureFresh();
            var result = new List<ObjectiveUnitSnapshot>(_match.Units.Count);
            foreach (var unit in _match.Units)
            {
                if (!unit.IsAlive)
                {
                    continue;
                }

                result.Add(new ObjectiveUnitSnapshot(
                    unit.Id,
                    unit.OwnerId,
                    unit.TypeId,
                    unit.Body.Position,
                    unit.Hp,
                    unit.MaxHp,
                    unit.Tag,
                    IsHero: unit.StoryRole is StoryUnitRole.Hero or StoryUnitRole.Guest,
                    IsEscort: unit.StoryRole == StoryUnitRole.Escort,
                    unit.IsEcho,
                    unit.IsAlive,
                    Invulnerable: _match.IsUnitInvulnerable(unit),
                    IsBoss: unit.StoryRole == StoryUnitRole.Boss));
            }

            return result;
        }
    }

    public IReadOnlyList<ObjectiveBuildingSnapshot> Buildings
    {
        get
        {
            EnsureFresh();
            var result = new List<ObjectiveBuildingSnapshot>(_match.Buildings.Count);
            foreach (var building in _match.Buildings)
            {
                if (!building.IsAlive)
                {
                    continue;
                }

                result.Add(new ObjectiveBuildingSnapshot(
                    building.Id,
                    building.OwnerId,
                    building.TypeId,
                    building.Position,
                    building.Hp,
                    building.MaxHp,
                    building.Tag,
                    building.IsComplete,
                    building.IsAlive,
                    building.Definition.Role));
            }

            return result;
        }
    }

    public IReadOnlyList<MapAreaDefinition> Areas => _match.Scenario.Areas;

    public int HostileUnitLosses
    {
        get
        {
            var losses = _match.Players
                .Where(player => player.Id != HumanPlayerId && _match.ArePlayersHostile(HumanPlayerId, player.Id))
                .Sum(player => player.UnitsLost);
            return Math.Max(losses, _hostileTrackedDeaths);
        }
    }

    public bool ArePlayersHostile(int playerA, int playerB) => _match.ArePlayersHostile(playerA, playerB);

    public int GetVariable(string name)
    {
        if (_match.TriggerRuntime is { } runtime && runtime.Variables.TryGetValue(name, out var value))
        {
            return value;
        }

        return 0;
    }

    public int GetUnitsTrained(int playerId, string? unitTypeId)
    {
        EnsureFresh();
        if (!string.IsNullOrEmpty(unitTypeId) &&
            _unitsTrainedByType.TryGetValue((playerId, unitTypeId), out var byType))
        {
            return byType;
        }

        if (!string.IsNullOrEmpty(unitTypeId))
        {
            return 0;
        }

        var player = _match.Players.FirstOrDefault(candidate => candidate.Id == playerId);
        return player?.UnitsTrained ?? 0;
    }

    public int GetBuildingsCompleted(int playerId, string? buildingTypeId)
    {
        EnsureFresh();
        if (!string.IsNullOrEmpty(buildingTypeId) &&
            _buildingsCompletedByType.TryGetValue((playerId, buildingTypeId), out var byType))
        {
            return byType;
        }

        if (!string.IsNullOrEmpty(buildingTypeId))
        {
            return 0;
        }

        var player = _match.Players.FirstOrDefault(candidate => candidate.Id == playerId);
        return player?.BuildingsCompleted ?? 0;
    }

    public bool HasUpgrade(int playerId, string upgradeId) => _match.HasUpgrade(playerId, upgradeId);

    public bool IsUpgradePending(int playerId, string upgradeId) => _match.IsUpgradePending(playerId, upgradeId);
}

/// <summary>
/// Deterministic shared objective evaluator supporting all 13 story objective
/// kinds, staged requirements, capture contention/decay, mastery tracking,
/// declaration-order outcomes and Ledger flag grants.
/// </summary>
public sealed class ObjectiveTracker
{
    private sealed class ObjectiveRuntime
    {
        public ObjectiveRuntime(StoryObjectiveDefinition definition)
        {
            Definition = definition;
            State = definition.RequirementIds.Count == 0
                ? StoryObjectiveState.Active
                : StoryObjectiveState.Locked;
        }

        public StoryObjectiveDefinition Definition { get; }

        public StoryObjectiveState State { get; set; }

        public int Progress { get; set; }

        public int Goal { get; set; }

        public string? Status { get; set; }

        public int ActivatedTick { get; set; } = -1;

        public bool IsProduceKind => Definition.Kind == StoryObjectiveKind.ProduceEntity;

        public int CompletedTick { get; set; } = -1;

        public int FailedTick { get; set; } = -1;

        public int Baseline { get; set; }

        public bool BaselineCaptured { get; set; } = true;

        public HashSet<int> AssignedUnitIds { get; } = new();

        public HashSet<int> SeenIds { get; } = new();

        public HashSet<int> AliveTrackedIds { get; } = new();

        public int Counter { get; set; }

        public bool SawEnoughTargets { get; set; }

        public int DefendProgress { get; set; }
    }

    private readonly List<ObjectiveRuntime> _states = new();
    private readonly Dictionary<string, ObjectiveRuntime> _byId = new(StringComparer.Ordinal);
    private readonly List<StoryObjectiveDefinition> _definitions = new();
    private readonly IReadOnlyList<StoryOutcomeDefinition> _outcomes;
    private readonly StoryMasteryDefinition? _mastery;
    private readonly int? _parTicks;
    private readonly int _humanPlayerId;
    private readonly IReadOnlyList<int> _alliedPlayerIds;
    private readonly Dictionary<string, int> _variables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ledgerFlags = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _grantedLedgerFlags = new(StringComparer.Ordinal);
    private readonly List<StoryLedgerWrite> _ledgerWrites = new();
    private readonly HashSet<int> _seenHeroEscortIds = new();
    private readonly HashSet<int> _liveHeroEscortIds = new();
    private List<StoryObjectiveProgress> _snapshot = new();
    private MatchSimulationObjectiveWorldView? _matchWorld;
    private MatchSimulation? _matchWorldOwner;
    private int? _firstTick;
    private int _lastTick;
    private bool _heroEscortLoss;
    private bool _victory;
    private bool _defeat;
    private int? _completionTick;
    private StoryOutcomeDefinition? _resolvedOutcome;
    private bool _outcomeResolved;
    private bool _forceDefeat;

    public ObjectiveTracker(
        IReadOnlyList<StoryObjectiveDefinition> definitions,
        IReadOnlyList<StoryOutcomeDefinition>? outcomes = null,
        StoryMasteryDefinition? mastery = null,
        int? parTicks = null,
        int humanPlayerId = 0,
        IReadOnlyList<int>? alliedPlayerIds = null)
        : this(definitions, outcomes, mastery, parTicks, humanPlayerId, alliedPlayerIds, story: null)
    {
    }

    public ObjectiveTracker(
        IReadOnlyList<StoryObjectiveDefinition> definitions,
        int humanPlayer,
        IReadOnlyList<int>? allied = null)
        : this(definitions, null, null, null, humanPlayer, allied, story: null)
    {
    }

    public ObjectiveTracker(
        StoryMissionDefinition story,
        IReadOnlyList<StoryObjectiveDefinition> definitions,
        StoryMasteryDefinition? mastery = null,
        int? parTicks = null,
        int humanPlayerId = 0,
        IReadOnlyList<int>? alliedPlayerIds = null)
        : this(
            definitions,
            story?.Outcomes,
            mastery ?? story?.Mastery,
            parTicks ?? story?.ParTicks ?? story?.Mastery?.ParTicks,
            humanPlayerId,
            alliedPlayerIds,
            story)
    {
    }

    private ObjectiveTracker(
        IReadOnlyList<StoryObjectiveDefinition> definitions,
        IReadOnlyList<StoryOutcomeDefinition>? outcomes,
        StoryMasteryDefinition? mastery,
        int? parTicks,
        int humanPlayerId,
        IReadOnlyList<int>? alliedPlayerIds,
        StoryMissionDefinition? story)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        _definitions.AddRange(definitions);
        _outcomes = outcomes ?? story?.OutcomeList ?? Array.Empty<StoryOutcomeDefinition>();
        _mastery = mastery ?? story?.Mastery;
        _parTicks = parTicks ?? _mastery?.ParTicks ?? story?.ParTicks;
        _humanPlayerId = humanPlayerId;
        _alliedPlayerIds = alliedPlayerIds is { Count: > 0 }
            ? alliedPlayerIds.Distinct().OrderBy(id => id).ToArray()
            : new[] { humanPlayerId };

        foreach (var definition in _definitions)
        {
            var runtime = new ObjectiveRuntime(definition)
            {
                BaselineCaptured = definition.RequirementIds.Count == 0
            };
            _states.Add(runtime);
            _byId[definition.Id] = runtime;
        }

        RefreshSnapshot();
    }

    public IReadOnlyList<StoryObjectiveDefinition> Definitions => _definitions;

    public IReadOnlyList<StoryObjectiveProgress> Objectives => _snapshot;

    public IReadOnlyList<StoryOutcomeDefinition> Outcomes => _outcomes;

    public bool IsVictory => _victory;

    public bool IsDefeat => _defeat;

    public bool IsDecided => _victory || _defeat;

    public StoryOutcomeDefinition? ResolvedOutcome => _resolvedOutcome;

    public StoryOutcomeDefinition? Outcome => _resolvedOutcome;

    public IReadOnlyDictionary<string, int> GrantedFlags => _grantedLedgerFlags;

    public IReadOnlyDictionary<string, int> LedgerFlags => _ledgerFlags;

    public IReadOnlyDictionary<string, int> GrantedLedgerFlags => _grantedLedgerFlags;

    public IReadOnlyList<StoryLedgerWrite> LedgerWrites => _ledgerWrites;

    public IReadOnlyDictionary<string, int> Variables => _variables;

    public int? ParTicks => _parTicks;

    public int? CompletionTick => _completionTick;

    public int? BestTicks => _completionTick;

    public bool IsUnbroken => !_heroEscortLoss && UnbrokenObjectiveSatisfied();

    public bool IsSwiftDraft =>
        _completionTick.HasValue &&
        _parTicks is > 0 &&
        _completionTick.Value <= _parTicks.Value;

    public bool IsIdeal =>
        _victory &&
        IsUnbroken &&
        _states.Where(state => state.Definition.Primary).All(state => state.State == StoryObjectiveState.Completed) &&
        (_mastery?.IdealRequiresAllBonus != true ||
         _states.Where(state => !state.Definition.Primary).All(state => state.State == StoryObjectiveState.Completed));

    public MissionMasteryRecord Mastery => new(
        Ideal: IsIdeal,
        Unbroken: IsUnbroken,
        SwiftDraft: IsSwiftDraft,
        BestTicks: BestTicks);

    public MissionMasteryRecord MasteryStatus => Mastery;

    public static StoryObjectiveDefinition FromCampaignObjective(CampaignObjectiveDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var kind = Enum.TryParse<StoryObjectiveKind>(definition.Kind.ToString(), out var parsed)
            ? parsed
            : StoryObjectiveKind.DestroyEnemyHeadquarters;
        return new StoryObjectiveDefinition(
            definition.Id,
            definition.Description,
            kind,
            definition.Primary,
            definition.TargetTicks,
            definition.TargetCount,
            definition.UnitTypeId,
            TargetTag: definition.TargetTag,
            RegionCenter: definition.RegionCenter,
            RegionRadius: definition.RegionRadius,
            Requires: string.IsNullOrWhiteSpace(definition.RequiresObjectiveId)
                ? null
                : new[] { definition.RequiresObjectiveId! },
            FailOnLoss: definition.FailOnLoss,
            RequireBothPlayers: definition.RequireBothPlayers,
            AssignedPlayerSlot: definition.AssignedPlayerSlot);
    }

    public static ObjectiveTracker FromCampaignMission(
        CampaignMissionDefinition mission,
        int humanPlayerId = 0,
        IReadOnlyList<int>? alliedPlayerIds = null)
    {
        ArgumentNullException.ThrowIfNull(mission);
        var definitions = mission.Objectives.Select(FromCampaignObjective).ToArray();
        var outcomes = mission.MissionOutcomes
            .Select(outcome => new StoryOutcomeDefinition(
                outcome.Id,
                outcome.Name,
                outcome.Description,
                outcome.RequiresObjectiveIds,
                outcome.NextMissionId,
                outcome.GrantLedgerFlags))
            .ToArray();
        return new ObjectiveTracker(
            definitions,
            outcomes.Length == 0 ? null : outcomes,
            mastery: null,
            parTicks: null,
            humanPlayerId,
            alliedPlayerIds);
    }

    public void Update(MatchSimulation match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (!ReferenceEquals(_matchWorldOwner, match) || _matchWorld is null)
        {
            _matchWorldOwner = match;
            _matchWorld = new MatchSimulationObjectiveWorldView(match) { HumanPlayerId = _humanPlayerId };
        }

        Update(_matchWorld);
    }

    public void Update(IObjectiveWorldView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_defeat || _victory)
        {
            return;
        }

        _lastTick = world.CurrentTick;
        _firstTick ??= world.CurrentTick;

        TrackHeroEscortLosses(world);
        UnlockStagedObjectives(world);

        foreach (var state in _states)
        {
            if (state.State == StoryObjectiveState.Locked)
            {
                UnlockStagedObjectives(world);
            }

            if (state.State is not (StoryObjectiveState.Active or StoryObjectiveState.Locked))
            {
                continue;
            }

            if (state.State == StoryObjectiveState.Locked)
            {
                state.Goal = ComputeGoal(state.Definition);
                state.Status = LockedStatus(state);
                continue;
            }

            if (state.ActivatedTick < 0)
            {
                state.ActivatedTick = world.CurrentTick;
            }

            EvaluateObjective(state, world);
        }

        UpdateMissionState(world.CurrentTick);
        RefreshSnapshot();
    }

    public void Step(IObjectiveWorldView world) => Update(world);

    public void Step(MatchSimulation match) => Update(match);

    public void Evaluate(IObjectiveWorldView world) => Update(world);

    public void Evaluate(MatchSimulation match) => Update(match);

    private static string LockedStatus(ObjectiveRuntime state)
    {
        var missing = state.Definition.RequirementIds
            .Where(id => id.Length > 0)
            .ToArray();
        return missing.Length == 0
            ? "Locked"
            : $"Locked - complete {string.Join(", ", missing.Select(id => $"'{id}'"))} first";
    }

    private void UnlockStagedObjectives(IObjectiveWorldView world)
    {
        foreach (var state in _states)
        {
            if (state.State != StoryObjectiveState.Locked)
            {
                continue;
            }

            var requirements = state.Definition.RequirementIds;
            if (requirements.Count == 0)
            {
                state.State = StoryObjectiveState.Active;
                state.ActivatedTick = world.CurrentTick;
                continue;
            }

            var satisfied = true;
            foreach (var requirementId in requirements)
            {
                if (!_byId.TryGetValue(requirementId, out var required) ||
                    required.State != StoryObjectiveState.Completed)
                {
                    satisfied = false;
                    break;
                }
            }

            if (satisfied)
            {
                state.State = StoryObjectiveState.Active;
                state.ActivatedTick = world.CurrentTick;
                state.Goal = ComputeGoal(state.Definition);
                state.Status = null;
                if (state.IsProduceKind)
                {
                    if (state.ActivatedTick > (_firstTick ?? world.CurrentTick))
                    {
                        state.Baseline = CurrentProduceCount(state.Definition, world);
                    }

                    state.BaselineCaptured = true;
                }
            }
        }
    }

    private void EvaluateObjective(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        switch (definition.Kind)
        {
            case StoryObjectiveKind.DestroyEnemyHeadquarters:
                EvaluateDestroyHeadquarters(state, world);
                break;
            case StoryObjectiveKind.DestroyAllEnemyBuildings:
                EvaluateDestroyAllBuildings(state, world);
                break;
            case StoryObjectiveKind.SurviveTicks:
                EvaluateSurviveTicks(state, world);
                break;
            case StoryObjectiveKind.KillEnemyUnits:
                EvaluateKillEnemyUnits(state, world);
                break;
            case StoryObjectiveKind.Escort:
                EvaluateEscort(state, world);
                break;
            case StoryObjectiveKind.Capture:
                EvaluateCapture(state, world);
                break;
            case StoryObjectiveKind.Boss:
                EvaluateBoss(state, world);
                break;
            case StoryObjectiveKind.DestroyTaggedBuildings:
                EvaluateDestroyTaggedBuildings(state, world);
                break;
            case StoryObjectiveKind.DefendTaggedBuildings:
                EvaluateDefendTaggedBuildings(state, world);
                break;
            case StoryObjectiveKind.ReachArea:
                EvaluateReachArea(state, world);
                break;
            case StoryObjectiveKind.ProtectTaggedUnits:
                EvaluateProtectTaggedUnits(state, world);
                break;
            case StoryObjectiveKind.ProduceEntity:
                EvaluateProduceEntity(state, world);
                break;
            case StoryObjectiveKind.CustomCounter:
                EvaluateCustomCounter(state, world);
                break;
            default:
                state.Goal = 1;
                state.Status = "Unsupported objective kind";
                break;
        }
    }

    private void EvaluateDestroyHeadquarters(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        state.Goal = 0;
        var hasHostileHq = world.Buildings.Any(building =>
            building.IsAlive &&
            IsHostile(world, building.OwnerId) &&
            IsHeadquarters(building));
        if (hasHostileHq)
        {
            state.Status = "Destroy enemy headquarters";
            return;
        }

        Complete(state, world.CurrentTick);
        state.Status = null;
    }

    private static bool IsHeadquarters(ObjectiveBuildingSnapshot building)
    {
        if (building.Role is BuildingRole role)
        {
            return role == BuildingRole.Headquarters;
        }

        return building.TypeId.Contains("headquarter", StringComparison.OrdinalIgnoreCase) ||
               building.TypeId.Equals("hq", StringComparison.OrdinalIgnoreCase) ||
               building.TypeId.Contains(".hq", StringComparison.OrdinalIgnoreCase) ||
               building.TypeId.Contains("_hq", StringComparison.OrdinalIgnoreCase);
    }

    private void EvaluateDestroyAllBuildings(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        state.Goal = 0;
        var hasHostileBuilding = world.Buildings.Any(building =>
            building.IsAlive && IsHostile(world, building.OwnerId));
        if (hasHostileBuilding)
        {
            state.Status = "Destroy all enemy structures";
            return;
        }

        Complete(state, world.CurrentTick);
        state.Status = null;
    }

    private void EvaluateSurviveTicks(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var target = Math.Max(1, state.Definition.TargetTicks);
        state.Goal = target;
        var activated = state.ActivatedTick >= 0 ? state.ActivatedTick : world.CurrentTick;
        var elapsed = Math.Max(0, world.CurrentTick - activated);
        state.Progress = Math.Min(target, elapsed);
        state.Status = $"{state.Progress}/{target} ticks";
        if (elapsed >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateKillEnemyUnits(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var target = Math.Max(1, state.Definition.TargetCount);
        state.Goal = target;

        var aliveHostile = new HashSet<int>();
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive || !IsHostile(world, unit.OwnerId))
            {
                continue;
            }

            aliveHostile.Add(unit.UnitId);
            if (state.SeenIds.Add(unit.UnitId))
            {
                state.AliveTrackedIds.Add(unit.UnitId);
            }
        }

        var killed = Math.Max(0, world.HostileUnitLosses);
        foreach (var trackedId in state.AliveTrackedIds.ToArray())
        {
            if (!aliveHostile.Contains(trackedId))
            {
                state.AliveTrackedIds.Remove(trackedId);
                killed = Math.Max(killed, state.SeenIds.Count - state.AliveTrackedIds.Count);
            }
        }

        var trackedKills = state.SeenIds.Count - state.AliveTrackedIds.Count;
        // Prefer host-tracked losses when available, but never undercount local disappearances.
        var totalKills = Math.Max(killed, Math.Max(0, trackedKills));
        state.Progress = Math.Min(target, totalKills);
        state.Status = $"{state.Progress}/{target} kills";
        if (totalKills >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateEscort(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        if (!TryResolveRegion(definition, world, out var center, out var radius))
        {
            state.Goal = Math.Max(1, definition.TargetCount);
            state.Status = "Invalid escort region";
            return;
        }

        var area = FindArea(definition, world);

        var targetCount = Math.Max(1, definition.TargetCount);
        state.Goal = targetCount;

        if (state.AssignedUnitIds.Count < targetCount)
        {
            var candidates = world.Units
                .Where(unit =>
                    unit.IsAlive &&
                    !unit.IsEcho &&
                    IsAllied(world, unit.OwnerId) &&
                    MatchesAssignedSlot(definition, unit.OwnerId) &&
                    (string.IsNullOrWhiteSpace(definition.UnitTypeId) || unit.TypeId == definition.UnitTypeId) &&
                    (string.IsNullOrWhiteSpace(definition.TargetTag) ||
                     string.Equals(unit.Tag, definition.TargetTag, StringComparison.Ordinal)) &&
                    !state.AssignedUnitIds.Contains(unit.UnitId))
                .OrderBy(unit => unit.UnitId)
                .Take(targetCount - state.AssignedUnitIds.Count)
                .ToArray();
            foreach (var candidate in candidates)
            {
                state.AssignedUnitIds.Add(candidate.UnitId);
            }
        }

        var aliveIds = new HashSet<int>(world.Units.Where(unit => unit.IsAlive).Select(unit => unit.UnitId));
        var aliveAssigned = state.AssignedUnitIds.Where(aliveIds.Contains).ToArray();
        var arrived = 0;
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive || !state.AssignedUnitIds.Contains(unit.UnitId))
            {
                continue;
            }

            if (PointInRegion(area, center, radius, unit.Position))
            {
                arrived++;
            }
        }

        var aliveCount = aliveAssigned.Length;
        if (state.AssignedUnitIds.Count > 0 && aliveCount == 0 && definition.FailOnLoss)
        {
            Fail(state, world.CurrentTick, "Escort lost");
            return;
        }

        state.Progress = Math.Min(targetCount, arrived);
        state.Status = state.AssignedUnitIds.Count == 0
            ? "Awaiting escort unit"
            : aliveCount == 0
                ? "Escort lost"
                : $"Escort {aliveCount}/{state.AssignedUnitIds.Count} alive - {state.Progress}/{targetCount} at zone";
        if (arrived >= targetCount)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private bool MatchesAssignedSlot(StoryObjectiveDefinition definition, int ownerId)
    {
        if (definition.AssignedPlayerSlot is not int slot)
        {
            return true;
        }

        if (slot >= 0 && slot < _alliedPlayerIds.Count)
        {
            return ownerId == _alliedPlayerIds[slot];
        }

        return ownerId == slot;
    }

    private void EvaluateCapture(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        if (!TryResolveRegion(definition, world, out var center, out var radius))
        {
            state.Goal = Math.Max(1, definition.TargetTicks);
            state.Status = "Invalid capture setup";
            return;
        }

        var target = Math.Max(1, definition.TargetTicks);
        state.Goal = target;
        var requiredUnits = Math.Max(1, definition.TargetCount);
        var area = FindArea(definition, world);

        var alliedUnits = 0;
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive || unit.IsEcho || !IsAllied(world, unit.OwnerId))
            {
                continue;
            }

            if (PointInRegion(area, center, radius, unit.Position))
            {
                alliedUnits++;
            }
        }

        var hostileUnits = 0;
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive || unit.IsEcho || !IsHostile(world, unit.OwnerId))
            {
                continue;
            }

            if (PointInRegion(area, center, radius, unit.Position))
            {
                hostileUnits++;
            }
        }

        var requireBoth = definition.RequireBothPlayers && _alliedPlayerIds.Count >= 2;
        var allPresent = true;
        if (requireBoth)
        {
            foreach (var playerId in _alliedPlayerIds)
            {
                var present = world.Units.Any(unit =>
                    unit.IsAlive &&
                    unit.OwnerId == playerId &&
                    !unit.IsEcho &&
                    PointInRegion(area, center, radius, unit.Position));
                if (!present)
                {
                    allPresent = false;
                    break;
                }
            }
        }

        var enough = requireBoth ? allPresent : alliedUnits >= requiredUnits;
        if (hostileUnits > 0)
        {
            state.Progress = Math.Max(0, state.Progress - 1);
        }
        else if (enough)
        {
            state.Progress = Math.Min(target, state.Progress + 1);
        }

        if (state.Progress >= target)
        {
            Complete(state, world.CurrentTick, "Secured");
            return;
        }

        state.Status = hostileUnits > 0
            ? $"Contested ({state.Progress}/{target})"
            : requireBoth
                ? allPresent
                    ? $"Both commanders holding ({state.Progress}/{target})"
                    : $"Need both commanders ({state.Progress}/{target})"
                : enough
                    ? $"Holding ({state.Progress}/{target})"
                    : $"Awaiting forces ({state.Progress}/{target})";
    }

    private void EvaluateBoss(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var target = Math.Max(1, definition.TargetCount);
        state.Goal = target;
        var aliveNow = new HashSet<int>();
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive || !IsHostile(world, unit.OwnerId))
            {
                continue;
            }

            var matchesType = string.IsNullOrWhiteSpace(definition.UnitTypeId) ||
                              string.Equals(unit.TypeId, definition.UnitTypeId, StringComparison.Ordinal);
            var matchesTag = string.IsNullOrWhiteSpace(definition.TargetTag) ||
                             string.Equals(unit.Tag, definition.TargetTag, StringComparison.Ordinal);
            if (!matchesType || !matchesTag)
            {
                continue;
            }

            aliveNow.Add(unit.UnitId);
            if (state.SeenIds.Add(unit.UnitId))
            {
                state.AliveTrackedIds.Add(unit.UnitId);
            }
        }

        foreach (var tracked in state.AliveTrackedIds.ToArray())
        {
            if (!aliveNow.Contains(tracked))
            {
                state.AliveTrackedIds.Remove(tracked);
                state.Counter++;
            }
        }

        state.Progress = Math.Min(target, state.Counter);
        state.Status = $"Boss defeated {state.Progress}/{target}";
        if (state.Counter >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateDestroyTaggedBuildings(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var target = Math.Max(1, definition.TargetCount);
        state.Goal = target;
        if (string.IsNullOrWhiteSpace(definition.TargetTag))
        {
            state.Status = "Invalid target tag";
            return;
        }

        var aliveNow = new HashSet<int>();
        foreach (var building in world.Buildings)
        {
            if (!building.IsAlive ||
                !IsHostile(world, building.OwnerId) ||
                !string.Equals(building.Tag, definition.TargetTag, StringComparison.Ordinal))
            {
                continue;
            }

            aliveNow.Add(building.BuildingId);
            if (state.SeenIds.Add(building.BuildingId))
            {
                state.AliveTrackedIds.Add(building.BuildingId);
            }
        }

        foreach (var tracked in state.AliveTrackedIds.ToArray())
        {
            if (!aliveNow.Contains(tracked))
            {
                state.AliveTrackedIds.Remove(tracked);
                state.Counter++;
            }
        }

        state.Progress = Math.Min(target, state.Counter);
        state.Status = $"Targets destroyed {state.Progress}/{target}";
        if (state.Counter >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateDefendTaggedBuildings(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var targetTicks = Math.Max(1, definition.TargetTicks);
        var targetCount = Math.Max(1, definition.TargetCount);
        state.Goal = targetTicks;
        if (string.IsNullOrWhiteSpace(definition.TargetTag))
        {
            state.Status = "Invalid defend setup";
            return;
        }

        var alive = world.Buildings.Count(building =>
            building.IsAlive &&
            IsAllied(world, building.OwnerId) &&
            string.Equals(building.Tag, definition.TargetTag, StringComparison.Ordinal));
        if (alive >= targetCount)
        {
            state.SawEnoughTargets = true;
        }

        if (alive < targetCount && (state.SawEnoughTargets || definition.FailOnLoss))
        {
            if (definition.FailOnLoss)
            {
                Fail(state, world.CurrentTick, $"Structures lost ({alive}/{targetCount})");
            }
            else
            {
                state.Status = $"Structures lost ({alive}/{targetCount})";
            }

            return;
        }

        var activated = state.ActivatedTick >= 0 ? state.ActivatedTick : world.CurrentTick;
        var elapsed = Math.Max(0, world.CurrentTick - activated);
        state.Progress = Math.Min(targetTicks, elapsed);
        state.Status = $"{state.Progress}/{targetTicks} ticks · {alive}/{targetCount} held";
        if (elapsed >= targetTicks)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateReachArea(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var target = Math.Max(1, definition.TargetCount);
        state.Goal = target;
        if (!TryResolveRegion(definition, world, out var center, out var radius))
        {
            state.Status = "Invalid reach region";
            return;
        }

        var area = FindArea(definition, world);
        var count = world.Units.Count(unit =>
            unit.IsAlive &&
            !unit.IsEcho &&
            IsAllied(world, unit.OwnerId) &&
            MatchesAssignedSlot(definition, unit.OwnerId) &&
            (string.IsNullOrWhiteSpace(definition.UnitTypeId) ||
             string.Equals(unit.TypeId, definition.UnitTypeId, StringComparison.Ordinal)) &&
            (string.IsNullOrWhiteSpace(definition.TargetTag) ||
             string.Equals(unit.Tag, definition.TargetTag, StringComparison.Ordinal)) &&
            PointInRegion(area, center, radius, unit.Position));
        state.Progress = Math.Min(target, count);
        state.Status = $"{state.Progress}/{target} at area";
        if (count >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateProtectTaggedUnits(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var target = Math.Max(1, definition.TargetCount);
        state.Goal = definition.TargetTicks > 0 ? Math.Max(1, definition.TargetTicks) : target;

        var taggedAlive = new HashSet<int>();
        var count = 0;
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive || !IsAllied(world, unit.OwnerId))
            {
                continue;
            }

            var matches = !string.IsNullOrWhiteSpace(definition.TargetTag)
                ? string.Equals(unit.Tag, definition.TargetTag, StringComparison.Ordinal)
                : unit.IsHero || unit.IsEscort;
            if (!matches)
            {
                continue;
            }

            taggedAlive.Add(unit.UnitId);
            count++;
            if (state.SeenIds.Add(unit.UnitId))
            {
                state.AliveTrackedIds.Add(unit.UnitId);
            }
        }

        foreach (var tracked in state.AliveTrackedIds.ToArray())
        {
            if (!taggedAlive.Contains(tracked))
            {
                state.AliveTrackedIds.Remove(tracked);
            }
        }

        if (state.SeenIds.Count >= target && state.AliveTrackedIds.Count >= target)
        {
            state.SawEnoughTargets = true;
        }

        if (count < target)
        {
            if (state.SawEnoughTargets || definition.FailOnLoss)
            {
                Fail(state, world.CurrentTick, $"Protected units lost ({count}/{target})");
            }
            else
            {
                state.Status = $"Awaiting protected units ({count}/{target})";
            }

            return;
        }

        if (definition.TargetTicks > 0)
        {
            var activated = state.ActivatedTick >= 0 ? state.ActivatedTick : world.CurrentTick;
            var elapsed = Math.Max(0, world.CurrentTick - activated);
            state.Progress = Math.Min(definition.TargetTicks, elapsed);
            state.Status = $"{state.Progress}/{definition.TargetTicks} ticks · {count}/{target} protected";
            if (elapsed >= definition.TargetTicks)
            {
                Complete(state, world.CurrentTick);
            }

            return;
        }

        state.Progress = Math.Min(target, count);
        state.Status = $"{state.Progress}/{target} protected";
        var anyOtherCompleted = _states.Any(other =>
            !ReferenceEquals(other, state) && other.State == StoryObjectiveState.Completed);
        if (anyOtherCompleted)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void EvaluateProduceEntity(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var target = Math.Max(1, definition.TargetCount);
        state.Goal = target;

        if (!string.IsNullOrWhiteSpace(definition.UpgradeId))
        {
            var hasUpgrade = _alliedPlayerIds.Any(playerId => world.HasUpgrade(playerId, definition.UpgradeId!));
            var pending = !hasUpgrade &&
                          _alliedPlayerIds.Any(playerId => world.IsUpgradePending(playerId, definition.UpgradeId!));
            state.Progress = hasUpgrade ? 1 : 0;
            state.Status = hasUpgrade
                ? $"{definition.UpgradeId} complete"
                : pending
                    ? $"Researching {definition.UpgradeId}"
                    : $"Awaiting {definition.UpgradeId}";
            if (hasUpgrade)
            {
                Complete(state, world.CurrentTick);
            }

            return;
        }

        if (!state.BaselineCaptured)
        {
            state.Baseline = CurrentProduceCount(definition, world);
            state.BaselineCaptured = true;
        }

        var current = CurrentProduceCount(definition, world);
        var progress = Math.Max(0, current - state.Baseline);
        state.Progress = Math.Min(target, progress);
        state.Status = $"{state.Progress}/{target} produced";
        if (progress >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private int CurrentProduceCount(StoryObjectiveDefinition definition, IObjectiveWorldView world)
    {
        var current = 0;
        if (!string.IsNullOrWhiteSpace(definition.BuildingTypeId))
        {
            foreach (var playerId in _alliedPlayerIds)
            {
                current += world.GetBuildingsCompleted(playerId, definition.BuildingTypeId);
            }
        }
        else
        {
            foreach (var playerId in _alliedPlayerIds)
            {
                current += world.GetUnitsTrained(playerId, definition.UnitTypeId);
            }
        }

        return current;
    }

    private void EvaluateCustomCounter(ObjectiveRuntime state, IObjectiveWorldView world)
    {
        var definition = state.Definition;
        var target = Math.Max(1, definition.TargetCount);
        state.Goal = target;
        var variableName = definition.VariableName ?? definition.Id;
        var value = _variables.TryGetValue(variableName, out var local)
            ? local
            : world.GetVariable(variableName);
        state.Counter = value;
        state.Progress = Math.Min(target, Math.Max(0, value));
        state.Status = $"{state.Progress}/{target}";
        if (value >= target)
        {
            Complete(state, world.CurrentTick);
        }
    }

    private void TrackHeroEscortLosses(IObjectiveWorldView world)
    {
        var aliveNow = new HashSet<int>();
        foreach (var unit in world.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            if (unit.IsHero || unit.IsEscort)
            {
                aliveNow.Add(unit.UnitId);
                if (_seenHeroEscortIds.Add(unit.UnitId))
                {
                    _liveHeroEscortIds.Add(unit.UnitId);
                }
            }
        }

        foreach (var tracked in _liveHeroEscortIds.ToArray())
        {
            if (!aliveNow.Contains(tracked))
            {
                _liveHeroEscortIds.Remove(tracked);
                _heroEscortLoss = true;
            }
        }
    }

    private bool UnbrokenObjectiveSatisfied()
    {
        if (string.IsNullOrWhiteSpace(_mastery?.UnbrokenObjectiveId))
        {
            return true;
        }

        return _byId.TryGetValue(_mastery.UnbrokenObjectiveId!, out var state) &&
               state.State == StoryObjectiveState.Completed;
    }

    private void UpdateMissionState(int tick)
    {
        var primaryStates = _states.Where(state => state.Definition.Primary).ToArray();
        var failedState = _states.FirstOrDefault(state =>
            state.State == StoryObjectiveState.Failed &&
            (state.Definition.FailOnLoss || state.Definition.Primary));
        if (_forceDefeat || failedState is not null)
        {
            _defeat = true;
            return;
        }

        if (primaryStates.Length > 0 &&
            primaryStates.All(state => state.State == StoryObjectiveState.Completed))
        {
            if (!_victory)
            {
                _victory = true;
                _completionTick = tick;
                ResolveOutcome(tick);
            }
        }
    }

    private void ResolveOutcome(int tick)
    {
        if (_outcomeResolved)
        {
            return;
        }

        _outcomeResolved = true;
        foreach (var outcome in _outcomes)
        {
            var satisfied = true;
            foreach (var requiredId in outcome.RequirementIds)
            {
                if (!_byId.TryGetValue(requiredId, out var required) ||
                    required.State != StoryObjectiveState.Completed)
                {
                    satisfied = false;
                    break;
                }
            }

            if (!satisfied)
            {
                continue;
            }

            _resolvedOutcome = outcome;
            if (outcome.GrantLedgerFlags is not null)
            {
                foreach (var pair in outcome.GrantLedgerFlags.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    _ledgerFlags[pair.Key] = pair.Value;
                    _grantedLedgerFlags[pair.Key] = pair.Value;
                    _ledgerWrites.Add(new StoryLedgerWrite(pair.Key, pair.Value, tick));
                }
            }

            break;
        }
    }

    public StoryOutcomeDefinition? ResolveOutcome()
    {
        if (_resolvedOutcome is not null || _outcomeResolved)
        {
            return _resolvedOutcome;
        }

        ResolveOutcome(_completionTick ?? _lastTick);
        return _resolvedOutcome;
    }

    public bool TryActivateObjective(string objectiveId, int tick = -1)
    {
        if (!_byId.TryGetValue(objectiveId, out var state))
        {
            return false;
        }

        if (state.State == StoryObjectiveState.Locked)
        {
            state.State = StoryObjectiveState.Active;
            state.ActivatedTick = tick >= 0 ? tick : _lastTick;
            state.Status = null;
            state.Goal = ComputeGoal(state.Definition);
            if (state.IsProduceKind)
            {
                state.BaselineCaptured = false;
            }

            RefreshSnapshot();
        }

        return true;
    }

    public bool ActivateObjective(string objectiveId, int tick = -1) =>
        TryActivateObjective(objectiveId, tick);

    public bool AddObjective(StoryObjectiveDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (_byId.ContainsKey(definition.Id))
        {
            return false;
        }

        _definitions.Add(definition);
        var runtime = new ObjectiveRuntime(definition)
        {
            ActivatedTick = _firstTick is null ? -1 : _lastTick,
            BaselineCaptured = _firstTick is null || definition.RequirementIds.Count > 0
        };
        _states.Add(runtime);
        _byId[definition.Id] = runtime;
        RefreshSnapshot();
        return true;
    }

    public bool CompleteObjective(string objectiveId)
    {
        if (!_byId.TryGetValue(objectiveId, out var state))
        {
            return false;
        }

        Complete(state, _lastTick);
        UpdateMissionState(_lastTick);
        RefreshSnapshot();
        return true;
    }

    public bool FailObjective(string objectiveId, string? status = null)
    {
        if (!_byId.TryGetValue(objectiveId, out var state))
        {
            return false;
        }

        Fail(state, _lastTick, status);
        UpdateMissionState(_lastTick);
        RefreshSnapshot();
        return true;
    }

    public void ForceDefeat()
    {
        _forceDefeat = true;
        _defeat = true;
    }

    public bool SetObjectiveState(string objectiveId, StoryObjectiveState objectiveState)
    {
        if (!_byId.TryGetValue(objectiveId, out var state))
        {
            return false;
        }

        switch (objectiveState)
        {
            case StoryObjectiveState.Active:
                state.State = StoryObjectiveState.Active;
                state.ActivatedTick = _lastTick;
                if (state.IsProduceKind)
                {
                    state.BaselineCaptured = false;
                }

                break;
            case StoryObjectiveState.Completed:
                Complete(state, _lastTick);
                break;
            case StoryObjectiveState.Failed:
                Fail(state, _lastTick, null);
                break;
            case StoryObjectiveState.Locked:
                state.State = StoryObjectiveState.Locked;
                break;
        }

        UpdateMissionState(_lastTick);
        RefreshSnapshot();
        return true;
    }

    public void UpdateObjectiveCounter(string objectiveId, string? op, int value)
    {
        var effectiveOp = string.IsNullOrWhiteSpace(op) ? "add" : op;
        var state = _byId.TryGetValue(objectiveId, out var found) ? found : null;
        if (state is null)
        {
            // Accept objective id or variable name.
            var variable = _variables.TryGetValue(objectiveId, out var existing) ? existing : 0;
            _variables[objectiveId] = ApplyOp(variable, effectiveOp, value);
            RefreshSnapshot();
            return;
        }

        var name = state.Definition.VariableName ?? state.Definition.Id;
        var current = _variables.TryGetValue(name, out var local) ? local : state.Counter;
        _variables[name] = ApplyOp(current, effectiveOp, value);
        state.Counter = _variables[name];
        if (state.Definition.Kind == StoryObjectiveKind.CustomCounter)
        {
            var target = Math.Max(1, state.Definition.TargetCount);
            state.Goal = target;
            state.Progress = Math.Min(target, Math.Max(0, state.Counter));
            state.Status = $"{state.Progress}/{target}";
            if (state.Counter >= target)
            {
                Complete(state, _lastTick);
                UpdateMissionState(_lastTick);
            }
        }

        RefreshSnapshot();
    }

    public void UpdateCounter(string objectiveId, int value, string? op = null) =>
        UpdateObjectiveCounter(objectiveId, op, value);

    public void SetVariable(string variableName, int value)
    {
        if (string.IsNullOrWhiteSpace(variableName))
        {
            return;
        }

        _variables[variableName] = value;
    }

    public void AddVariable(string variableName, int delta)
    {
        if (string.IsNullOrWhiteSpace(variableName))
        {
            return;
        }

        _variables[variableName] = (_variables.TryGetValue(variableName, out var value) ? value : 0) + delta;
    }

    public void ApplyVariableAssignment(StoryVariableAssignment assignment, string? op = null)
    {
        if (assignment is null)
        {
            return;
        }

        var current = _variables.TryGetValue(assignment.VariableName, out var value) ? value : 0;
        _variables[assignment.VariableName] = ApplyOp(current, op, assignment.Value);
    }

    public void ApplyFlagAssignment(StoryFlagAssignment assignment, int tick = -1)
    {
        if (assignment is null)
        {
            return;
        }

        SetLedgerFlag(assignment.FlagName, assignment.Value, tick);
    }

    public void SetLedgerFlag(string flagName, int value, int tick = -1)
    {
        if (string.IsNullOrWhiteSpace(flagName))
        {
            return;
        }

        _ledgerFlags[flagName] = value;
        _ledgerWrites.Add(new StoryLedgerWrite(flagName, value, tick >= 0 ? tick : _lastTick));
    }

    public int GetVariable(string name) =>
        _variables.TryGetValue(name, out var value) ? value : 0;

    public StoryObjectiveState GetObjectiveState(string objectiveId) =>
        _byId.TryGetValue(objectiveId, out var state) ? state.State : StoryObjectiveState.Locked;

    public bool IsObjectiveCompleted(string objectiveId) =>
        _byId.TryGetValue(objectiveId, out var state) && state.State == StoryObjectiveState.Completed;

    public StoryObjectiveProgress? GetProgress(string objectiveId) =>
        _snapshot.FirstOrDefault(progress => string.Equals(progress.Definition.Id, objectiveId, StringComparison.Ordinal));

    private void Complete(ObjectiveRuntime state, int tick, string? status = null)
    {
        if (state.State == StoryObjectiveState.Completed)
        {
            return;
        }

        state.State = StoryObjectiveState.Completed;
        state.CompletedTick = tick;
        state.Status = status ?? state.Status ?? "Completed";
        state.Progress = Math.Max(state.Progress, state.Goal > 0 ? state.Goal : 1);
    }

    private void Fail(ObjectiveRuntime state, int tick, string? status = null)
    {
        if (state.State is StoryObjectiveState.Failed or StoryObjectiveState.Completed)
        {
            return;
        }

        state.State = StoryObjectiveState.Failed;
        state.FailedTick = tick;
        state.Status = status ?? "Failed";
    }

    private static int ComputeGoal(StoryObjectiveDefinition definition)
    {
        return definition.Kind switch
        {
            StoryObjectiveKind.SurviveTicks => Math.Max(1, definition.TargetTicks),
            StoryObjectiveKind.DefendTaggedBuildings => Math.Max(1, definition.TargetTicks),
            StoryObjectiveKind.Capture => Math.Max(1, definition.TargetTicks),
            StoryObjectiveKind.CustomCounter => Math.Max(1, definition.TargetCount),
            StoryObjectiveKind.ProtectTaggedUnits => definition.TargetTicks > 0
                ? Math.Max(1, definition.TargetTicks)
                : Math.Max(1, definition.TargetCount),
            StoryObjectiveKind.DestroyEnemyHeadquarters => 0,
            StoryObjectiveKind.DestroyAllEnemyBuildings => 0,
            _ => Math.Max(1, definition.TargetCount)
        };
    }

    private static int ApplyOp(int current, string? op, int value) => op?.Trim().ToLowerInvariant() switch
    {
        "add" or "+" => current + value,
        "sub" or "-" or "subtract" => current - value,
        "set" or "=" or "assign" => value,
        _ => value
    };

    private bool IsAllied(IObjectiveWorldView world, int ownerId) =>
        _alliedPlayerIds.Contains(ownerId) || ownerId == _humanPlayerId;

    private bool IsHostile(IObjectiveWorldView world, int ownerId) =>
        ownerId != _humanPlayerId && world.ArePlayersHostile(_humanPlayerId, ownerId);

    private bool TryResolveRegion(
        StoryObjectiveDefinition definition,
        IObjectiveWorldView world,
        out Vec2 center,
        out float radius)
    {
        if (!string.IsNullOrWhiteSpace(definition.AreaId))
        {
            var area = world.Areas.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, definition.AreaId, StringComparison.Ordinal));
            if (area is not null)
            {
                center = area.TargetPoint;
                radius = area.Shape == MapAreaShape.Rect
                    ? Math.Max(area.Max.X - area.Min.X, area.Max.Y - area.Min.Y) * 0.5f
                    : area.Radius;
                // For rectangles, exact containment is checked separately via helper; expand enough
                // for circular fallback but prefer exact when needed.
                return radius > 0f;
            }
        }

        if (definition.RegionCenter is Vec2 regionCenter && definition.RegionRadius > 0f)
        {
            center = regionCenter;
            radius = definition.RegionRadius;
            return true;
        }

        center = Vec2.Zero;
        radius = 0f;
        return false;
    }

    private static MapAreaDefinition? FindArea(StoryObjectiveDefinition definition, IObjectiveWorldView world)
    {
        if (string.IsNullOrWhiteSpace(definition.AreaId))
        {
            return null;
        }

        return world.Areas.FirstOrDefault(area =>
            string.Equals(area.Id, definition.AreaId, StringComparison.Ordinal));
    }

    private static bool PointInRegion(
        MapAreaDefinition? area,
        Vec2 center,
        float radius,
        Vec2 point)
    {
        if (area is not null)
        {
            return area.Contains(point);
        }

        return Vec2.DistanceSquared(point, center) <= radius * radius;
    }

    private void RefreshSnapshot()
    {
        var list = new List<StoryObjectiveProgress>(_states.Count);
        foreach (var state in _states)
        {
            var goal = state.Goal > 0 ? state.Goal : ComputeGoal(state.Definition);
            list.Add(new StoryObjectiveProgress(
                state.Definition,
                state.State,
                state.Progress,
                goal,
                state.Status,
                state.CompletedTick,
                state.FailedTick));
        }

        _snapshot = list;
    }

    /// <summary>Stable conditional-state hash for determinism tests and replay verification.</summary>
    public string DeterminismHash()
    {
        var hasher = new ObjectiveHashBuilder();
        hasher.AddInt(_lastTick);
        hasher.AddBool(_victory);
        hasher.AddBool(_defeat);
        hasher.AddInt(_completionTick ?? -1);
        hasher.AddString(_resolvedOutcome?.Id ?? string.Empty);
        hasher.AddBool(_heroEscortLoss);
        hasher.AddBool(_outcomeResolved);
        foreach (var state in _states)
        {
            var d = state.Definition;
            hasher.AddString(d.Id);
            hasher.AddInt((int)state.State);
            hasher.AddInt(state.Progress);
            hasher.AddInt(state.Goal);
            hasher.AddString(state.Status ?? string.Empty);
            hasher.AddInt(state.ActivatedTick);
            hasher.AddInt(state.CompletedTick);
            hasher.AddInt(state.FailedTick);
            hasher.AddInt(state.Counter);
            hasher.AddInt(state.Baseline);
            hasher.AddBool(state.BaselineCaptured);
            hasher.AddInt(state.DefendProgress);
            hasher.AddBool(state.SawEnoughTargets);
            hasher.AddInt(state.AssignedUnitIds.Count);
            foreach (var id in state.AssignedUnitIds.OrderBy(value => value))
            {
                hasher.AddInt(id);
            }

            hasher.AddInt(state.SeenIds.Count);
            foreach (var id in state.SeenIds.OrderBy(value => value))
            {
                hasher.AddInt(id);
            }

            hasher.AddInt(state.AliveTrackedIds.Count);
            foreach (var id in state.AliveTrackedIds.OrderBy(value => value))
            {
                hasher.AddInt(id);
            }
        }

        hasher.AddInt(_variables.Count);
        foreach (var pair in _variables.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddInt(pair.Value);
        }

        hasher.AddInt(_ledgerFlags.Count);
        foreach (var pair in _ledgerFlags.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddInt(pair.Value);
        }

        hasher.AddInt(_ledgerWrites.Count);
        foreach (var write in _ledgerWrites)
        {
            hasher.AddString(write.FlagName);
            hasher.AddInt(write.Value);
            hasher.AddInt(write.StoryTick);
        }

        hasher.AddInt(_seenHeroEscortIds.Count);
        foreach (var id in _seenHeroEscortIds.OrderBy(value => value))
        {
            hasher.AddInt(id);
        }

        hasher.AddInt(_liveHeroEscortIds.Count);
        foreach (var id in _liveHeroEscortIds.OrderBy(value => value))
        {
            hasher.AddInt(id);
        }

        return hasher.Finish();
    }

    public string DeterministicHash() => DeterminismHash();

    private struct ObjectiveHashBuilder
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong _hash;

        private void Ensure()
        {
            if (_hash == 0)
            {
                _hash = Offset;
            }
        }

        public void AddInt(int value)
        {
            Ensure();
            _hash ^= (uint)value;
            _hash *= Prime;
            if (_hash == 0)
            {
                _hash = Offset;
            }
        }

        public void AddBool(bool value) => AddInt(value ? 1 : 0);

        public void AddString(string value)
        {
            Ensure();
            foreach (var character in value)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        public string Finish() => (_hash == 0 ? Offset : _hash).ToString("x16");
    }
}
