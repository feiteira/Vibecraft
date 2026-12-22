using Vibecraft.Ai.Belief;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Bot;

/// <summary>
/// Campaign playtest bot. Wraps the fair economy bot for macro play and layers
/// public mission-objective tactics (escort, capture, boss, survive, assault)
/// on top using only the player's observation, the public mission objectives,
/// and public map starts. It never reads hidden enemy state.
/// </summary>
public sealed class CampaignBot
{
    private static readonly CampaignObjectiveKind[] ObjectivePriority =
    {
        CampaignObjectiveKind.Escort,
        CampaignObjectiveKind.Capture,
        CampaignObjectiveKind.Boss,
        CampaignObjectiveKind.SurviveTicks,
        CampaignObjectiveKind.DestroyAllEnemyBuildings
    };

    private readonly EconomyBot _inner;
    private readonly MatchCatalog _catalog;
    private readonly MatchScenario _scenario;
    private readonly CampaignMissionDefinition _mission;
    private readonly string _workerUnitTypeId;
    private readonly Vec2 _mapCenter;
    private readonly Vec2 _ownStart;
    private readonly Vec2[] _enemyStarts;
    private readonly bool _pursueBonus;
    private readonly bool _squadMode;
    private Vec2? _lastGroupTarget;
    private int _lastGroupOrderTick = -1000;
    private int _lastGroupMode = -1;
    private int _lastAttackTargetId = -1;

