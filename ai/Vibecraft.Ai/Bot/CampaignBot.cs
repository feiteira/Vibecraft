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
    private readonly CampaignMissionDefinition _mission;
    private readonly string _workerUnitTypeId;
    private readonly Vec2 _mapCenter;
    private readonly Vec2 _ownStart;
    private readonly Vec2[] _enemyStarts;
    private readonly bool _pursueBonus;
    private Vec2? _lastGroupTarget;
    private int _lastGroupOrderTick = -1000;
    private int _lastGroupMode = -1;
    private int _lastAttackTargetId = -1;

    public CampaignBot(
        MatchCatalog catalog,
        MatchScenario scenario,
        CampaignMissionDefinition mission,
        BotDifficulty difficulty = BotDifficulty.Normal,
        bool pursueBonus = false)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _mission = mission ?? throw new ArgumentNullException(nameof(mission));
        ArgumentNullException.ThrowIfNull(scenario);
        _workerUnitTypeId = catalog.GetRace(mission.RaceId).WorkerUnitId;
        var starts = mission.CreatePlayerSetups(scenario)
            .OrderBy(setup => setup.PlayerId)
            .Select(setup => scenario.GetStart(setup.StartSlot).Center)
            .ToArray();
        _ownStart = starts.Length > 0 ? starts[0] : scenario.Starts[0].Center;
        _enemyStarts = starts.Skip(1).ToArray();
        _mapCenter = new Vec2(scenario.Grid.Width * 0.5f, scenario.Grid.Height * 0.5f);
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
            enableResearch: false);
        _pursueBonus = pursueBonus;
    }

    public IReadOnlyList<PlayerCommand> Decide(BotContext context, CampaignMissionState state)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(state);
        if (context.Economy is null || context.OwnBuildings is null || context.OwnUnits.Count == 0)
        {
            return Array.Empty<PlayerCommand>();
        }

        var baseCommands = _inner.Decide(context);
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
                return baseCommands;
            }
        }

        if (context.Tick % 5 != 0)
        {
            return baseCommands.Where(command => !IsTacticalUnitCommand(command, context)).ToArray();
        }

        var commands = baseCommands.Where(command => !IsTacticalUnitCommand(command, context)).ToList();
        var combat = context.OwnUnits
            .Where(unit => unit.UnitTypeId != _workerUnitTypeId)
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

    private bool IsTacticalUnitCommand(PlayerCommand command, BotContext context)
    {
        var combatIds = context.OwnUnits
            .Where(unit => unit.UnitTypeId != _workerUnitTypeId)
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

        var anchor = GetAnchor(context);
        var escortType = definition.UnitTypeId;
        var escort = combat
            .Where(unit => unit.UnitTypeId == escortType)
            .ToArray();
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

        var anchor = GetAnchor(context);
        var requiredForce = Math.Max(5, Math.Max(1, definition.TargetCount) + 4);
        if (combat.Count < requiredForce)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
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

        if (spawnTick > 0 && context.Tick < spawnTick - 180)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        if (combat.Count < 4)
        {
            ApplySurvive(commands, context, combat, selectStrikeForce: false);
            return;
        }

        MoveGroupTo(commands, context, mobile, spawnPoint ?? _mapCenter, 2.5f, mode: 31);
        MoveGroupTo(commands, context, guards, anchor, 4.5f, mode: 32);
    }

    private void ApplyDestroyAll(
        List<PlayerCommand> commands,
        BotContext context,
        IReadOnlyList<OwnUnit> combat)
    {
        if (combat.Count < 9)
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

        commands.Add(new MoveUnitsCommand(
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
