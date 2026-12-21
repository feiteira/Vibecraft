namespace Vibecraft.Sim.Match;

/// <summary>
/// Deterministic conditions &amp; tasks engine owned by <see cref="MatchSimulation"/>.
/// It tracks trigger state, named variables, execution logs, messages, pings and
/// temporary vision reveals, and is stepped once per simulation tick.
/// </summary>
public sealed class MapTriggerRuntime
{
    private readonly MatchScenario _scenario;
    private readonly Dictionary<string, MapAreaDefinition> _areasById;
    private readonly Dictionary<string, TriggerRuntimeState> _states = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _variables = new(StringComparer.Ordinal);
    private readonly List<MapTriggerExecutionRecord> _executionLog = new();
    private readonly List<MapTriggerMessage> _messages = new();
    private readonly List<MapTriggerPing> _pings = new();
    private readonly List<MapRevealZone> _activeReveals = new();

    public MapTriggerRuntime(MatchScenario scenario)
    {
        _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
        _areasById = scenario.Areas.ToDictionary(area => area.Id, StringComparer.Ordinal);
        foreach (var trigger in scenario.Triggers)
        {
            _states[trigger.Id] = new TriggerRuntimeState(trigger.Enabled);
        }
    }

    public IReadOnlyDictionary<string, TriggerRuntimeState> States => _states;

    public IReadOnlyDictionary<string, int> Variables => _variables;

    public IReadOnlyList<MapTriggerExecutionRecord> ExecutionLog => _executionLog;

    public IReadOnlyList<MapTriggerMessage> Messages => _messages;

    public IReadOnlyList<MapTriggerPing> Pings => _pings;

    public IReadOnlyList<MapRevealZone> ActiveReveals => _activeReveals;

    /// <summary>Evaluates every trigger in scenario order and runs satisfied tasks.</summary>
    public void Step(MatchSimulation match)
    {
        ArgumentNullException.ThrowIfNull(match);

        for (var i = _activeReveals.Count - 1; i >= 0; i--)
        {
            var reveal = _activeReveals[i];
            if (reveal.Permanent)
            {
                continue;
            }

            reveal.RemainingTicks--;
            if (reveal.RemainingTicks <= 0)
            {
                _activeReveals.RemoveAt(i);
            }
        }

        foreach (var trigger in _scenario.Triggers)
        {
            if (!_states.TryGetValue(trigger.Id, out var state) || !state.Enabled)
            {
                continue;
            }

            if (match.Tick < state.CooldownUntilTick)
            {
                continue;
            }

            if (!trigger.Repeatable && state.ExecutionCount >= 1)
            {
                continue;
            }

            if (trigger.Repeatable && trigger.MaxExecutions > 0 && state.ExecutionCount >= trigger.MaxExecutions)
            {
                continue;
            }

            if (!EvaluateTrigger(trigger, match))
            {
                continue;
            }

            state.ExecutionCount++;
            state.LastExecutedTick = match.Tick;
            state.CooldownUntilTick = match.Tick + Math.Max(0, trigger.CooldownTicks);

            var executed = new List<string>();
            foreach (var task in trigger.TaskList)
            {
                if (ExecuteTask(task, match))
                {
                    executed.Add(task.Kind.ToString());
                }
            }

            _executionLog.Add(new MapTriggerExecutionRecord(match.Tick, trigger.Id, executed));
        }
    }

    private bool EvaluateTrigger(MapTriggerDefinition trigger, MatchSimulation match)
    {
        var conditions = trigger.ConditionList;
        if (conditions.Count == 0)
        {
            return true;
        }

        if (trigger.ConditionLogic == TriggerConditionLogic.Any)
        {
            foreach (var condition in conditions)
            {
                if (EvaluateCondition(condition, match))
                {
                    return true;
                }
            }

            return false;
        }

        foreach (var condition in conditions)
        {
            if (!EvaluateCondition(condition, match))
            {
                return false;
            }
        }

        return true;
    }