    public CampaignBot(
        MatchCatalog catalog,
        MatchScenario scenario,
        CampaignMissionDefinition mission,
        BotDifficulty difficulty = BotDifficulty.Normal,
        bool pursueBonus = false,
        int playerId = 0)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _mission = mission ?? throw new ArgumentNullException(nameof(mission));
        _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
        var setups = BuildSetups(scenario, mission);
        var orderedSetups = setups.OrderBy(setup => setup.PlayerId).ToArray();
        var ownSetup = orderedSetups.FirstOrDefault(setup => setup.PlayerId == playerId) ??
                       orderedSetups.FirstOrDefault();
        var ownRace = ownSetup?.RaceId ?? mission.RaceId;
        _workerUnitTypeId = catalog.GetRace(ownRace).WorkerUnitId;
        var ownTeamId = ownSetup?.TeamId ?? 0;
        var startByPlayerId = orderedSetups.ToDictionary(
            setup => setup.PlayerId,
            setup => ResolveStartPoint(scenario, setup.StartSlot));
        _ownStart = ownSetup is not null && startByPlayerId.TryGetValue(ownSetup.PlayerId, out var ownStart)
            ? ownStart
            : ResolveStartPoint(scenario, ownSetup?.StartSlot ?? 0);
        _enemyStarts = orderedSetups
            .Where(setup => setup.TeamId != ownTeamId)
            .Select(setup => startByPlayerId[setup.PlayerId])
            .ToArray();
        _mapCenter = new Vec2(scenario.Grid.Width * 0.5f, scenario.Grid.Height * 0.5f);
        var ownSlot = ownSetup?.StartSlot ?? 0;
        _squadMode = scenario.PlayerSlots.Any(slot =>
                           slot.Slot == ownSlot && !slot.SpawnDefaultHeadquarters) &&
                       scenario.PreplacedUnits.Count > 0;
        var primaryHint = _enemyStarts.Length > 0
            ? _enemyStarts.OrderBy(position => Vec2.DistanceSquared(position, _ownStart)).First()
            : _mapCenter;
        _inner = new EconomyBot(
            catalog,
            scenario.Grid,
            primaryHint,
            difficulty,
            hostileBaseHints: _enemyStarts.Length > 0 ? _enemyStarts : new[] { _mapCenter },
            allowGathererConstruction: true,
            enableFocusFire: false,
            enableRetreat: false,
            enableAbilities: false,
            enableOpeningTemplates: false,
            enableResearch: false,
            singleConstructionPerDecision: true);
        _pursueBonus = pursueBonus;
    }

    public bool PlaysInSquadMode => _squadMode;

    public bool IsSquadContext(BotContext context) =>
        _squadMode ||
        context.OwnBuildings is null ||
        context.OwnBuildings.Count == 0 ||
        !context.OwnBuildings.Any(building => building.Role == BuildingRole.Headquarters);

    public IReadOnlyList<PlayerCommand> Decide(BotContext context, CampaignMissionState state)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(state);
        if (context.AiPaused || context.Economy is null || context.OwnUnits.Count == 0)
        {
            return Array.Empty<PlayerCommand>();
        }

        var squad = IsSquadContext(context);
        var baseCommands = squad ? Array.Empty<PlayerCommand>() : _inner.Decide(context);
        var pendingPrimaries = state.Objectives
            .Where(objective => objective.Definition.Primary && !objective.Completed)
            .ToArray();
        if (pendingPrimaries.Length == 0)
        {
            return baseCommands;
        }

        var tacticalObjective = SelectTacticalObjective(pendingPrimaries, state);
        CampaignObjectiveProgress? bonusCapture = null;
        if (tacticalObjective is null)
        {
            if (!_pursueBonus || !TrySelectBonusCapture(state, out bonusCapture))
            {
                // Only destroy-objective primaries remain: delegate assault to the economy bot.
                if (squad)
                {
                    return ApplySquadFallback(context, baseCommands);
                }

                return baseCommands;
            }
        }

        var cadence = context.Difficulty switch
        {
            CampaignDifficulty.Story => 10,
            CampaignDifficulty.Veteran => 4,
            CampaignDifficulty.Master => 3,
            _ => 5
        };
        if (context.Tick % cadence != 0)
        {
            return baseCommands.Where(command => !IsTacticalUnitCommand(command, context)).ToArray();
        }

        var commands = baseCommands.Where(command => !IsTacticalUnitCommand(command, context)).ToList();
        var combat = context.OwnUnits
            .Where(unit => unit.UnitTypeId != _workerUnitTypeId || squad)
            .OrderBy(unit => unit.UnitId)
            .ToArray();
        if (combat.Length == 0)
        {
            return commands;
        }

        var visibleEnemyUnits = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible && !enemy.IsBuilding)
            .OrderBy(enemy => enemy.UnitId)
            .ToArray();
        var defenseThreat = FindDefenseThreat(context, visibleEnemyUnits);
        if (defenseThreat is not null &&
            tacticalObjective?.Definition.Kind != CampaignObjectiveKind.Escort)
        {
            var defenders = combat;
            if (tacticalObjective?.Definition.Kind == CampaignObjectiveKind.Escort &&
                tacticalObjective.Definition.UnitTypeId is { } escortTypeId)
            {
                var escortUnits = combat.Where(unit => unit.UnitTypeId == escortTypeId).ToArray();
                KeepUnitsAtAnchor(commands, context, escortUnits, GetAnchor(context));
                defenders = combat.Where(unit => unit.UnitTypeId != escortTypeId).ToArray();
            }

            if (defenders.Length > 0)
            {
                AddAttackIfNeeded(commands, context, defenders, defenseThreat.UnitId, mode: 9);
            }

            return commands;
        }

        if (tacticalObjective is not null)
        {
            switch (tacticalObjective.Definition.Kind)
            {
                case CampaignObjectiveKind.Escort:
                    ApplyEscort(commands, context, tacticalObjective.Definition, combat);
                    break;
                case CampaignObjectiveKind.Capture:
                    ApplyCapture(commands, context, tacticalObjective.Definition, combat);
                    break;
                case CampaignObjectiveKind.Boss:
                    ApplyBoss(commands, context, tacticalObjective.Definition, combat);
                    break;
                case CampaignObjectiveKind.SurviveTicks:
                    ApplySurvive(commands, context, combat, selectStrikeForce: false);
                    break;
                case CampaignObjectiveKind.DestroyAllEnemyBuildings:
                    ApplyDestroyAll(commands, context, combat);
                    break;
            }
        }
        else if (bonusCapture is not null)
        {
            ApplyCapture(commands, context, bonusCapture.Definition, combat);
        }

        return commands;
    }

    private static bool IsObjectiveUnlocked(
        CampaignObjectiveDefinition definition,
        CampaignMissionState state)
    {
        if (string.IsNullOrWhiteSpace(definition.RequiresObjectiveId))
        {
            return true;
        }

        return state.Objectives.Any(objective =>
            string.Equals(objective.Definition.Id, definition.RequiresObjectiveId, StringComparison.Ordinal) &&
            objective.Completed);
    }

    private static CampaignObjectiveProgress? SelectTacticalObjective(
        IReadOnlyList<CampaignObjectiveProgress> pendingPrimaries,
        CampaignMissionState state)
    {
        foreach (var kind in ObjectivePriority)
        {
            foreach (var objective in pendingPrimaries)
            {
                if (objective.Definition.Kind == kind && IsObjectiveUnlocked(objective.Definition, state))
                {
                    return objective;
                }
            }
        }

        return null;
    }

    private static bool TrySelectBonusCapture(
        CampaignMissionState state,
        out CampaignObjectiveProgress? result)
    {
        foreach (var objective in state.Objectives)
        {
            if (!objective.Completed &&
                !objective.Definition.Primary &&
                objective.Definition.Kind == CampaignObjectiveKind.Capture &&
                IsObjectiveUnlocked(objective.Definition, state))
            {
                result = objective;
                return true;
            }
        }

        result = null;
        return false;
    }

    private bool IsTacticalUnitCommand(
        PlayerCommand command,
        BotContext context,
        IReadOnlySet<int>? objectiveWorkerIds = null)
    {
        var combatIds = context.OwnUnits
            .Where(unit => unit.UnitTypeId != _workerUnitTypeId ||
                           (objectiveWorkerIds is not null && objectiveWorkerIds.Contains(unit.UnitId)))
            .Select(unit => unit.UnitId)
            .ToHashSet();
        if (combatIds.Count == 0)
        {
            return false;
        }

        bool TouchesCombat(IEnumerable<int> unitIds) => unitIds.Any(combatIds.Contains);
        return command switch
        {
            MoveUnitsCommand move => TouchesCombat(move.UnitIds),
            AttackMoveCommand attackMove => TouchesCombat(attackMove.UnitIds),
            AttackCommand attack => TouchesCombat(attack.UnitIds),
            PatrolUnitsCommand patrol => TouchesCombat(patrol.UnitIds),
            HoldUnitsCommand hold => TouchesCombat(hold.UnitIds),
            StopUnitsCommand stop => TouchesCombat(stop.UnitIds),
            GatherCommand gather => TouchesCombat(gather.UnitIds),
            BuildCommand build => TouchesCombat(build.UnitIds),
            ResumeBuildCommand resume => TouchesCombat(resume.UnitIds),
            _ => false
        };
    }

    private Vec2 GetAnchor(BotContext context)
    {
        return context.OwnBuildings!
                   .Where(building => building.Role == BuildingRole.Headquarters)
                   .OrderByDescending(building => building.IsComplete)
                   .ThenBy(building => building.BuildingId)
                   .Select(building => (Vec2?)building.Position)
                   .FirstOrDefault()
               ?? _ownStart;
    }

    private EnemyContact? FindDefenseThreat(
        BotContext context,
        IReadOnlyList<EnemyContact> visibleEnemyUnits)
    {
        if (visibleEnemyUnits.Count == 0 || context.OwnBuildings is null)
        {
            return null;
        }

        var workers = context.OwnUnits.Where(unit => unit.UnitTypeId == _workerUnitTypeId).ToArray();
        var anchor = GetAnchor(context);
        var threats = visibleEnemyUnits
            .Where(enemy =>
                context.OwnBuildings!.Any(building =>
                    Vec2.DistanceSquared(building.Position, enemy.LastSeenPosition) <=
                    (building.Role == BuildingRole.Headquarters ? 16f : 6.25f)) ||
                workers.Any(worker =>
                    Vec2.DistanceSquared(worker.Position, enemy.LastSeenPosition) <= 16f))
            .ToArray();
        if (threats.Length == 0)
        {
            return null;
        }

        var previous = _lastAttackTargetId >= 0
            ? threats.FirstOrDefault(enemy => enemy.UnitId == _lastAttackTargetId)
            : null;
        return previous ?? threats
            .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor))
            .ThenBy(enemy => enemy.UnitId)
            .First();
    }

    private void ApplyEscort(
        List<PlayerCommand> commands,
        BotContext context,
        CampaignObjectiveDefinition definition,
        IReadOnlyList<OwnUnit> combat)
    {
        if (definition.Region is not CampaignRegionDefinition region || string.IsNullOrWhiteSpace(definition.UnitTypeId))
        {
            return;
        }

        var squad = IsSquadContext(context);
        var anchor = GetAnchor(context);
        var escortType = definition.UnitTypeId;
        var escort = combat
            .Where(unit => unit.UnitTypeId == escortType)
            .ToArray();
        if (squad)
        {
            var focus = escort.Length > 0 ? combat : combat;
            MoveGroupTo(commands, context, focus, region.Center, MathF.Max(0.5f, region.Radius - 0.1f), mode: 13);
            AttackNearbyEnemy(commands, context, combat, region.Center, mode: 14);
            return;
        }

        if (escort.Length == 0)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        var nonEscortCombat = combat
            .Where(unit => unit.UnitTypeId != escortType)
            .ToArray();
        if (nonEscortCombat.Length < 4)
        {
            KeepUnitsAtAnchor(commands, context, escort, anchor);
            ApplySurvive(commands, context, nonEscortCombat, selectStrikeForce: false);
            return;
        }

        var (guards, mobile) = SplitHomeGuard(context, combat, escortType);
        MoveGroupTo(commands, context, mobile, region.Center, MathF.Max(0.5f, region.Radius - 0.1f), mode: 13);
        MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 11);
    }

    private void ApplyCapture(
        List<PlayerCommand> commands,
        BotContext context,
        CampaignObjectiveDefinition definition,
        IReadOnlyList<OwnUnit> combat)
    {
        if (definition.Region is not CampaignRegionDefinition region)
        {
            return;
        }

        var squad = IsSquadContext(context);
        var anchor = GetAnchor(context);
        var requiredForce = squad ? 1 : Math.Max(5, Math.Max(1, definition.TargetCount) + 4);
        if (combat.Count < requiredForce)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        if (squad)
        {
            MoveGroupTo(commands, context, combat, region.Center, MathF.Max(0.75f, region.Radius - 0.2f), mode: 21);
            AttackNearbyEnemy(commands, context, combat, region.Center, mode: 23);
            return;
        }

        var (guards, mobile) = SplitHomeGuard(context, combat, escortType: null);
        if (mobile.Length < Math.Max(1, definition.TargetCount) + 1)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        MoveGroupTo(commands, context, mobile, region.Center, MathF.Max(0.75f, region.Radius - 0.2f), mode: 21);
        MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 22);
    }

    private void ApplyBoss(
        List<PlayerCommand> commands,
        BotContext context,
        CampaignObjectiveDefinition definition,
        IReadOnlyList<OwnUnit> combat)
    {
        if (string.IsNullOrWhiteSpace(definition.UnitTypeId))
        {
            return;
        }

        var squad = IsSquadContext(context);
        var bossType = definition.UnitTypeId;
        var visibleBoss = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible && !enemy.IsBuilding && enemy.UnitTypeId == bossType)
            .OrderByDescending(enemy => enemy.LastSeenTick)
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (visibleBoss is not null)
        {
            AddAttackIfNeeded(commands, context, combat, visibleBoss.UnitId, mode: 31);
            return;
        }

        var knownBoss = context.Belief.KnownEnemies
            .Where(enemy => !enemy.IsBuilding && enemy.UnitTypeId == bossType)
            .OrderByDescending(enemy => enemy.LastSeenTick)
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        var (spawnTick, spawnPoint) = FindBossSpawnHint(bossType);
        var anchor = GetAnchor(context);
        var (guards, mobile) = SplitHomeGuard(context, combat, escortType: null);

        if (knownBoss is not null)
        {
            MoveGroupTo(commands, context, mobile, knownBoss.LastSeenPosition, 2.5f, mode: 31);
            MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 32);
            return;
        }

        if (!squad && spawnTick > 0 && context.Tick < spawnTick - 180)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        if (!squad && combat.Count < 4)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        MoveGroupTo(commands, context, squad ? combat : mobile, spawnPoint ?? _mapCenter, 2.5f, mode: 31);
        if (!squad)
        {
            MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 32);
        }
    }

    private void ApplyDestroyAll(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> combat)
    {
        var squad = IsSquadContext(context);
        if (!squad && combat.Count < 9)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        var anchor = GetAnchor(context);
        var (guards, mobile) = SplitHomeGuard(context, combat, escortType: null);
        if (mobile.Length == 0)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }
        var target = _enemyStarts.Length > 0
            ? _enemyStarts.OrderBy(position => Vec2.DistanceSquared(position, anchor)).First()
            : _mapCenter;
        var visibleBuilding = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsBuilding && enemy.IsCurrentlyVisible)
            .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, target))
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (visibleBuilding is not null)
        {
            target = visibleBuilding.LastSeenPosition;
        }

        MoveGroupTo(commands, context, mobile, target, 4.5f, mode: 51);
        MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 52);
    }

    private void ApplySurvive(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> combat,
        bool selectStrikeForce)
    {
        var anchor = GetAnchor(context);
        var nearbyEnemies = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible &&
                            !enemy.IsBuilding &&
                            Vec2.DistanceSquared(enemy.LastSeenPosition, anchor) <= 100f)
            .ToArray();
        var previous = _lastAttackTargetId >= 0
            ? nearbyEnemies.FirstOrDefault(enemy => enemy.UnitId == _lastAttackTargetId)
            : null;
        var visibleEnemy = previous ?? nearbyEnemies
            .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor))
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (visibleEnemy is not null)
        {
            AddAttackIfNeeded(commands, context, combat, visibleEnemy.UnitId, mode: 41);
            return;
        }

        MoveGroupTo(commands, context, combat, anchor, 4.5f, mode: 41);
    }

    private (OwnUnit[] Guards, OwnUnit[] Mobile) SplitHomeGuard(
        BotContext context,
        IReadOnlyList<OwnUnit> combat,
        string? escortType)
    {
        if (!_mission.FailOnHeadquartersLoss)
        {
            return (Array.Empty<OwnUnit>(), combat.ToArray());
        }

        var eligibleGuards = combat.Count(unit => unit.UnitTypeId != escortType);
        var guardCount = eligibleGuards >= 7
            ? 2
            : eligibleGuards >= 5
                ? 1
                : 0;
        if (guardCount == 0)
        {
            return (Array.Empty<OwnUnit>(), combat.ToArray());
        }

        var anchor = GetAnchor(context);
        var candidates = combat
            .Where(unit => unit.UnitTypeId != escortType)
            .OrderBy(unit => Vec2.DistanceSquared(unit.Position, anchor))
            .ThenBy(unit => unit.UnitId)
            .Take(guardCount)
            .ToArray();
        var guardIds = candidates.Select(unit => unit.UnitId).ToHashSet();
        var mobile = combat.Where(unit => !guardIds.Contains(unit.UnitId)).ToArray();
        return (candidates, mobile);
    }

    private static void KeepUnitsAtAnchor(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> units,
        Vec2 anchor)
    {
        var outside = units
            .Where(unit => Vec2.DistanceSquared(unit.Position, anchor) > 16f &&
                           Vec2.DistanceSquared(unit.Position, anchor) > 1e-6f)
            .Select(unit => unit.UnitId)
            .ToArray();
        if (outside.Length == 0)
        {
            return;
        }

        commands.Add(new MoveUnitsCommand(context.PlayerId, outside, anchor));
    }

    private void MoveGroupTo(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> units,
        Vec2 target,
        float holdRadius,
        int mode)
    {
        if (units.Count == 0)
        {
            return;
        }

        var radiusSquared = holdRadius * holdRadius;
        var outside = units
            .Where(unit => Vec2.DistanceSquared(unit.Position, target) > radiusSquared)
            .ToArray();
        if (outside.Length == 0)
        {
            return;
        }

        var targetChanged = _lastGroupTarget is null ||
                            Vec2.DistanceSquared(_lastGroupTarget.Value, target) > 0.25f ||
                            _lastGroupMode != mode;
        var anyIdleOutside = outside.Any(unit => unit.IsIdle);
        var stale = context.Tick - _lastGroupOrderTick >= 15;
        if (!targetChanged && !anyIdleOutside && !stale)
        {
            return;
        }

        commands.Add(new MoveUnitsCommand(
            context.PlayerId,
            outside.Select(unit => unit.UnitId),
            target));
        _lastGroupTarget = target;
        _lastGroupMode = mode;
        _lastGroupOrderTick = context.Tick;
    }

    private void AddAttackMoveIfNeeded(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> units,
        Vec2 target,
        int mode)
    {
        if (units.Count == 0)
        {
            return;
        }

        var targetChanged = _lastGroupTarget is null ||
                            Vec2.DistanceSquared(_lastGroupTarget.Value, target) > 0.25f ||
                            _lastGroupMode != mode;
        var anyIdle = units.Any(unit => unit.IsIdle);
        var stale = context.Tick - _lastGroupOrderTick >= 10;
        if (!targetChanged && !anyIdle && !stale)
        {
            return;
        }

        commands.Add(new AttackMoveCommand(
            context.PlayerId,
            units.Select(unit => unit.UnitId),
            target));
        _lastGroupTarget = target;
        _lastGroupMode = mode;
        _lastGroupOrderTick = context.Tick;
    }

    private void AddAttackIfNeeded(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> combat,
        int targetId,
        int mode = 0)
    {
        var targetChanged = _lastGroupMode != mode || _lastAttackTargetId != targetId;
        var anyIdle = combat.Any(unit => unit.IsIdle);
        if (!targetChanged && !anyIdle)
        {
            return;
        }

        commands.Add(new AttackCommand(
            context.PlayerId,
            combat.Select(unit => unit.UnitId),
            targetId));
        _lastGroupMode = mode;
        _lastAttackTargetId = targetId;
        _lastGroupOrderTick = context.Tick;
    }

    /// <summary>
    /// V3 story-objective driving for no-economy squad missions and story maps
    /// that expose <see cref="StoryObservation"/> instead of legacy campaign JSON.
    /// </summary>
    public IReadOnlyList<PlayerCommand> Decide(BotContext context, StoryObservation? story)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.AiPaused || context.OwnUnits.Count == 0)
        {
            return Array.Empty<PlayerCommand>();
        }

        var squad = IsSquadContext(context);
        var activeObjective = story?.Objectives is { Count: > 0 }
            ? SelectStoryObjective(story.Objectives)
            : null;
        var objectiveWorkerIds = activeObjective is null
            ? new HashSet<int>()
            : context.OwnUnits
                .Where(unit => unit.UnitTypeId == _workerUnitTypeId &&
                               MatchesObjectiveUnit(unit, activeObjective.Definition))
                .Select(unit => unit.UnitId)
                .ToHashSet();
        var baseCommands = squad ? new List<PlayerCommand>() : _inner.Decide(context).ToList();
        if (story?.Objectives is not { Count: > 0 })
        {
            return squad ? ApplySquadFallback(context, baseCommands) : baseCommands;
        }

        var cadence = context.Difficulty switch
        {
            CampaignDifficulty.Story => 10,
            CampaignDifficulty.Veteran => 4,
            CampaignDifficulty.Master => 3,
            _ => 5
        };
        if (context.Tick % cadence != 0)
        {
            return baseCommands.Where(command => !IsTacticalUnitCommand(command, context, objectiveWorkerIds)).ToArray();
        }

        var commands = baseCommands.Where(command => !IsTacticalUnitCommand(command, context, objectiveWorkerIds)).ToList();
        var combat = context.OwnUnits
            .Where(unit => unit.UnitTypeId != _workerUnitTypeId ||
                           squad ||
                           (activeObjective is not null && MatchesObjectiveUnit(unit, activeObjective.Definition)))
            .OrderBy(unit => unit.UnitId)
            .ToArray();
        if (combat.Length == 0)
        {
            return commands;
        }

        var visibleEnemyUnits = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible && !enemy.IsBuilding)
            .OrderBy(enemy => enemy.UnitId)
            .ToArray();
        if (!squad)
        {
            var defenseThreat = FindDefenseThreat(context, visibleEnemyUnits);
            if (defenseThreat is not null)
            {
                var defenders = combat
                    .Where(unit => unit.UnitTypeId != _workerUnitTypeId)
                    .ToArray();
                if (defenders.Length > 0)
                {
                    AddAttackIfNeeded(commands, context, defenders, defenseThreat.UnitId, mode: 9);
                }

                return commands;
            }
        }

        if (activeObjective is null)
        {
            return squad ? ApplySquadFallback(context, commands) : commands;
        }

        if (!squad && activeObjective.Definition.Kind == StoryObjectiveKind.ProduceEntity)
        {
            // Let the economy bot raise the required building while combat holds
            // near the base; new units are trained in parallel.
            var anchor = GetAnchor(context);
            var threat = visibleEnemyUnits
                .Where(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor) <= 144f)
                .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, anchor))
                .ThenBy(enemy => enemy.UnitId)
                .FirstOrDefault();
            if (threat is not null)
            {
                AddAttackIfNeeded(commands, context, combat, threat.UnitId, mode: 91);
            }
            else
            {
                MoveGroupTo(commands, context, combat, anchor, 5.5f, mode: 92);
            }

            return commands;
        }

        ApplyStoryObjectives(commands, context, story.Objectives, combat);
        if ((story.HeroStates?.Any(hero => hero.HasFallen || hero.IsAwaitingRevive) ?? false))
        {
            return FilterSupplyHeadroom(commands, context, 3);
        }

        return commands;
    }

    private IReadOnlyList<PlayerCommand> FilterSupplyHeadroom(
        IEnumerable<PlayerCommand> commands,
        BotContext context,
        int reserve)
    {
        if (context.Economy is null)
        {
            return commands.ToArray();
        }

        var used = context.Economy.SupplyUsed;
        var cap = context.Economy.SupplyCap - reserve;
        var result = new List<PlayerCommand>();
        foreach (var command in commands)
        {
            if (command is TrainUnitCommand train &&
                _catalog.Units.TryGetValue(train.UnitTypeId, out var definition))
            {
                if (used + definition.Supply > cap)
                {
                    continue;
                }

                used += definition.Supply;
            }

            result.Add(command);
        }

        return result;
    }

    private static StoryObjectiveProgress? SelectStoryObjective(IReadOnlyList<StoryObjectiveProgress> objectives) =>
        objectives
            .Where(objective => objective.Definition.Primary &&
                                objective.State == StoryObjectiveState.Active)
            .OrderBy(objective => StoryPriority(objective.Definition.Kind))
            .ThenBy(objective => objective.Definition.Id, StringComparer.Ordinal)
            .FirstOrDefault()
        ?? objectives
            .Where(objective => objective.Definition.Primary &&
                                objective.State == StoryObjectiveState.Locked)
            .OrderBy(objective => StoryPriority(objective.Definition.Kind))
            .ThenBy(objective => objective.Definition.Id, StringComparer.Ordinal)
            .FirstOrDefault();

    private static bool MatchesObjectiveUnit(OwnUnit unit, StoryObjectiveDefinition objective)
    {
        if (!string.IsNullOrWhiteSpace(objective.TargetTag))
        {
            return string.Equals(unit.Tag, objective.TargetTag, StringComparison.Ordinal);
        }

        return !string.IsNullOrWhiteSpace(objective.UnitTypeId) &&
               string.Equals(unit.UnitTypeId, objective.UnitTypeId, StringComparison.Ordinal);
    }

    private IReadOnlyList<PlayerCommand> ApplySquadFallback(
        BotContext context,
        IReadOnlyList<PlayerCommand> baseCommands)
    {
        if (context.Tick % 5 != 0)
        {
            return baseCommands;
        }

        var commands = baseCommands.Where(command => !IsTacticalUnitCommand(command, context)).ToList();
        var combat = context.OwnUnits.OrderBy(unit => unit.UnitId).ToArray();
        if (combat.Length == 0)
        {
            return commands;
        }

        var visible = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible)
            .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, combat[0].Position))
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (visible is not null)
        {
            AddAttackIfNeeded(commands, context, combat, visible.UnitId, mode: 71);
            return commands;
        }

        var target = _enemyStarts.Length > 0
            ? _enemyStarts.OrderBy(position => Vec2.DistanceSquared(position, _ownStart)).First()
            : _mapCenter;
        MoveGroupTo(commands, context, combat, target, 3.5f, mode: 72);
        return commands;
    }

    private void ApplyStoryObjectives(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<StoryObjectiveProgress> objectives,
        IReadOnlyList<OwnUnit> combat)
    {
        var selected = SelectStoryObjective(objectives);
        if (selected is null)
        {
            return;
        }

        var objective = selected.Definition;
        var squad = IsSquadContext(context);
        var visibleEnemies = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible)
            .OrderBy(enemy => enemy.UnitId)
            .ToArray();
        Vec2? targetPoint = ResolveStoryObjectivePoint(objective, context);
        var anchor = GetAnchor(context);
        var escortType = objective.Kind == StoryObjectiveKind.Escort ? objective.UnitTypeId : null;
        OwnUnit[] guards;
        OwnUnit[] mobile;
        if (squad)
        {
            guards = Array.Empty<OwnUnit>();
            mobile = combat.OrderBy(unit => unit.UnitId).ToArray();
        }
        else
        {
            (guards, mobile) = SplitHomeGuard(context, combat, escortType);
            if (mobile.Length == 0)
            {
                guards = Array.Empty<OwnUnit>();
                mobile = combat.OrderBy(unit => unit.UnitId).ToArray();
            }
        }

        void HoldGuards()
        {
            if (guards.Length > 0)
            {
                MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 90);
            }
        }

        void HoldAll()
        {
            MoveGroupTo(commands, context, combat, anchor, 5.0f, mode: 93);
        }

        switch (objective.Kind)
        {
            case StoryObjectiveKind.Escort:
            case StoryObjectiveKind.Capture:
            case StoryObjectiveKind.ReachArea:
            {
                var requiredForce = objective.Kind == StoryObjectiveKind.Capture ? 4 : 1;
                if (!squad && mobile.Length < requiredForce)
                {
                    HoldAll();
                    return;
                }

                var destination = targetPoint ?? _mapCenter;
                var radius = ResolveStoryObjectiveRadius(objective);
                MoveGroupTo(commands, context, mobile, destination, MathF.Max(0.5f, radius - 0.25f), mode: 80);
                AttackNearbyEnemy(
                    commands,
                    context,
                    mobile.Where(unit => unit.UnitTypeId != _workerUnitTypeId).ToArray(),
                    destination,
                    mode: 81);
                HoldGuards();
                break;
            }
            case StoryObjectiveKind.ProtectTaggedUnits:
            case StoryObjectiveKind.DefendTaggedBuildings:
            case StoryObjectiveKind.SurviveTicks:
            {
                var tagged = combat.Where(unit => MatchesStoryTag(unit, objective.TargetTag)).ToArray();
                var holdPoint = tagged.Length > 0
                    ? new Vec2(tagged.Average(unit => unit.Position.X), tagged.Average(unit => unit.Position.Y))
                    : targetPoint ?? anchor;
                var threat = visibleEnemies
                    .Where(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, holdPoint) <= 121f)
                    .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, holdPoint))
                    .ThenBy(enemy => enemy.UnitId)
                    .FirstOrDefault();
                if (threat is not null)
                {
                    AddAttackIfNeeded(commands, context, combat, threat.UnitId, mode: 82);
                }
                else
                {
                    MoveGroupTo(commands, context, combat, holdPoint, 4.5f, mode: 83);
                }

                break;
            }
            case StoryObjectiveKind.Boss:
            {
                if (!squad && mobile.Length < BossForceRequirement())
                {
                    HoldAll();
                    return;
                }

                var boss = visibleEnemies.FirstOrDefault(enemy =>
                               !enemy.IsBuilding &&
                               (string.IsNullOrWhiteSpace(objective.UnitTypeId) || enemy.UnitTypeId == objective.UnitTypeId))
                           ?? visibleEnemies.FirstOrDefault(enemy =>
                               !enemy.IsBuilding &&
                               !string.IsNullOrWhiteSpace(objective.TargetTag) &&
                               string.Equals(enemy.UnitTypeId, objective.TargetTag, StringComparison.Ordinal));
                if (boss is not null)
                {
                    AddAttackIfNeeded(commands, context, mobile, boss.UnitId, mode: 84);
                    HoldGuards();
                    break;
                }

                var knownBoss = context.Belief.KnownEnemies
                    .Where(enemy => !enemy.IsBuilding &&
                                    (string.IsNullOrWhiteSpace(objective.UnitTypeId) ||
                                     enemy.UnitTypeId == objective.UnitTypeId))
                    .OrderByDescending(enemy => enemy.LastSeenTick)
                    .ThenBy(enemy => enemy.UnitId)
                    .FirstOrDefault();
                var bossPoint = knownBoss?.LastSeenPosition ??
                                FindPreplacedTargetPoint(objective) ??
                                targetPoint ??
                                ChooseBuildingSearchPoint(context, mobile, headquartersOnly: true);
                MoveGroupTo(commands, context, mobile, bossPoint, 2.5f, mode: 85);
                AttackNearbyEnemy(commands, context, mobile, bossPoint, mode: 86);
                HoldGuards();
                break;
            }
            case StoryObjectiveKind.KillEnemyUnits:
            {
                var enemyUnit = visibleEnemies
                    .Where(candidate => !candidate.IsBuilding)
                    .OrderBy(candidate => Vec2.DistanceSquared(candidate.LastSeenPosition, mobile[0].Position))
                    .ThenBy(candidate => candidate.UnitId)
                    .FirstOrDefault();
                if (enemyUnit is not null)
                {
                    AddAttackIfNeeded(commands, context, mobile, enemyUnit.UnitId, mode: 87);
                    HoldGuards();
                }
                else
                {
                    MoveGroupTo(commands, context, mobile, targetPoint ?? EnemyTarget(context), 3f, mode: 88);
                    HoldGuards();
                }

                break;
            }
            case StoryObjectiveKind.DestroyEnemyHeadquarters:
            case StoryObjectiveKind.DestroyAllEnemyBuildings:
            case StoryObjectiveKind.DestroyTaggedBuildings:
            {
                if (!squad && mobile.Length < AssaultForceRequirement())
                {
                    HoldAll();
                    return;
                }

                var nearbyThreat = visibleEnemies
                    .Where(enemy => !enemy.IsBuilding &&
                                    mobile.Any(unit =>
                                        Vec2.DistanceSquared(unit.Position, enemy.LastSeenPosition) <= 100f))
                    .OrderBy(enemy => mobile.Min(unit => Vec2.DistanceSquared(unit.Position, enemy.LastSeenPosition)))
                    .ThenBy(enemy => enemy.UnitId)
                    .FirstOrDefault();
                if (nearbyThreat is not null)
                {
                    AddAttackIfNeeded(commands, context, mobile, nearbyThreat.UnitId, mode: 88);
                    HoldGuards();
                    break;
                }

                var headquartersOnly = objective.Kind == StoryObjectiveKind.DestroyEnemyHeadquarters;
                var visibleBuilding = visibleEnemies
                    .Where(candidate => candidate.IsBuilding)
                    .Where(candidate => objective.Kind switch
                    {
                        StoryObjectiveKind.DestroyEnemyHeadquarters => IsHeadquartersType(candidate.UnitTypeId),
                        StoryObjectiveKind.DestroyTaggedBuildings => true,
                        _ => true
                    })
                    .OrderBy(candidate => Vec2.DistanceSquared(candidate.LastSeenPosition, mobile[0].Position))
                    .ThenBy(candidate => candidate.UnitId)
                    .FirstOrDefault();
                if (visibleBuilding is not null)
                {
                    AddAttackIfNeeded(commands, context, mobile, visibleBuilding.UnitId, mode: 89);
                    HoldGuards();
                    break;
                }

                var target = targetPoint ?? ChooseBuildingSearchPoint(context, mobile, headquartersOnly);
                MoveGroupTo(commands, context, mobile, target, 3f, mode: 86);
                AttackNearbyEnemy(commands, context, mobile, target, mode: 87);
                HoldGuards();
                break;
            }
            case StoryObjectiveKind.ProduceEntity:
            case StoryObjectiveKind.CustomCounter:
            default:
            {
                var destination = targetPoint ?? anchor;
                MoveGroupTo(commands, context, mobile, destination, 4.5f, mode: 89);
                HoldGuards();
                break;
            }
        }
    }

    private static int StoryPriority(StoryObjectiveKind kind) => kind switch
    {
        StoryObjectiveKind.ProduceEntity => 0,
        StoryObjectiveKind.CustomCounter => 1,
        StoryObjectiveKind.Escort => 2,
        StoryObjectiveKind.Capture => 3,
        StoryObjectiveKind.ReachArea => 4,
        StoryObjectiveKind.ProtectTaggedUnits => 5,
        StoryObjectiveKind.DefendTaggedBuildings => 6,
        StoryObjectiveKind.Boss => 7,
        StoryObjectiveKind.DestroyTaggedBuildings => 8,
        StoryObjectiveKind.DestroyEnemyHeadquarters => 9,
        StoryObjectiveKind.DestroyAllEnemyBuildings => 10,
        StoryObjectiveKind.KillEnemyUnits => 11,
        StoryObjectiveKind.SurviveTicks => 12,
        _ => 13
    };


    private int AssaultForceRequirement()
    {
        var order = _mission.Order ?? 0;
        return order >= 7 ? 10 : order >= 5 ? 9 : 8;
    }

    private int BossForceRequirement()
    {
        var order = _mission.Order ?? 0;
        return order <= 4 ? 6 : AssaultForceRequirement();
    }

    private bool IsHeadquartersType(string typeId) =>
        _catalog.Buildings.TryGetValue(typeId, out var definition) &&
        definition.Role == BuildingRole.Headquarters;

    private Vec2? FindPreplacedTargetPoint(StoryObjectiveDefinition objective)
    {
        var unit = _scenario.PreplacedUnits
            .Where(candidate =>
                !string.IsNullOrWhiteSpace(objective.TargetTag) &&
                string.Equals(candidate.Tag, objective.TargetTag, StringComparison.Ordinal) ||
                !string.IsNullOrWhiteSpace(objective.UnitTypeId) &&
                string.Equals(candidate.UnitTypeId, objective.UnitTypeId, StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        return unit?.Position;
    }

    private Vec2 ChooseBuildingSearchPoint(
        BotContext context,
        IReadOnlyList<OwnUnit> mobile,
        bool headquartersOnly)
    {
        var knownBuilding = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsBuilding && !enemy.IsCurrentlyVisible)
            .Where(enemy => !headquartersOnly || IsHeadquartersType(enemy.UnitTypeId))
            .Where(enemy => mobile.All(unit =>
                Vec2.DistanceSquared(unit.Position, enemy.LastSeenPosition) > 9f))
            .OrderByDescending(enemy => enemy.LastSeenTick)
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (knownBuilding is not null)
        {
            return knownBuilding.LastSeenPosition;
        }

        var centroid = mobile.Count > 0
            ? new Vec2(mobile.Average(unit => unit.Position.X), mobile.Average(unit => unit.Position.Y))
            : _ownStart;
        var bases = _enemyStarts
            .Concat(_scenario.BaseSites)
            .Where(point => Vec2.DistanceSquared(point, _ownStart) > 64f)
            .Distinct()
            .OrderBy(point => Vec2.DistanceSquared(point, _ownStart))
            .ToArray();
        var notNear = bases.FirstOrDefault(point =>
            mobile.All(unit => Vec2.DistanceSquared(unit.Position, point) > 9f));
        if (bases.Length > 0 && notNear != default)
        {
            return notNear;
        }

        if (bases.Length > 0)
        {
            return bases.OrderBy(point => Vec2.DistanceSquared(point, centroid)).First();
        }

        return EnemyTarget(context);
    }

    private Vec2? ResolveStoryObjectivePoint(StoryObjectiveDefinition definition, BotContext context)
    {
        if (!string.IsNullOrWhiteSpace(definition.AreaId))
        {
            var area = _scenario.Areas.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, definition.AreaId, StringComparison.Ordinal));
            if (area is not null)
            {
                return area.TargetPoint;
            }
        }

        if (definition.RegionCenter is Vec2 center)
        {
            return center;
        }

        if (definition.Kind == StoryObjectiveKind.Boss)
        {
            return FindPreplacedTargetPoint(definition) ?? EnemyTarget(context);
        }

        return null;
    }

    private static float ResolveStoryObjectiveRadius(StoryObjectiveDefinition definition)
    {
        if (definition.RegionRadius > 0f)
        {
            return definition.RegionRadius;
        }

        return 3f;
    }

    private static bool MatchesStoryTag(OwnUnit unit, string? tag) =>
        string.IsNullOrWhiteSpace(tag) || string.Equals(unit.Tag, tag, StringComparison.Ordinal);

    private Vec2 EnemyTarget(BotContext context)
    {
        var visibleBuilding = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible && enemy.IsBuilding)
            .OrderBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (visibleBuilding is not null)
        {
            return visibleBuilding.LastSeenPosition;
        }

        var knownBuilding = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsBuilding)
            .OrderByDescending(enemy => enemy.LastSeenTick)
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (knownBuilding is not null)
        {
            return knownBuilding.LastSeenPosition;
        }

        var any = context.Belief.KnownEnemies
            .OrderByDescending(enemy => enemy.LastSeenTick)
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (any is not null)
        {
            return any.LastSeenPosition;
        }

        if (_enemyStarts.Length > 0)
        {
            return _enemyStarts.OrderBy(position => Vec2.DistanceSquared(position, _ownStart)).First();
        }

        return _mapCenter;
    }

    private void AttackNearbyEnemy(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> combat,
        Vec2 center,
        int mode)
    {
        var threat = context.Belief.KnownEnemies
            .Where(enemy => enemy.IsCurrentlyVisible &&
                            Vec2.DistanceSquared(enemy.LastSeenPosition, center) <= 144f)
            .OrderBy(enemy => Vec2.DistanceSquared(enemy.LastSeenPosition, center))
            .ThenBy(enemy => enemy.UnitId)
            .FirstOrDefault();
        if (threat is not null)
        {
            AddAttackIfNeeded(commands, context, combat, threat.UnitId, mode);
        }
    }

    private static PlayerSetup[] BuildSetups(MatchScenario scenario, CampaignMissionDefinition mission)
    {
        try
        {
            var setups = mission.CreatePlayerSetups(scenario);
            if (setups.Length > 0)
            {
                return setups;
            }
        }
        catch (InvalidOperationException)
        {
        }

        if (scenario.PlayerSlots.Count > 0)
        {
            return scenario.PlayerSlots
                .OrderBy(slot => slot.Slot)
                .Select((slot, index) => new PlayerSetup(
                    index,
                    string.IsNullOrWhiteSpace(slot.DefaultRace)
                        ? (index == 0 ? mission.RaceId : mission.EnemyRace)
                        : slot.DefaultRace!,
                    slot.Slot,
                    slot.TeamId ?? (index == 0 ? 0 : 1)))
                .ToArray();
        }

        var startSlot = scenario.Starts.OrderBy(start => start.Slot).Select(start => (int?)start.Slot).FirstOrDefault() ?? 0;
        return new[] { new PlayerSetup(0, mission.RaceId, startSlot, 0) };
    }

    private static Vec2 ResolveStartPoint(MatchScenario scenario, int slot)
    {
        var start = scenario.Starts.FirstOrDefault(candidate => candidate.Slot == slot) ?? scenario.Starts.FirstOrDefault();
        if (start is not null)
        {
            return start.Center;
        }

        var owned = scenario.PreplacedUnits
            .Where(unit => unit.OwnerSlot == slot)
            .OrderBy(unit => unit.Id, StringComparer.Ordinal)
            .ToArray();
        if (owned.Length == 0)
        {
            owned = scenario.PreplacedUnits
                .OrderBy(unit => unit.Id, StringComparer.Ordinal)
                .ToArray();
        }

        if (owned.Length > 0)
        {
            return new Vec2(
                owned.Average(unit => unit.Position.X),
                owned.Average(unit => unit.Position.Y));
        }

        return new Vec2(scenario.Grid.Width * 0.5f, scenario.Grid.Height * 0.5f);
    }

    private (int SpawnTick, Vec2? SpawnPoint) FindBossSpawnHint(string bossType)
    {
        if (_mission.Triggers is null)
        {
            return (0, null);
        }

        var spawn = _mission.Triggers
            .Where(trigger =>
                trigger.Kind == CampaignTriggerKind.SpawnWave &&
                trigger.UnitTypeId == bossType &&
                trigger.Owner == "enemy")
            .OrderBy(trigger => trigger.AtTick)
            .ThenBy(trigger => trigger.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        if (spawn is null)
        {
            return (0, null);
        }

        Vec2? point = spawn.SpawnPoint;
        if (point is null && spawn.Spawn == "center")
        {
            point = _mapCenter;
        }
        else if (point is null && spawn.Spawn == "enemy_base" && _enemyStarts.Length > 0)
        {
            point = _enemyStarts[0];
        }

        return (spawn.AtTick, point ?? _mapCenter);
    }
}
