using Vibecraft.Ai.Belief;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Bot;

/// <summary>
/// Fair utility bot that plays a complete POC skirmish through legal player commands.
/// It only consumes BotContext observations: own state, visible enemies, and public map data.
/// </summary>
public sealed class EconomyBot : IBot
{
    private readonly MatchCatalog _catalog;
    private readonly TerrainGrid _grid;
    private readonly Vec2 _enemyBaseHint;
    private readonly Vec2[] _hostileBaseHints;
    private readonly Vec2[] _patrolHints;
    private Vec2[] _sweepHints;
    private int _sweepHintNodeCount = -1;
    private int _sweepHintFirstNodeId = -1;
    private readonly BotDifficulty _difficulty;
    private readonly int _decisionIntervalTicks;
    public int DecisionIntervalTicks => _decisionIntervalTicks;
    private readonly int _workerTarget;
    private readonly int _waveSize;
    private readonly int _maxCommandsPerDecision;
    private readonly int _maxQueuePerBuilding;
    private readonly int _secondProductionWorkers;
    private readonly int _secondProductionLoam;
    private readonly int _maxHqCount;
    private readonly int _expansionWorkers;
    private readonly int _expansionLoam;
    private readonly bool _allowGathererConstruction;
    private readonly bool _singleConstructionPerDecision;
    private readonly bool _enableFocusFire;
    private readonly bool _enableRetreat;
    private readonly bool _enableAbilities;
    private readonly bool _enableOpeningTemplates;
    private readonly bool _enableResearch;
    private sealed record OpeningTemplate(
        string[] BuildOrder,
        int HearthtapWorkers,
        int TechWorkers,
        int SecondProductionOffset);

    private static readonly IReadOnlyDictionary<string, OpeningTemplate> OpeningTemplates =
        new Dictionary<string, OpeningTemplate>(StringComparer.Ordinal)
        {
            ["earthans"] = new(
                new[]
                {
                    "earthans.supply_depot", "earthans.drill_hall", "earthans.lantern_kiln",
                    "earthans.sky_dock", "earthans.censorate"
                },
                7,
                9,
                -1),
            ["choir"] = new(
                new[]
                {
                    "choir.seedpod", "choir.brood_grove", "choir.hearttree", "choir.sunwell_bloom",
                    "choir.elder_glade"
                },
                8,
                8,
                0),
            ["rorgh"] = new(
                new[]
                {
                    "rorgh.relay", "rorgh.chorus_hall", "rorgh.sanctum", "rorgh.chorus_lens",
                    "rorgh.procession_gate", "rorgh.radiance_spire"
                },
                8,
                9,
                0),
            ["unwritten"] = new(
                new[]
                {
                    "unwritten.folio_cache", "unwritten.drafting_hall", "unwritten.observatory",
                    "unwritten.margin_siphon", "unwritten.cathedral", "unwritten.palimpsest_hall"
                },
                8,
                9,
                0)
        };

    private static readonly (float X, float Y)[] ScoutOrbitOffsets =
    {
        (0f, 0f),
        (4.5f, 0f),
        (0f, 4.5f),
        (-4.5f, 0f),
        (0f, -4.5f)
    };

    private const float RetreatThresholdRatio = 0.20f;
    private const float RecoverThresholdRatio = 0.45f;
    private const int RetreatOrderCooldownTicks = 80;
    private const int RetreatDurationTicks = 120;
    private const int RetreatReengageGraceTicks = 300;
    private const int ChoirWorkerTargetBonus = 2;

    private int? _scoutUnitId;
    private int _scoutOrderedTick;
    private int _scoutOrbitIndex;
    private float _placementAngleOffset;
    private int _nextFocusFireTick;
    private readonly HashSet<int> _retreatedUnitIds = new();
    private readonly Dictionary<int, int> _retreatUntilTicks = new();
    private readonly Dictionary<int, int> _nextRetreatAllowedTicks = new();
    private readonly Dictionary<int, int> _retreatOrderTicks = new();
    private int? _lastExpansionNodeId;
    private int? _lastTapNodeId;
    private Vec2[] _knownEnemyBuildingPositions = Array.Empty<Vec2>();
    private Vec2? _homeBaseHint;
    private int _ffaPlayerCount;
    private int _ffaPlayerId;
    private readonly int? _ffaOwnershipSlot;
    private Dictionary<int, int>? _nodeOrderById;
    private int _attackHintIndex;
    private readonly List<PendingBuild> _pendingBuilds = new();
    private readonly List<BlockedBuildSite> _blockedBuildSites = new();
    private readonly Dictionary<int, int> _lastDraftReanchorTicks = new();
    private TeamCoordinator? _teamCoordinator;
    private int _currentPlayerId;
    private int _currentTick;
    private IReadOnlyList<OwnUnit> _currentOwnUnits = Array.Empty<OwnUnit>();

    private sealed record PendingBuild(string BuildingTypeId, float Radius, Vec2 Position, int IssuedTick);

    private sealed record BlockedBuildSite(float Radius, Vec2 Position, int ExpiryTick);

    public EconomyBot(
        MatchCatalog catalog,
        TerrainGrid grid,
        Vec2 enemyBaseHint,
        BotDifficulty difficulty = BotDifficulty.Normal,
        IReadOnlyList<Vec2>? hostileBaseHints = null,
        bool allowGathererConstruction = false,
        bool enableFocusFire = true,
        bool enableRetreat = true,
        bool enableAbilities = true,
        bool enableOpeningTemplates = true,
        bool enableResearch = true,
        int? ffaOwnershipSlot = null,
        bool singleConstructionPerDecision = false)
    {
        _ffaOwnershipSlot = ffaOwnershipSlot;
        _allowGathererConstruction = allowGathererConstruction;
        _singleConstructionPerDecision = singleConstructionPerDecision;
        _enableFocusFire = enableFocusFire;
        _enableRetreat = enableRetreat;
        _enableAbilities = enableAbilities;
        _enableOpeningTemplates = enableOpeningTemplates;
        _enableResearch = enableResearch;
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _enemyBaseHint = enemyBaseHint;
        _hostileBaseHints = hostileBaseHints is { Count: > 0 }
            ? hostileBaseHints.Distinct().ToArray()
            : new[] { enemyBaseHint };
        if (_hostileBaseHints.Length > 1)
        {
            var center = new Vec2(grid.Width * 0.5f, grid.Height * 0.5f);
            _patrolHints = _hostileBaseHints
                .Append(center)
                .Where((position, index) => _hostileBaseHints.Take(index).All(existing => existing != position))
                .ToArray();
        }
        else
        {
            _patrolHints = _hostileBaseHints;
        }
        _sweepHints = _patrolHints;
        _difficulty = difficulty;
        switch (difficulty)
        {
            case BotDifficulty.Easy:
                _decisionIntervalTicks = 20;
                _workerTarget = 9;
                _waveSize = 8;
                _maxCommandsPerDecision = 16;
                _maxQueuePerBuilding = 1;
                _secondProductionWorkers = int.MaxValue;
                _secondProductionLoam = int.MaxValue;
                _maxHqCount = 2;
                _expansionWorkers = 12;
                _expansionLoam = 600;
                break;
            case BotDifficulty.Hard:
                _decisionIntervalTicks = 5;
                _workerTarget = 16;
                _waveSize = 4;
                _maxCommandsPerDecision = 28;
                _maxQueuePerBuilding = 2;
                _secondProductionWorkers = 10;
                _secondProductionLoam = 240;
                _maxHqCount = 3;
                _expansionWorkers = 10;
                _expansionLoam = 420;
                break;
            default:
                _decisionIntervalTicks = 10;
                _workerTarget = 14;
                _waveSize = 5;
                _maxCommandsPerDecision = 24;
                _maxQueuePerBuilding = 2;
                _secondProductionWorkers = 12;
                _secondProductionLoam = 300;
                _maxHqCount = 2;
                _expansionWorkers = 12;
                _expansionLoam = 500;
                break;
        }
    }

    public string Name => $"AI-1 Economy ({_difficulty})";