    private bool EvaluateCondition(TriggerConditionDefinition condition, MatchSimulation match)
    {
        var result = condition.Kind switch
        {
            TriggerConditionKind.UnitInArea => EvaluateUnitInArea(condition, match),
            TriggerConditionKind.BuildingInArea => EvaluateBuildingInArea(condition, match),
            TriggerConditionKind.ElapsedTicks => Compare(match.Tick, condition.Operator, condition.Ticks),
            TriggerConditionKind.UnitCount => EvaluateUnitCount(condition, match),
            TriggerConditionKind.BuildingCount => EvaluateBuildingCount(condition, match),
            TriggerConditionKind.PlayerResources => EvaluatePlayerResources(condition, match),
            TriggerConditionKind.WatchtowerControlled => EvaluateWatchtowerControlled(condition, match),
            TriggerConditionKind.DestructibleDestroyed => EvaluateDestructibleDestroyed(condition, match),
            TriggerConditionKind.VariableCompare => EvaluateVariableCompare(condition),
            TriggerConditionKind.TriggerFired => EvaluateTriggerFired(condition),
            _ => false
        };

        return condition.Negate ? !result : result;
    }

    private bool EvaluateUnitInArea(TriggerConditionDefinition condition, MatchSimulation match)
    {
        var owners = ResolveOwners(condition.Owner, match);
        MapAreaDefinition? area = null;
        if (condition.AreaId is not null)
        {
            area = GetArea(condition.AreaId);
            if (area is null)
            {
                return Compare(0, condition.Operator, condition.Count);
            }
        }

        var count = 0;
        foreach (var unit in match.Units)
        {
            if (MatchesUnit(unit, owners, area, condition.UnitTypeId, condition.Tag, condition.ExcludeEchoes, condition.OnlyIdle))
            {
                count++;
            }
        }

        return Compare(count, condition.Operator, condition.Count);
    }

    private bool EvaluateUnitCount(TriggerConditionDefinition condition, MatchSimulation match)
    {
        var owners = ResolveOwners(condition.Owner, match);
        MapAreaDefinition? area = null;
        if (condition.AreaId is not null)
        {
            area = GetArea(condition.AreaId);
            if (area is null)
            {
                return Compare(0, condition.Operator, condition.Count);
            }
        }

        var count = 0;
        foreach (var unit in match.Units)
        {
            if (MatchesUnit(unit, owners, area, condition.UnitTypeId, condition.Tag, condition.ExcludeEchoes, condition.OnlyIdle))
            {
                count++;
            }
        }

        return Compare(count, condition.Operator, condition.Count);
    }

    private bool EvaluateBuildingInArea(TriggerConditionDefinition condition, MatchSimulation match)
    {
        var owners = ResolveOwners(condition.Owner, match);
        MapAreaDefinition? area = null;
        if (condition.AreaId is not null)
        {
            area = GetArea(condition.AreaId);
            if (area is null)
            {
                return Compare(0, condition.Operator, condition.Count);
            }
        }

        var count = 0;
        foreach (var building in match.Buildings)
        {
            if (MatchesBuilding(building, owners, area, condition.BuildingTypeId, condition.Tag))
            {
                count++;
            }
        }

        return Compare(count, condition.Operator, condition.Count);
    }

    private bool EvaluateBuildingCount(TriggerConditionDefinition condition, MatchSimulation match)
    {
        var owners = ResolveOwners(condition.Owner, match);
        var count = 0;
        foreach (var building in match.Buildings)
        {
            if (MatchesBuilding(building, owners, null, condition.BuildingTypeId, condition.Tag))
            {
                count++;
            }
        }

        return Compare(count, condition.Operator, condition.Count);
    }

