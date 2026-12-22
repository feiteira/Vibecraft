using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>
/// Deterministic fixed-tick skirmish simulation. It owns the economy, construction,
/// production, combat, visibility, and command validation for a POC match.
/// </summary>
public sealed partial class MatchSimulation : ICommandSink
{
    private const float GatherSplitRadius = 6f;
    private const int LoamGatherCapacity = 2;
    private const int LumenGatherCapacity = 3;
    private const int RevisionInsightCost = 5;
    private const int RevisionCooldownTicks = 600;
    private const int RevisionWindowTicks = 40;
    private readonly MatchCatalog _catalog;
    private readonly MatchScenario _scenario;
    private readonly TerrainGrid _grid;
    private readonly MovementTable _table;
    private readonly MovementSettings _movementSettings;
    private readonly bool _sandbox;
    private readonly CrowdMover _crowdMover;
    private readonly List<MatchPlayer> _players;
    private readonly Dictionary<int, MatchPlayer> _playerById;
    private readonly int[] _teamByPlayerId = Array.Empty<int>();
    private readonly List<UnitBody> _movementBodies = new();
    private readonly bool _hasChoirPlayer;
    private readonly bool _hasUnwrittenPlayer;
    private readonly List<MatchUnit> _units = new();
    private readonly Dictionary<int, List<MatchUnit>> _unitsByTeam = new();
    private readonly List<MatchProjectile> _projectiles = new();
    private readonly List<MatchStandard> _standards = new();
    private readonly Dictionary<int, MatchStandard> _standardById = new();
    private readonly List<MatchProcessionField> _processionFields = new();
    private readonly List<MatchWatchtower> _watchtowers = new();
    private readonly List<MatchDestructible> _destructibles = new();
    private readonly Dictionary<int, MatchDestructible> _destructibleById = new();
    private readonly List<MatchScan> _scans = new();
    private readonly List<MatchRemains> _remains = new();
    private readonly List<MatchCanopyClearZone> _canopyClearZones = new();
    private readonly List<MatchAdvanceRecord> _advanceRecords = new();
    private readonly Dictionary<int, Queue<RevisionFrame>> _revisionHistory = new();
    private readonly Dictionary<int, bool[]> _exploredByPlayer = new();
    private readonly Dictionary<int, MatchUnit> _unitById = new();
    private readonly List<MatchBuilding> _buildings = new();
    private readonly Dictionary<int, MatchBuilding> _buildingById = new();
    private readonly List<ResourceNode> _nodes = new();
    private readonly Dictionary<int, ResourceNode> _nodeById = new();
    private readonly HashSet<GridPos> _blockedCells = new();
    private readonly Queue<PlayerCommand> _commands = new();
    private readonly List<Action> _postTickHooks = new();
    private Replays.IReplayRecorder? _replayRecorder;
    private readonly Dictionary<int, bool[]> _visibilityByPlayer = new();
    private readonly Dictionary<int, List<bool[]>> _teamVisibilityScratch = new();
    private int[][][]? _revealRuns;
    private TerrainGrid? _revealRunsGrid;
    private readonly MapTriggerRuntime? _triggerRuntime;
    private readonly bool _allowUnitOnlySurvival;
    private int _nextEntityId;

    public MatchSimulation(
        MatchCatalog catalog,
        MatchScenario scenario,
        IEnumerable<PlayerSetup> players,
        MovementTable movementTable,
        MovementSettings? movementSettings = null,
        bool sandbox = false,
        CampaignDifficulty campaignDifficulty = CampaignDifficulty.Standard,
        CampaignDoctrineModifierSet? doctrines = null,
        IReadOnlyDictionary<string, int>? initialLedgerFlags = null,
        string? launchMode = null,
        CuratorsTrialSet? activeTrials = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
        _sandbox = sandbox;
        _grid = scenario.Grid;
        _table = movementTable ?? throw new ArgumentNullException(nameof(movementTable));
        _movementSettings = movementSettings ?? new MovementSettings();
        _movementSettings.Validate();
        _crowdMover = new CrowdMover(_movementSettings);

        _activeTrials = activeTrials is null || activeTrials.IsEmpty ? null : activeTrials;
        CuratorsTrialRuntime.EnsureIsolated(_activeTrials, launchMode, _scenario.Metadata?.Layout);

        ArgumentNullException.ThrowIfNull(players);
        var setupArray = players.OrderBy(setup => setup.PlayerId).ToArray();
        if (setupArray.Length == 0)
        {
            throw new ArgumentException("A match requires at least one player.", nameof(players));
        }

        var effectiveSetupArray = setupArray;
        if (_activeTrials is not null &&
            _activeTrials.IsInvertedRegister &&
            effectiveSetupArray.Length > 0)
        {
            var humanSetup = effectiveSetupArray[0];
            var alternateRace = CuratorsTrialRuntime.ResolveInvertedRace(
                humanSetup.RaceId,
                _activeTrials.InvertedRaceId);
            if (!string.Equals(alternateRace, humanSetup.RaceId, StringComparison.Ordinal))
            {
                effectiveSetupArray = effectiveSetupArray
                    .Select(setup => setup.PlayerId == humanSetup.PlayerId
                        ? CuratorsTrialRuntime.ApplyInvertedSetup(setup, alternateRace)
                        : setup)
                    .ToArray();
            }
        }

        var trialResourceMultiplier = _activeTrials is null
            ? 1f
            : MathF.Max(0f, _activeTrials.GetModifier("starting_resources_multiplier", 1f));
        var humanTeamId = effectiveSetupArray[0].TeamId < 0
            ? effectiveSetupArray[0].PlayerId
            : effectiveSetupArray[0].TeamId;

        var seenPlayers = new HashSet<int>();
        var seenStarts = new HashSet<int>();
        _players = new List<MatchPlayer>(effectiveSetupArray.Length);
        _playerById = new Dictionary<int, MatchPlayer>();

        foreach (var setup in effectiveSetupArray)
        {
            if (setup.PlayerId < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(players), "Player ids must be non-negative.");
            }

            if (!seenPlayers.Add(setup.PlayerId))
            {
                throw new ArgumentException($"Duplicate player id {setup.PlayerId}.", nameof(players));
            }

            if (!_catalog.Races.ContainsKey(setup.RaceId))
            {
                throw new ArgumentException($"Unknown race '{setup.RaceId}'.", nameof(players));
            }

            if (!seenStarts.Add(setup.StartSlot))
            {
                throw new ArgumentException($"Start slot {setup.StartSlot} is used more than once.", nameof(players));
            }

            var hasStart = _scenario.Starts.Any(start => start.Slot == setup.StartSlot);
            var configuredSlot = _scenario.PlayerSlots.Any(slot => slot.Slot == setup.StartSlot);
            if (!hasStart && !(scenario.FormatVersion >= 3 && configuredSlot))
            {
                _scenario.GetStart(setup.StartSlot);
            }

            var teamId = setup.TeamId < 0 ? setup.PlayerId : setup.TeamId;
            var startingLoam = setup.StartingLoam ?? _catalog.StartingLoam;
            var startingLumen = setup.StartingLumen ?? _catalog.StartingLumen;
            if (MathF.Abs(trialResourceMultiplier - 1f) > 1e-5f && teamId == humanTeamId)
            {
                startingLoam = Math.Max(0, (int)MathF.Floor(startingLoam * trialResourceMultiplier));
                startingLumen = Math.Max(0, (int)MathF.Floor(startingLumen * trialResourceMultiplier));
            }

            var player = new MatchPlayer(setup.PlayerId, setup.RaceId, setup.StartSlot, teamId)
            {
                Loam = startingLoam,
                Lumen = startingLumen,
                SeedCharges = setup.RaceId == "choir" ? 1 : 0
            };
            _players.Add(player);
            _playerById.Add(player.Id, player);
            _visibilityByPlayer.Add(player.Id, new bool[_grid.Width * _grid.Height]);
            _exploredByPlayer.Add(player.Id, new bool[_grid.Width * _grid.Height]);
        }

        var maxPlayerId = _players.Count == 0 ? -1 : _players.Max(player => player.Id);
        if (maxPlayerId >= 0 && maxPlayerId <= 4096)
        {
            _teamByPlayerId = new int[maxPlayerId + 1];
            Array.Fill(_teamByPlayerId, -1);
            foreach (var player in _players)
            {
                _teamByPlayerId[player.Id] = player.TeamId;
            }
        }

        _hasChoirPlayer = _players.Any(player => player.RaceId == "choir");
        _hasUnwrittenPlayer = _players.Any(player => player.RaceId == "unwritten");
        _allowUnitOnlySurvival = scenario.PreplacedUnits.Count > 0 || scenario.PreplacedBuildings.Count > 0;
        InitializeStoryRuntime(campaignDifficulty, doctrines, initialLedgerFlags, launchMode, _activeTrials);
        if (scenario.Triggers.Count > 0 || scenario.Areas.Count > 0)
        {
            _triggerRuntime = new MapTriggerRuntime(scenario);
        }

        foreach (var definition in scenario.Nodes)
        {
            var node = new ResourceNode(_nextEntityId++, definition.Kind, definition.Position, definition.Amount);
            _nodes.Add(node);
            _nodeById.Add(node.Id, node);
        }

        foreach (var player in _players)
        {
            var setup = effectiveSetupArray.First(candidate => candidate.PlayerId == player.Id);
            var slotDefinition = _scenario.PlayerSlots.FirstOrDefault(slot => slot.Slot == player.StartSlot);
            var spawnHeadquarters = setup.SpawnDefaultHeadquarters &&
                                    (slotDefinition?.SpawnDefaultHeadquarters ?? true);
            if (!spawnHeadquarters)
            {
                continue;
            }

            var race = _catalog.GetRace(player.RaceId);
            var hqDefinition = _catalog.GetBuildingsForRace(race.Id)
                .Single(building => building.Role == BuildingRole.Headquarters);
            var start = _scenario.GetStart(player.StartSlot);
            if (!CanPlaceBuilding(hqDefinition, start.Center, null, null))
            {
                throw new ArgumentException(
                    $"Headquarters for player {player.Id} cannot be placed at start slot {player.StartSlot}.",
                    nameof(scenario));
            }

            var hq = SpawnBuilding(
                player.Id,
                hqDefinition,
                start.Center,
                isComplete: true,
                buildProgressTicks: hqDefinition.BuildTicks,
                hp: hqDefinition.MaxHp,
                boundNode: null);

            var workerDefinition = _catalog.GetUnit(race.WorkerUnitId);
            for (var i = 0; i < _catalog.StartingWorkers; i++)
            {
                var spawn = FindSpawnPoint(hq.Position, hq.Radius, workerDefinition);
                if (spawn is null)
                {
                    throw new InvalidOperationException(
                        $"No valid starting worker spawn near start slot {player.StartSlot}.");
                }

                SpawnUnit(player.Id, workerDefinition, spawn.Value, countAsTrained: false);
            }

            if (setup.StartingUnits is not null)
            {
                foreach (var unitTypeId in setup.StartingUnits)
                {
                    if (!_catalog.Units.TryGetValue(unitTypeId, out var startingDefinition) ||
                        startingDefinition.RaceId != player.RaceId)
                    {
                        throw new ArgumentException(
                            $"Starting unit '{unitTypeId}' is invalid for player {player.Id} race '{player.RaceId}'.",
                            nameof(players));
                    }

                    var spawn = FindSpawnPoint(hq.Position, hq.Radius, startingDefinition);
                    if (spawn is null)
                    {
                        throw new InvalidOperationException(
                            $"No valid spawn point for starting unit '{unitTypeId}' near start slot {player.StartSlot}.");
                    }

                    SpawnUnit(player.Id, startingDefinition, spawn.Value, countAsTrained: false);
                }
            }
        }

        foreach (var tower in scenario.Watchtowers)
        {
            _watchtowers.Add(new MatchWatchtower(tower.Id, tower.Position, tower.Vision, tower.CaptureRadius));
        }