    public static IReadOnlyList<string> OpeningBuildOrder(string raceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raceId);
        return OpeningTemplates.TryGetValue(raceId, out var template)
            ? template.BuildOrder
            : Array.Empty<string>();
    }

    public IReadOnlyList<PlayerCommand> Decide(BotContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.AiPaused)
        {
            return Array.Empty<PlayerCommand>();
        }

        var decisionInterval = _decisionIntervalTicks;
        switch (context.Difficulty)
        {
            case CampaignDifficulty.Story:
                decisionInterval = Math.Max(decisionInterval, Math.Max(10, _decisionIntervalTicks * 2));
                break;
            case CampaignDifficulty.Master:
                decisionInterval = Math.Max(1, _decisionIntervalTicks / 2);
                break;
            case CampaignDifficulty.Veteran:
                decisionInterval = Math.Max(1, _decisionIntervalTicks * 3 / 4);
                break;
        }

        if (decisionInterval <= 0 || context.Tick % decisionInterval != 0 ||
            context.Economy is null ||
            context.OwnBuildings is null ||
            context.ResourceNodes is null ||
            context.OwnBuildings.Count == 0)
        {
            return Array.Empty<PlayerCommand>();
        }

        _teamCoordinator = context.Team;
        _currentPlayerId = context.PlayerId;
        _currentTick = context.Tick;
        ResolvePendingBuilds(context);
        var economy = context.Economy;
        _knownEnemyBuildingPositions = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsBuilding)
            .Select(enemy => enemy.LastSeenPosition)
            .ToArray();
        _placementAngleOffset = _enableOpeningTemplates
            ? context.PlayerId * 2.39996323f
            : 0f;
        var ownBuildings = context.OwnBuildings.OrderBy(building => building.BuildingId).ToArray();
        var plannedBuildings = ownBuildings.ToList();
        var ownUnits = context.OwnUnits.OrderBy(unit => unit.UnitId).ToArray();
        _currentOwnUnits = ownUnits;
        var nodes = context.ResourceNodes.OrderBy(node => node.NodeId).ToArray();
        _ffaPlayerCount = _hostileBaseHints.Length > 1 && nodes.Length > 9 ? _hostileBaseHints.Length + 1 : 0;
        _ffaPlayerId = context.PlayerId;
        _nodeOrderById = _ffaPlayerCount > 0
            ? nodes.Select((node, index) => (node.NodeId, index)).ToDictionary(pair => pair.NodeId, pair => pair.index)
            : null;
        context.Team?.ReportVisibleEnemies(context.PlayerId, context.Belief.KnownEnemies, context.Tick);
        var race = ResolveRace(ownBuildings);
        if (race is null)
        {
            return Array.Empty<PlayerCommand>();
        }

        var opening = _enableOpeningTemplates &&
                      OpeningTemplates.TryGetValue(race.Id, out var raceOpening)
            ? raceOpening
            : new OpeningTemplate(Array.Empty<string>(), 8, 9, 0);
        var hqDefinition = DefinitionFor(race, BuildingRole.Headquarters);
        var productionDefinition = DefinitionFor(race, BuildingRole.Production);
        var supplyDefinition = DefinitionFor(race, BuildingRole.Supply);
        var tapDefinition = DefinitionFor(race, BuildingRole.Hearthtap);
        var techDefinition = race.Id switch
        {
            "choir" => _catalog.GetBuildingsForRace(race.Id).FirstOrDefault(building => building.Id == "choir.hearttree"),
            "rorgh" => _catalog.GetBuildingsForRace(race.Id).FirstOrDefault(building => building.Id == "rorgh.sanctum"),
            "unwritten" => _catalog.GetBuildingsForRace(race.Id).FirstOrDefault(building => building.Id == "unwritten.observatory"),
            _ => null
        };
        if (hqDefinition is null || productionDefinition is null ||
            supplyDefinition is null || tapDefinition is null)
        {
            return Array.Empty<PlayerCommand>();
        }

        var workerDefinition = _catalog.GetUnit(race.WorkerUnitId);
        var workers = ownUnits.Where(unit => unit.UnitTypeId == race.WorkerUnitId).ToArray();
        // Scripted (trigger-ordered) units must not be pulled back to base by the bot.
        var combatUnits = ownUnits
            .Where(unit => unit.UnitTypeId != race.WorkerUnitId && !unit.IsScriptedLocked)
            .ToArray();
        var activeBuilderTargets = ownUnits
            .Where(unit => unit.BuildTargetBuildingId is int)
            .Select(unit => unit.BuildTargetBuildingId!.Value)
            .ToHashSet();
        bool IsBuildInProgress(OwnBuilding building)
        {
            if (building.IsComplete)
            {
                return false;
            }

            if (building.BuildingId < 0 ||
                building.ConstructionMode is ConstructionMode.WorkerMutate or
                    ConstructionMode.AutonomousWarp or
                    ConstructionMode.EchoDraft or
                    ConstructionMode.CanopySeed or
                    ConstructionMode.FrameRemote)
            {
                return true;
            }

            return activeBuilderTargets.Contains(building.BuildingId);
        }
        bool IsOperationalOrBuilding(OwnBuilding building) =>
            building.IsComplete || IsBuildInProgress(building);
        var completeHqs = ownBuildings
            .Where(building => building.Role == BuildingRole.Headquarters && building.IsComplete)
            .OrderBy(building => building.BuildingId)
            .ToArray();
        var completeProductions = ownBuildings
            .Where(building => building.Role == BuildingRole.Production && building.IsComplete)
            .OrderBy(building => building.BuildingId)
            .ToArray();
        var completedBuildingTypes = ownBuildings
            .Where(building => building.IsComplete)
            .Select(building => building.BuildingTypeId)
            .ToHashSet(StringComparer.Ordinal);
        bool HasBuildingPrerequisite(BuildingDefinition definition) =>
            definition.RequiresBuildingId is null ||
            completedBuildingTypes.Contains(definition.RequiresBuildingId);

        var anchor = completeHqs.FirstOrDefault() ?? ownBuildings.First();
        _homeBaseHint ??= anchor.Position;
        EnsureSweepHints(nodes);
        var commands = new List<PlayerCommand>();
        var builtThisDecision = false;
        var loam = economy.Loam;
        var lumen = economy.Lumen;
        var supplyUsed = economy.SupplyUsed;
        var supplyCap = economy.SupplyCap;
        var localQueues = ownBuildings.ToDictionary(building => building.BuildingId, building => building.QueueCount);
        var reservedWorkers = new HashSet<int>();
        var idleWorkers = workers.Where(unit => unit.IsIdle).OrderBy(unit => unit.UnitId).ToList();
        var workerTarget = _workerTarget + (race.Id == "choir" ? ChoirWorkerTargetBonus : 0);
        var existingMutateReservations =
            ownBuildings.Count(building =>
                !building.IsComplete &&
                building.ConstructionMode == ConstructionMode.WorkerMutate &&
                !building.ForagerConsumed) +
            _pendingBuilds.Count(pending =>
                _catalog.Buildings.TryGetValue(pending.BuildingTypeId, out var pendingDefinition) &&
                pendingDefinition.ConstructionMode == ConstructionMode.WorkerMutate);

        OwnUnit? TakeIdleWorker(BuildingDefinition? buildDefinition = null)
        {
            if (buildDefinition?.ConstructionMode == ConstructionMode.WorkerMutate &&
                workers.Length - reservedWorkers.Count - existingMutateReservations <= 1)
            {
                return null;
            }

            var worker = idleWorkers.FirstOrDefault(candidate => !reservedWorkers.Contains(candidate.UnitId));
            if (worker is null && (_allowGathererConstruction || race.Id == "unwritten"))
            {
                // Construction can pull an assigned gatherer off the line; idle-only
                // selection deadlocks supply/production once every worker is gathering.
                worker = workers
                    .Where(candidate =>
                        !reservedWorkers.Contains(candidate.UnitId) &&
                        (candidate.IsIdle || candidate.GatherNodeId is not null))
                    .OrderBy(candidate => candidate.GatherNodeId is null ? 1 : 0)
                    .ThenBy(candidate => candidate.UnitId)
                    .FirstOrDefault();
            }

            if (worker is not null)
            {
                reservedWorkers.Add(worker.UnitId);
            }

            return worker;
        }

        bool CanAfford(int costLoam, int costLumen) => loam >= costLoam && lumen >= costLumen;

        void Spend(int costLoam, int costLumen)
        {
            loam -= costLoam;
            lumen -= costLumen;
        }

        bool CanAddCommand() => commands.Count < _maxCommandsPerDecision;
        var hasCompleteDropOff = ownBuildings.Any(building =>
            building.IsComplete &&
            _catalog.Buildings.TryGetValue(building.BuildingTypeId, out var buildingDefinition) &&
            buildingDefinition.DropOff);
        if (race.Id == "unwritten")
        {
            var ownBuildingIds = ownBuildings.Select(building => building.BuildingId).ToHashSet();
            foreach (var staleId in _lastDraftReanchorTicks.Keys.Where(id => !ownBuildingIds.Contains(id)).ToArray())
            {
                _lastDraftReanchorTicks.Remove(staleId);
            }

            foreach (var stalled in ownBuildings
                         .Where(building =>
                             !building.IsComplete &&
                             building.ConstructionMode == ConstructionMode.EchoDraft &&
                             building.IsDraftStalled &&
                             !ownUnits.Any(unit => unit.BuildTargetBuildingId == building.BuildingId))
                         .OrderBy(building => building.BuildingId))
            {
                if (!CanAddCommand())
                {
                    break;
                }

                if (_lastDraftReanchorTicks.TryGetValue(stalled.BuildingId, out var lastTick) &&
                    context.Tick - lastTick < _decisionIntervalTicks)
                {
                    continue;
                }

                var worker = idleWorkers.FirstOrDefault(candidate =>
                                 !reservedWorkers.Contains(candidate.UnitId) && candidate.IsIdle) ??
                             workers
                                 .Where(candidate =>
                                     !reservedWorkers.Contains(candidate.UnitId) &&
                                     candidate.GatherNodeId is not null)
                                 .OrderBy(candidate => candidate.UnitId)
                                 .FirstOrDefault();
                if (worker is null)
                {
                    break;
                }

                commands.Add(new ResumeBuildCommand(context.PlayerId, new[] { worker.UnitId }, stalled.BuildingId));
                reservedWorkers.Add(worker.UnitId);
                _lastDraftReanchorTicks[stalled.BuildingId] = context.Tick;
            }
        }

        if (race.Id == "earthans" && completeHqs.Length > 0)
        {
            if (economy.EdictId != "hearth" && economy.EdictCooldownTicks == 0 && CanAddCommand())
            {
                commands.Add(new SetEdictCommand(context.PlayerId, "hearth"));
            }

            if (economy.CallBannersCooldownTicks == 0 &&
                workers.Length >= 2 &&
                context.Belief.KnownEnemies.Any(enemy => enemy.IsCurrentlyVisible) &&
                CanAddCommand())
            {
                commands.Add(new CallBannersCommand(context.PlayerId));
            }

            if (economy.SurveyCooldownTicks == 0 && CanAddCommand())
            {
                commands.Add(new SurveyCommand(context.PlayerId, _enemyBaseHint));
            }

            if (economy.CensusCooldownTicks == 0 &&
                CanAddCommand() &&
                loam >= 50 &&
                supplyUsed + workerDefinition.Supply <= supplyCap)
            {
                commands.Add(new CensusCommand(context.PlayerId));
                loam -= 50;
                supplyUsed += workerDefinition.Supply;
            }

            var visibleThreats = context.Belief.KnownEnemies
                .Where(enemy => enemy.IsCurrentlyVisible)
                .Select(enemy => enemy.LastSeenPosition)
                .ToArray();
            if (visibleThreats.Length > 0 && CanAddCommand())
            {
                var standardGuard = combatUnits
                    .Where(unit => unit.UnitTypeId == "earthans.banner_guard" &&
                                   unit.StandardCooldownTicks == 0 &&
                                   !unit.HasPlantedStandard)
                    .Where(unit => visibleThreats.Any(position =>
                        Vec2.DistanceSquared(unit.Position, position) <= 100f))
                    .OrderBy(unit => unit.UnitId)
                    .FirstOrDefault();
                if (standardGuard is not null)
                {
                    commands.Add(new PlantStandardCommand(context.PlayerId, standardGuard.UnitId));
                }
            }
        }

        if (race.Id == "choir" && completeHqs.Length > 0)
        {
            var hasHearttree = ownBuildings.Any(building =>
                building.BuildingTypeId == "choir.hearttree" && building.IsComplete);
            if (hasHearttree &&
                economy.Biomass >= 30 &&
                economy.SuccessionBiomeId is null &&
                economy.PendingSuccessionBiomeId is null &&
                CanAddCommand())
            {
                commands.Add(new SetSuccessionCommand(context.PlayerId, "bloom"));
            }

            var hatchUnit = _catalog.Units.Values
                .Where(unit => unit.RaceId == "choir" && unit.Hatchable && unit.RequiresUpgradeId is null)
                .OrderBy(unit => unit.Loam + unit.Lumen)
                .ThenBy(unit => unit.Id, StringComparer.Ordinal)
                .FirstOrDefault(unit =>
                    economy.SeedCharges > 0 &&
                    context.IsUnitAllowed(unit.Id) &&
                    CanAfford(unit.Loam, unit.Lumen) &&
                    supplyUsed + unit.Supply <= supplyCap);
            if (hatchUnit is not null && CanAddCommand())
            {
                commands.Add(new HatchBroodCommand(context.PlayerId, hatchUnit.Id));
                Spend(hatchUnit.Loam, hatchUnit.Lumen);
                supplyUsed += hatchUnit.Supply;
            }
        }

        // 1) Supply: never float at the supply cap while a worker is available.
        // Rorgh also drops a Relay first when it has no active Procession power source.
        var supplyInProgress = ownBuildings.Any(building =>
            building.Role == BuildingRole.Supply && IsBuildInProgress(building));
        var needsRorghPowerSource = race.Id == "rorgh" &&
            !ownBuildings.Any(building =>
                building.IsComplete &&
                _catalog.Buildings.TryGetValue(building.BuildingTypeId, out var sourceDefinition) &&
                sourceDefinition.ProcessionRadius >= 7f);
        if ((!_singleConstructionPerDecision || !builtThisDecision) &&
            CanAddCommand() &&
            context.IsBuildingAllowed(supplyDefinition.Id) &&
            supplyCap < _catalog.MaxSupply &&
            (supplyCap - supplyUsed <= 2 || needsRorghPowerSource) &&
            !supplyInProgress &&
            CanAfford(supplyDefinition.Loam, supplyDefinition.Lumen))
        {
            var worker = TakeIdleWorker(supplyDefinition);
            if (worker is not null)
            {
                var site = FindBuildSite(
                    supplyDefinition,
                    anchor.Position,
                    anchor.Radius,
                    plannedBuildings,
                    nodes,
                    processionFields: context.ProcessionFields,
                    canopyClearZones: context.CanopyClearZones);
                if (site is not null)
                {
                    commands.Add(new BuildCommand(
                        context.PlayerId,
                        new[] { worker.UnitId },
                        supplyDefinition.Id,
                        site.Value));
                    plannedBuildings.Add(new OwnBuilding(
                        -1,
                        supplyDefinition.Id,
                        supplyDefinition.Role,
                        site.Value,
                        supplyDefinition.Radius,
                        false,
                        0,
                        false));
                    Spend(supplyDefinition.Loam, supplyDefinition.Lumen);
                    RecordPendingBuild(supplyDefinition, site.Value, context.Tick);
                    builtThisDecision = true;
                }
                else
                {
                    reservedWorkers.Remove(worker.UnitId);
                }
            }
        }

        // 2) Hearthtaps open the Lumen economy at every established base.
        var tappedLumen = ownBuildings.Count(building =>
            building.Role == BuildingRole.Hearthtap && IsOperationalOrBuilding(building));
        // Every base now carries 2-3 Hearthwells. Open one tap per HQ first; only
        // expand to additional wells once a completed tap has actually been drained
        // (or all existing taps are gone), preserving worker tempo for expansion.
        var activeTappedWell = nodes.Any(node =>
            node.Kind == ResourceKind.Lumen && node.HasOwnHearthtap && node.Remaining > 0);
        var completedTaps = ownBuildings.Count(building =>
            building.Role == BuildingRole.Hearthtap && building.IsComplete);
        var extraTapBudget = activeTappedWell || completedTaps == 0
            ? completeHqs.Length
            : completeHqs.Length * BaseLayoutRules.MaxHearthwellNodes;
        var maxTaps = Math.Max(1, extraTapBudget);
        if ((!_singleConstructionPerDecision || !builtThisDecision) &&
            CanAddCommand() &&
            context.IsBuildingAllowed(tapDefinition.Id) &&
            tappedLumen < maxTaps &&
            workers.Length >= opening.HearthtapWorkers &&
            CanAfford(tapDefinition.Loam, tapDefinition.Lumen))
        {
            var lumenNode = nodes
                .Where(node => node.Kind == ResourceKind.Lumen &&
                               node.Remaining > 0 &&
                               node.NodeId != _lastTapNodeId &&
                               CanOwnFfaNode(node) &&
                               !node.HasOwnHearthtap &&
                               !IsTeamBuildSiteClaimed(node.Position, tapDefinition.Radius) &&
                               !ownBuildings.Any(building =>
                                   Vec2.DistanceSquared(building.Position, node.Position) < 1.44f) &&
                               completeHqs.Any(hq =>
                                   Vec2.DistanceSquared(hq.Position, node.Position) <= 144f))
                .OrderBy(node => completeHqs.Min(hq => Vec2.DistanceSquared(hq.Position, node.Position)))
                .ThenBy(node => node.NodeId)
                .FirstOrDefault();
            var worker = lumenNode is null ? null : TakeIdleWorker(tapDefinition);
            if (lumenNode is not null && worker is not null)
            {
                _lastTapNodeId = lumenNode.NodeId;
                commands.Add(new BuildCommand(
                    context.PlayerId,
                    new[] { worker.UnitId },
                    tapDefinition.Id,
                    lumenNode.Position));
                plannedBuildings.Add(new OwnBuilding(
                    -1,
                    tapDefinition.Id,
                    tapDefinition.Role,
                    lumenNode.Position,
                    tapDefinition.Radius,
                    false,
                    0,
                    false));
                _teamCoordinator?.ClaimBuildSite(
                    context.PlayerId,
                    lumenNode.Position,
                    tapDefinition.Radius,
                    context.Tick);
                RecordPendingBuild(tapDefinition, lumenNode.Position, context.Tick);
                    builtThisDecision = true;
                Spend(tapDefinition.Loam, tapDefinition.Lumen);
            }
            else if (worker is not null)
            {
                reservedWorkers.Remove(worker.UnitId);
            }
        }

        // 3) Production: one early hall, a second once the economy is established.
        var productionCount = ownBuildings.Count(building =>
            building.Role == BuildingRole.Production && IsOperationalOrBuilding(building));
        var secondProductionWorkers = _secondProductionWorkers == int.MaxValue
            ? int.MaxValue
            : Math.Max(4, _secondProductionWorkers + opening.SecondProductionOffset);
        var desiredProduction = workers.Length >= secondProductionWorkers && loam >= _secondProductionLoam ? 2 : 1;
        var productionInProgress = ownBuildings.Any(building =>
            building.Role == BuildingRole.Production && IsBuildInProgress(building));
        var buildProductionDefinition = productionCount >= 1 && race.Id == "rorgh"
            ? _catalog.GetBuilding("rorgh.procession_gate")
            : productionCount >= 1 && race.Id == "unwritten"
                ? _catalog.GetBuilding("unwritten.cathedral")
                : productionDefinition;
        if (race.Id == "unwritten" &&
            productionCount >= 1 &&
            buildProductionDefinition.Id == "unwritten.cathedral" &&
            !CanAfford(buildProductionDefinition.Loam, buildProductionDefinition.Lumen) &&
            CanAfford(productionDefinition.Loam, productionDefinition.Lumen))
        {
            buildProductionDefinition = productionDefinition;
        }
        if ((!_singleConstructionPerDecision || !builtThisDecision) &&
            CanAddCommand() &&
            context.IsBuildingAllowed(buildProductionDefinition.Id) &&
            productionCount < desiredProduction &&
            !productionInProgress &&
            HasBuildingPrerequisite(buildProductionDefinition) &&
            CanAfford(buildProductionDefinition.Loam, buildProductionDefinition.Lumen))
        {
            var worker = TakeIdleWorker(buildProductionDefinition);
            if (worker is not null)
            {
                var site = FindBuildSite(
                    buildProductionDefinition,
                    anchor.Position,
                    anchor.Radius,
                    plannedBuildings,
                    nodes,
                    processionFields: context.ProcessionFields,
                    canopyClearZones: context.CanopyClearZones);
                if (site is not null)
                {
                    commands.Add(new BuildCommand(
                        context.PlayerId,
                        new[] { worker.UnitId },
                        buildProductionDefinition.Id,
                        site.Value));
                    plannedBuildings.Add(new OwnBuilding(
                        -1,
                        buildProductionDefinition.Id,
                        buildProductionDefinition.Role,
                        site.Value,
                        buildProductionDefinition.Radius,
                        false,
                        0,
                        false));
                    Spend(buildProductionDefinition.Loam, buildProductionDefinition.Lumen);
                    RecordPendingBuild(buildProductionDefinition, site.Value, context.Tick);
                    builtThisDecision = true;
                }
                else
                {
                    reservedWorkers.Remove(worker.UnitId);
                }
            }
        }

        // 3a) Expansion: claim a distant resource cluster with a second headquarters.
        var hqCount = ownBuildings.Count(building =>
            building.Role == BuildingRole.Headquarters && IsOperationalOrBuilding(building));
        var expansionInProgress = ownBuildings.Any(building =>
            building.Role == BuildingRole.Headquarters && IsBuildInProgress(building));
        if ((!_singleConstructionPerDecision || !builtThisDecision) &&
            CanAddCommand() &&
            context.IsBuildingAllowed(hqDefinition.Id) &&
            hqCount < _maxHqCount &&
            !expansionInProgress &&
            productionCount >= 1 &&
            workers.Length >= _expansionWorkers &&
            loam >= Math.Max(hqDefinition.Loam, _expansionLoam) &&
            lumen >= hqDefinition.Lumen)
        {
            var worker = TakeIdleWorker(hqDefinition);
            if (worker is not null)
            {
                var site = FindExpansionSite(
                    hqDefinition,
                    anchor.Position,
                    plannedBuildings,
                    nodes,
                    context.ProcessionFields,
                    context.CanopyClearZones);
                if (site is not null)
                {
                    commands.Add(new BuildCommand(
                        context.PlayerId,
                        new[] { worker.UnitId },
                        hqDefinition.Id,
                        site.Value));
                    plannedBuildings.Add(new OwnBuilding(
                        -1,
                        hqDefinition.Id,
                        hqDefinition.Role,
                        site.Value,
                        hqDefinition.Radius,
                        false,
                        0,
                        false));
                    Spend(hqDefinition.Loam, hqDefinition.Lumen);
                    RecordPendingBuild(hqDefinition, site.Value, context.Tick);
                    builtThisDecision = true;
                }
                else
                {
                    reservedWorkers.Remove(worker.UnitId);
                }
            }
        }

        // 3b) Race tech buildings (Choir Hearttree / Rorgh Sanctum / Unwritten Observatory).
        if ((!_singleConstructionPerDecision || !builtThisDecision) &&
            techDefinition is not null && (race.Id == "choir" || race.Id == "rorgh" || race.Id == "unwritten") &&
            CanAddCommand() &&
            context.IsBuildingAllowed(techDefinition.Id) &&
            workers.Length >= opening.TechWorkers &&
            productionCount >= 1 &&
            HasBuildingPrerequisite(techDefinition) &&
            !ownBuildings.Any(building =>
                building.BuildingTypeId == techDefinition.Id && IsOperationalOrBuilding(building)) &&
            CanAfford(techDefinition.Loam, techDefinition.Lumen))
        {
            var worker = TakeIdleWorker(techDefinition);
            if (worker is not null)
            {
                var site = FindBuildSite(
                    techDefinition,
                    anchor.Position,
                    anchor.Radius,
                    plannedBuildings,
                    nodes,
                    processionFields: context.ProcessionFields,
                    canopyClearZones: context.CanopyClearZones);
                if (site is not null)
                {
                    commands.Add(new BuildCommand(
                        context.PlayerId,
                        new[] { worker.UnitId },
                        techDefinition.Id,
                        site.Value));
                    plannedBuildings.Add(new OwnBuilding(
                        -1,
                        techDefinition.Id,
                        techDefinition.Role,
                        site.Value,
                        techDefinition.Radius,
                        false,
                        0,
                        false));
                    Spend(techDefinition.Loam, techDefinition.Lumen);
                    RecordPendingBuild(techDefinition, site.Value, context.Tick);
                    builtThisDecision = true;
                }
                else
                {
                    reservedWorkers.Remove(worker.UnitId);
                }
            }
        }

        // 3c) Launch-tier third production hall (Censorate / Radiance Spire / Palimpsest Hall)
        // once the economy is established and both standard production halls are complete.
        var launchProductionId = race.Id switch
        {
            "earthans" => "earthans.censorate",
            "rorgh" => "rorgh.radiance_spire",
            "unwritten" => "unwritten.palimpsest_hall",
            _ => null
        };
        if ((!_singleConstructionPerDecision || !builtThisDecision) &&
            launchProductionId is not null &&
            CanAddCommand() &&
            context.IsBuildingAllowed(launchProductionId) &&
            productionCount >= 2 &&
            workers.Length >= Math.Max(10, workerTarget - 2) &&
            !plannedBuildings.Any(building =>
                building.Role == BuildingRole.Production &&
                (building.BuildingId < 0 || activeBuilderTargets.Contains(building.BuildingId))) &&
            !plannedBuildings.Any(building => building.BuildingTypeId == launchProductionId))
        {
            var launchProductionDefinition = _catalog.GetBuilding(launchProductionId);
            if (HasBuildingPrerequisite(launchProductionDefinition) &&
                CanAfford(launchProductionDefinition.Loam, launchProductionDefinition.Lumen))
            {
                var worker = TakeIdleWorker(launchProductionDefinition);
                if (worker is not null)
                {
                    var site = FindBuildSite(
                        launchProductionDefinition,
                        anchor.Position,
                        anchor.Radius,
                        plannedBuildings,
                        nodes,
                        processionFields: context.ProcessionFields,
                    canopyClearZones: context.CanopyClearZones);
                    if (site is not null)
                    {
                        commands.Add(new BuildCommand(
                            context.PlayerId,
                            new[] { worker.UnitId },
                            launchProductionDefinition.Id,
                            site.Value));
                        plannedBuildings.Add(new OwnBuilding(
                            -1,
                            launchProductionDefinition.Id,
                            launchProductionDefinition.Role,
                            site.Value,
                            launchProductionDefinition.Radius,
                            false,
                            0,
                            false));
                        Spend(launchProductionDefinition.Loam, launchProductionDefinition.Lumen);
                        RecordPendingBuild(launchProductionDefinition, site.Value, context.Tick);
                    builtThisDecision = true;
                    }
                    else
                    {
                        reservedWorkers.Remove(worker.UnitId);
                    }
                }
            }
        }

        // Keep enough Lumen to finish the planned production building before
        // spending it on Lumen-costing combat units.
        var productionLumenReserve =
            productionCount < desiredProduction &&
            !productionInProgress &&
            HasBuildingPrerequisite(buildProductionDefinition) &&
            loam >= buildProductionDefinition.Loam
                ? buildProductionDefinition.Lumen
                : 0;
        bool CanAffordUnit(int costLoam, int costLumen) =>
            loam >= costLoam && lumen - costLumen >= productionLumenReserve;

        // 4) Workers from every completed headquarters.
        var queuedWorkers = completeHqs.Sum(building => localQueues[building.BuildingId]);
        if (CanAddCommand() &&
            context.IsUnitAllowed(race.WorkerUnitId) &&
            workers.Length + queuedWorkers < workerTarget &&
            supplyUsed + workerDefinition.Supply <= supplyCap &&
            CanAfford(workerDefinition.Loam, workerDefinition.Lumen))
        {
            var hq = completeHqs
                .Where(building => localQueues[building.BuildingId] < _maxQueuePerBuilding)
                .OrderBy(building => localQueues[building.BuildingId])
                .ThenBy(building => building.BuildingId)
                .FirstOrDefault();
            if (hq is not null)
            {
                commands.Add(new TrainUnitCommand(context.PlayerId, hq.BuildingId, race.WorkerUnitId));
                Spend(workerDefinition.Loam, workerDefinition.Lumen);
                supplyUsed += workerDefinition.Supply;
                localQueues[hq.BuildingId]++;
            }
        }

        // 5) Army from completed production halls, alternating line and Lumen units.
        var queuedArmy = completeProductions.Sum(building => localQueues[building.BuildingId]);
        var armyIndex = combatUnits.Length + queuedArmy;

        foreach (var production in completeProductions)
        {
            if (!CanAddCommand() || localQueues[production.BuildingId] >= _maxQueuePerBuilding)
            {
                continue;
            }

            var productionDefinitionForBuilding = _catalog.GetBuilding(production.BuildingTypeId);
            var basicCandidates = productionDefinitionForBuilding.Trains
                .Select(_catalog.GetUnit)
                .Where(unit => !unit.IsWorker && unit.Lumen == 0 && unit.RequiresUpgradeId is null &&
                               context.IsUnitAllowed(unit.Id))
                .OrderBy(unit => unit.Loam)
                .ThenBy(unit => unit.Id, StringComparer.Ordinal)
                .ToArray();
            var advancedCandidates = productionDefinitionForBuilding.Trains
                .Select(_catalog.GetUnit)
                .Where(unit => !unit.IsWorker && unit.Lumen > 0 && unit.RequiresUpgradeId is null &&
                               context.IsUnitAllowed(unit.Id))
                .OrderBy(unit => unit.Loam + unit.Lumen)
                .ThenBy(unit => unit.Id, StringComparer.Ordinal)
                .ToArray();

            UnitDefinition? pick = null;
            if (armyIndex % 2 == 1)
            {
                pick = advancedCandidates.FirstOrDefault(unit =>
                    CanAffordUnit(unit.Loam, unit.Lumen) &&
                    supplyUsed + unit.Supply <= supplyCap);
            }

            pick ??= basicCandidates.FirstOrDefault(unit =>
                CanAffordUnit(unit.Loam, unit.Lumen) &&
                supplyUsed + unit.Supply <= supplyCap);
            if (pick is null && armyIndex % 2 == 0)
            {
                pick = advancedCandidates.FirstOrDefault(unit =>
                    CanAffordUnit(unit.Loam, unit.Lumen) &&
                    supplyUsed + unit.Supply <= supplyCap);
            }
            if (pick is null)
            {
                continue;
            }

            commands.Add(new TrainUnitCommand(context.PlayerId, production.BuildingId, pick.Id));
            Spend(pick.Loam, pick.Lumen);
            supplyUsed += pick.Supply;
            localQueues[production.BuildingId]++;
            armyIndex++;
        }

        // 5b) Production add-ons and upgrade research (skirmish bots; campaign bots
        // opt out to preserve the tuned campaign balance).
        if (_enableResearch)
        {
            var researched = (context.Economy.UpgradeIds ?? Array.Empty<string>())
                .ToHashSet(StringComparer.Ordinal);
            var pendingResearch = ownBuildings
                .SelectMany(building => building.ResearchQueueUpgradeIds ?? Array.Empty<string>())
                .ToHashSet(StringComparer.Ordinal);

            foreach (var building in ownBuildings
                         .Where(building => building.IsComplete && building.AddonId is null)
                         .OrderBy(building => building.BuildingId))
            {
                if (!CanAddCommand() ||
                    !_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var buildingDefinition) ||
                    buildingDefinition.Addons.Count == 0)
                {
                    continue;
                }

                var addonId = race.Id == "earthans" &&
                              buildingDefinition.Addons.Contains("earthans.drill_yard", StringComparer.Ordinal)
                    ? "earthans.drill_yard"
                    : buildingDefinition.Addons[0];
                if (!context.IsAddonAllowed(addonId) ||
                    !_catalog.Addons.TryGetValue(addonId, out var addon) ||
                    !CanAfford(addon.Loam + 150, addon.Lumen + 50))
                {
                    continue;
                }

                commands.Add(new BuildAddonCommand(context.PlayerId, building.BuildingId, addon.Id));
                Spend(addon.Loam, addon.Lumen);
            }

            foreach (var building in ownBuildings
                         .Where(building => building.IsComplete && building.ResearchQueueCount == 0)
                         .OrderBy(building => building.BuildingId))
            {
                if (!CanAddCommand() ||
                    !_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var buildingDefinition))
                {
                    continue;
                }

                foreach (var upgradeId in buildingDefinition.Researches)
                {
                    if (!context.IsUpgradeAllowed(upgradeId) ||
                        !_catalog.Upgrades.TryGetValue(upgradeId, out var upgrade) ||
                        upgrade.RaceId != race.Id ||
                        researched.Contains(upgrade.Id) ||
                        pendingResearch.Contains(upgrade.Id) ||
                        (upgrade.RequiresUpgradeId is not null && !researched.Contains(upgrade.RequiresUpgradeId)) ||
                        (upgrade.RequiredAddonId is not null &&
                         (building.AddonId != upgrade.RequiredAddonId || !building.AddonComplete)) ||
                        !CanAfford(upgrade.Loam + 250, upgrade.Lumen + 50))
                    {
                        continue;
                    }

                    commands.Add(new ResearchUpgradeCommand(context.PlayerId, building.BuildingId, upgrade.Id));
                    Spend(upgrade.Loam, upgrade.Lumen);
                    pendingResearch.Add(upgrade.Id);
                    break;
                }
            }
        }

        // 6) Lumen gathering once Hearthtaps are complete; keep two workers per tapped well.
        var ownedLumenNodes = nodes
            .Where(node => node.Kind == ResourceKind.Lumen &&
                           node.HasOwnHearthtap &&
                           node.Remaining > 0)
            .OrderBy(node => node.NodeId)
            .ToArray();
        if (hasCompleteDropOff && ownedLumenNodes.Length > 0 && CanAddCommand())
        {
            var nodeById = nodes.ToDictionary(node => node.NodeId);
            foreach (var ownedLumenNode in ownedLumenNodes)
            {
                if (!CanAddCommand())
                {
                    break;
                }

                var lumenGatherers = workers.Count(worker => worker.GatherNodeId == ownedLumenNode.NodeId);
                if (lumenGatherers >= 2)
                {
                    continue;
                }

                var candidates = workers
                    .Where(worker => !reservedWorkers.Contains(worker.UnitId))
                    .Where(worker => worker.IsIdle ||
                                     (worker.GatherNodeId is int gatherNodeId &&
                                      nodeById.TryGetValue(gatherNodeId, out var current) &&
                                      current.Kind == ResourceKind.Loam))
                    .OrderBy(worker => worker.IsIdle ? 0 : 1)
                    .ThenBy(worker => Vec2.DistanceSquared(worker.Position, ownedLumenNode.Position))
                    .ThenBy(worker => worker.UnitId)
                    .Take(2 - lumenGatherers)
                    .ToArray();
                foreach (var worker in candidates)
                {
                    if (!CanAddCommand())
                    {
                        break;
                    }

                    commands.Add(new GatherCommand(
                        context.PlayerId,
                        new[] { worker.UnitId },
                        ownedLumenNode.NodeId));
                    reservedWorkers.Add(worker.UnitId);
                }
            }
        }

        // 7) Idle workers gather the nearest available Loam beds, spread across nodes.
        var nodeLoads = nodes.ToDictionary(node => node.NodeId, _ => 0);
        foreach (var worker in workers)
        {
            if (worker.GatherNodeId is int gatherNodeId && nodeLoads.ContainsKey(gatherNodeId))
            {
                nodeLoads[gatherNodeId]++;
            }
        }

        var loamNodes = nodes
            .Where(node => node.Kind == ResourceKind.Loam && node.Remaining > 0)
            .ToArray();
        if (hasCompleteDropOff)
        {
            foreach (var worker in idleWorkers)
            {
                if (reservedWorkers.Contains(worker.UnitId) || !CanAddCommand())
                {
                    continue;
                }

                var pick = loamNodes
                    .OrderBy(node => nodeLoads[node.NodeId] * 16f +
                                     Vec2.DistanceSquared(worker.Position, node.Position))
                    .ThenBy(node => node.NodeId)
                    .FirstOrDefault();
                if (pick is null)
                {
                    continue;
                }

                commands.Add(new GatherCommand(context.PlayerId, new[] { worker.UnitId }, pick.NodeId));
                nodeLoads[pick.NodeId]++;
            }
        }

        // 8) Combat, defense, scouting, team defense, and coordinated attack waves.
        var visibleEnemies = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible)
            .OrderBy(enemy => enemy.UnitId)
            .ToArray();
        var visibleEnemyUnits = visibleEnemies
            .Where(enemy => !enemy.IsBuilding)
            .ToArray();

        // 8a) Retreat badly damaged combat units to the primary base for a short
        // regroup window, then re-engage with a grace period before another retreat.
        if (_enableRetreat)
        {
            var aliveCombatIds = combatUnits.Select(unit => unit.UnitId).ToHashSet();
            _retreatedUnitIds.RemoveWhere(id => !aliveCombatIds.Contains(id));
            foreach (var stale in _retreatUntilTicks.Keys.Where(id => !aliveCombatIds.Contains(id)).ToArray())
            {
                _retreatUntilTicks.Remove(stale);
            }

            foreach (var stale in _nextRetreatAllowedTicks.Keys.Where(id => !aliveCombatIds.Contains(id)).ToArray())
            {
                _nextRetreatAllowedTicks.Remove(stale);
            }

            foreach (var unit in combatUnits)
            {
                if (_retreatedUnitIds.Contains(unit.UnitId) &&
                    (!_retreatUntilTicks.TryGetValue(unit.UnitId, out var until) || context.Tick >= until))
                {
                    _retreatedUnitIds.Remove(unit.UnitId);
                    _retreatUntilTicks.Remove(unit.UnitId);
                    _nextRetreatAllowedTicks[unit.UnitId] = context.Tick + RetreatReengageGraceTicks;
                }

                if (unit.MaxHp <= 0 || unit.Hp <= 0)
                {
                    continue;
                }

                var healthRatio = unit.Hp / (float)unit.MaxHp;
                if (healthRatio >= RecoverThresholdRatio)
                {
                    _retreatedUnitIds.Remove(unit.UnitId);
                    _retreatUntilTicks.Remove(unit.UnitId);
                    _nextRetreatAllowedTicks.Remove(unit.UnitId);
                    continue;
                }

                if (!_retreatedUnitIds.Contains(unit.UnitId) &&
                    healthRatio <= RetreatThresholdRatio &&
                    (!_nextRetreatAllowedTicks.TryGetValue(unit.UnitId, out var nextAllowed) ||
                     context.Tick >= nextAllowed))
                {
                    _retreatedUnitIds.Add(unit.UnitId);
                    _retreatUntilTicks[unit.UnitId] = context.Tick + RetreatDurationTicks;
                }
            }

            foreach (var unit in combatUnits)
            {
                if (!_retreatedUnitIds.Contains(unit.UnitId) ||
                    Vec2.DistanceSquared(unit.Position, anchor.Position) <= 81f ||
                    !CanAddCommand())
                {
                    continue;
                }

                if (!_retreatOrderTicks.TryGetValue(unit.UnitId, out var lastOrderTick) ||
                    context.Tick - lastOrderTick >= RetreatOrderCooldownTicks)
                {
                    commands.Add(new MoveUnitsCommand(context.PlayerId, new[] { unit.UnitId }, anchor.Position));
                    _retreatOrderTicks[unit.UnitId] = context.Tick;
                }
            }
        }

        var attackCombatUnits = combatUnits
            .Where(unit => !_retreatedUnitIds.Contains(unit.UnitId))
            .ToArray();
        var idleCombat = attackCombatUnits
            .Where(unit => unit.IsIdle)
            .Select(unit => unit.UnitId)
            .ToArray();
        var allCombat = combatUnits.Select(unit => unit.UnitId).ToArray();
        var defenseThreat = visibleEnemies
            .Where(enemy =>
                ownBuildings.Any(building =>
                    Vec2.DistanceSquared(building.Position, enemy.LastSeenPosition) <= 64f) ||
                workers.Any(worker =>
                    Vec2.DistanceSquared(worker.Position, enemy.LastSeenPosition) <= 25f))
            .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor.Position))
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        var combatHandled = false;
        if (defenseThreat is not null)
        {
            context.Team?.RequestDefense(context.PlayerId, defenseThreat.LastSeenPosition, context.Tick);
            if (allCombat.Length > 0 && CanAddCommand())
            {
                commands.Add(new AttackCommand(context.PlayerId, allCombat, defenseThreat.UnitId));
            }

            combatHandled = true;
        }

        if (!combatHandled && idleCombat.Length > 0 && visibleEnemies.Length > 0 && CanAddCommand())
        {
            var target = visibleEnemies
                .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor.Position))
                .ThenBy(enemy => enemy.UnitId)
                .First();
            commands.Add(new AttackCommand(context.PlayerId, idleCombat, target.UnitId));
            combatHandled = true;
        }

        if (!combatHandled &&
            idleCombat.Length > 0 &&
            context.Team is not null &&
            context.Team.TryGetDefenseRequest(context.PlayerId, context.Tick, 120, out var defenseRequest) &&
            CanAddCommand())
        {
            commands.Add(new AttackMoveCommand(context.PlayerId, idleCombat, defenseRequest.Position));
            combatHandled = true;
        }

        // 8b) Attack-group focus fire: concentrate nearby attackers on the weakest
        // visible hostile unit (using only observed health/shield values).
        if (_enableFocusFire &&
            !combatHandled &&
            visibleEnemyUnits.Length > 0 &&
            context.Tick >= _nextFocusFireTick &&
            CanAddCommand())
        {
            var focusTarget = visibleEnemyUnits
                .Where(enemy => enemy.MaxHp > 0 && enemy.Hp / (float)enemy.MaxHp <= 0.35f)
                .OrderBy(enemy => enemy.Hp / (float)enemy.MaxHp)
                .ThenBy(enemy => enemy.MaxShield > 0 && enemy.Shield > 0 ? 1 : 0)
                .ThenBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor.Position))
                .ThenBy(enemy => enemy.UnitId)
                .FirstOrDefault();
            if (focusTarget is not null)
            {
                var nearbyAttackers = attackCombatUnits
                    .Where(unit => Vec2.DistanceSquared(unit.Position, focusTarget.LastSeenPosition) <= 144f)
                    .Select(unit => unit.UnitId)
                    .OrderBy(id => id)
                    .ToArray();
                if (nearbyAttackers.Length > 0)
                {
                    commands.Add(new AttackCommand(context.PlayerId, nearbyAttackers, focusTarget.UnitId));
                    combatHandled = true;
                    _nextFocusFireTick = context.Tick + Math.Max(20, _decisionIntervalTicks * 3);
                }
            }
        }

        // Prefer launching a real attack wave once enough idle combat units are ready;
        // this also scouts the map by pressure instead of waiting for a lone scout.
        if (!combatHandled &&
            idleCombat.Length >= _waveSize &&
            attackCombatUnits.Length >= _waveSize &&
            CanAddCommand())
        {
            var hasRecentBuildingTarget = context.Belief.KnownEnemies.Any(enemy =>
                enemy.IsBuilding && enemy.LastSeenTick >= context.Tick - 900);
            var waveGoal = SelectAttackGoal(context);
            if (_sweepHints.Length > 1 && !hasRecentBuildingTarget)
            {
                _attackHintIndex = (_attackHintIndex + 1) % _sweepHints.Length;
            }
            commands.Add(new AttackMoveCommand(context.PlayerId, idleCombat, waveGoal));
            _scoutUnitId = null;
            combatHandled = true;
        }

        var hasBuildingIntel = _patrolHints.Length > 1
            ? context.Belief.KnownEnemies.Any(enemy => enemy.IsBuilding && enemy.IsCurrentlyVisible)
            : context.Belief.KnownEnemies.Any(enemy => enemy.IsBuilding);
        if (hasBuildingIntel)
        {
            _scoutUnitId = null;
            _scoutOrbitIndex = 0;
        }

        if (!combatHandled && !hasBuildingIntel)
        {
            var scoutGoal = SelectScoutGoal(context);
            var existingScout = _scoutUnitId is int scoutId
                ? combatUnits.FirstOrDefault(unit => unit.UnitId == scoutId)
                : null;
            if (existingScout is null)
            {
                _scoutUnitId = null;
            }
            else if (!existingScout.IsIdle)
            {
                if (context.Tick - _scoutOrderedTick >= 600)
                {
                    _scoutUnitId = null;
                    AdvanceScoutRoute();
                }
                else
                {
                    combatHandled = true;
                }
            }
            else
            {
                _scoutUnitId = null;
                AdvanceScoutRoute();
                combatHandled = true;
            }

            if (!combatHandled && CanAddCommand())
            {
                var scout = attackCombatUnits
                    .Where(unit => unit.IsIdle)
                    .OrderByDescending(unit => _catalog.GetUnit(unit.UnitTypeId).Speed)
                    .ThenBy(unit => unit.UnitId)
                    .FirstOrDefault();
                if (scout is not null)
                {
                    commands.Add(new MoveUnitsCommand(context.PlayerId, new[] { scout.UnitId }, scoutGoal));
                    _scoutUnitId = scout.UnitId;
                    _scoutOrderedTick = context.Tick;
                    combatHandled = true;
                }
            }
        }

        // 9) Per-unit ability scheduling (heals/shields/buffs/debuffs/reveals,
        // plus guaranteed non-lethal direct damage). Appended last so no later
        // command can reference a target whose state changed this tick.
        if (_enableAbilities)
        {
            AppendAbilityCommands(context, ownUnits, combatUnits, visibleEnemyUnits, commands);
        }

        return commands.Count == 0 ? Array.Empty<PlayerCommand>() : commands;
    }

    private Vec2 SelectScoutGoal(BotContext context)
    {
        var baseGoal = SelectAttackGoal(context);
        var offset = ScoutOrbitOffsets[_scoutOrbitIndex % ScoutOrbitOffsets.Length];
        if (offset.X == 0f && offset.Y == 0f)
        {
            return baseGoal;
        }

        var margin = 1f;
        return new Vec2(
            Math.Clamp(baseGoal.X + offset.X, margin, Math.Max(margin, _grid.Width - 1f - margin)),
            Math.Clamp(baseGoal.Y + offset.Y, margin, Math.Max(margin, _grid.Height - 1f - margin)));
    }

    private void AdvanceScoutRoute()
    {
        _scoutOrbitIndex++;
        if (_scoutOrbitIndex >= ScoutOrbitOffsets.Length)
        {
            _scoutOrbitIndex = 0;
            if (_sweepHints.Length > 1)
            {
                _attackHintIndex = (_attackHintIndex + 1) % _sweepHints.Length;
            }
        }
    }

    private void AppendAbilityCommands(
        BotContext context,
        IReadOnlyList<OwnUnit> ownUnits,
        IReadOnlyList<OwnUnit> combatUnits,
        IReadOnlyList<EnemyContact> visibleEnemyUnits,
        List<PlayerCommand> commands)
    {
        if (context.Economy is null || commands.Count >= _maxCommandsPerDecision)
        {
            return;
        }

        var maxCasts = Math.Min(8, _maxCommandsPerDecision - commands.Count);
        var safeCasts = new List<CastAbilityCommand>();
        var damageCasts = new List<CastAbilityCommand>();
        var damageTargets = new HashSet<int>();
        var insightBudget = context.Economy.Insight;

        foreach (var unit in combatUnits.OrderBy(unit => unit.UnitId))
        {
            if (unit.IsSilenced ||
                !_catalog.Units.TryGetValue(unit.UnitTypeId, out var unitDefinition) ||
                unitDefinition.Abilities.Count == 0)
            {
                continue;
            }

            foreach (var abilityId in unitDefinition.Abilities.OrderBy(id => id, StringComparer.Ordinal))
            {
                if (safeCasts.Count + damageCasts.Count >= maxCasts)
                {
                    break;
                }

                if (!_catalog.Abilities.TryGetValue(abilityId, out var ability) ||
                    ability.Id == "earthans.emp_pulse")
                {
                    // EMP is intentionally not scheduled by bots: it silences
                    // opponents for a full tick, which can otherwise cause
                    // simultaneous-order rejections in batch simulations.
                    continue;
                }

                if (unit.AbilityCooldowns is not null &&
                    unit.AbilityCooldowns.TryGetValue(ability.Id, out var cooldown) &&
                    cooldown > 0)
                {
                    continue;
                }

                if (IsStealthAbility(ability) ||
                    (unit.IsObserved && IsAbilityBlockedByObserved(ability)))
                {
                    continue;
                }

                if (ability.Effect == AbilityEffectKind.AreaDamage)
                {
                    // Area damage can clip unseen low-health units; skip in bots
                    // to keep batch command acceptance deterministic.
                    continue;
                }

                switch (ability.TargetMode)
                {
                    case AbilityTargetMode.Self:
                        if (ShouldCastSelfAbility(ability, unit, visibleEnemyUnits))
                        {
                            safeCasts.Add(new CastAbilityCommand(context.PlayerId, unit.UnitId, ability.Id));
                        }
                        break;
                    case AbilityTargetMode.FriendlyUnit:
                        if (FindFriendlyAbilityTarget(ability, unit, ownUnits) is int friendlyId)
                        {
                            safeCasts.Add(new CastAbilityCommand(
                                context.PlayerId,
                                unit.UnitId,
                                ability.Id,
                                friendlyId));
                        }
                        break;
                    case AbilityTargetMode.EnemyUnit:
                        if (ability.Effect == AbilityEffectKind.Damage)
                        {
                            if (ability.Id == "unwritten.actualize")
                            {
                                break;
                            }

                            var damagedTarget = FindEnemyAbilityTarget(
                                ability,
                                unit,
                                visibleEnemyUnits,
                                damageTargets,
                                requireNonLethal: true);
                            if (damagedTarget is int damageTargetId)
                            {
                                damageCasts.Add(new CastAbilityCommand(
                                    context.PlayerId,
                                    unit.UnitId,
                                    ability.Id,
                                    damageTargetId));
                                damageTargets.Add(damageTargetId);
                            }
                        }
                        else
                        {
                            if (ability.Id == "unwritten.actualize")
                            {
                                if (insightBudget < 5)
                                {
                                    break;
                                }

                                insightBudget -= 5;
                            }

                            if (FindEnemyAbilityTarget(
                                    ability,
                                    unit,
                                    visibleEnemyUnits,
                                    damageTargets: null,
                                    requireNonLethal: false) is int targetId)
                            {
                                safeCasts.Add(new CastAbilityCommand(
                                    context.PlayerId,
                                    unit.UnitId,
                                    ability.Id,
                                    targetId));
                            }
                            else if (ability.Id == "unwritten.actualize")
                            {
                                insightBudget += 5;
                            }
                        }
                        break;
                    case AbilityTargetMode.HostileArea:
                        if (HasEnemyInArea(ability, unit, visibleEnemyUnits))
                        {
                            safeCasts.Add(new CastAbilityCommand(context.PlayerId, unit.UnitId, ability.Id));
                        }
                        break;
                    case AbilityTargetMode.AlliedArea:
                        if (ShouldCastAlliedArea(ability, unit, visibleEnemyUnits))
                        {
                            safeCasts.Add(new CastAbilityCommand(context.PlayerId, unit.UnitId, ability.Id));
                        }
                        break;
                }
            }
        }

        foreach (var cast in safeCasts)
        {
            if (commands.Count >= _maxCommandsPerDecision)
            {
                break;
            }

            commands.Add(cast);
        }

        foreach (var cast in damageCasts)
        {
            if (commands.Count >= _maxCommandsPerDecision)
            {
                break;
            }

            commands.Add(cast);
        }
    }

    private bool IsStealthAbility(AbilityDefinition ability)
    {
        if (ability.Id == "choir.mire_cloak")
        {
            return true;
        }

        return ability.StatusEffectId is string statusId &&
               _catalog.StatusEffects.TryGetValue(statusId, out var status) &&
               status.Stealth;
    }

    private bool IsAbilityBlockedByObserved(AbilityDefinition ability)
    {
        if (ability.Id == "choir.mire_cloak")
        {
            return true;
        }

        return ability.StatusEffectId is string statusId &&
               _catalog.StatusEffects.TryGetValue(statusId, out var status) &&
               (status.Stealth || status.SpeedMultiplier > 1.001f);
    }

    private static bool ShouldCastSelfAbility(
        AbilityDefinition ability,
        OwnUnit unit,
        IReadOnlyList<EnemyContact> visibleEnemyUnits)
    {
        if (visibleEnemyUnits.Count == 0)
        {
            return false;
        }

        return ability.Effect switch
        {
            AbilityEffectKind.Reveal => visibleEnemyUnits.Any(enemy =>
                Vec2.DistanceSquared(unit.Position, enemy.LastSeenPosition) <=
                Math.Max(ability.Radius, 8f) * Math.Max(ability.Radius, 8f)),
            AbilityEffectKind.DeployProcessionField => visibleEnemyUnits.Any(enemy =>
                Vec2.DistanceSquared(unit.Position, enemy.LastSeenPosition) <= 100f),
            _ => visibleEnemyUnits.Any(enemy =>
            {
                var radius = ability.Radius > 0f ? ability.Radius + 4f : 8f;
                return Vec2.DistanceSquared(unit.Position, enemy.LastSeenPosition) <= radius * radius;
            })
        };
    }

    private static int? FindFriendlyAbilityTarget(
        AbilityDefinition ability,
        OwnUnit caster,
        IReadOnlyList<OwnUnit> ownUnits)
    {
        var candidates = new List<OwnUnit>();
        foreach (var candidate in ownUnits)
        {
            if (candidate.MaxHp <= 0 && candidate.MaxShield <= 0)
            {
                continue;
            }

            var distance = ability.Range + candidate.Radius + 0.2f;
            if (Vec2.DistanceSquared(caster.Position, candidate.Position) > distance * distance)
            {
                continue;
            }

            if (ability.Effect == AbilityEffectKind.Heal)
            {
                if (candidate.MaxHp <= 0 || candidate.Hp <= 0 || candidate.Hp >= candidate.MaxHp)
                {
                    continue;
                }
            }
            else if (ability.Effect == AbilityEffectKind.RestoreShield)
            {
                if (candidate.MaxShield <= 0 || candidate.Shield >= candidate.MaxShield)
                {
                    continue;
                }
            }

            candidates.Add(candidate);
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates
            .OrderBy(candidate =>
                candidate.MaxHp > 0 ? candidate.Hp / (float)candidate.MaxHp : 1f)
            .ThenBy(candidate => candidate.UnitId)
            .Select(candidate => (int?)candidate.UnitId)
            .First();
    }

    private int? FindEnemyAbilityTarget(
        AbilityDefinition ability,
        OwnUnit caster,
        IReadOnlyList<EnemyContact> visibleEnemyUnits,
        ISet<int>? damageTargets,
        bool requireNonLethal)
    {
        var candidates = new List<(EnemyContact Enemy, float DistanceSquared)>();
        foreach (var enemy in visibleEnemyUnits)
        {
            if (enemy.IsBuilding ||
                (damageTargets is not null && damageTargets.Contains(enemy.UnitId)) ||
                !_catalog.Units.TryGetValue(enemy.UnitTypeId, out var targetDefinition))
            {
                continue;
            }

            if (requireNonLethal && (enemy.MaxHp <= 0 || enemy.Hp <= ability.Amount))
            {
                continue;
            }

            var maxRange = ability.Range + targetDefinition.Radius + 0.2f;
            var distanceSquared = Vec2.DistanceSquared(caster.Position, enemy.LastSeenPosition);
            if (distanceSquared > maxRange * maxRange)
            {
                continue;
            }

            candidates.Add((enemy, distanceSquared));
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates
            .OrderBy(candidate =>
                candidate.Enemy.MaxHp > 0 ? candidate.Enemy.Hp / (float)candidate.Enemy.MaxHp : 1f)
            .ThenBy(candidate => candidate.DistanceSquared)
            .ThenBy(candidate => candidate.Enemy.UnitId)
            .Select(candidate => (int?)candidate.Enemy.UnitId)
            .First();
    }

    private bool HasEnemyInArea(
        AbilityDefinition ability,
        OwnUnit caster,
        IReadOnlyList<EnemyContact> visibleEnemyUnits)
    {
        foreach (var enemy in visibleEnemyUnits)
        {
            if (enemy.IsBuilding ||
                !_catalog.Units.TryGetValue(enemy.UnitTypeId, out var targetDefinition))
            {
                continue;
            }

            var radius = ability.Radius + targetDefinition.Radius + 0.2f;
            if (Vec2.DistanceSquared(caster.Position, enemy.LastSeenPosition) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ShouldCastAlliedArea(
        AbilityDefinition ability,
        OwnUnit caster,
        IReadOnlyList<EnemyContact> visibleEnemyUnits)
    {
        var radius = ability.Radius + 4f;
        return visibleEnemyUnits.Any(enemy =>
            Vec2.DistanceSquared(caster.Position, enemy.LastSeenPosition) <= radius * radius);
    }

    private void EnsureSweepHints(IReadOnlyList<BotResourceNode> nodes)
    {
        var firstNodeId = nodes.Count == 0 ? -1 : nodes[0].NodeId;
        if (_sweepHintNodeCount == nodes.Count && _sweepHintFirstNodeId == firstNodeId)
        {
            return;
        }

        _sweepHintNodeCount = nodes.Count;
        _sweepHintFirstNodeId = firstNodeId;
        if (nodes.Count == 0)
        {
            _sweepHints = _patrolHints;
            return;
        }

        // Every base sits on a public resource cluster. Keep the known base hints
        // and add each remaining cluster centroid as a deterministic hunt target
        // so waves still find relocated or expanded enemy buildings.
        var hints = new List<Vec2>(_patrolHints);
        var visited = new bool[nodes.Count];
        var queue = new Queue<int>();
        var joinDistance = BaseLayoutRules.BaseClusterJoinDistance + 1e-4f;
        var joinDistanceSquared = joinDistance * joinDistance;
        for (var i = 0; i < nodes.Count; i++)
        {
            if (visited[i])
            {
                continue;
            }

            visited[i] = true;
            queue.Enqueue(i);
            float sumX = 0f;
            float sumY = 0f;
            var members = 0;
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                sumX += nodes[current].Position.X;
                sumY += nodes[current].Position.Y;
                members++;
                for (var next = 0; next < nodes.Count; next++)
                {
                    if (visited[next] ||
                        Vec2.DistanceSquared(nodes[current].Position, nodes[next].Position) > joinDistanceSquared)
                    {
                        continue;
                    }

                    visited[next] = true;
                    queue.Enqueue(next);
                }
            }

            var centroid = new Vec2(sumX / members, sumY / members);
            if ((_homeBaseHint is { } home &&
                 Vec2.DistanceSquared(home, centroid) < 36f) ||
                hints.Any(hint => Vec2.DistanceSquared(hint, centroid) < 36f))
            {
                continue;
            }

            hints.Add(centroid);
        }

        _sweepHints = hints.ToArray();
    }

    private Vec2 SelectAttackGoal(BotContext context)
    {
        var knownBuilding = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsBuilding && enemy.LastSeenTick >= context.Tick - 900)
            .OrderByDescending(enemy => enemy.IsCurrentlyVisible ? 1 : 0)
            .ThenByDescending(enemy => enemy.LastSeenTick)
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (knownBuilding is not null)
        {
            return knownBuilding.LastSeenPosition;
        }

        var index = _attackHintIndex % _sweepHints.Length;
        if (index < 0)
        {
            index += _sweepHints.Length;
        }

        if (_sweepHints.Length > 1)
        {
            return _sweepHints[index];
        }

        return context.Team?.GetAttackGoal(context.Tick, _sweepHints[index]) ?? _sweepHints[index];
    }

    private RaceDefinition? ResolveRace(IReadOnlyList<OwnBuilding> ownBuildings)
    {
        foreach (var building in ownBuildings)
        {
            if (_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var definition))
            {
                return _catalog.GetRace(definition.RaceId);
            }
        }

        return null;
    }

    private BuildingDefinition? DefinitionFor(RaceDefinition race, BuildingRole role)
    {
        return _catalog.GetBuildingsForRace(race.Id).FirstOrDefault(building => building.Role == role);
    }

    private void ResolvePendingBuilds(BotContext context)
    {
        var ownBuildings = context.OwnBuildings;
        if (ownBuildings is null)
        {
            return;
        }

        for (var i = _pendingBuilds.Count - 1; i >= 0; i--)
        {
            var pending = _pendingBuilds[i];
            var appeared = ownBuildings.Any(building =>
                building.BuildingTypeId == pending.BuildingTypeId &&
                Vec2.DistanceSquared(building.Position, pending.Position) < 0.25f);
            if (appeared)
            {
                _pendingBuilds.RemoveAt(i);
                continue;
            }

            if (context.Tick - pending.IssuedTick >= _decisionIntervalTicks)
            {
                _blockedBuildSites.Add(new BlockedBuildSite(
                    pending.Radius,
                    pending.Position,
                    context.Tick + 2400));
                _pendingBuilds.RemoveAt(i);
            }
        }

        _blockedBuildSites.RemoveAll(site => site.ExpiryTick <= context.Tick);
    }

    private void RecordPendingBuild(BuildingDefinition definition, Vec2 site, int tick)
    {
        if (_pendingBuilds.Any(pending =>
                pending.BuildingTypeId == definition.Id &&
                Vec2.DistanceSquared(pending.Position, site) < 0.25f))
        {
            return;
        }

        _pendingBuilds.Add(new PendingBuild(definition.Id, definition.Radius, site, tick));
        _teamCoordinator?.ClaimBuildSite(_currentPlayerId, site, definition.Radius, tick);
    }

    private bool IsTeamBuildSiteClaimed(Vec2 position, float radius) =>
        _teamCoordinator is not null &&
        _teamCoordinator.IsBuildSiteClaimedByOther(_currentPlayerId, position, radius, _currentTick);

    private bool IsBlockedBuildSite(BuildingDefinition definition, Vec2 candidate)
    {
        foreach (var blocked in _blockedBuildSites)
        {
            var minDistance = definition.Radius + blocked.Radius + 0.25f;
            if (Vec2.DistanceSquared(candidate, blocked.Position) < minDistance * minDistance)
            {
                return true;
            }
        }

        return false;
    }

    private Vec2? FindExpansionSite(
        BuildingDefinition definition,
        Vec2 anchor,
        IReadOnlyList<OwnBuilding> buildings,
        IReadOnlyList<BotResourceNode> nodes,
        IReadOnlyList<ObservedProcessionField>? processionFields = null,
        IReadOnlyList<ObservedCanopyClearZone>? canopyClearZones = null)
    {
        var candidates = nodes
            .Where(node => node.Remaining > 0 &&
                           node.NodeId != _lastExpansionNodeId &&
                           CanOwnFfaNode(node) &&
                           IsFarFromHostileBases(node.Position) &&
                           !(_teamCoordinator?.IsNearOtherTeamStart(
                               _currentPlayerId,
                               node.Position,
                               9.0f) ?? false) &&
                           (_homeBaseHint is null ||
                            Vec2.DistanceSquared(node.Position, _homeBaseHint.Value) >= 30.25f) &&
                           !buildings.Any(building =>
                               Vec2.DistanceSquared(building.Position, node.Position) < 49f))
            .OrderBy(node => Vec2.DistanceSquared(node.Position, anchor))
            .ThenBy(node => node.NodeId)
            .ToArray();
        var rebuildingHeadquarters = !buildings.Any(building =>
            building.Role == BuildingRole.Headquarters && building.IsComplete);
        foreach (var node in candidates)
        {
            var site = FindBuildSite(
                definition,
                node.Position,
                0.5f,
                buildings,
                nodes,
                rotateForPlayer: rebuildingHeadquarters,
                processionFields: processionFields,
                canopyClearZones: canopyClearZones);
            if (site is null)
            {
                continue;
            }

            if (!IsFarFromHostileBases(site.Value) ||
                IsBlockedBuildSite(definition, site.Value) ||
                buildings.Any(building =>
                    Vec2.DistanceSquared(building.Position, site.Value) < 49f))
            {
                continue;
            }

            _lastExpansionNodeId = node.NodeId;
            return site;
        }

        return null;
    }

    private bool CanOwnFfaNode(BotResourceNode node)
    {
        if (_ffaPlayerCount <= 0)
        {
            return true;
        }

        var ownerSlot = _ffaOwnershipSlot ?? _ffaPlayerId;
        return _nodeOrderById is not null &&
               _nodeOrderById.TryGetValue(node.NodeId, out var index) &&
               index % _ffaPlayerCount == ownerSlot;
    }

    private bool IsFarFromHostileBases(Vec2 position)
    {
        foreach (var hint in _hostileBaseHints)
        {
            if (Vec2.DistanceSquared(position, hint) < 100f)
            {
                return false;
            }
        }

        return true;
    }

    private bool IsPlaceableAt(
        BuildingDefinition definition,
        Vec2 candidate,
        IReadOnlyList<OwnBuilding> buildings,
        IReadOnlyList<ObservedProcessionField>? processionFields,
        IReadOnlyList<ObservedCanopyClearZone>? canopyClearZones)
    {
        if (definition.RequiresCanopy)
        {
            if (canopyClearZones is not null)
            {
                foreach (var zone in canopyClearZones)
                {
                    if (zone.RemainingTicks > 0 &&
                        zone.SourcePlayerId != _currentPlayerId &&
                        Vec2.DistanceSquared(candidate, zone.Position) <= zone.Radius * zone.Radius)
                    {
                        return false;
                    }
                }
            }

            var inCanopy = false;
            foreach (var building in buildings)
            {
                if (!building.IsComplete ||
                    !_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var source) ||
                    source.CanopyRadius <= 0f)
                {
                    continue;
                }

                if (Vec2.DistanceSquared(candidate, building.Position) <=
                    source.CanopyRadius * source.CanopyRadius)
                {
                    inCanopy = true;
                    break;
                }
            }

            if (!inCanopy)
            {
                return false;
            }
        }

        if (definition.RequiresProcessionPower)
        {
            var powered = false;
            foreach (var building in buildings)
            {
                if (!building.IsComplete ||
                    !_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var source) ||
                    source.ProcessionRadius < 7f)
                {
                    continue;
                }

                if (Vec2.DistanceSquared(candidate, building.Position) <=
                    source.ProcessionRadius * source.ProcessionRadius)
                {
                    powered = true;
                    break;
                }
            }

            if (!powered && processionFields is not null)
            {
                foreach (var field in processionFields)
                {
                    if (field.RemainingTicks > 0 &&
                        Vec2.DistanceSquared(candidate, field.Position) <= field.Radius * field.Radius)
                    {
                        powered = true;
                        break;
                    }
                }
            }

            if (!powered)
            {
                return false;
            }
        }

        return true;
    }

    private bool HasOwnFrameSource(IReadOnlyList<OwnBuilding> buildings)
    {
        foreach (var building in buildings)
        {
            if (building.IsComplete &&
                _catalog.Buildings.TryGetValue(building.BuildingTypeId, out var definition) &&
                definition.FrameRadius > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsInOwnFrameGeometry(Vec2 candidate, IReadOnlyList<OwnBuilding> buildings)
    {
        foreach (var building in buildings)
        {
            if (!building.IsComplete ||
                !_catalog.Buildings.TryGetValue(building.BuildingTypeId, out var definition) ||
                definition.FrameRadius <= 0f)
            {
                continue;
            }

            if (Vec2.DistanceSquared(candidate, building.Position) <=
                definition.FrameRadius * definition.FrameRadius)
            {
                return true;
            }
        }

        return false;
    }

    private Vec2? FindBuildSite(
        BuildingDefinition definition,
        Vec2 anchor,
        float anchorRadius,
        IReadOnlyList<OwnBuilding> buildings,
        IReadOnlyList<BotResourceNode> nodes,
        bool rotateForPlayer = false,
        IReadOnlyList<ObservedProcessionField>? processionFields = null,
        IReadOnlyList<ObservedCanopyClearZone>? canopyClearZones = null)
    {
        var start = anchorRadius + definition.Radius + 0.6f;
        var max = start + 8f;
        var preferFrame = definition.RaceId == "unwritten" && HasOwnFrameSource(buildings);
        Vec2? fallback = null;
        for (var radius = start; radius <= max; radius += 0.45f)
        {
            var steps = Math.Max(16, (int)MathF.Ceiling(MathF.PI * 2f * radius / 0.6f));
            for (var i = 0; i < steps; i++)
            {
                var angle = (rotateForPlayer ? _placementAngleOffset : 0f) +
                            i * (MathF.PI * 2f / steps);
                var candidate = anchor + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                if (!IsLandFootprint(candidate, definition.Radius))
                {
                    continue;
                }

                if (!IsPlaceableAt(definition, candidate, buildings, processionFields, canopyClearZones))
                {
                    continue;
                }

                var blocked = false;
                if (definition.RaceId == "rorgh")
                {
                    foreach (var unit in _currentOwnUnits)
                    {
                        var minDistance = definition.Radius + unit.Radius + 0.05f;
                        if (Vec2.DistanceSquared(candidate, unit.Position) < minDistance * minDistance)
                        {
                            blocked = true;
                            break;
                        }
                    }
                }

                if (blocked)
                {
                    continue;
                }
                foreach (var building in buildings)
                {
                    var minDistance = definition.Radius + building.Radius + 0.25f;
                    if (Vec2.DistanceSquared(candidate, building.Position) < minDistance * minDistance)
                    {
                        blocked = true;
                        break;
                    }
                }

                if (blocked)
                {
                    continue;
                }

                foreach (var node in nodes)
                {
                    var minDistance = definition.Radius + 0.7f;
                    if (Vec2.DistanceSquared(candidate, node.Position) < minDistance * minDistance)
                    {
                        blocked = true;
                        break;
                    }
                }

                if (!blocked)
                {
                    foreach (var enemyBuilding in _knownEnemyBuildingPositions)
                    {
                        var minDistance = definition.Radius + 2.0f;
                        if (Vec2.DistanceSquared(candidate, enemyBuilding) < minDistance * minDistance)
                        {
                            blocked = true;
                            break;
                        }
                    }
                }

                if (!blocked && IsBlockedBuildSite(definition, candidate))
                {
                    blocked = true;
                }

                if (!blocked && IsTeamBuildSiteClaimed(candidate, definition.Radius))
                {
                    blocked = true;
                }

                if (!blocked)
                {
                    if (preferFrame && !IsInOwnFrameGeometry(candidate, buildings))
                    {
                        fallback ??= candidate;
                        continue;
                    }

                    return candidate;
                }
            }
        }

        return fallback;
    }

    private bool IsLandFootprint(Vec2 center, float radius)
    {
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y))
        {
            return false;
        }

        var minX = (int)MathF.Floor(center.X - radius);
        var maxX = (int)MathF.Floor(center.X + radius);
        var minY = (int)MathF.Floor(center.Y - radius);
        var maxY = (int)MathF.Floor(center.Y + radius);
        if (minX < 0 || minY < 0 || maxX >= _grid.Width || maxY >= _grid.Height)
        {
            return false;
        }

        var centerCell = GridGeometry.CellOf(center);
        if (!_grid.InBounds(centerCell) || _grid.IsRamp(centerCell))
        {
            return false;
        }

        var centerElevation = _grid.GetElevation(centerCell);
        var radiusSquared = radius * radius;
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var closestX = Math.Clamp(center.X, x, x + 1f);
                var closestY = Math.Clamp(center.Y, y, y + 1f);
                var dx = center.X - closestX;
                var dy = center.Y - closestY;
                if (dx * dx + dy * dy < radiusSquared - 1e-6f)
                {
                    if (_grid[x, y] != TerrainKind.Land)
                    {
                        return false;
                    }

                    if (_grid.HasElevation &&
                        (_grid.IsRamp(x, y) || _grid.GetElevation(x, y) != centerElevation))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }
}