    private bool EvaluatePlayerResources(TriggerConditionDefinition condition, MatchSimulation match)
    {
        var owners = ResolveOwners(condition.Owner, match);
        var lumen = string.Equals(condition.ResourceKind, "lumen", StringComparison.OrdinalIgnoreCase);
        var total = 0;
        foreach (var playerId in owners)
        {
            var player = match.Players.FirstOrDefault(candidate => candidate.Id == playerId);
            if (player is not null)
            {
                total += lumen ? player.Lumen : player.Loam;
            }
        }

        return Compare(total, condition.Operator, condition.Amount);
    }

    private bool EvaluateWatchtowerControlled(TriggerConditionDefinition condition, MatchSimulation match)
    {
        if (condition.TargetId is null)
        {
            return false;
        }

        var tower = match.Watchtowers.FirstOrDefault(candidate => candidate.Id == condition.TargetId);
        if (tower is null || tower.IsContested || tower.ControllingTeamId is not int controllingTeam)
        {
            return false;
        }

        foreach (var playerId in ResolveOwners(condition.Owner, match))
        {
            var player = match.Players.FirstOrDefault(candidate => candidate.Id == playerId);
            if (player is not null && player.TeamId == controllingTeam)
            {
                return true;
            }
        }

        return false;
    }

    private static bool EvaluateDestructibleDestroyed(TriggerConditionDefinition condition, MatchSimulation match)
    {
        if (condition.TargetId is null)
        {
            return false;
        }

        var destructible = match.Destructibles.FirstOrDefault(candidate => candidate.DefinitionId == condition.TargetId);
        return destructible is null || !destructible.IsAlive;
    }

    private bool EvaluateVariableCompare(TriggerConditionDefinition condition)
    {
        if (condition.VariableName is null)
        {
            return false;
        }

        _variables.TryGetValue(condition.VariableName, out var value);
        return Compare(value, condition.Operator, condition.Value);
    }

    private bool EvaluateTriggerFired(TriggerConditionDefinition condition)
    {
        if (condition.TargetId is null || !_states.TryGetValue(condition.TargetId, out var state))
        {
            return false;
        }

        return state.ExecutionCount >= Math.Max(1, condition.Count);
    }

    private bool ExecuteTask(TriggerTaskDefinition task, MatchSimulation match)
    {
        switch (task.Kind)
        {
            case TriggerTaskKind.OrderUnitsAttackMove:
                return OrderUnits(task, match, UnitOrderKind.AttackMove);
            case TriggerTaskKind.OrderUnitsMove:
                return OrderUnits(task, match, UnitOrderKind.Move);
            case TriggerTaskKind.OrderUnitsPatrol:
                return OrderUnits(task, match, UnitOrderKind.Patrol);
            case TriggerTaskKind.OrderUnitsHold:
                return OrderUnits(task, match, UnitOrderKind.Hold);
            case TriggerTaskKind.OrderUnitsStop:
                return OrderUnits(task, match, UnitOrderKind.Idle);
            case TriggerTaskKind.SpawnUnits:
                return SpawnUnits(task, match);
            case TriggerTaskKind.SpawnBuilding:
                return SpawnBuilding(task, match);
            case TriggerTaskKind.RemoveUnits:
                return RemoveUnits(task, match);
            case TriggerTaskKind.GrantResources:
                return GrantResources(task, match);
            case TriggerTaskKind.ShowMessage:
                _messages.Add(new MapTriggerMessage(
                    match.Tick,
                    task.Speaker ?? string.Empty,
                    task.Text ?? string.Empty,
                    Math.Max(0, task.DurationTicks)));
                return true;
            case TriggerTaskKind.PingMinimap:
                return PingMinimap(task, match);
            case TriggerTaskKind.RevealArea:
                return RevealArea(task, match);
            case TriggerTaskKind.SetVariable:
                return SetVariable(task);
            case TriggerTaskKind.SetTriggerEnabled:
                return SetTriggerEnabled(task);
            case TriggerTaskKind.EndMatch:
                return EndMatch(task, match);
            default:
                return false;
        }
    }