        foreach (var destructible in scenario.Destructibles)
        {
            var id = _nextEntityId++;
            var body = new UnitBody(
                id,
                destructible.Position,
                destructible.Radius,
                mass: 0f,
                maxSpeed: 0f,
                MovementClass.Terrestrial,
                immovable: true,
                CollisionLayer.Ground);
            var entity = new MatchDestructible(
                id,
                destructible.Id,
                destructible.Position,
                destructible.Radius,
                destructible.MaxHp,
                body);
            _destructibles.Add(entity);
            _destructibleById.Add(id, entity);
            _blockedCells.UnionWith(ComputeFootprintCells(destructible.Position, destructible.Radius));
        }

        SpawnPreplacedEntities();

        UpdateVisibility();
        foreach (var player in _players)
        {
            if (player.RaceId == "unwritten")
            {
                _revisionHistory[player.Id] = new Queue<RevisionFrame>();
            }
        }

        CaptureRevisionHistory();
    }

    public MatchCatalog Catalog => _catalog;

    public MatchScenario Scenario => _scenario;

    public TerrainGrid Grid => _grid;

    public bool IsSandbox => _sandbox || _players.Count <= 1;

    public int Tick { get; private set; }

    public MatchOutcome Outcome { get; private set; } = MatchOutcome.Ongoing;

    public int? WinnerId { get; private set; }

    public int? WinnerTeamId { get; private set; }

    public long AcceptedCommands { get; private set; }

    public long RejectedCommands { get; private set; }

    public Commands.PlayerCommand? LastRejectedCommand { get; private set; }

    public int LastRejectedCommandTick { get; private set; }

    public string? LastRejectedCommandDetail { get; internal set; }

    public int PendingCommandCount => _commands.Count;

    public IReadOnlyList<MatchPlayer> Players => _players;

    public IReadOnlyList<MatchUnit> Units => _units;

    public IReadOnlyList<MatchProjectile> Projectiles => _projectiles;

    public IReadOnlyList<MatchStandard> Standards => _standards;

    public IReadOnlyList<MatchProcessionField> ProcessionFields => _processionFields;

    public IReadOnlyList<MatchWatchtower> Watchtowers => _watchtowers;

    public IReadOnlyList<MatchDestructible> Destructibles => _destructibles;

    public IReadOnlyList<MatchRemains> Remains => _remains;

    public IReadOnlyList<MatchCanopyClearZone> CanopyClearZones => _canopyClearZones;

    public IReadOnlyList<MatchAdvanceRecord> AdvanceRecords => _advanceRecords;

    public IReadOnlyList<MatchBuilding> Buildings => _buildings;

    public IReadOnlyList<ResourceNode> Nodes => _nodes;

    public void Submit(PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _replayRecorder?.RecordCommand(StoryTick, command);
        _commands.Enqueue(command);
    }

    /// <summary>
    /// Requeues a command captured in a save snapshot that was recorded at the
    /// current tick but not yet applied when the snapshot was taken. The command
    /// is already present in the resumed recorder log, so it must not be recorded
    /// a second time.
    /// </summary>
    internal void EnqueueRestoredCommand(PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Enqueue(command);
    }

    /// <summary>Attaches (or detaches) a deterministic replay recorder to this match.</summary>
    public void AttachReplayRecorder(Replays.IReplayRecorder? recorder)
    {
        _replayRecorder = recorder;
    }

    /// <summary>
    /// Registers a deterministic post-tick system (used by campaign missions) that
    /// runs before replay snapshots are captured for the completed tick.
    /// </summary>
    public void RegisterPostTickHook(Action hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        _postTickHooks.Add(hook);
    }

    public void Step()
    {
        if (Outcome != MatchOutcome.Ongoing)
        {
            return;
        }

        _storyDirector.Step(this);
        ApplyCommands();
        ApplyStoryOverrides();
        if (!_storyDirector.IsSimulationHeld)
        {
            UpdatePlayerCooldowns();
            UpdateScans();
            UpdateProcessionFields();
            UpdateChoirSystems();
            UpdateStatusEffects();
            UpdateUnwrittenDebt();
            UpdateDuality();
            UpdateOrders();
            UpdateProjectiles();
            RegenerateUnitResources();
            UpdateBuildings();
            UpdateRelocatingBuildings();
            CleanupDeadEntities();
            SimulateMovement();
            UpdateWatchtowers();
            UpdateVisibility();
            UpdateUnwrittenObservation();
            CheckOutcome();
            Tick++;
            _triggerRuntime?.Step(this);
            _dynamicWorld.Step(StoryTick, this);
            if (_objectiveTracker is not null)
            {
                _objectiveTracker.Update(this);
                ResolveStoryMatchOutcome();
            }

            foreach (var hook in _postTickHooks)
            {
                hook();
            }

            ApplyStoryOverrides();
            CaptureRevisionHistory();
        }

        _replayRecorder?.OnTickCompleted(this);
    }

    private void ResolveStoryMatchOutcome()
    {
        if (Outcome != MatchOutcome.Ongoing)
        {
            return;
        }

        if (_storyDirector.IsDefeat || (_objectiveTracker?.IsDefeat ?? false))
        {
            Outcome = MatchOutcome.Draw;
            WinnerId = null;
            WinnerTeamId = null;
            return;
        }

        if (_objectiveTracker?.IsVictory == true && HasV3StoryFeatures)
        {
            var human = _playerById.TryGetValue(_humanPlayerId, out var humanPlayer) ? humanPlayer : null;
            Outcome = MatchOutcome.Winner;
            WinnerId = _humanPlayerId;
            WinnerTeamId = human?.TeamId;
        }
    }

    public bool ArePlayersHostile(int playerA, int playerB)
    {
        if (playerA == playerB || !TryGetTeamId(playerA, out var teamA) || !TryGetTeamId(playerB, out var teamB))
        {
            return false;
        }

        return teamA != teamB;
    }

    private bool TryGetTeamId(int playerId, out int teamId)
    {
        if ((uint)playerId < (uint)_teamByPlayerId.Length && _teamByPlayerId[playerId] >= 0)
        {
            teamId = _teamByPlayerId[playerId];
            return true;
        }

        if (_playerById.TryGetValue(playerId, out var player))
        {
            teamId = player.TeamId;
            return true;
        }

        teamId = 0;
        return false;
    }

    public IReadOnlyList<int> GetAlliedPlayerIds(int playerId)
    {
        if (!_playerById.TryGetValue(playerId, out var player))
        {
            throw new ArgumentOutOfRangeException(nameof(playerId), "Unknown player id.");
        }

        return _players
            .Where(candidate => candidate.TeamId == player.TeamId)
            .Select(candidate => candidate.Id)
            .ToArray();
    }

    public bool HasUpgrade(int playerId, string upgradeId) =>
        _playerById.TryGetValue(playerId, out var player) && player.HasUpgrade(upgradeId);

    public bool IsUpgradePending(int playerId, string upgradeId) =>
        _buildings.Any(building =>
            building.IsAlive &&
            building.OwnerId == playerId &&
            building.ResearchQueue.Any(entry => entry.UpgradeId == upgradeId));

    public int GetAttackBonus(int playerId) => SumUpgradeEffect(playerId, upgrade => upgrade.AttackBonus);

    public int GetArmorBonus(int playerId) => SumUpgradeEffect(playerId, upgrade => upgrade.ArmorBonus);

    public double GetVisionBonus(int playerId) => SumUpgradeEffect(playerId, upgrade => upgrade.VisionBonus);

    public int GetStandardHpBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.StandardHpBonus);

    public int GetStandardAuraRadiusBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.StandardAuraRadiusBonus);

    public int GetEdictCooldownReductionTicks(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.EdictCooldownReductionTicks);

    public int GetCensusSurveyCooldownReductionTicks(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.CensusSurveyCooldownReductionTicks);

    public int GetProductionSpeedBonusPercent(int playerId)
    {
        var bonus = SumUpgradeEffect(playerId, upgrade => upgrade.ProductionSpeedBonusPercent);
        if (_doctrineModifiers is not null && IsDoctrineBeneficiary(playerId))
        {
            var multiplier = GetDoctrineModifier("production_speed_multiplier", 1f);
            bonus += Math.Max(0, (int)MathF.Round((multiplier - 1f) * 100f));
        }

        if (_activeTrials is not null && IsDoctrineBeneficiary(playerId))
        {
            var trialMultiplier = GetTrialModifier("production_speed_multiplier", 1f);
            bonus += Math.Max(0, (int)MathF.Round((trialMultiplier - 1f) * 100f));
        }

        return bonus;
    }

    public int GetPackTacticsCapBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.PackTacticsCapBonus);

    public int GetSeedChargeCapBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.SeedChargeCapBonus);

    public int GetSeedRegenReductionTicks(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.SeedRegenReductionTicks);

    public int GetSuccessionCostReduction(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.SuccessionCostReduction);

    public int GetSuccessionTransitionReductionTicks(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.SuccessionTransitionReductionTicks);

    public int GetSuccessionCost(int playerId) =>
        Math.Max(5, 30 - GetSuccessionCostReduction(playerId));

    public int GetSuccessionTransitionTicks(int playerId) =>
        Math.Max(20, 120 - GetSuccessionTransitionReductionTicks(playerId));

    public int GetLatticeArmorBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.LatticeArmorBonus);

    public double GetLatticeRadiusBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.LatticeRadiusBonus);

    public int GetWelcomeDurationBonusTicks(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.WelcomeDurationBonusTicks);

    public int GetTestimonyBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.TestimonyBonus);

    public int GetInsightBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.InsightBonus);

    public int GetEchoReformReductionTicks(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.EchoReformReductionTicks);

    public int GetMaxDebtBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.MaxDebtBonus);

    public int GetAdvanceSurchargeReductionPercent(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.AdvanceSurchargeReductionPercent);

    public double GetFrameRadiusBonus(int playerId) =>
        SumUpgradeEffect(playerId, upgrade => upgrade.FrameRadiusBonus);

    public int GetEchoReformTicks(int playerId) =>
        Math.Max(60, 240 - GetEchoReformReductionTicks(playerId));

    public int GetMaxAdvanceDebt(int playerId)
    {
        if (!_playerById.TryGetValue(playerId, out var player) || player.RaceId != "unwritten")
        {
            return 0;
        }

        var built = _buildings.Count(building =>
            building.IsAlive &&
            building.IsComplete &&
            building.OwnerId == playerId &&
            building.Definition.RaceId == "unwritten" &&
            building.Definition.Role is BuildingRole.Production or BuildingRole.Tech);
        return 150 + GetMaxDebtBonus(playerId) + 75 * built;
    }

    public int GetAdvanceDebtLoam(int playerId)
    {
        var total = 0;
        foreach (var record in _advanceRecords)
        {
            if (record.OwnerId == playerId)
            {
                total += record.LoamDebt;
            }
        }

        return total;
    }

    public int GetAdvanceDebtLumen(int playerId)
    {
        var total = 0;
        foreach (var record in _advanceRecords)
        {
            if (record.OwnerId == playerId)
            {
                total += record.LumenDebt;
            }
        }

        return total;
    }

    public int GetAdvanceDueTicks(int playerId)
    {
        var nextDue = int.MaxValue;
        foreach (var record in _advanceRecords)
        {
            if (record.OwnerId == playerId && record.DueTick < nextDue)
            {
                nextDue = record.DueTick;
            }
        }

        return nextDue == int.MaxValue ? 0 : Math.Max(0, nextDue - Tick);
    }

    public bool IsInOwnFrame(int playerId, Vec2 position)
    {
        if (!_playerById.TryGetValue(playerId, out var player) || player.RaceId != "unwritten")
        {
            return false;
        }

        var radiusBonus = GetFrameRadiusBonus(playerId);
        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete ||
                building.OwnerId != playerId || building.Definition.FrameRadius <= 0f)
            {
                continue;
            }

            var radius = building.Definition.FrameRadius + radiusBonus;
            if (Vec2.DistanceSquared(building.Position, position) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    public bool IsRorghUnit(MatchUnit unit) =>
        unit.IsWilling || unit.Definition.RaceId == "rorgh";

    public double GetLatticeRadius(int playerId) =>
        4.5 + GetLatticeRadiusBonus(playerId);

    public bool IsLatticeSevered(MatchUnit unit) =>
        unit.StatusEffects.Any(status => status.Definition.BreaksLattice);

    public bool IsUnitSilenced(MatchUnit unit) =>
        unit.StatusEffects.Any(status => status.Definition.SilencesAbilities) ||
        (_dynamicWorld is not null && _dynamicWorld.IsPositionSilenced(unit.Body.Position));

    public int GetLatticeLinkCount(MatchUnit unit)
    {
        if (!unit.IsAlive || !IsRorghUnit(unit) || IsLatticeSevered(unit))
        {
            return 0;
        }

        var radius = GetLatticeRadius(unit.OwnerId);
        var radiusSquared = radius * radius;
        var links = 0;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Id == unit.Id ||
                other.OwnerId != unit.OwnerId || !IsRorghUnit(other) || IsLatticeSevered(other))
            {
                continue;
            }

            if (Vec2.DistanceSquared(other.Body.Position, unit.Body.Position) <= radiusSquared)
            {
                links++;
            }
        }

        return links;
    }

    public bool IsLatticeLinked(MatchUnit unit) =>
        unit.IsAlive && IsRorghUnit(unit) && GetLatticeLinkCount(unit) > 0;

    public bool IsInProcessionField(int playerId, Vec2 position)
    {
        if (!_playerById.TryGetValue(playerId, out var player) || player.RaceId != "rorgh")
        {
            return false;
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete ||
                building.OwnerId != playerId ||
                building.Definition.ProcessionRadius <= 0f)
            {
                continue;
            }

            if (Vec2.Distance(building.Position, position) <= building.Definition.ProcessionRadius)
            {
                return true;
            }
        }

        foreach (var field in _processionFields)
        {
            if (field.RemainingTicks <= 0 || field.OwnerId != playerId)
            {
                continue;
            }

            if (!_unitById.TryGetValue(field.SourceUnitId, out var source) ||
                !source.IsAlive ||
                source.OwnerId != field.OwnerId)
            {
                continue;
            }

            if (Vec2.Distance(field.Position, position) <= field.Radius)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsNearCompletedRorghStructure(MatchUnit unit, float radius = 4f)
    {
        if (!_playerById.TryGetValue(unit.OwnerId, out var owner) || owner.RaceId != "rorgh")
        {
            return false;
        }

        foreach (var building in _buildings)
        {
            if (building.IsAlive && building.IsComplete &&
                building.OwnerId == unit.OwnerId &&
                building.Definition.RaceId == "rorgh" &&
                Vec2.DistanceSquared(building.Position, unit.Body.Position) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    public int GetSeedChargeCap(int playerId)
    {
        if (!_playerById.ContainsKey(playerId))
        {
            return 0;
        }

        var choristers = _units.Count(unit =>
            unit.IsAlive && unit.OwnerId == playerId && unit.TypeId == "choir.chorister");
        return 3 + GetSeedChargeCapBonus(playerId) + choristers;
    }

    public int GetSeedRegenTicks(int playerId) =>
        Math.Max(40, 200 - GetSeedRegenReductionTicks(playerId));

    public bool IsChoirPlayer(int playerId) =>
        _playerById.TryGetValue(playerId, out var player) && player.RaceId == "choir";

    public bool IsInOwnCanopy(int playerId, Vec2 position) =>
        IsInCanopyGeometry(playerId, position) && !IsCanopySuppressedFor(playerId, position);

    private bool IsInCanopyGeometry(int playerId, Vec2 position)
    {
        if (!IsChoirPlayer(playerId))
        {
            return false;
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete ||
                building.OwnerId != playerId ||
                building.Definition.CanopyRadius <= 0f)
            {
                continue;
            }

            if (Vec2.Distance(building.Position, position) <= building.Definition.CanopyRadius)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsCanopySuppressedFor(int playerId, Vec2 position)
    {
        foreach (var zone in _canopyClearZones)
        {
            if (zone.RemainingTicks > 0 &&
                ArePlayersHostile(zone.SourcePlayerId, playerId) &&
                Vec2.DistanceSquared(zone.Position, position) <= zone.Radius * zone.Radius)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryClearCanopyAt(int sourcePlayerId, Vec2 position, float radius, int durationTicks)
    {
        if (radius <= 0f || durationTicks <= 0 || !_playerById.ContainsKey(sourcePlayerId))
        {
            return false;
        }

        var hasTargetCanopy = false;
        foreach (var player in _players)
        {
            if (player.RaceId == "choir" &&
                ArePlayersHostile(sourcePlayerId, player.Id) &&
                IsInCanopyGeometry(player.Id, position))
            {
                hasTargetCanopy = true;
                break;
            }
        }

        if (!hasTargetCanopy)
        {
            return false;
        }

        foreach (var zone in _canopyClearZones)
        {
            if (zone.SourcePlayerId == sourcePlayerId &&
                Vec2.DistanceSquared(zone.Position, position) < 0.25f)
            {
                zone.RemainingTicks = Math.Max(zone.RemainingTicks, durationTicks);
                return true;
            }
        }

        _canopyClearZones.Add(new MatchCanopyClearZone(
            _nextEntityId++,
            sourcePlayerId,
            position,
            radius,
            durationTicks));
        return true;
    }

    private void ApplyCanopyClearFromAttack(MatchUnit attacker, Vec2 targetPosition)
    {
        var firecart = attacker.TypeId == "earthans.firecart";
        TryClearCanopyAt(
            attacker.OwnerId,
            targetPosition,
            firecart ? 2.2f : 1.4f,
            firecart ? 80 : 50);
    }

    public string? GetActiveBiome(int playerId) =>
        _playerById.TryGetValue(playerId, out var player) ? player.SuccessionBiomeId : null;

    public string? GetPendingBiome(int playerId) =>
        _playerById.TryGetValue(playerId, out var player) ? player.PendingSuccessionBiomeId : null;

    public int GetSuccessionTransitionRemaining(int playerId) =>
        _playerById.TryGetValue(playerId, out var player) ? player.SuccessionTransitionTicks : 0;

    public int GetPackTacticsBonus(MatchUnit attacker, int targetEntityId)
    {
        if (!attacker.IsAlive || attacker.Definition.RaceId != "choir" ||
            _playerById.TryGetValue(attacker.OwnerId, out var owner) && owner.RaceId != "choir")
        {
            return 0;
        }

        var packmates = 0;
        foreach (var other in _units)
        {
            if (!other.IsAlive || other.Id == attacker.Id ||
                other.OwnerId != attacker.OwnerId ||
                other.Definition.RaceId != "choir" ||
                other.AttackTargetId != targetEntityId ||
                other.Order is not (UnitOrderKind.Attack or UnitOrderKind.AttackMove))
            {
                continue;
            }

            if (Vec2.DistanceSquared(other.Body.Position, attacker.Body.Position) <= 16f)
            {
                packmates++;
            }
        }

        var cap = 3 + GetPackTacticsCapBonus(attacker.OwnerId);
        return Math.Min(cap, packmates);
    }

    public int GetChoirBiomeDamageBonus(
        MatchUnit attacker,
        bool targetIsBuilding,
        IReadOnlyList<DamageTag> targetTags)
    {
        if (attacker.Definition.RaceId != "choir" ||
            !_playerById.TryGetValue(attacker.OwnerId, out var owner) ||
            owner.SuccessionBiomeId != "ember" ||
            !IsInOwnCanopy(owner.Id, attacker.Body.Position))
        {
            return 0;
        }

        if (!targetIsBuilding && !targetTags.Contains(DamageTag.Armored))
        {
            return 0;
        }

        return 4;
    }

    public int GetBuildingArmorTotal(MatchBuilding building)
    {
        var armor = building.Definition.Armor +
                    GetArmorBonus(building.OwnerId) +
                    GetEdictArmorBonus(building.OwnerId);
        if (building.Definition.RaceId == "choir" &&
            GetActiveBiome(building.OwnerId) == "bloom" &&
            IsInOwnCanopy(building.OwnerId, building.Position))
        {
            armor += 1;
        }

        return Math.Max(0, armor);
    }

    private int SumUpgradeEffect(int playerId, Func<UpgradeDefinition, int> selector)
    {
        if (!_playerById.TryGetValue(playerId, out var player))
        {
            return 0;
        }

        var total = 0;
        foreach (var upgradeId in player.Upgrades)
        {
            total += selector(_catalog.GetUpgrade(upgradeId));
        }

        return total;
    }

    private double SumUpgradeEffect(int playerId, Func<UpgradeDefinition, double> selector)
    {
        if (!_playerById.TryGetValue(playerId, out var player))
        {
            return 0.0;
        }

        var total = 0.0;
        foreach (var upgradeId in player.Upgrades)
        {
            total += selector(_catalog.GetUpgrade(upgradeId));
        }

        return total;
    }

    public int GetSupplyUsed(int playerId)
    {
        var used = 0;
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.OwnerId == playerId && !unit.IsEcho)
            {
                used += unit.Definition.Supply;
                foreach (var passenger in unit.CargoUnits)
                {
                    used += passenger.Definition.Supply;
                }
            }
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive || building.OwnerId != playerId)
            {
                continue;
            }

            foreach (var entry in building.Queue)
            {
                used += _catalog.GetUnit(entry.UnitTypeId).Supply;
            }
        }

        return used;
    }

    public int GetSupplyCap(int playerId)
    {
        var cap = 0;
        foreach (var building in _buildings)
        {
            if (building.IsAlive && building.IsComplete &&
                building.OwnerId == playerId && building.Definition.SupplyProvided > 0)
            {
                cap += building.Definition.SupplyProvided;
            }
        }

        return Math.Min(cap, _catalog.MaxSupply);
    }

    public void CopyVisibilityTo(int playerId, bool[] destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!_visibilityByPlayer.TryGetValue(playerId, out var visible))
        {
            throw new ArgumentOutOfRangeException(nameof(playerId), "Unknown player id.");
        }

        if (destination.Length < visible.Length)
        {
            throw new ArgumentException("Destination visibility buffer is too small.", nameof(destination));
        }

        Array.Copy(visible, destination, visible.Length);
    }

    public bool IsPositionVisibleTo(int playerId, Vec2 position)
    {
        if (!_visibilityByPlayer.TryGetValue(playerId, out var visible))
        {
            throw new ArgumentOutOfRangeException(nameof(playerId), "Unknown player id.");
        }

        var cell = GridGeometry.CellOf(position);
        return _grid.InBounds(cell) && visible[_grid.Index(cell)];
    }

    public bool IsEntityVisibleTo(int playerId, int entityId)
    {
        if (_unitById.TryGetValue(entityId, out var unit) && unit.IsAlive)
        {
            return IsUnitVisibleTo(playerId, unit);
        }

        if (!TryGetEntityInfo(entityId, out var info))
        {
            return false;
        }

        if (info.OwnerId == playerId)
        {
            return true;
        }

        return IsPositionVisibleTo(playerId, info.Position);
    }

    public bool IsUnitVisibleTo(int viewerPlayerId, MatchUnit unit)
    {
        if (!unit.IsAlive || !_playerById.ContainsKey(viewerPlayerId))
        {
            return false;
        }

        if (unit.StatusEffects.Any(status =>
                status.Definition.Id == "unwritten.actualized" &&
                _playerById.TryGetValue(status.SourceOwnerId, out var source) &&
                _playerById.TryGetValue(viewerPlayerId, out var viewer) &&
                viewer.TeamId == source.TeamId))
        {
            return true;
        }

        if (!ArePlayersHostile(viewerPlayerId, unit.OwnerId))
        {
            return true;
        }

        if (IsUnitStealthed(unit) && !HasDetectorCoverage(viewerPlayerId, unit.Body.Position))
        {
            return false;
        }

        return IsPositionVisibleTo(viewerPlayerId, unit.Body.Position);
    }

    private bool IsUnitStealthed(MatchUnit unit)
    {
        if (unit.IsStealthed)
        {
            return true;
        }

        return unit.TypeId == "choir.scythe_mantis" &&
               unit.Definition.RaceId == "choir" &&
               GetActiveBiome(unit.OwnerId) == "mire" &&
               IsInOwnCanopy(unit.OwnerId, unit.Body.Position);
    }

    private bool HasDetectorCoverage(int viewerPlayerId, Vec2 position)
    {
        if (!_playerById.TryGetValue(viewerPlayerId, out var viewer))
        {
            return false;
        }

        foreach (var candidate in _units)
        {
            if (!candidate.IsAlive || !candidate.Definition.IsDetector)
            {
                continue;
            }

            if (!_playerById.TryGetValue(candidate.OwnerId, out var owner) ||
                owner.TeamId != viewer.TeamId)
            {
                continue;
            }

            if (Vec2.Distance(candidate.Body.Position, position) <= candidate.Definition.Vision)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetEntityInfo(int entityId, out EntityInfo info)
    {
        if (_unitById.TryGetValue(entityId, out var unit) && unit.IsAlive)
        {
            info = new EntityInfo(unit.Id, unit.OwnerId, unit.Body.Position, unit.Definition.Radius, EntityKind.Unit);
            return true;
        }

        if (_buildingById.TryGetValue(entityId, out var building) && building.IsAlive)
        {
            info = new EntityInfo(building.Id, building.OwnerId, building.Position, building.Radius, EntityKind.Building);
            return true;
        }

        if (_standardById.TryGetValue(entityId, out var standard) && standard.IsAlive)
        {
            info = new EntityInfo(standard.Id, standard.OwnerId, standard.Position, standard.Radius, EntityKind.Standard);
            return true;
        }

        if (_destructibleById.TryGetValue(entityId, out var destructible) && destructible.IsAlive)
        {
            info = new EntityInfo(destructible.Id, -1, destructible.Position, destructible.Radius, EntityKind.Destructible);
            return true;
        }

        info = default;
        return false;
    }

    private MatchBuilding SpawnBuilding(
        int ownerId,
        BuildingDefinition definition,
        Vec2 position,
        bool isComplete,
        int buildProgressTicks,
        int hp,
        ResourceNode? boundNode)
    {
        var id = _nextEntityId++;
        var body = new UnitBody(
            id,
            position,
            definition.Radius,
            mass: 0f,
            maxSpeed: 0f,
            MovementClass.Terrestrial,
            immovable: true,
            CollisionLayer.Ground);
        var building = new MatchBuilding(
            id,
            ownerId,
            definition,
            position,
            hp,
            isComplete,
            buildProgressTicks,
            body);
        if (boundNode is not null)
        {
            building.BoundNodeId = boundNode.Id;
            boundNode.ExtractorBuildingId = id;
        }

        _buildings.Add(building);
        _buildingById.Add(id, building);
        var footprint = ComputeFootprintCells(position, definition.Radius);
        _blockedCells.UnionWith(footprint);
        EvacuateUnitsFromFootprint(position, definition.Radius, footprint);
        return building;
    }

    private bool HasPassableNeighbor(MatchUnit unit, GridPos cell)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                var neighbor = new GridPos(cell.X + dx, cell.Y + dy);
                if (!_grid.InBounds(neighbor) ||
                    _blockedCells.Contains(neighbor) ||
                    !_grid.IsPassable(neighbor, unit.Definition.MovementClass, _table))
                {
                    continue;
                }

                if (CrowdMover.CanOccupy(
                        GridGeometry.CellCenter(neighbor),
                        _grid,
                        _table,
                        unit.Definition.MovementClass,
                        unit.Definition.Radius))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void EvacuateUnitsFromFootprint(Vec2 center, float buildingRadius, List<GridPos> footprint)
    {
        foreach (var unit in _units.OrderBy(unit => unit.Id))
        {
            if (!unit.IsAlive ||
                unit.IsCarried ||
                unit.Definition.MovementClass == MovementClass.Air)
            {
                continue;
            }

            var cell = GridGeometry.CellOf(unit.Body.Position);
            if (!_blockedCells.Contains(cell) || HasPassableNeighbor(unit, cell))
            {
                continue;
            }

            var startRadius = buildingRadius + unit.Definition.Radius + 0.25f;
            var maxRadius = startRadius + 8f;
            var angleOffset = ((unit.Id * 7) % 24) * (MathF.PI * 2f / 24f);
            Vec2? evacuationPoint = null;
            for (var radius = startRadius; radius <= maxRadius && evacuationPoint is null; radius += 0.35f)
            {
                var steps = Math.Max(12, (int)MathF.Ceiling(MathF.PI * 2f * radius / 0.5f));
                for (var i = 0; i < steps; i++)
                {
                    var angle = angleOffset + i * (MathF.PI * 2f / steps);
                    var candidate = center + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                    var candidateCell = GridGeometry.CellOf(candidate);
                    if (!_grid.InBounds(candidateCell) ||
                        _blockedCells.Contains(candidateCell) ||
                        !CrowdMover.CanOccupy(candidate, _grid, _table, unit.Definition.MovementClass, unit.Definition.Radius))
                    {
                        continue;
                    }

                    evacuationPoint = candidate;
                    break;
                }
            }

            if (evacuationPoint is not Vec2 spot)
            {
                continue;
            }

            unit.Body.Position = spot;
            unit.Body.Stop();
            unit.HasPathTarget = false;
            unit.PathTarget = Vec2.Zero;
            unit.RepathTicks = 0;
        }
    }

    private MatchUnit SpawnUnit(int ownerId, UnitDefinition definition, Vec2 position, bool countAsTrained)
    {
        var id = _nextEntityId++;
        var body = new UnitBody(
            id,
            position,
            definition.Radius,
            definition.Mass,
            definition.Speed,
            definition.MovementClass);
        var unit = new MatchUnit(id, ownerId, definition, body);
        if (_playerById.TryGetValue(ownerId, out var scaledOwner) &&
            IsHostileToHuman(ownerId) &&
            MathF.Abs(EnemyHpMultiplier - 1f) > 1e-5f &&
            _scenario.Story is not null)
        {
            unit.MaxHp = Math.Max(1, (int)MathF.Round(unit.MaxHp * EnemyHpMultiplier));
            unit.Hp = unit.MaxHp;
        }

        if (scaledOwner is not null &&
            scaledOwner.RaceId == "rorgh" &&
            scaledOwner.PerspectiveUnwritten &&
            !definition.IsWorker &&
            definition.RaceId == "rorgh")
        {
            unit.DecoyAvailable = true;
        }

        _units.Add(unit);
        _unitById.Add(id, unit);
        AddUnitToTeamList(unit);
        if (countAsTrained && scaledOwner is not null)
        {
            scaledOwner.UnitsTrained++;
            if (definition.IsWorker)
            {
                scaledOwner.WorkersTrained++;
            }
        }

        if (scaledOwner is not null &&
            scaledOwner.RaceId == "unwritten" &&
            !definition.IsWorker)
        {
            CreateEcho(unit);
        }

        return unit;
    }

    public int SpawnScriptedUnits(int ownerId, string unitTypeId, int count, Vec2 near)
    {
        if (!_playerById.TryGetValue(ownerId, out var player))
        {
            throw new ArgumentOutOfRangeException(nameof(ownerId), "Unknown player id.");
        }

        if (count <= 0 || !_catalog.Units.TryGetValue(unitTypeId, out var definition) ||
            definition.RaceId != player.RaceId)
        {
            return 0;
        }

        var spawned = 0;
        for (var i = 0; i < count; i++)
        {
            var spawn = FindSpawnPoint(near, 0.85f + i * 0.15f, definition);
            if (spawn is null)
            {
                break;
            }

            SpawnUnit(ownerId, definition, spawn.Value, countAsTrained: false);
            spawned++;
        }

        return spawned;
    }

    private MatchPlayer? PlayerForSlot(int slot) =>
        _players.FirstOrDefault(player => player.StartSlot == slot);

    private void SpawnPreplacedEntities()
    {
        foreach (var building in _scenario.PreplacedBuildings.OrderBy(entry => entry.Id, StringComparer.Ordinal))
        {
            var owner = PlayerForSlot(building.OwnerSlot);
            if (owner is null ||
                !_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var definition) ||
                (definition.RaceId != owner.RaceId && _activeTrials is not { IsInvertedRegister: true }))
            {
                continue;
            }

            var spawned = SpawnBuilding(
                owner.Id,
                definition,
                building.Position,
                building.IsComplete,
                building.IsComplete ? definition.BuildTicks : 0,
                building.IsComplete ? definition.MaxHp : Math.Max(1, definition.MaxHp / 10),
                boundNode: null);
            spawned.Tag = building.Tag;
        }

        foreach (var unit in _scenario.PreplacedUnits.OrderBy(entry => entry.Id, StringComparer.Ordinal))
        {
            var owner = PlayerForSlot(unit.OwnerSlot);
            if (owner is null ||
                !_catalog.Units.TryGetValue(unit.UnitTypeId, out var definition) ||
                (definition.RaceId != owner.RaceId && _activeTrials is not { IsInvertedRegister: true }))
            {
                continue;
            }

            var spawned = SpawnUnit(owner.Id, definition, unit.Position, countAsTrained: false);
            spawned.Tag = unit.Tag;
            ConfigureStoryUnitFromPreplaced(spawned, unit);
            if (string.Equals(unit.InitialOrder, "hold", StringComparison.OrdinalIgnoreCase))
            {
                spawned.Body.Stop();
                spawned.Order = UnitOrderKind.Hold;
            }
        }
    }

    /// <summary>The deterministic trigger runtime, or null when the scenario has no triggers or areas.</summary>
    public MapTriggerRuntime? TriggerRuntime => _triggerRuntime;

    public IReadOnlyList<MapTriggerMessage> TriggerMessages =>
        _triggerRuntime?.Messages ?? (IReadOnlyList<MapTriggerMessage>)Array.Empty<MapTriggerMessage>();

    public IReadOnlyList<MapTriggerPing> TriggerPings =>
        _triggerRuntime?.Pings ?? (IReadOnlyList<MapTriggerPing>)Array.Empty<MapTriggerPing>();

    public string? TriggerOutcomeReason { get; private set; }

    private void SimulateMovement()
    {
        if (_units.Count == 0 && _buildings.Count == 0)
        {
            return;
        }

        _movementBodies.Clear();
        foreach (var unit in _units)
        {
            if (unit.IsAlive)
            {
                _movementBodies.Add(unit.Body);
            }
        }

        foreach (var building in _buildings)
        {
            if (building.IsAlive)
            {
                _movementBodies.Add(building.Body);
            }
        }

        foreach (var destructible in _destructibles)
        {
            if (destructible.IsAlive)
            {
                _movementBodies.Add(destructible.Body);
            }
        }

        _crowdMover.Step(_movementBodies, _grid, _table, 1f / _catalog.TickRate);
    }

    private void UpdateWatchtowers()
    {
        if (_watchtowers.Count == 0)
        {
            return;
        }

        foreach (var tower in _watchtowers)
        {
            var firstTeam = -1;
            var contested = false;
            var radiusSquared = tower.CaptureRadius * tower.CaptureRadius;
            foreach (var unit in _units)
            {
                if (!unit.IsAlive || unit.IsCarried ||
                    Vec2.DistanceSquared(unit.Body.Position, tower.Position) > radiusSquared ||
                    !TryGetTeamId(unit.OwnerId, out var teamId))
                {
                    continue;
                }

                if (firstTeam < 0)
                {
                    firstTeam = teamId;
                }
                else if (firstTeam != teamId)
                {
                    contested = true;
                    break;
                }
            }

            if (contested)
            {
                tower.IsContested = true;
                tower.ControllingTeamId = null;
            }
            else if (firstTeam >= 0)
            {
                tower.IsContested = false;
                tower.ControllingTeamId = firstTeam;
            }
            else
            {
                tower.IsContested = false;
            }
        }
    }

    private void UpdateVisibility()
    {
        foreach (var visible in _visibilityByPlayer.Values)
        {
            Array.Clear(visible);
        }

        if (IsSandbox)
        {
            foreach (var visible in _visibilityByPlayer.Values)
            {
                Array.Fill(visible, true);
            }

            return;
        }

        foreach (var list in _teamVisibilityScratch.Values)
        {
            list.Clear();
        }

        foreach (var player in _players)
        {
            if (!_visibilityByPlayer.TryGetValue(player.Id, out var playerVisible))
            {
                continue;
            }

            if (!_teamVisibilityScratch.TryGetValue(player.TeamId, out var teamList))
            {
                teamList = new List<bool[]>();
                _teamVisibilityScratch[player.TeamId] = teamList;
            }

            teamList.Add(playerVisible);
        }

        foreach (var unit in _units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var vision = GetUnitVision(unit) +
                         (IsInWater(unit.Body.Position) ? unit.Definition.WaterTraits.VisionBonus : 0.0);
            var observerElevation = GetVisionElevation(unit.Body.Position, unit.Definition.MovementClass);
            RevealToAllies(unit.OwnerId, unit.Body.Position, vision, observerElevation);
        }

        foreach (var building in _buildings)
        {
            if (building.IsAlive && building.IsComplete)
            {
                var observerElevation = GetVisionElevation(building.Position, MovementClass.Terrestrial);
                RevealToAllies(building.OwnerId, building.Position, building.Definition.Vision, observerElevation);
            }
        }

        foreach (var scan in _scans)
        {
            if (scan.RemainingTicks > 0)
            {
                // Arcane/aerial scans look over elevation shelves.
                RevealToAllies(scan.OwnerId, scan.Position, scan.Radius, 3);
            }
        }

        foreach (var tower in _watchtowers)
        {
            if (tower.ControllingTeamId is not int controllingTeamId)
            {
                continue;
            }

            foreach (var player in _players)
            {
                if (player.TeamId == controllingTeamId &&
                    _visibilityByPlayer.TryGetValue(player.Id, out var visible))
                {
                    // Watchtowers overlook lower shelves and the high ground around them.
                    Reveal(visible, tower.Position, tower.Vision, 3);
                }
            }
        }

        if (_triggerRuntime is not null)
        {
            foreach (var reveal in _triggerRuntime.ActiveReveals)
            {
                if (!reveal.Permanent && reveal.RemainingTicks <= 0)
                {
                    continue;
                }

                foreach (var player in _players)
                {
                    if (player.TeamId == reveal.TeamId &&
                        _visibilityByPlayer.TryGetValue(player.Id, out var visible))
                    {
                        Reveal(visible, reveal.Position, reveal.Radius, 3);
                    }
                }
            }
        }
    }

    private void RevealToAllies(int ownerId, Vec2 position, double radius, int maxElevation = 3)
    {
        if (!_playerById.TryGetValue(ownerId, out var owner))
        {
            return;
        }

        if (_teamVisibilityScratch.TryGetValue(owner.TeamId, out var teamVisible))
        {
            for (var i = 0; i < teamVisible.Count; i++)
            {
                Reveal(teamVisible[i], position, radius, maxElevation);
            }

            return;
        }

        foreach (var player in _players)
        {
            if (player.TeamId == owner.TeamId &&
                _visibilityByPlayer.TryGetValue(player.Id, out var visible))
            {
                Reveal(visible, position, radius, maxElevation);
            }
        }
    }

    private void EnsureRevealRuns()
    {
        if (ReferenceEquals(_revealRunsGrid, _grid) && _revealRuns is not null)
        {
            return;
        }

        _revealRunsGrid = _grid;
        var width = _grid.Width;
        var height = _grid.Height;
        var elevations = _grid.ElevationCells;
        var runs = new int[3][][];
        for (var threshold = 0; threshold < 3; threshold++)
        {
            var rows = new int[height][];
            var row = new int[Math.Max(1, width) * 2];
            for (var y = 0; y < height; y++)
            {
                var count = 0;
                var x = 0;
                var rowOffset = y * width;
                while (x < width)
                {
                    while (x < width && elevations[rowOffset + x] > threshold)
                    {
                        x++;
                    }

                    if (x >= width)
                    {
                        break;
                    }

                    var start = x;
                    while (x < width && elevations[rowOffset + x] <= threshold)
                    {
                        x++;
                    }

                    if (count + 2 > row.Length)
                    {
                        Array.Resize(ref row, row.Length * 2);
                    }

                    row[count++] = start;
                    row[count++] = x - 1;
                }

                var rowRuns = new int[count];
                Array.Copy(row, rowRuns, count);
                rows[y] = rowRuns;
            }

            runs[threshold] = rows;
        }

        _revealRuns = runs;
    }

    /// <summary>
    /// High-ground sightline rule: ground observers see cells at their own elevation or
    /// lower; flying observers ignore elevation and units standing on a connecting ramp
    /// gain the higher adjacent tier. Watchtowers and scans bypass the check explicitly.
    /// </summary>
    private int GetVisionElevation(Vec2 position, MovementClass movementClass)
    {
        if (!_grid.HasElevation || movementClass == MovementClass.Air)
        {
            return 3;
        }

        var cell = GridGeometry.CellOf(position);
        if (!_grid.InBounds(cell))
        {
            return 0;
        }

        var level = _grid.GetElevation(cell);
        if (!_grid.IsRamp(cell))
        {
            return level;
        }

        var highest = Math.Min(3, level + 1);
        foreach (var neighbor in new[]
                 {
                     new GridPos(cell.X + 1, cell.Y),
                     new GridPos(cell.X - 1, cell.Y),
                     new GridPos(cell.X, cell.Y + 1),
                     new GridPos(cell.X, cell.Y - 1)
                 })
        {
            if (_grid.InBounds(neighbor) && _grid[neighbor] == TerrainKind.Land)
            {
                highest = Math.Max(highest, _grid.GetElevation(neighbor));
            }
        }

        return Math.Min(3, highest);
    }

    private void Reveal(bool[] visible, Vec2 position, double radius, int maxElevation = 3)
    {
        var radiusSquared = radius * radius;
        var minY = Math.Max(0, (int)Math.Floor(position.Y - radius));
        var maxY = Math.Min(_grid.Height - 1, (int)Math.Floor(position.Y + radius));
        var width = _grid.Width;
        var checkElevation = _grid.HasElevation && maxElevation < 3;
        var maxElevationByte = (byte)Math.Clamp(maxElevation, 0, 3);

        for (var y = minY; y <= maxY; y++)
        {
            var dy = y + 0.5f - position.Y;
            var dySquared = dy * dy;
            if (dySquared > radiusSquared)
            {
                continue;
            }

            var dxMax = Math.Sqrt(Math.Max(0.0, radiusSquared - dySquared));
            var xStart = (int)Math.Ceiling(position.X - dxMax - 0.5);
            var xEnd = (int)Math.Floor(position.X + dxMax - 0.5);
            while (xStart <= xEnd)
            {
                var dx = xStart + 0.5f - position.X;
                if ((double)dx * dx + dySquared <= radiusSquared)
                {
                    break;
                }

                xStart++;
            }

            while (xEnd >= xStart)
            {
                var dx = xEnd + 0.5f - position.X;
                if ((double)dx * dx + dySquared <= radiusSquared)
                {
                    break;
                }

                xEnd--;
            }

            if (xStart < 0)
            {
                xStart = 0;
            }

            if (xEnd >= width)
            {
                xEnd = width - 1;
            }

            if (xStart > xEnd)
            {
                continue;
            }

            var row = y * width;
            if (!checkElevation)
            {
                Array.Fill(visible, true, row + xStart, xEnd - xStart + 1);
            }
            else
            {
                EnsureRevealRuns();
                var rowRuns = _revealRuns![maxElevationByte][y];
                for (var r = 0; r < rowRuns.Length; r += 2)
                {
                    var lo = Math.Max(xStart, rowRuns[r]);
                    var hi = Math.Min(xEnd, rowRuns[r + 1]);
                    if (lo <= hi)
                    {
                        Array.Fill(visible, true, row + lo, hi - lo + 1);
                    }
                }
            }
        }
    }

    private void UpdateProjectiles()
    {
        if (_projectiles.Count == 0)
        {
            return;
        }

        var dt = 1f / _catalog.TickRate;
        var writeIndex = 0;
        var projectileCount = _projectiles.Count;
        for (var i = 0; i < projectileCount; i++)
        {
            var projectile = _projectiles[i];
            if (!projectile.IsAlive)
            {
                continue;
            }

            if (!TryGetEntityInfo(projectile.TargetEntityId, out var target))
            {
                projectile.IsAlive = false;
                continue;
            }

            var toTarget = target.Position - projectile.Position;
            var distance = toTarget.Length;
            var step = projectile.Speed * dt;
            if (distance <= step + 0.02f)
            {
                projectile.Position = target.Position;
                DamageEntity(projectile.TargetEntityId, projectile.Source);
                projectile.IsAlive = false;
                continue;
            }

            if (distance > 1e-5f)
            {
                projectile.Position += toTarget / distance * step;
            }

            projectile.RemainingTicks--;
            if (projectile.RemainingTicks <= 0)
            {
                projectile.IsAlive = false;
                continue;
            }

            _projectiles[writeIndex++] = projectile;
        }

        if (writeIndex < projectileCount)
        {
            _projectiles.RemoveRange(writeIndex, projectileCount - writeIndex);
        }
    }

    private void UpdatePlayerCooldowns()
    {
        foreach (var player in _players)
        {
            if (player.EdictCooldownTicks > 0)
            {
                player.EdictCooldownTicks--;
            }

            if (player.CallBannersCooldownTicks > 0)
            {
                player.CallBannersCooldownTicks--;
            }

            if (player.CensusCooldownTicks > 0)
            {
                player.CensusCooldownTicks--;
            }

            if (player.SurveyCooldownTicks > 0)
            {
                player.SurveyCooldownTicks--;
            }

            if (player.WarpCooldownTicks > 0)
            {
                player.WarpCooldownTicks--;
            }

            if (player.RevisionCooldownTicks > 0)
            {
                player.RevisionCooldownTicks--;
            }
        }
    }

    private void UpdateProcessionFields()
    {
        if (_processionFields.Count == 0)
        {
            return;
        }

        for (var i = _processionFields.Count - 1; i >= 0; i--)
        {
            var field = _processionFields[i];
            field.RemainingTicks--;
            var sourceAlive = _unitById.TryGetValue(field.SourceUnitId, out var source) &&
                              source.IsAlive &&
                              source.OwnerId == field.OwnerId;
            if (field.RemainingTicks <= 0 || !sourceAlive)
            {
                _processionFields.RemoveAt(i);
            }
        }
    }

    private void UpdateScans()
    {
        for (var i = _scans.Count - 1; i >= 0; i--)
        {
            var scan = _scans[i];
            scan.RemainingTicks--;
            if (scan.RemainingTicks <= 0)
            {
                _scans.RemoveAt(i);
            }
        }
    }

    private sealed class MatchScan
    {
        public MatchScan(int ownerId, Vec2 position, float radius, int remainingTicks)
        {
            OwnerId = ownerId;
            Position = position;
            Radius = radius;
            RemainingTicks = remainingTicks;
        }

        public int OwnerId { get; }

        public Vec2 Position { get; }

        public float Radius { get; }

        public int RemainingTicks { get; set; }
    }

    private int GetEdictArmorBonus(int playerId) =>
        _playerById.TryGetValue(playerId, out var player) && player.EdictId == "mountain" ? 1 : 0;

    private float GetEdictSpeedMultiplier(int playerId) =>
        _playerById.TryGetValue(playerId, out var player) && player.EdictId == "river" ? 1.15f : 1f;

    private void UpdateStatusEffects()
    {
        var applyPeriodic = Tick > 0 && Tick % _catalog.TickRate == 0;
        var unitCount = _units.Count;
        for (var unitIndex = 0; unitIndex < unitCount; unitIndex++)
        {
            var unit = _units[unitIndex];
            if (applyPeriodic && unit.IsAlive &&
                unit.Definition.RaceId == "choir" &&
                GetActiveBiome(unit.OwnerId) == "bloom" &&
                IsInOwnCanopy(unit.OwnerId, unit.Body.Position) &&
                unit.Hp < unit.MaxHp)
            {
                unit.Hp = Math.Min(unit.MaxHp, unit.Hp + 2);
            }

            if (unit.IsAlive && unit.ExpiresAtTick is int expiresAt && expiresAt <= Tick)
            {
                unit.IsAlive = false;
                continue;
            }

            if (!unit.IsAlive || unit.ActiveStatuses.Count == 0)
            {
                continue;
            }

            for (var i = unit.ActiveStatuses.Count - 1; i >= 0; i--)
            {
                var status = unit.ActiveStatuses[i];
                var definition = status.Definition;
                if (applyPeriodic)
                {
                    if (definition.DamagePerSecond > 0)
                    {
                        ApplyRawStatusDamage(unit, definition.DamagePerSecond);
                        if (!unit.IsAlive)
                        {
                            break;
                        }
                    }

                    if (definition.HealPerSecond > 0)
                    {
                        unit.Hp = Math.Min(unit.MaxHp, unit.Hp + definition.HealPerSecond);
                    }
                }

                status.RemainingTicks--;
                if (status.RemainingTicks <= 0)
                {
                    unit.ActiveStatuses.RemoveAt(i);
                }
            }

            if (unit.IsAlive)
            {
                unit.Body.SpeedMultiplier = ComputeUnitSpeedMultiplier(unit);
            }
        }
    }

    private void ApplyRawStatusDamage(MatchUnit unit, int amount)
    {
        if (amount <= 0 || !unit.IsAlive || IsUnitInvulnerable(unit))
        {
            return;
        }

        var remaining = amount;
        if (unit.Shield > 0)
        {
            var absorbed = Math.Min(unit.Shield, remaining);
            unit.Shield -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0)
        {
            unit.Hp = Math.Max(0, unit.Hp - remaining);
            if (unit.Hp == 0)
            {
                unit.IsAlive = false;
            }
        }
    }

    public int GetUnitAttackBonus(MatchUnit unit) =>
        unit.StatusEffects.Sum(status => status.Definition.AttackBonus) +
        SumBuildingAura(unit, building => building.AuraAttackBonus) +
        (unit.Reading == UnitReading.B ? 2 : 0);

    public int GetUnitArmorTotal(MatchUnit unit)
    {
        var armor = unit.Definition.Armor + GetArmorBonus(unit.OwnerId) +
                    GetEdictArmorBonus(unit.OwnerId) +
                    (ProtectsInfantry(unit) && FindProtectingStandard(unit) is not null ? 1 : 0) +
                    unit.StatusEffects.Sum(status => status.Definition.ArmorBonus) +
                    SumBuildingAura(unit, building => building.AuraArmorBonus) +
                    (unit.Reading == UnitReading.B ? -1 : 0);
        if (IsRorghUnit(unit))
        {
            if (IsLatticeLinked(unit))
            {
                armor += 1 + GetLatticeArmorBonus(unit.OwnerId);
            }

            if (_playerById.TryGetValue(unit.OwnerId, out var owner) &&
                owner.PerspectiveEarthans &&
                IsNearCompletedRorghStructure(unit))
            {
                armor += 1;
            }

            if (unit.IsWilling)
            {
                armor += 1;
            }
        }

        return Math.Max(0, armor);
    }

    public double GetUnitVision(MatchUnit unit)
    {
        var vision = unit.Definition.Vision + GetVisionBonus(unit.OwnerId);
        for (var i = 0; i < unit.StatusEffects.Count; i++)
        {
            vision += unit.StatusEffects[i].Definition.VisionBonus;
        }

        if (unit.Reading == UnitReading.B)
        {
            vision += 1.0;
        }

        if (_buildings.Count > 0)
        {
            vision += SumBuildingAura(unit, building => building.AuraVisionBonus);
        }

        if (_doctrineModifiers is not null && IsDoctrineBeneficiary(unit.OwnerId))
        {
            vision *= GetDoctrineModifier("vision_multiplier", 1f);
        }

        if (_dynamicWorld is not null && _dynamicWorld.QuietZones.Count > 0)
        {
            vision *= _dynamicWorld.GetVisionMultiplier(unit.Body.Position);
        }

        return Math.Max(1.0, vision);
    }

    private static bool ProtectsInfantry(MatchUnit unit) =>
        !unit.Definition.IsWorker && unit.Definition.RaceId == "earthans";

    private MatchStandard? FindProtectingStandard(MatchUnit unit)
    {
        if (!ProtectsInfantry(unit))
        {
            return null;
        }

        MatchStandard? best = null;
        var bestDistance = float.MaxValue;
        foreach (var standard in _standards)
        {
            if (!standard.IsAlive || standard.OwnerId != unit.OwnerId)
            {
                continue;
            }

            var distance = Vec2.DistanceSquared(standard.Position, unit.Body.Position);
            if (distance <= standard.AuraRadius * standard.AuraRadius && distance <= bestDistance)
            {
                bestDistance = distance;
                best = standard;
            }
        }

        return best;
    }

    private int SumBuildingAura(MatchUnit unit, Func<BuildingDefinition, int> selector)
    {
        var total = 0;
        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete ||
                building.OwnerId != unit.OwnerId ||
                building.Definition.AuraRadius <= 0f ||
                Vec2.Distance(building.Position, unit.Body.Position) > building.Definition.AuraRadius)
            {
                continue;
            }

            total += selector(building.Definition);
        }

        return total;
    }

    private double SumBuildingAura(MatchUnit unit, Func<BuildingDefinition, double> selector)
    {
        var total = 0.0;
        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete ||
                building.OwnerId != unit.OwnerId ||
                building.Definition.AuraRadius <= 0f ||
                Vec2.Distance(building.Position, unit.Body.Position) > building.Definition.AuraRadius)
            {
                continue;
            }

            total += selector(building.Definition);
        }

        return total;
    }

    public float ComputeUnitSpeedMultiplier(MatchUnit unit)
    {
        var multiplier = 1f;
        var disabled = false;
        foreach (var status in unit.StatusEffects)
        {
            multiplier *= status.Definition.SpeedMultiplier;
            disabled |= status.Definition.DisablesMovement;
        }

        multiplier *= GetEdictSpeedMultiplier(unit.OwnerId);
        if (_doctrineModifiers is not null && IsDoctrineBeneficiary(unit.OwnerId))
        {
            multiplier *= GetDoctrineModifier("pack_speed_multiplier", 1f);
        }

        if (_dynamicWorld is not null && _dynamicWorld.QuietZones.Count > 0)
        {
            multiplier *= _dynamicWorld.GetMovementSpeedMultiplier(unit.Body.Position);
        }

        if (_playerById.TryGetValue(unit.OwnerId, out var owner) &&
            owner.RaceId == "choir" &&
            owner.SuccessionBiomeId == "mire" &&
            IsInOwnCanopy(owner.Id, unit.Body.Position))
        {
            multiplier *= 1.15f;
        }

        if (unit.Definition.RaceId == "choir" || unit.OwnerId >= 0)
        {
            foreach (var player in _players)
            {
                if (player.RaceId == "choir" &&
                    player.SuccessionBiomeId == "mire" &&
                    ArePlayersHostile(unit.OwnerId, player.Id) &&
                    IsInOwnCanopy(player.Id, unit.Body.Position))
                {
                    multiplier *= 0.9f;
                    break;
                }
            }
        }

        if (unit.IsWilling)
        {
            multiplier *= 1.1f;
        }

        return disabled ? 0f : Math.Max(0f, multiplier);
    }

    private void UpdateChoirSystems()
    {
        if (!_hasChoirPlayer && _canopyClearZones.Count == 0 && _remains.Count == 0)
        {
            return;
        }

        for (var i = _canopyClearZones.Count - 1; i >= 0; i--)
        {
            var zone = _canopyClearZones[i];
            zone.RemainingTicks--;
            if (zone.RemainingTicks <= 0)
            {
                _canopyClearZones.RemoveAt(i);
            }
        }

        for (var i = _remains.Count - 1; i >= 0; i--)
        {
            if (_remains[i].Remaining <= 0 || _remains[i].ExpiresAtTick <= Tick)
            {
                _remains.RemoveAt(i);
            }
        }

        foreach (var player in _players)
        {
            if (player.RaceId != "choir")
            {
                continue;
            }

            var hearthroots = _buildings.Count(building =>
                building.IsAlive && building.IsComplete &&
                building.OwnerId == player.Id &&
                building.Definition.Role == BuildingRole.Headquarters);
            var hearttreePositions = _buildings
                .Where(building =>
                    building.IsAlive && building.IsComplete &&
                    building.OwnerId == player.Id &&
                    building.TypeId == "choir.hearttree")
                .Select(building => building.Position)
                .ToArray();
            var hearttrees = hearttreePositions.Length;

            if (hearthroots > 0)
            {
                var cap = GetSeedChargeCap(player.Id);
                if (player.SeedCharges < cap)
                {
                    player.SeedChargeTimer++;
                    if (player.SeedChargeTimer >= GetSeedRegenTicks(player.Id))
                    {
                        player.SeedChargeTimer = 0;
                        player.SeedCharges = Math.Min(cap, player.SeedCharges + 1);
                    }
                }
                else
                {
                    player.SeedChargeTimer = 0;
                }
            }

            var matureSources = hearttrees + hearthroots;
            if (matureSources > 0)
            {
                player.BiomassTrickleTimer++;
                if (player.BiomassTrickleTimer >= 80)
                {
                    player.BiomassTrickleTimer = 0;
                    player.Biomass += matureSources;
                }
            }
            else
            {
                player.BiomassTrickleTimer = 0;
            }

            if (player.PendingSuccessionBiomeId is not null)
            {
                if (hearttrees == 0)
                {
                    player.PendingSuccessionBiomeId = null;
                    player.SuccessionTransitionTicks = 0;
                }
                else
                {
                    var unsuppressedHearttrees = hearttreePositions.Count(position =>
                        !IsCanopySuppressedFor(player.Id, position));
                    if (unsuppressedHearttrees > 0)
                    {
                        player.SuccessionTransitionTicks--;
                        if (player.SuccessionTransitionTicks <= 0)
                        {
                            player.SuccessionBiomeId = player.PendingSuccessionBiomeId;
                            player.PendingSuccessionBiomeId = null;
                            player.SuccessionTransitionTicks = 0;
                        }
                    }
                }
            }
            else if (player.SuccessionBiomeId is not null && hearttrees == 0)
            {
                player.SuccessionBiomeId = null;
            }
        }

        if (Tick % 10 == 0 && _remains.Count > 0)
        {
            foreach (var remains in _remains.OrderBy(remains => remains.Id).ToArray())
            {
                if (remains.Remaining <= 0)
                {
                    continue;
                }

                MatchUnit? nearest = null;
                var bestDistance = 6.25f;
                foreach (var unit in _units)
                {
                    if (!unit.IsAlive || !unit.Definition.IsWorker ||
                        unit.Definition.RaceId != "choir" ||
                        !_playerById.TryGetValue(unit.OwnerId, out var owner) ||
                        owner.RaceId != "choir")
                    {
                        continue;
                    }

                    var distance = Vec2.DistanceSquared(unit.Body.Position, remains.Position);
                    if (distance <= bestDistance &&
                        (nearest is null || distance < bestDistance ||
                         MathF.Abs(distance - bestDistance) <= 1e-6f && unit.Id < nearest.Id))
                    {
                        bestDistance = distance;
                        nearest = unit;
                    }
                }

                if (nearest is null || !_playerById.TryGetValue(nearest.OwnerId, out var collector))
                {
                    continue;
                }

                collector.Biomass++;
                remains.Remaining--;
            }

            _remains.RemoveAll(remains => remains.Remaining <= 0);
        }
    }

    private bool ConsumeDecoy(MatchUnit target)
    {
        if (!target.IsAlive || !target.DecoyAvailable || !IsRorghUnit(target) || target.Definition.IsWorker)
        {
            return false;
        }

        target.DecoyAvailable = false;
        return true;
    }

    private void GrantTestimonyForDeath(MatchUnit unit)
    {
        ActiveStatusEffect? welcomed = null;
        foreach (var status in unit.StatusEffects)
        {
            if (status.Definition.Id == "rorgh.welcomed")
            {
                welcomed = status;
                break;
            }
        }

        if (welcomed is null ||
            !_playerById.TryGetValue(welcomed.SourceOwnerId, out var owner) ||
            owner.RaceId != "rorgh")
        {
            return;
        }

        var amount = 1 + GetTestimonyBonus(owner.Id);
        switch (unit.Definition.RaceId)
        {
            case "earthans":
                owner.TestimonyEarthans += amount;
                if (!owner.PerspectiveEarthans)
                {
                    owner.PerspectiveEarthans = true;
                }
                break;
            case "choir":
                owner.TestimonyChoir += amount;
                if (!owner.PerspectiveChoir)
                {
                    owner.PerspectiveChoir = true;
                }
                break;
            case "unwritten":
                owner.TestimonyUnwritten += amount;
                if (!owner.PerspectiveUnwritten)
                {
                    owner.PerspectiveUnwritten = true;
                    foreach (var own in _units)
                    {
                        if (own.IsAlive && own.OwnerId == owner.Id &&
                            !own.Definition.IsWorker && own.Definition.RaceId == "rorgh")
                        {
                            own.DecoyAvailable = true;
                        }
                    }
                }
                break;
        }
    }

    private bool IsIntegratableTarget(MatchUnit target)
    {
        if (target.Definition.RaceId == "rorgh")
        {
            return false;
        }

        if (target.Definition.IsWorker)
        {
            return true;
        }

        return target.Definition.Supply <= 2 &&
               target.Definition.AttackRange <= 4.5f &&
               !target.Definition.Tags.Contains(DamageTag.Massive) &&
               !target.Definition.IsDetector;
    }

    public MatchUnit? GetEcho(MatchUnit actual)
    {
        if (!actual.IsAlive || actual.IsEcho || actual.EchoUnitId is not int echoId)
        {
            return null;
        }

        return _unitById.TryGetValue(echoId, out var echo) && echo.IsAlive && echo.IsEcho
            ? echo
            : null;
    }

    private MatchUnit CreateEcho(MatchUnit actual)
    {
        var definition = actual.Definition;
        var spawn = FindSpawnPoint(actual.Body.Position, definition.Radius, definition);
        var position = spawn ?? actual.Body.Position;
        var id = _nextEntityId++;
        var body = new UnitBody(
            id,
            position,
            definition.Radius,
            definition.Mass,
            definition.Speed,
            definition.MovementClass);
        var echo = new MatchUnit(id, actual.OwnerId, definition, body)
        {
            IsEcho = true,
            EchoOfUnitId = actual.Id,
            MaxHp = Math.Max(1, definition.MaxHp / 2),
            Reading = actual.Reading
        };
        echo.Hp = echo.MaxHp;
        actual.EchoUnitId = echo.Id;
        actual.EchoReformTicks = 0;
        _units.Add(echo);
        _unitById.Add(echo.Id, echo);
        AddUnitToTeamList(echo);
        return echo;
    }

    private void AddUnitToTeamList(MatchUnit unit)
    {
        if (!_playerById.TryGetValue(unit.OwnerId, out var owner))
        {
            return;
        }

        if (!_unitsByTeam.TryGetValue(owner.TeamId, out var teamUnits))
        {
            teamUnits = new List<MatchUnit>();
            _unitsByTeam.Add(owner.TeamId, teamUnits);
        }

        teamUnits.Add(unit);
    }

    private void RemoveUnitFromTeamList(MatchUnit unit)
    {
        if (!_playerById.TryGetValue(unit.OwnerId, out var owner))
        {
            return;
        }

        if (_unitsByTeam.TryGetValue(owner.TeamId, out var teamUnits))
        {
            teamUnits.Remove(unit);
        }
    }

    private void RemoveUnitSilently(MatchUnit unit)
    {
        _unitById.Remove(unit.Id);
        _units.Remove(unit);
        RemoveUnitFromTeamList(unit);
        if (unit.IsEcho)
        {
            if (unit.EchoOfUnitId is int actualId &&
                _unitById.TryGetValue(actualId, out var actual) &&
                actual.EchoUnitId == unit.Id)
            {
                actual.EchoUnitId = null;
            }
        }
        else if (unit.EchoUnitId is int echoId &&
                 _unitById.TryGetValue(echoId, out var echo) &&
                 echo.EchoOfUnitId == unit.Id)
        {
            echo.EchoOfUnitId = null;
        }
    }

    private void PromoteEchoToActual(MatchUnit deadActual, MatchUnit echo)
    {
        echo.IsEcho = false;
        echo.EchoOfUnitId = null;
        echo.MaxHp = echo.Definition.MaxHp;
        echo.Hp = Math.Max(1, echo.Definition.MaxHp / 4);
        echo.EchoUnitId = null;
        echo.EchoReformTicks = GetEchoReformTicks(echo.OwnerId);
        echo.TransposeCooldownTicks = 0;
        ClearActionState(echo, stopBody: true);
        echo.Order = UnitOrderKind.Idle;
        echo.CooldownTicks = 0;
        echo.Body.SpeedMultiplier = ComputeUnitSpeedMultiplier(echo);
        if (_catalog.StatusEffects.TryGetValue("unwritten.stunned", out var stunned))
        {
            ApplyStatusToUnit(echo, stunned, echo.OwnerId);
        }

        RemoveUnitSilently(deadActual);
    }

    private void UpdateDuality()
    {
        if (!_hasUnwrittenPlayer)
        {
            return;
        }

        var unitCount = _units.Count;
        for (var unitIndex = 0; unitIndex < unitCount; unitIndex++)
        {
            var unit = _units[unitIndex];
            if (!unit.IsAlive || unit.IsEcho ||
                unit.Definition.RaceId != "unwritten" ||
                unit.Definition.IsWorker)
            {
                continue;
            }

            if (unit.TransposeCooldownTicks > 0)
            {
                unit.TransposeCooldownTicks--;
            }

            if (unit.ReadingSwapCooldownTicks > 0)
            {
                unit.ReadingSwapCooldownTicks--;
            }

            var echo = GetEcho(unit);
            if (echo is null)
            {
                if (unit.EchoReformTicks > 0)
                {
                    var outOfCombat = unit.LastDamagedTick == 0 || unit.LastDamagedTick <= Tick - 60;
                    if (outOfCombat)
                    {
                        var inFrame = IsInOwnFrame(unit.OwnerId, unit.Body.Position);
                        unit.EchoReformTicks -= inFrame ? 2 : 1;
                    }

                    if (unit.EchoReformTicks <= 0)
                    {
                        unit.EchoReformTicks = 0;
                        CreateEcho(unit);
                    }
                }
                else if (_playerById.TryGetValue(unit.OwnerId, out var owner) && owner.RaceId == "unwritten")
                {
                    unit.EchoReformTicks = GetEchoReformTicks(unit.OwnerId);
                }

                continue;
            }

            if (unit.Order == UnitOrderKind.Hold)
            {
                if (echo.Order != UnitOrderKind.Hold)
                {
                    ClearActionState(echo, stopBody: true);
                    echo.Order = UnitOrderKind.Hold;
                    echo.Body.Stop();
                }

                continue;
            }

            if (unit.AttackTargetId is int targetId &&
                unit.Order is UnitOrderKind.Attack or UnitOrderKind.AttackMove &&
                _unitById.TryGetValue(targetId, out var target) &&
                target.IsAlive)
            {
                if (echo.Order != unit.Order ||
                    echo.AttackTargetId != targetId ||
                    echo.HasAttackMoveGoal != unit.HasAttackMoveGoal)
                {
                    echo.Order = unit.Order;
                    echo.AttackTargetId = targetId;
                    echo.HasAttackMoveGoal = unit.HasAttackMoveGoal;
                    echo.AttackMoveGoal = unit.AttackMoveGoal;
                    echo.RepathTicks = 0;
                }

                continue;
            }

            if (echo.Order == UnitOrderKind.Hold ||
                (echo.Order is UnitOrderKind.Attack or UnitOrderKind.AttackMove && echo.AttackTargetId is not null))
            {
                ClearActionState(echo, stopBody: false);
                echo.Order = UnitOrderKind.Idle;
            }

            if (Vec2.DistanceSquared(echo.Body.Position, unit.Body.Position) > 2.25f)
            {
                if (echo.Order != UnitOrderKind.Move ||
                    !echo.HasPathTarget ||
                    Vec2.DistanceSquared(echo.PathTarget, unit.Body.Position) > 1.5f)
                {
                    echo.Order = UnitOrderKind.Move;
                    echo.HasAttackMoveGoal = false;
                    echo.RepathTicks = 0;
                    SetUnitPathToPoint(echo, unit.Body.Position);
                }
            }
            else if (echo.Order == UnitOrderKind.Move && !echo.Body.HasWaypoints)
            {
                echo.Order = UnitOrderKind.Idle;
            }
        }
    }

    public bool CanSwapReading(int playerId, MatchUnit unit)
    {
        return _playerById.TryGetValue(playerId, out var player) &&
               player.RaceId == "unwritten" &&
               unit.IsAlive &&
               unit.OwnerId == playerId &&
               unit.Definition.RaceId == "unwritten" &&
               !unit.Definition.IsWorker &&
               !unit.IsEcho &&
               unit.ReadingSwapCooldownTicks == 0 &&
               unit.AttackTargetId is null &&
               unit.Order is not (UnitOrderKind.Attack or UnitOrderKind.AttackMove) &&
               Tick - unit.LastCombatTick >= 80;
    }

    private readonly record struct RevisionUnitState(int UnitId, Vec2 Position, int Hp, int Shield);

    private sealed record RevisionFrame(int Tick, RevisionUnitState[] Units);

    private void CaptureRevisionHistory()
    {
        if (_revisionHistory.Count == 0)
        {
            return;
        }

        foreach (var player in _players)
        {
            if (player.RaceId != "unwritten" ||
                !_revisionHistory.TryGetValue(player.Id, out var history))
            {
                continue;
            }

            var states = new List<RevisionUnitState>();
            foreach (var unit in _units)
            {
                if (unit.IsAlive && unit.OwnerId == player.Id)
                {
                    states.Add(new RevisionUnitState(
                        unit.Id,
                        unit.Body.Position,
                        unit.Hp,
                        unit.Shield));
                }
            }

            history.Enqueue(new RevisionFrame(Tick, states.ToArray()));
            while (history.Count > 0 && history.Peek().Tick < Tick - RevisionWindowTicks)
            {
                history.Dequeue();
            }
        }
    }

    private int RewindWithRevision(MatchPlayer player, MatchBuilding building)
    {
        if (!_revisionHistory.TryGetValue(player.Id, out var history) || history.Count == 0)
        {
            return 0;
        }

        var frame = history.Peek();
        var radius = building.Definition.FrameRadius + GetFrameRadiusBonus(player.Id);
        var radiusSquared = radius * radius;
        var restorations = new List<(MatchUnit Unit, RevisionUnitState State)>();
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.OwnerId != player.Id)
            {
                continue;
            }

            var currentDistance = Vec2.DistanceSquared(unit.Body.Position, building.Position);
            RevisionUnitState? matched = null;
            var snapshotDistance = float.MaxValue;
            foreach (var state in frame.Units)
            {
                if (state.UnitId == unit.Id)
                {
                    matched = state;
                    snapshotDistance = Vec2.DistanceSquared(state.Position, building.Position);
                    break;
                }
            }

            if (matched is null ||
                (currentDistance > radiusSquared && snapshotDistance > radiusSquared))
            {
                continue;
            }

            restorations.Add((unit, matched.Value));
        }

        foreach (var (unit, state) in restorations)
        {
            unit.Body.Position = state.Position;
            unit.Hp = Math.Clamp(state.Hp, 1, unit.MaxHp);
            unit.Shield = Math.Clamp(state.Shield, 0, unit.MaxShield);
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            unit.RepathTicks = 0;
            unit.LastDamagedTick = Tick;
        }

        return restorations.Count;
    }

    private void UpdateUnwrittenDebt()
    {
        foreach (var player in _players)
        {
            if (player.RaceId != "unwritten")
            {
                continue;
            }

            if (player.AdvanceLockTicks > 0)
            {
                player.AdvanceLockTicks--;
            }

            var due = _advanceRecords
                .Where(record => record.OwnerId == player.Id && record.DueTick <= Tick)
                .OrderBy(record => record.Id)
                .ToArray();
            if (due.Length == 0)
            {
                continue;
            }

            var dueLoam = due.Sum(record => record.LoamDebt);
            var dueLumen = due.Sum(record => record.LumenDebt);
            if (player.Loam >= dueLoam && player.Lumen >= dueLumen)
            {
                player.Loam -= dueLoam;
                player.Lumen -= dueLumen;
                foreach (var record in due)
                {
                    _advanceRecords.Remove(record);
                }

                continue;
            }

            var latest = _advanceRecords
                .Where(record => record.OwnerId == player.Id)
                .OrderByDescending(record => record.Id)
                .FirstOrDefault();
            if (latest is not null)
            {
                ApplyAdvanceCorrection(player, latest);
            }

            for (var i = _advanceRecords.Count - 1; i >= 0; i--)
            {
                if (_advanceRecords[i].OwnerId == player.Id)
                {
                    _advanceRecords.RemoveAt(i);
                }
            }

            player.AdvanceLockTicks = 600;
        }
    }

    private void ApplyAdvanceCorrection(MatchPlayer player, MatchAdvanceRecord record)
    {
        switch (record.Kind)
        {
            case AdvanceAssetKind.Building:
                if (_buildingById.TryGetValue(record.TargetBuildingId, out var building) &&
                    building.IsAlive && building.OwnerId == player.Id)
                {
                    building.IsAlive = false;
                }
                break;
            case AdvanceAssetKind.Research:
                player.RemoveUpgrade(record.AssetId);
                break;
            case AdvanceAssetKind.Unit:
                if (record.SpecificUnitId is int unitId &&
                    _unitById.TryGetValue(unitId, out var unit) &&
                    unit.IsAlive && unit.OwnerId == player.Id)
                {
                    unit.IsAlive = false;
                    if (unit.EchoUnitId is int echoId &&
                        _unitById.TryGetValue(echoId, out var echo) &&
                        echo.IsAlive)
                    {
                        echo.IsAlive = false;
                    }
                }
                break;
        }
    }

    private void UpdateUnwrittenObservation()
    {
        if (!_hasUnwrittenPlayer ||
            !_catalog.StatusEffects.TryGetValue("unwritten.observed", out var observed))
        {
            return;
        }

        foreach (var player in _players)
        {
            if (player.RaceId != "unwritten")
            {
                continue;
            }

            var visible = _visibilityByPlayer[player.Id];
            var explored = _exploredByPlayer[player.Id];
            var newCells = 0;
            for (var i = 0; i < visible.Length; i++)
            {
                if (visible[i] && !explored[i])
                {
                    explored[i] = true;
                    newCells++;
                }
            }

            player.ExplorationProgress += newCells;
            while (player.ExplorationProgress >= 40)
            {
                player.ExplorationProgress -= 40;
                player.Insight++;
            }

            var gain = 1 + GetInsightBonus(player.Id);
            foreach (var unit in _units)
            {
                if (!unit.IsAlive || !ArePlayersHostile(player.Id, unit.OwnerId) ||
                    !IsUnitVisibleTo(player.Id, unit))
                {
                    continue;
                }

                if (player.SeenEnemyIds.Add(unit.Id))
                {
                    player.Insight += gain;
                }

                ApplyStatusToUnit(unit, observed, player.Id);
            }

            foreach (var building in _buildings)
            {
                if (!building.IsAlive || !ArePlayersHostile(player.Id, building.OwnerId) ||
                    !IsPositionVisibleTo(player.Id, building.Position))
                {
                    continue;
                }

                if (player.SeenEnemyIds.Add(building.Id))
                {
                    player.Insight += gain + 1;
                }
            }

            var surveyors = _units.Count(unit =>
                unit.IsAlive && unit.OwnerId == player.Id && unit.TypeId == "unwritten.surveyor");
            if (surveyors > 0)
            {
                player.InsightTrickleTimer++;
                if (player.InsightTrickleTimer >= 200)
                {
                    player.InsightTrickleTimer = 0;
                    player.Insight += surveyors;
                }
            }
            else
            {
                player.InsightTrickleTimer = 0;
            }
        }
    }

    private bool IsBlockedByObservationAbility(AbilityDefinition ability)
    {
        if (ability.StatusEffectId is string statusId &&
            _catalog.StatusEffects.TryGetValue(statusId, out var status) &&
            (status.Stealth || status.SpeedMultiplier > 1.001f))
        {
            return true;
        }

        return ability.Id == "choir.mire_cloak";
    }

    private void ApplyStatusToUnit(
        MatchUnit unit,
        StatusEffectDefinition definition,
        int sourceOwnerId,
        int durationBonus = 0)
    {
        if (!unit.IsAlive)
        {
            return;
        }

        unit.ApplyStatus(definition, sourceOwnerId, durationBonus);
        unit.Body.SpeedMultiplier = ComputeUnitSpeedMultiplier(unit);
        if (unit.Body.SpeedMultiplier <= 0f)
        {
            unit.Body.Stop();
        }
    }

    private void UpdateRelocatingBuildings()
    {
        var moved = false;
        var dt = 1f / _catalog.TickRate;
        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsRelocating)
            {
                continue;
            }

            var relocationMultiplier = GetEdictSpeedMultiplier(building.OwnerId);
            if (_doctrineModifiers is not null && IsDoctrineBeneficiary(building.OwnerId))
            {
                relocationMultiplier *= GetDoctrineModifier("building_relocation_speed_multiplier", 1f);
            }

            var remaining = building.RelocationSpeed * relocationMultiplier * dt;
            while (remaining > 0f && building.RelocationIndex < building.RelocationWaypoints.Count)
            {
                var waypoint = building.RelocationWaypoints[building.RelocationIndex];
                var delta = waypoint - building.Position;
                var distance = delta.Length;
                if (distance <= remaining + 1e-5f)
                {
                    building.Position = waypoint;
                    remaining -= distance;
                    building.RelocationIndex++;
                }
                else
                {
                    building.Position += delta / distance * remaining;
                    remaining = 0f;
                }
            }

            building.Body.Position = building.Position;
            moved = true;
            if (building.RelocationIndex >= building.RelocationWaypoints.Count)
            {
                building.IsRelocating = false;
                building.RelocationTarget = null;
                building.RelocationWaypoints.Clear();
                building.RelocationIndex = 0;
            }
        }

        if (moved)
        {
            RebuildBlockedCells();
        }
    }

    private void RegenerateUnitResources()
    {
        foreach (var unit in _units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            if (unit.Hp < unit.MaxHp &&
                unit.Definition.WaterTraits.Regen > 0 &&
                Tick % _catalog.TickRate == 0 &&
                IsInWater(unit.Body.Position))
            {
                unit.Hp = Math.Min(unit.MaxHp, unit.Hp + unit.Definition.WaterTraits.Regen);
            }

            if (unit.MaxShield > 0 && unit.Shield < unit.MaxShield)
            {
                var rorgh = IsRorghUnit(unit);
                var linked = rorgh && IsLatticeLinked(unit);
                var delay = linked ? 60 : 100;
                var interval = linked ? 2 : 4;
                if (unit.LastDamagedTick <= Tick - delay && Tick % interval == 0)
                {
                    unit.Shield++;
                }

                if (rorgh &&
                    _playerById.TryGetValue(unit.OwnerId, out var shieldOwner) &&
                    shieldOwner.PerspectiveChoir &&
                    Tick % _catalog.TickRate == 0 &&
                    unit.Shield < unit.MaxShield)
                {
                    unit.Shield++;
                }
            }
        }
    }

    private bool IsInWater(Vec2 position)
    {
        var cell = GridGeometry.CellOf(position);
        if (!_grid.InBounds(cell))
        {
            return false;
        }

        return _grid[cell] is TerrainKind.ShallowWater or TerrainKind.DeepWater;
    }

    private void CheckOutcome()
    {
        if (Outcome != MatchOutcome.Ongoing || IsSandbox)
        {
            return;
        }

        foreach (var player in _players)
        {
            if (player.IsEliminated)
            {
                continue;
            }

            var hasBuilding = _buildings.Any(building => building.IsAlive && building.OwnerId == player.Id);
            var hasUnits = _allowUnitOnlySurvival &&
                           _units.Any(unit => unit.IsAlive && unit.OwnerId == player.Id);
            if (!hasBuilding && !hasUnits)
            {
                player.IsEliminated = true;
                foreach (var unit in _units)
                {
                    if (unit.IsAlive && unit.OwnerId == player.Id)
                    {
                        unit.IsAlive = false;
                    }
                }
            }
        }

        var hasActive = false;
        var firstTeam = -1;
        var multipleTeams = false;
        var winningPlayer = -1;
        foreach (var player in _players)
        {
            if (player.IsEliminated)
            {
                continue;
            }

            if (!hasActive)
            {
                hasActive = true;
                firstTeam = player.TeamId;
                winningPlayer = player.Id;
            }
            else
            {
                if (player.TeamId != firstTeam)
                {
                    multipleTeams = true;
                }
                else if (player.Id < winningPlayer)
                {
                    winningPlayer = player.Id;
                }
            }
        }

        // Story-objective maps resolve victory/defeat through the shared
        // ObjectiveTracker/StoryDirector so survive/escort/bonus goals are not
        // short-circuited by eliminating the last enemy unit.
        if (_objectiveTracker is not null && HasV3StoryFeatures)
        {
            return;
        }

        if (hasActive && !multipleTeams)
        {
            Outcome = MatchOutcome.Winner;
            WinnerTeamId = firstTeam;
            WinnerId = winningPlayer;
        }
        else if (!hasActive)
        {
            Outcome = MatchOutcome.Draw;
            WinnerTeamId = null;
            WinnerId = null;
        }
    }
}

public enum EntityKind
{
    Unit,
    Building,
    Standard,
    Destructible
}

public readonly record struct EntityInfo(
    int EntityId,
    int OwnerId,
    Vec2 Position,
    float Radius,
    EntityKind Kind)
{
    public bool IsBuilding => Kind == EntityKind.Building;
}