    private bool OrderUnits(TriggerTaskDefinition task, MatchSimulation match, UnitOrderKind orderKind)
    {
        var owners = ResolveOwners(task.Owner, match);
        MapAreaDefinition? sourceArea = null;
        if (task.SourceAreaId is not null)
        {
            sourceArea = GetArea(task.SourceAreaId);
            if (sourceArea is null)
            {
                return false;
            }
        }

        var ids = SelectUnits(match, owners, sourceArea, task.UnitTypeId, task.Tag, task.ExcludeEchoes, task.OnlyIdle);
        if (ids.Count == 0)
        {
            return false;
        }

        Vec2? target = orderKind is UnitOrderKind.Hold or UnitOrderKind.Idle
            ? null
            : ResolveTargetPoint(task.TargetAreaId, task.TargetPosition);
        if (orderKind is not (UnitOrderKind.Hold or UnitOrderKind.Idle) && target is null)
        {
            return false;
        }

        var lockTicks = orderKind == UnitOrderKind.Idle ? 0 : Math.Max(0, task.LockTicks);
        return match.IssueScriptedOrder(ids, orderKind, target, lockTicks) > 0;
    }

    private bool SpawnUnits(TriggerTaskDefinition task, MatchSimulation match)
    {
        if (task.UnitTypeId is null)
        {
            return false;
        }

        var target = ResolveTargetPoint(task.TargetAreaId, task.TargetPosition);
        if (target is null)
        {
            return false;
        }

        var count = Math.Clamp(task.Count, 1, 30);
        var spawned = false;
        foreach (var ownerId in ResolveOwners(task.Owner, match).OrderBy(id => id))
        {
            for (var i = 0; i < count; i++)
            {
                var unit = match.SpawnScriptedUnitWithTag(
                    ownerId,
                    task.UnitTypeId,
                    target.Value,
                    task.Tag,
                    searchRadius: 0.85f + i * 0.15f);
                if (unit is null)
                {
                    break;
                }

                spawned = true;
                if (task.PostSpawnOrder is not null &&
                    TryParsePostSpawnOrder(task.PostSpawnOrder, out var orderKind))
                {
                    var orderTarget = ResolveTargetPoint(task.OrderTargetAreaId, task.OrderTargetPosition) ?? target.Value;
                    var lockTicks = orderKind == UnitOrderKind.Idle ? 0 : Math.Max(0, task.LockTicks);
                    match.IssueScriptedOrder(
                        new[] { unit.Id },
                        orderKind,
                        orderKind is UnitOrderKind.Hold or UnitOrderKind.Idle ? null : orderTarget,
                        lockTicks);
                }
            }
        }

        return spawned;
    }

    private bool SpawnBuilding(TriggerTaskDefinition task, MatchSimulation match)
    {
        if (task.BuildingTypeId is null)
        {
            return false;
        }

        var target = ResolveTargetPoint(task.TargetAreaId, task.TargetPosition);
        if (target is null)
        {
            return false;
        }

        var spawned = false;
        foreach (var ownerId in ResolveOwners(task.Owner, match).OrderBy(id => id))
        {
            if (match.SpawnScriptedBuilding(ownerId, task.BuildingTypeId, target.Value, isComplete: true, task.Tag) is not null)
            {
                spawned = true;
            }
        }

        return spawned;
    }

    private bool RemoveUnits(TriggerTaskDefinition task, MatchSimulation match)
    {
        var owners = ResolveOwners(task.Owner, match);
        MapAreaDefinition? sourceArea = null;
        if (task.SourceAreaId is not null)
        {
            sourceArea = GetArea(task.SourceAreaId);
            if (sourceArea is null)
            {
                return false;
            }
        }

        var ids = SelectUnits(match, owners, sourceArea, task.UnitTypeId, task.Tag, task.ExcludeEchoes, task.OnlyIdle);
        if (ids.Count == 0)
        {
            return false;
        }

        var kill = !string.Equals(task.KillMode, "despawn", StringComparison.OrdinalIgnoreCase);
        foreach (var id in ids)
        {
            match.RemoveScriptedUnit(id, kill);
        }

        return true;
    }

    private bool GrantResources(TriggerTaskDefinition task, MatchSimulation match)
    {
        var owners = ResolveOwners(task.Owner, match);
        if (owners.Count == 0)
        {
            return false;
        }

        foreach (var ownerId in owners.OrderBy(id => id))
        {
            match.GrantScriptedResources(ownerId, task.Loam, task.Lumen);
        }

        return true;
    }

    private bool PingMinimap(TriggerTaskDefinition task, MatchSimulation match)
    {
        var target = ResolveTargetPoint(task.TargetAreaId, task.TargetPosition);
        if (target is null)
        {
            return false;
        }

        _pings.Add(new MapTriggerPing(match.Tick, target.Value, task.PingKind ?? "attack"));
        return true;
    }

    private bool RevealArea(TriggerTaskDefinition task, MatchSimulation match)
    {
        var targetArea = task.TargetAreaId is null ? null : GetArea(task.TargetAreaId);
        var target = ResolveTargetPoint(task.TargetAreaId, task.TargetPosition);
        if (target is null)
        {
            return false;
        }

        float radius;
        if (task.Radius > 0f)
        {
            radius = task.Radius;
        }
        else if (targetArea is not null)
        {
            radius = targetArea.Shape == MapAreaShape.Circle
                ? MathF.Max(1f, targetArea.Radius)
                : MathF.Max(2f, Vec2.Distance(targetArea.Min, targetArea.Max) * 0.5f);
        }
        else
        {
            radius = 6f;
        }
        var duration = Math.Max(0, task.DurationTicks);
        var teams = new HashSet<int>();
        foreach (var ownerId in ResolveOwners(task.Owner, match))
        {
            var player = match.Players.FirstOrDefault(candidate => candidate.Id == ownerId);
            if (player is not null)
            {
                teams.Add(player.TeamId);
            }
        }

        if (teams.Count == 0)
        {
            return false;
        }

        foreach (var teamId in teams.OrderBy(id => id))
        {
            _activeReveals.Add(new MapRevealZone(teamId, target.Value, radius, duration));
        }

        return true;
    }

    private bool SetVariable(TriggerTaskDefinition task)
    {
        if (task.VariableName is null)
        {
            return false;
        }

        _variables.TryGetValue(task.VariableName, out var current);
        var value = task.VariableOp switch
        {
            "add" => current + task.Value,
            "sub" => current - task.Value,
            _ => task.Value
        };
        _variables[task.VariableName] = value;
        return true;
    }

    private bool SetTriggerEnabled(TriggerTaskDefinition task)
    {
        if (task.TargetTriggerId is null || !_states.TryGetValue(task.TargetTriggerId, out var state))
        {
            return false;
        }

        state.Enabled = task.EnabledValue;
        return true;
    }

    private bool EndMatch(TriggerTaskDefinition task, MatchSimulation match)
    {
        var owners = ResolveOwners(task.Owner, match);
        if (owners.Count == 0)
        {
            return false;
        }

        var player = match.Players
            .Where(candidate => owners.Contains(candidate.Id))
            .OrderBy(candidate => candidate.Id)
            .FirstOrDefault();
        if (player is null)
        {
            return false;
        }

        match.ForceTriggerOutcome(player.TeamId, task.Text);
        return true;
    }

    private IReadOnlyList<int> SelectUnits(
        MatchSimulation match,
        IReadOnlySet<int> owners,
        MapAreaDefinition? area,
        string? unitTypeId,
        string? tag,
        bool excludeEchoes,
        bool onlyIdle)
    {
        var ids = new List<int>();
        foreach (var unit in match.Units)
        {
            if (MatchesUnit(unit, owners, area, unitTypeId, tag, excludeEchoes, onlyIdle))
            {
                ids.Add(unit.Id);
            }
        }

        return ids;
    }

    private static bool MatchesUnit(
        MatchUnit unit,
        IReadOnlySet<int> owners,
        MapAreaDefinition? area,
        string? unitTypeId,
        string? tag,
        bool excludeEchoes,
        bool onlyIdle)
    {
        if (!unit.IsAlive)
        {
            return false;
        }

        if (excludeEchoes && unit.IsEcho)
        {
            return false;
        }

        if (!owners.Contains(unit.OwnerId))
        {
            return false;
        }

        if (unitTypeId is not null && unit.TypeId != unitTypeId)
        {
            return false;
        }

        if (tag is not null && unit.Tag != tag)
        {
            return false;
        }

        if (onlyIdle && !unit.IsIdle)
        {
            return false;
        }

        return area is null || area.Contains(unit.Body.Position);
    }

    private static bool MatchesBuilding(
        MatchBuilding building,
        IReadOnlySet<int> owners,
        MapAreaDefinition? area,
        string? buildingTypeId,
        string? tag)
    {
        if (!building.IsAlive || !owners.Contains(building.OwnerId))
        {
            return false;
        }

        if (buildingTypeId is not null && building.TypeId != buildingTypeId)
        {
            return false;
        }

        if (tag is not null && building.Tag != tag)
        {
            return false;
        }

        return area is null || area.Contains(building.Position);
    }

    private IReadOnlySet<int> ResolveOwners(string owner, MatchSimulation match)
    {
        var players = match.Players;
        if (players.Count == 0)
        {
            return new HashSet<int>();
        }

        var reference = players.OrderBy(player => player.Id).First();
        switch (owner)
        {
            case "any":
                return players.Select(player => player.Id).ToHashSet();
            case "player":
                return new HashSet<int> { reference.Id };
            case "ally":
                return players.Where(player => player.TeamId == reference.TeamId).Select(player => player.Id).ToHashSet();
            case "enemy":
                return players.Where(player => player.TeamId != reference.TeamId).Select(player => player.Id).ToHashSet();
        }

        if (owner.StartsWith("slot:", StringComparison.Ordinal) &&
            int.TryParse(owner.AsSpan("slot:".Length), out var slot))
        {
            return players.Where(player => player.StartSlot == slot).Select(player => player.Id).ToHashSet();
        }

        if (owner.StartsWith("team:", StringComparison.Ordinal) &&
            int.TryParse(owner.AsSpan("team:".Length), out var team))
        {
            return players.Where(player => player.TeamId == team).Select(player => player.Id).ToHashSet();
        }

        return new HashSet<int>();
    }

    private MapAreaDefinition? GetArea(string areaId) =>
        _areasById.TryGetValue(areaId, out var area) ? area : null;

    private Vec2? ResolveTargetPoint(string? areaId, Vec2? position)
    {
        if (areaId is not null && GetArea(areaId) is MapAreaDefinition area)
        {
            return area.TargetPoint;
        }

        return position;
    }

    private static bool TryParsePostSpawnOrder(string token, out UnitOrderKind orderKind)
    {
        switch (token)
        {
            case "attack_move":
                orderKind = UnitOrderKind.AttackMove;
                return true;
            case "move":
                orderKind = UnitOrderKind.Move;
                return true;
            case "patrol":
                orderKind = UnitOrderKind.Patrol;
                return true;
            case "hold":
                orderKind = UnitOrderKind.Hold;
                return true;
            case "stop":
                orderKind = UnitOrderKind.Idle;
                return true;
            default:
                orderKind = UnitOrderKind.Idle;
                return false;
        }
    }

    private static bool Compare(int actual, ComparisonOperator op, int expected) => op switch
    {
        ComparisonOperator.GreaterOrEqual => actual >= expected,
        ComparisonOperator.Greater => actual > expected,
        ComparisonOperator.Equal => actual == expected,
        ComparisonOperator.NotEqual => actual != expected,
        ComparisonOperator.LessOrEqual => actual <= expected,
        ComparisonOperator.Less => actual < expected,
        _ => false
    };
}
