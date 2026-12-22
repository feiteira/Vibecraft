using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed partial class MatchSimulation
{
    private const int TargetGridCellSize = 5;
    private List<MatchUnit>?[] _targetGrid = Array.Empty<List<MatchUnit>?>();
    private readonly List<List<MatchUnit>> _targetGridPool = new();
    private readonly List<int> _targetGridUsed = new();
    private int _targetGridWidth;
    private int _targetGridHeight;

    private void RebuildTargetGrid()
    {
        for (var i = 0; i < _targetGridUsed.Count; i++)
        {
            var index = _targetGridUsed[i];
            var bucket = _targetGrid[index];
            if (bucket is not null)
            {
                bucket.Clear();
                _targetGridPool.Add(bucket);
                _targetGrid[index] = null;
            }
        }

        _targetGridUsed.Clear();
        var width = Math.Max(1, (_grid.Width + TargetGridCellSize - 1) / TargetGridCellSize);
        var height = Math.Max(1, (_grid.Height + TargetGridCellSize - 1) / TargetGridCellSize);
        if (_targetGrid.Length != width * height)
        {
            _targetGrid = new List<MatchUnit>?[width * height];
        }

        _targetGridWidth = width;
        _targetGridHeight = height;
        for (var i = 0; i < _units.Count; i++)
        {
            var unit = _units[i];
            if (!unit.IsAlive)
            {
                continue;
            }

            var cellX = Math.Clamp((int)(unit.Body.Position.X / TargetGridCellSize), 0, width - 1);
            var cellY = Math.Clamp((int)(unit.Body.Position.Y / TargetGridCellSize), 0, height - 1);
            var index = cellY * width + cellX;
            var bucket = _targetGrid[index];
            if (bucket is null)
            {
                if (_targetGridPool.Count > 0)
                {
                    bucket = _targetGridPool[^1];
                    _targetGridPool.RemoveAt(_targetGridPool.Count - 1);
                }
                else
                {
                    bucket = new List<MatchUnit>();
                }

                _targetGrid[index] = bucket;
                _targetGridUsed.Add(index);
            }

            bucket.Add(unit);
        }
    }

    private void UpdateOrders()
    {
        RebuildTargetGrid();
        var unitCount = _units.Count;
        for (var unitIndex = 0; unitIndex < unitCount; unitIndex++)
        {
            var unit = _units[unitIndex];
            if (!unit.IsAlive)
            {
                continue;
            }

            if (unit.CooldownTicks > 0)
            {
                unit.CooldownTicks--;
            }

            if (unit.RepathTicks > 0)
            {
                unit.RepathTicks--;
            }

            if (unit.StandardCooldownTicks > 0)
            {
                unit.StandardCooldownTicks--;
            }

            if (unit.AbilityCooldowns.Count > 0)
            {
                foreach (var abilityId in unit.AbilityCooldowns.Keys.ToArray())
                {
                    if (unit.AbilityCooldowns[abilityId] > 0)
                    {
                        unit.AbilityCooldowns[abilityId]--;
                    }
                }
            }

            switch (unit.Order)
            {
                case UnitOrderKind.Move:
                    if (!unit.Body.HasWaypoints)
                    {
                        ClearActionState(unit, stopBody: false);
                        unit.Order = UnitOrderKind.Idle;
                    }
                    break;
                case UnitOrderKind.Gather:
                    UpdateGather(unit);
                    break;
                case UnitOrderKind.Build:
                    UpdateBuild(unit);
                    break;
                case UnitOrderKind.Attack:
                    UpdateAttack(unit);
                    break;
                case UnitOrderKind.AttackMove:
                    UpdateAttackMove(unit);
                    break;
                case UnitOrderKind.Patrol:
                    UpdatePatrol(unit);
                    break;
                case UnitOrderKind.Hold:
                    break;
                case UnitOrderKind.Morph:
                    UpdateMorph(unit);
                    break;
                case UnitOrderKind.Integrate:
                    UpdateIntegration(unit);
                    break;
                case UnitOrderKind.Channel:
                    UpdateChannel(unit);
                    break;
                case UnitOrderKind.Idle:
                    TryIdleAcquire(unit);
                    break;
            }
        }
    }

    private void UpdateGather(MatchUnit unit)
    {
        if (unit.GatherTargetNodeId is not int nodeId ||
            !_nodeById.TryGetValue(nodeId, out var node))
        {
            StopAndIdle(unit);
            return;
        }

        if (unit.GatherPhase == GatherPhase.None)
        {
            unit.GatherPhase = unit.CarriedAmount > 0 ? GatherPhase.ToDropOff : GatherPhase.ToNode;
        }

        if (unit.CarriedAmount > 0 && unit.GatherPhase == GatherPhase.ToNode)
        {
            unit.GatherPhase = GatherPhase.ToDropOff;
        }

        switch (unit.GatherPhase)
        {
            case GatherPhase.ToNode:
                UpdateGatherToNode(unit, node);
                break;
            case GatherPhase.Harvesting:
                UpdateHarvesting(unit, node);
                break;
            case GatherPhase.ToDropOff:
                UpdateGatherToDropOff(unit, node);
                break;
            default:
                StopAndIdle(unit);
                break;
        }
    }

    private void UpdateGatherToNode(MatchUnit unit, ResourceNode node)
    {
        if (node.IsDepleted || !IsNodeAvailableTo(unit.OwnerId, node))
        {
            if (unit.CarriedAmount > 0)
            {
                BeginGatherDropOff(unit);
            }
            else if (!TryRetargetGatherNode(unit, node))
            {
                StopAndIdle(unit);
            }

            return;
        }

        if (Vec2.Distance(unit.Body.Position, node.Position) <= _catalog.Harvest.HarvestRange)
        {
            unit.Body.Stop();
            unit.GatherPhase = GatherPhase.Harvesting;
            unit.HarvestProgressTicks = 0;
            return;
        }

        EnsureUnitPathTo(unit, node.Position);
    }

    private void UpdateHarvesting(MatchUnit unit, ResourceNode node)
    {
        if (node.IsDepleted || !IsNodeAvailableTo(unit.OwnerId, node))
        {
            if (unit.CarriedAmount > 0)
            {
                BeginGatherDropOff(unit);
            }
            else if (!TryRetargetGatherNode(unit, node))
            {
                StopAndIdle(unit);
            }

            return;
        }

        if (Vec2.Distance(unit.Body.Position, node.Position) > _catalog.Harvest.HarvestRange)
        {
            unit.GatherPhase = GatherPhase.ToNode;
            EnsureUnitPathTo(unit, node.Position);
            return;
        }

        unit.Body.Stop();

        if (unit.CarriedAmount > 0 && unit.CarriedKind != node.Kind)
        {
            BeginGatherDropOff(unit);
            return;
        }

        var capacity = node.Kind == ResourceKind.Loam
            ? _catalog.Harvest.LoamCarry
            : _catalog.Harvest.LumenCarry;
        var ticksPerUnit = node.Kind == ResourceKind.Loam
            ? _catalog.Harvest.LoamTicksPerUnit
            : _catalog.Harvest.LumenTicksPerUnit;
        if (_playerById.TryGetValue(unit.OwnerId, out var harvesterOwner) &&
            (harvesterOwner.EdictId == "hearth" ||
             (harvesterOwner.RaceId == "choir" &&
              harvesterOwner.SuccessionBiomeId == "bloom" &&
              IsInOwnCanopy(harvesterOwner.Id, unit.Body.Position))))
        {
            ticksPerUnit = Math.Max(1, ticksPerUnit - 1);
        }
        if (unit.CarriedAmount >= capacity)
        {
            BeginGatherDropOff(unit);
            return;
        }

        unit.HarvestProgressTicks++;
        while (unit.HarvestProgressTicks >= ticksPerUnit &&
               unit.CarriedAmount < capacity &&
               !node.IsDepleted)
        {
            unit.HarvestProgressTicks -= ticksPerUnit;
            unit.CarriedKind ??= node.Kind;
            unit.CarriedAmount++;
            node.Remaining--;
        }

        if (unit.CarriedAmount >= capacity || node.IsDepleted)
        {
            BeginGatherDropOff(unit);
        }
    }

    private void BeginGatherDropOff(MatchUnit unit)
    {
        unit.GatherPhase = GatherPhase.ToDropOff;
        unit.HarvestProgressTicks = 0;
        unit.HasPathTarget = false;
        unit.RepathTicks = 0;
        var dropOff = FindNearestDropOff(unit.OwnerId, unit.Body.Position);
        if (dropOff is null)
        {
            StopAndIdle(unit);
            return;
        }

        EnsureUnitPathTo(unit, dropOff.Position);
    }

    private void UpdateGatherToDropOff(MatchUnit unit, ResourceNode node)
    {
        var dropOff = FindNearestDropOff(unit.OwnerId, unit.Body.Position);
        if (dropOff is null)
        {
            StopAndIdle(unit);
            return;
        }

        var range = dropOff.Radius + unit.Definition.Radius + _catalog.Harvest.DropOffBuffer;
        if (Vec2.Distance(unit.Body.Position, dropOff.Position) <= range)
        {
            unit.Body.Stop();
            if (unit.CarriedAmount > 0 && unit.CarriedKind is ResourceKind kind)
            {
                if (_playerById.TryGetValue(unit.OwnerId, out var player))
                {
                    var delivered = unit.CarriedAmount;
                    if (_doctrineModifiers is not null && IsDoctrineBeneficiary(unit.OwnerId))
                    {
                        delivered = Math.Max(
                            delivered,
                            (int)MathF.Round(delivered * GetDoctrineModifier("resource_gain_multiplier", 1f)));
                    }

                    if (kind == ResourceKind.Loam)
                    {
                        player.Loam += delivered;
                        player.LoamGathered += delivered;
                    }
                    else
                    {
                        player.Lumen += delivered;
                        player.LumenGathered += delivered;
                    }
                }

                unit.CarriedAmount = 0;
                unit.CarriedKind = null;
            }

            if (!node.IsDepleted && IsNodeAvailableTo(unit.OwnerId, node))
            {
                unit.GatherPhase = GatherPhase.ToNode;
                unit.HasPathTarget = false;
                unit.RepathTicks = 0;
                EnsureUnitPathTo(unit, node.Position);
            }
            else if (!TryRetargetGatherNode(unit, node))
            {
                StopAndIdle(unit);
            }

            return;
        }

        EnsureUnitPathTo(unit, dropOff.Position);
    }

    private bool TryRetargetGatherNode(MatchUnit unit, ResourceNode previousNode)
    {
        var self = new HashSet<int> { unit.Id };
        var candidates = _nodes
            .Where(candidate =>
                candidate.Id != previousNode.Id &&
                candidate.Kind == previousNode.Kind &&
                !candidate.IsDepleted &&
                IsNodeAvailableTo(unit.OwnerId, candidate) &&
                Vec2.DistanceSquared(candidate.Position, previousNode.Position) <=
                GatherSplitRadius * GatherSplitRadius)
            .Select(candidate => (
                Node: candidate,
                Capacity: GatherCapacity(candidate.Kind),
                Load: CountAssignedGatherers(candidate.Id, self),
                DistanceSquared: Vec2.DistanceSquared(candidate.Position, previousNode.Position)))
            .OrderBy(candidate => candidate.DistanceSquared)
            .ThenBy(candidate => candidate.Node.Id)
            .ToList();
        if (candidates.Count == 0)
        {
            return false;
        }

        var choice = candidates
            .Where(candidate => candidate.Load < candidate.Capacity)
            .OrderBy(candidate => candidate.DistanceSquared)
            .ThenBy(candidate => candidate.Load)
            .ThenBy(candidate => candidate.Node.Id)
            .Select(candidate => (candidate.Node, Found: true))
            .FirstOrDefault();
        if (!choice.Found)
        {
            var fallback = candidates
                .OrderBy(candidate => candidate.Load)
                .ThenBy(candidate => candidate.DistanceSquared)
                .ThenBy(candidate => candidate.Node.Id)
                .First();
            choice = (fallback.Node, true);
        }

        unit.GatherTargetNodeId = choice.Node.Id;
        unit.GatherPhase = GatherPhase.ToNode;
        unit.HarvestProgressTicks = 0;
        unit.HasPathTarget = false;
        unit.RepathTicks = 0;
        unit.Body.Stop();
        return true;
    }

    private void UpdateBuild(MatchUnit unit)
    {
        UpdateWorkerBuildOrder(unit);
    }

    private bool TryAutoGatherCompletedHearthtap(MatchUnit unit, MatchBuilding building)
    {
        if (!unit.Definition.IsWorker ||
            building.Definition.Role != BuildingRole.Hearthtap ||
            building.BoundNodeId is not int nodeId ||
            !_nodeById.TryGetValue(nodeId, out var node) ||
            node.Kind != ResourceKind.Lumen ||
            !IsNodeAvailableTo(unit.OwnerId, node))
        {
            return false;
        }

        ClearActionState(unit, stopBody: false);
        unit.Body.Stop();
        unit.Order = UnitOrderKind.Gather;
        unit.GatherTargetNodeId = node.Id;
        unit.HarvestProgressTicks = 0;
        unit.GatherPhase = GatherPhase.ToNode;
        if (!SetUnitPathToPoint(unit, node.Position))
        {
            unit.RepathTicks = 20;
        }

        return true;
    }

    private void CompleteBuilding(MatchBuilding building)
    {
        if (!building.IsAlive || building.IsComplete)
        {
            return;
        }

        building.IsComplete = true;
        building.BuildProgressTicks = building.BuildTicksRequired;
        building.Hp = building.MaxHp;
        building.DraftingEchoHp = 0;
        building.IsPowerStalled = false;
        building.InitChannelTicksRemaining = 0;
        building.ActiveAssistWorkers = 0;
        building.AssistWorkAccumulator = 0;
        building.AssignedWorkerId = null;
        if (_playerById.TryGetValue(building.OwnerId, out var player))
        {
            player.BuildingsCompleted++;
        }

        // Completed sites immediately release on-site workers (preserving the
        // original same-tick Hearthtap auto-gather behaviour).
        foreach (var unit in _units)
        {
            if (!unit.IsAlive ||
                unit.OwnerId != building.OwnerId ||
                unit.Order != UnitOrderKind.Build ||
                unit.BuildBuildingId != building.Id)
            {
                continue;
            }

            if (!TryAutoGatherCompletedHearthtap(unit, building))
            {
                ClearActionState(unit, stopBody: true);
                unit.Order = UnitOrderKind.Idle;
            }
        }
    }

    private void UpdateAttack(MatchUnit unit)
    {
        if (!TryResolveAttackTarget(unit, out var target))
        {
            StopAndIdle(unit);
            return;
        }

        UpdateAttackOnTarget(unit, target);
    }

    private bool TryResolveAttackTarget(MatchUnit unit, out EntityInfo target)
    {
        if (unit.AttackTargetId is int targetId &&
            TryGetEntityInfo(targetId, out target) &&
            (target.Kind == EntityKind.Destructible || ArePlayersHostile(unit.OwnerId, target.OwnerId)) &&
            IsEntityVisibleTo(unit.OwnerId, targetId))
        {
            return true;
        }

        target = default;
        return false;
    }

    private void UpdateAttackOnTarget(MatchUnit unit, EntityInfo target)
    {
        if (InAttackRange(unit, target))
        {
            unit.Body.Stop();
            unit.RepathTicks = 0;
            if (unit.CooldownTicks <= 0)
            {
                if (unit.Definition.AttackRange > 1.5f)
                {
                    _projectiles.Add(new MatchProjectile(
                        _nextEntityId++,
                        unit.OwnerId,
                        unit,
                        target.EntityId,
                        unit.Body.Position,
                        16f));
                }
                else
                {
                    DamageEntity(target.EntityId, unit);
                }

                var attackCooldown = unit.Definition.AttackCooldownTicks;
                if (_dynamicWorld is not null && _dynamicWorld.QuietZones.Count > 0)
                {
                    var attackSpeed = MathF.Max(0.1f, _dynamicWorld.GetAttackSpeedMultiplier(unit.Body.Position));
                    attackCooldown = Math.Max(1, (int)MathF.Ceiling(attackCooldown / attackSpeed));
                }

                unit.CooldownTicks = attackCooldown;
            }

            return;
        }

        if (unit.RepathTicks > 0)
        {
            return;
        }

        if (TrySetPathToEntity(unit, target))
        {
            unit.RepathTicks = 10;
        }
        else
        {
            unit.RepathTicks = 20;
        }
    }

    private void UpdateAttackMove(MatchUnit unit)
    {
        var lostTarget = false;
        if (unit.AttackTargetId is not null)
        {
            if (TryResolveAttackTarget(unit, out var target))
            {
                UpdateAttackOnTarget(unit, target);
                return;
            }

            unit.AttackTargetId = null;
            unit.RepathTicks = 0;
            unit.HasPathTarget = false;
            unit.Body.Stop();
            lostTarget = true;
        }

        if (TryAcquireTarget(unit, out var enemyId))
        {
            unit.AttackTargetId = enemyId;
            unit.RepathTicks = 0;
            if (TryGetEntityInfo(enemyId, out var enemyInfo))
            {
                UpdateAttackOnTarget(unit, enemyInfo);
            }
            return;
        }

        if (!unit.HasAttackMoveGoal)
        {
            StopAndIdle(unit);
            return;
        }

        if (lostTarget)
        {
            if (!SetUnitPathToPoint(unit, unit.AttackMoveGoal))
            {
                StopAndIdle(unit);
            }

            return;
        }

        if (!unit.Body.HasWaypoints)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
        }
    }

    private void UpdateMorph(MatchUnit unit)
    {
        unit.Body.Stop();
        if (unit.MorphId is null ||
            !_catalog.Morphs.TryGetValue(unit.MorphId, out var morph) ||
            morph.FromUnitId != unit.TypeId)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            return;
        }

        if (unit.MorphRemainingTicks > 0)
        {
            unit.MorphRemainingTicks--;
        }

        if (unit.MorphRemainingTicks > 0)
        {
            return;
        }

        var oldMaxHp = unit.Definition.MaxHp;
        var healthRatio = oldMaxHp <= 0 ? 1f : Math.Clamp((float)unit.Hp / oldMaxHp, 0f, 1f);
        var target = _catalog.GetUnit(morph.ToUnitId);
        ClearActionState(unit, stopBody: true);
        unit.TypeId = target.Id;
        unit.Definition = target;
        unit.MaxHp = target.MaxHp;
        unit.Hp = Math.Max(1, (int)MathF.Round(healthRatio * target.MaxHp));
        unit.Shield = target.Shields;
        unit.Body = new UnitBody(
            unit.Id,
            unit.Body.Position,
            target.Radius,
            target.Mass,
            target.Speed,
            target.MovementClass);
        unit.Body.SpeedMultiplier = ComputeUnitSpeedMultiplier(unit);
        unit.CooldownTicks = 0;
        unit.Order = UnitOrderKind.Idle;
    }

    private void UpdateIntegration(MatchUnit unit)
    {
        unit.Body.Stop();
        if (unit.IntegrationTargetId is not int targetId ||
            !_unitById.TryGetValue(targetId, out var target) ||
            !target.IsAlive ||
            target.OwnerId == unit.OwnerId ||
            !ArePlayersHostile(unit.OwnerId, target.OwnerId) ||
            !IsIntegratableTarget(target) ||
            unit.LastDamagedTick > unit.IntegrationStartedTick ||
            Vec2.Distance(unit.Body.Position, target.Body.Position) > 5.5f ||
            !target.StatusEffects.Any(status => status.Definition.Id == "rorgh.welcomed"))
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            return;
        }

        if (unit.IntegrationRemainingTicks > 0)
        {
            unit.IntegrationRemainingTicks--;
        }

        if (unit.IntegrationRemainingTicks > 0)
        {
            return;
        }

        if (!_playerById.TryGetValue(unit.OwnerId, out var player) ||
            player.HasIntegratedType(target.TypeId))
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            return;
        }

        RemoveUnitFromTeamList(target);
        target.OwnerId = player.Id;
        AddUnitToTeamList(target);
        target.IsWilling = true;
        target.DecoyAvailable = player.PerspectiveUnwritten && !target.Definition.IsWorker;
        target.ActiveStatuses.RemoveAll(status => status.Definition.Id == "rorgh.welcomed");
        ClearActionState(target, stopBody: true);
        target.Order = UnitOrderKind.Idle;
        target.CooldownTicks = 0;
        target.Body.SpeedMultiplier = ComputeUnitSpeedMultiplier(target);
        player.IntegratedUnitTypes.Add(target.TypeId);
        ClearActionState(unit, stopBody: true);
        unit.Order = UnitOrderKind.Idle;
    }

    private void UpdateChannel(MatchUnit unit)
    {
        unit.Body.Stop();
        if (unit.ChannelAbilityId is not string abilityId ||
            !_catalog.Abilities.TryGetValue(abilityId, out var ability) ||
            ability.ChannelTicks <= 0)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            return;
        }

        if (ability.InterruptOnDamage && unit.LastDamagedTick != unit.ChannelDamageBaselineTick)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            return;
        }

        if (unit.ChannelTicksRemaining > 0)
        {
            unit.ChannelTicksRemaining--;
        }

        if (unit.ChannelTicksRemaining > 0)
        {
            return;
        }

        var targetId = unit.ChannelTargetEntityId;
        MatchUnit? target = null;
        if (targetId >= 0 && _unitById.TryGetValue(targetId, out var candidate) && candidate.IsAlive)
        {
            target = candidate;
        }

        ClearActionState(unit, stopBody: true);
        unit.Order = UnitOrderKind.Idle;
        if (ability.TargetMode is AbilityTargetMode.FriendlyUnit or AbilityTargetMode.EnemyUnit)
        {
            if (target is null)
            {
                return;
            }

            if (ability.TargetMode == AbilityTargetMode.FriendlyUnit &&
                ArePlayersHostile(unit.OwnerId, target.OwnerId))
            {
                return;
            }

            if (ability.TargetMode == AbilityTargetMode.EnemyUnit &&
                (!ArePlayersHostile(unit.OwnerId, target.OwnerId) ||
                 !IsEntityVisibleTo(unit.OwnerId, target.Id)))
            {
                return;
            }

            if (Vec2.Distance(unit.Body.Position, target.Body.Position) >
                ability.Range + target.Definition.Radius + 0.25f)
            {
                return;
            }
        }

        ApplyAbilityEffect(
            unit,
            ability,
            ability.TargetMode == AbilityTargetMode.Self ? unit : target);
    }

    private void UpdatePatrol(MatchUnit unit)
    {
        if (!unit.HasPatrolRoute)
        {
            StopAndIdle(unit);
            return;
        }

        if (TryResolveAttackTarget(unit, out var target))
        {
            UpdateAttackOnTarget(unit, target);
            return;
        }

        var goal = unit.PatrolHeadingToTarget ? unit.PatrolTarget : unit.PatrolOrigin;
        if (unit.AttackTargetId is not null)
        {
            unit.AttackTargetId = null;
            unit.RepathTicks = 0;
            unit.HasPathTarget = false;
            unit.Body.Stop();
            if (!SetUnitPathToPoint(unit, goal))
            {
                StopAndIdle(unit);
            }

            return;
        }

        if (!unit.Definition.IsWorker && TryAcquireTarget(unit, out var enemyId))
        {
            unit.AttackTargetId = enemyId;
            unit.RepathTicks = 0;
            if (TryGetEntityInfo(enemyId, out var enemyInfo))
            {
                UpdateAttackOnTarget(unit, enemyInfo);
            }

            return;
        }

        if (!unit.Body.HasWaypoints)
        {
            if (Vec2.Distance(unit.Body.Position, goal) <= 0.75f)
            {
                unit.PatrolHeadingToTarget = !unit.PatrolHeadingToTarget;
                goal = unit.PatrolHeadingToTarget ? unit.PatrolTarget : unit.PatrolOrigin;
            }

            unit.HasPathTarget = false;
            unit.RepathTicks = 0;
            if (!SetUnitPathToPoint(unit, goal))
            {
                StopAndIdle(unit);
            }
        }
    }

    private void TryIdleAcquire(MatchUnit unit)
    {
        if (unit.IsEcho || unit.Definition.IsWorker || unit.Definition.AttackDamage <= 0)
        {
            return;
        }

        if (!TryAcquireTarget(unit, out var enemyId))
        {
            return;
        }

        unit.Order = UnitOrderKind.AttackMove;
        unit.HasAttackMoveGoal = true;
        unit.AttackMoveGoal = unit.Body.Position;
        unit.AttackTargetId = enemyId;
        unit.RepathTicks = 0;
        if (TryGetEntityInfo(enemyId, out var info))
        {
            UpdateAttackOnTarget(unit, info);
        }
    }

    private bool TryAcquireTarget(MatchUnit unit, out int enemyId)
    {
        enemyId = -1;
        var bestDistance = float.PositiveInfinity;
        var vision = (float)unit.Definition.Vision;
        var ownerId = unit.OwnerId;
        var position = unit.Body.Position;
        _visibilityByPlayer.TryGetValue(ownerId, out var visibility);
        var gridWidth = _grid.Width;
        var gridHeight = _grid.Height;
        if (visibility is null)
        {
            return false;
        }

        if (!TryGetTeamId(ownerId, out var ownerTeamId))
        {
            return false;
        }

        var centerCellX = Math.Clamp((int)(position.X / TargetGridCellSize), 0, _targetGridWidth - 1);
        var centerCellY = Math.Clamp((int)(position.Y / TargetGridCellSize), 0, _targetGridHeight - 1);
        var cellRange = Math.Max(1, (int)MathF.Ceiling((vision + 4f) / TargetGridCellSize));
        var minCellX = Math.Max(0, centerCellX - cellRange);
        var maxCellX = Math.Min(_targetGridWidth - 1, centerCellX + cellRange);
        var minCellY = Math.Max(0, centerCellY - cellRange);
        var maxCellY = Math.Min(_targetGridHeight - 1, centerCellY + cellRange);
        for (var cy = minCellY; cy <= maxCellY; cy++)
        {
            var rowBase = cy * _targetGridWidth;
            for (var cx = minCellX; cx <= maxCellX; cx++)
            {
                var bucket = _targetGrid[rowBase + cx];
                if (bucket is null)
                {
                    continue;
                }

                for (var i = 0; i < bucket.Count; i++)
                {
                    var other = bucket[i];
                    if (!other.IsAlive || !ArePlayersHostile(ownerId, other.OwnerId))
                    {
                        continue;
                    }

                    var dx = position.X - other.Body.Position.X;
                    var dy = position.Y - other.Body.Position.Y;
                    var distanceSquared = dx * dx + dy * dy;
                    var maxDistance = vision + other.Definition.Radius;
                    if (distanceSquared > maxDistance * maxDistance)
                    {
                        continue;
                    }

                    var normalVisibility = other.StatusEffects.Count == 0 &&
                                           !other.IsStealthed &&
                                           other.TypeId != "choir.scythe_mantis";
                    if (normalVisibility)
                    {
                        var cellX = (int)MathF.Floor(other.Body.Position.X);
                        var cellY = (int)MathF.Floor(other.Body.Position.Y);
                        if ((uint)cellX >= (uint)gridWidth ||
                            (uint)cellY >= (uint)gridHeight ||
                            !visibility[cellY * gridWidth + cellX])
                        {
                            continue;
                        }
                    }
                    else if (!IsUnitVisibleTo(ownerId, other))
                    {
                        continue;
                    }

                    var distance = MathF.Sqrt(distanceSquared);
                    if (distance < bestDistance - 1e-6f ||
                        (MathF.Abs(distance - bestDistance) <= 1e-6f && (enemyId < 0 || other.Id < enemyId)))
                    {
                        bestDistance = distance;
                        enemyId = other.Id;
                    }
                }
            }
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !ArePlayersHostile(ownerId, building.OwnerId))
            {
                continue;
            }

            var cellX = (int)MathF.Floor(building.Position.X);
            var cellY = (int)MathF.Floor(building.Position.Y);
            if ((uint)cellX >= (uint)gridWidth ||
                (uint)cellY >= (uint)gridHeight ||
                !visibility[cellY * gridWidth + cellX])
            {
                continue;
            }

            var dx = position.X - building.Position.X;
            var dy = position.Y - building.Position.Y;
            var distanceSquared = dx * dx + dy * dy;
            var maxDistance = vision + building.Radius;
            if (distanceSquared > maxDistance * maxDistance)
            {
                continue;
            }

            var distance = MathF.Sqrt(distanceSquared);
            if (distance < bestDistance - 1e-6f ||
                (MathF.Abs(distance - bestDistance) <= 1e-6f && (enemyId < 0 || building.Id < enemyId)))
            {
                bestDistance = distance;
                enemyId = building.Id;
            }
        }

        foreach (var standard in _standards)
        {
            if (!standard.IsAlive || !ArePlayersHostile(ownerId, standard.OwnerId))
            {
                continue;
            }

            var cellX = (int)MathF.Floor(standard.Position.X);
            var cellY = (int)MathF.Floor(standard.Position.Y);
            if ((uint)cellX >= (uint)gridWidth ||
                (uint)cellY >= (uint)gridHeight ||
                !visibility[cellY * gridWidth + cellX])
            {
                continue;
            }

            var dx = position.X - standard.Position.X;
            var dy = position.Y - standard.Position.Y;
            var distanceSquared = dx * dx + dy * dy;
            var maxDistance = vision + standard.Radius;
            if (distanceSquared > maxDistance * maxDistance)
            {
                continue;
            }

            var distance = MathF.Sqrt(distanceSquared);
            if (distance < bestDistance - 1e-6f ||
                (MathF.Abs(distance - bestDistance) <= 1e-6f && (enemyId < 0 || standard.Id < enemyId)))
            {
                bestDistance = distance;
                enemyId = standard.Id;
            }
        }

        return enemyId >= 0;
    }

    private static bool InAttackRange(MatchUnit unit, EntityInfo target)
    {
        return Vec2.Distance(unit.Body.Position, target.Position) <=
               unit.Definition.AttackRange + target.Radius + 0.05f;
    }

    private bool TrySetPathToEntity(MatchUnit unit, EntityInfo target)
    {
        var targetCell = GridGeometry.CellOf(target.Position);
        if (_grid.IsPassable(targetCell, unit.Definition.MovementClass, _table))
        {
            return SetUnitPathToPoint(unit, target.Position);
        }

        var maxCellRadius = Math.Max(1, (int)MathF.Ceiling(unit.Definition.AttackRange + target.Radius));
        var candidates = new List<(GridPos Cell, float DistanceSquared)>();
        for (var dy = -maxCellRadius; dy <= maxCellRadius; dy++)
        {
            for (var dx = -maxCellRadius; dx <= maxCellRadius; dx++)
            {
                var cell = new GridPos(targetCell.X + dx, targetCell.Y + dy);
                if (!_grid.IsPassable(cell, unit.Definition.MovementClass, _table))
                {
                    continue;
                }

                var center = GridGeometry.CellCenter(cell);
                if (Vec2.Distance(center, target.Position) - target.Radius > unit.Definition.AttackRange + 0.1f)
                {
                    continue;
                }

                candidates.Add((cell, Vec2.DistanceSquared(center, unit.Body.Position)));
            }
        }

        candidates.Sort(static (a, b) =>
        {
            var comparison = a.DistanceSquared.CompareTo(b.DistanceSquared);
            if (comparison != 0)
            {
                return comparison;
            }

            var yComparison = a.Cell.Y.CompareTo(b.Cell.Y);
            return yComparison != 0 ? yComparison : a.Cell.X.CompareTo(b.Cell.X);
        });

        foreach (var candidate in candidates)
        {
            if (SetUnitPathToPoint(unit, GridGeometry.CellCenter(candidate.Cell)))
            {
                return true;
            }
        }

        unit.Body.Stop();
        return false;
    }

    private void EnsureUnitPathTo(MatchUnit unit, Vec2 target)
    {
        var sameTarget = unit.HasPathTarget &&
                         Vec2.DistanceSquared(unit.PathTarget, target) <= 0.04f;
        if (sameTarget)
        {
            if (unit.Body.HasWaypoints || unit.Body.HasHoldPosition)
            {
                return;
            }

            if (unit.RepathTicks > 0)
            {
                return;
            }
        }

        if (SetUnitPathToPoint(unit, target))
        {
            unit.RepathTicks = 0;
        }
        else
        {
            unit.RepathTicks = 20;
        }
    }

    private void DamageEntity(int entityId, MatchUnit attacker)
    {
        var raw = attacker.Definition.AttackDamage + GetAttackBonus(attacker.OwnerId) + GetUnitAttackBonus(attacker);
        if (attacker.Definition.WaterTraits.DamageBonus > 0 &&
            IsInWater(attacker.Body.Position))
        {
            raw += attacker.Definition.WaterTraits.DamageBonus;
        }

        if (raw <= 0)
        {
            return;
        }

        raw = ScaleOutgoingDamage(attacker, raw);
        attacker.LastCombatTick = Tick;
        if (_unitById.TryGetValue(entityId, out var target) && target.IsAlive)
        {
            if (IsUnitInvulnerable(target))
            {
                return;
            }

            target.LastCombatTick = Tick;
            ApplyCanopyClearFromAttack(attacker, target.Body.Position);
            if (attacker.Definition.BonusVs is DamageTag bonusTag &&
                attacker.Definition.BonusDamage > 0 &&
                target.Definition.Tags.Contains(bonusTag))
            {
                raw += attacker.Definition.BonusDamage;
            }

            raw += GetPackTacticsBonus(attacker, entityId);
            raw += GetChoirBiomeDamageBonus(attacker, targetIsBuilding: false, target.Definition.Tags);
            if (attacker.Definition.RaceId == "unwritten" &&
                target.StatusEffects.Any(status => status.Definition.Id == "unwritten.observed"))
            {
                raw += 4;
            }

            if (attacker.IsEcho)
            {
                raw = Math.Max(1, (int)MathF.Round(raw * 0.35f));
            }

            var damage = Math.Max(1, raw - GetUnitArmorTotal(target));
            if (damage > 0 && ConsumeDecoy(target))
            {
                damage = 0;
            }

            if (target.Shield > 0)
            {
                var absorbed = Math.Min(target.Shield, damage);
                target.Shield -= absorbed;
                damage -= absorbed;
            }

            if (damage > 0)
            {
                var protecting = FindProtectingStandard(target);
                if (protecting is not null)
                {
                    var shared = Math.Max(1, damage / 4);
                    damage -= shared;
                    protecting.Hp = Math.Max(0, protecting.Hp - shared);
                    if (protecting.Hp == 0)
                    {
                        protecting.IsAlive = false;
                    }
                }

                if (damage > 0)
                {
                    target.Hp = Math.Max(0, target.Hp - damage);
                    if (target.Hp == 0)
                    {
                        target.IsAlive = false;
                    }
                }
            }

            target.LastDamagedTick = Tick;
            return;
        }

        if (_buildingById.TryGetValue(entityId, out var building) && building.IsAlive)
        {
            ApplyCanopyClearFromAttack(attacker, building.Position);
            if (attacker.Definition.BonusVs is DamageTag bonusTag &&
                attacker.Definition.BonusDamage > 0 &&
                bonusTag is DamageTag.Armored or DamageTag.Mechanical)
            {
                raw += attacker.Definition.BonusDamage;
            }

            raw += GetPackTacticsBonus(attacker, entityId);
            raw += GetChoirBiomeDamageBonus(attacker, targetIsBuilding: true, Array.Empty<DamageTag>());
            if (attacker.IsEcho)
            {
                raw = Math.Max(1, (int)MathF.Round(raw * 0.35f));
            }

            if (building.ConstructionMode == ConstructionMode.EchoDraft &&
                !building.IsComplete &&
                building.DraftingEchoHp > 0)
            {
                var echoDamage = Math.Max(1, raw);
                building.DraftingEchoHp = Math.Max(0, building.DraftingEchoHp - echoDamage);
                return;
            }

            var damage = Math.Max(1, raw - GetBuildingArmorTotal(building));
            building.Hp = Math.Max(0, building.Hp - damage);
            if (building.Hp == 0)
            {
                building.IsAlive = false;
            }

            return;
        }

        if (_destructibleById.TryGetValue(entityId, out var destructible) && destructible.IsAlive)
        {
            raw += GetPackTacticsBonus(attacker, entityId);
            if (attacker.IsEcho)
            {
                raw = Math.Max(1, (int)MathF.Round(raw * 0.35f));
            }

            var damage = Math.Max(1, raw - 1);
            destructible.Hp = Math.Max(0, destructible.Hp - damage);
            if (destructible.Hp == 0)
            {
                destructible.IsAlive = false;
                RebuildBlockedCells();
            }

            return;
        }

        if (_standardById.TryGetValue(entityId, out var standard) && standard.IsAlive)
        {
            ApplyCanopyClearFromAttack(attacker, standard.Position);
            raw += GetPackTacticsBonus(attacker, entityId);
            raw += GetChoirBiomeDamageBonus(attacker, targetIsBuilding: true, Array.Empty<DamageTag>());
            if (attacker.IsEcho)
            {
                raw = Math.Max(1, (int)MathF.Round(raw * 0.35f));
            }

            var damage = Math.Max(1, raw - 1);
            standard.Hp = Math.Max(0, standard.Hp - damage);
            if (standard.Hp == 0)
            {
                standard.IsAlive = false;
            }
        }
    }

    private void UpdateBuildings()
    {
        var snapshot = _buildings.ToArray();
        UpdateConstructionBuildings(snapshot);
        foreach (var building in snapshot)
        {
            if (!building.IsAlive || building.IsRelocating || building.AddonId is null || building.AddonComplete)
            {
                continue;
            }

            var addon = _catalog.GetAddon(building.AddonId);
            building.AddonProgressTicks++;
            if (building.AddonProgressTicks >= addon.BuildTicks)
            {
                building.AddonProgressTicks = addon.BuildTicks;
                building.AddonComplete = true;
            }
        }

        foreach (var building in snapshot)
        {
            if (!building.IsAlive || !building.IsComplete || building.IsRelocating || building.Queue.Count == 0)
            {
                continue;
            }

            if (IsRorghQueuePaused(building))
            {
                continue;
            }

            var entry = building.Queue[0];
            if (entry.RemainingTicks > 0)
            {
                entry.RemainingTicks--;
                if (entry.RemainingTicks > 0)
                {
                    var speedBonus = GetProductionSpeedBonusPercent(building.OwnerId);
                    if (building.AddonId is not null && building.AddonComplete)
                    {
                        speedBonus += _catalog.GetAddon(building.AddonId).ProductionSpeedBonusPercent;
                    }

                    if (speedBonus > 0)
                    {
                        building.AddonWorkAccumulator += speedBonus;
                        while (building.AddonWorkAccumulator >= 100 && entry.RemainingTicks > 0)
                        {
                            building.AddonWorkAccumulator -= 100;
                            entry.RemainingTicks--;
                        }
                    }
                }
            }

            if (entry.RemainingTicks > 0)
            {
                continue;
            }

            var definition = _catalog.GetUnit(entry.UnitTypeId);
            var spawn = FindSpawnPoint(building.Position, building.Radius, definition);
            if (spawn is null)
            {
                continue;
            }

            building.Queue.RemoveAt(0);
            var spawned = SpawnUnit(building.OwnerId, definition, spawn.Value, countAsTrained: true);
            if (building.RallyPoint is Vec2 rally)
            {
                spawned.Order = UnitOrderKind.Move;
                spawned.HasPathTarget = false;
                spawned.RepathTicks = 0;
                if (!SetUnitPathToPoint(spawned, rally))
                {
                    spawned.Body.Stop();
                    spawned.Order = UnitOrderKind.Idle;
                }
            }
        }

        foreach (var building in snapshot)
        {
            if (!building.IsAlive || !building.IsComplete || building.IsRelocating || building.ResearchQueue.Count == 0)
            {
                continue;
            }

            if (IsRorghQueuePaused(building))
            {
                continue;
            }

            var entry = building.ResearchQueue[0];
            if (entry.RemainingTicks > 0)
            {
                entry.RemainingTicks--;
            }

            if (entry.RemainingTicks > 0)
            {
                continue;
            }

            building.ResearchQueue.RemoveAt(0);
            if (_playerById.TryGetValue(building.OwnerId, out var owner))
            {
                owner.AddUpgrade(entry.UpgradeId);
            }
        }
    }

    private void CleanupDeadEntities()
    {
        if (_hasUnwrittenPlayer)
        {
            var hasDeadEcho = false;
            foreach (var unit in _units)
            {
                if (!unit.IsAlive && unit.IsEcho)
                {
                    hasDeadEcho = true;
                    break;
                }
            }

            if (hasDeadEcho)
            {
                var snapshot = _units.ToArray();
                foreach (var unit in snapshot)
                {
                    if (unit.IsAlive || !unit.IsEcho)
                    {
                        continue;
                    }

                    if (_playerById.TryGetValue(unit.OwnerId, out var echoOwner) &&
                        echoOwner.RaceId == "unwritten" &&
                        unit.EchoOfUnitId is int actualId &&
                        _unitById.TryGetValue(actualId, out var actual) &&
                        actual.IsAlive &&
                        !actual.IsEcho &&
                        actual.EchoUnitId == unit.Id)
                    {
                        actual.EchoUnitId = null;
                        actual.EchoReformTicks = GetEchoReformTicks(actual.OwnerId);
                    }

                    RemoveUnitSilently(unit);
                }
            }

            var hasDeadUnwrittenActual = false;
            foreach (var unit in _units)
            {
                if (!unit.IsAlive && !unit.IsEcho && !unit.Definition.IsWorker &&
                    unit.Definition.RaceId == "unwritten")
                {
                    hasDeadUnwrittenActual = true;
                    break;
                }
            }

            if (hasDeadUnwrittenActual)
            {
                var snapshot = _units.ToArray();
                foreach (var unit in snapshot)
                {
                    if (unit.IsAlive || unit.IsEcho || unit.Definition.IsWorker ||
                        unit.Definition.RaceId != "unwritten")
                    {
                        continue;
                    }

                    if (unit.EchoUnitId is int echoId &&
                        _unitById.TryGetValue(echoId, out var echo) &&
                        echo.IsAlive &&
                        echo.IsEcho &&
                        echo.EchoOfUnitId == unit.Id)
                    {
                        PromoteEchoToActual(unit, echo);
                    }
                }
            }
        }

        for (var i = _units.Count - 1; i >= 0; i--)
        {
            var unit = _units[i];
            if (unit.IsAlive)
            {
                continue;
            }

            if (unit.IsEcho)
            {
                RemoveUnitSilently(unit);
                continue;
            }

            if (unit.ConsumedSilently)
            {
                _unitById.Remove(unit.Id);
                RemoveUnitFromTeamList(unit);
                _units.RemoveAt(i);
                continue;
            }

            GrantTestimonyForDeath(unit);
            if (unit.ExpiresAtTick is null)
            {
                var amount = Math.Clamp(1 + unit.Definition.Supply / 2, 1, 4);
                _remains.Add(new MatchRemains(
                    _nextEntityId++,
                    unit.Body.Position,
                    amount,
                    Tick + 800));
            }

            RecordDeadUnit(unit);
            _unitById.Remove(unit.Id);
            RemoveUnitFromTeamList(unit);
            if (_playerById.TryGetValue(unit.OwnerId, out var owner))
            {
                owner.UnitsLost++;
                foreach (var passenger in unit.CargoUnits)
                {
                    passenger.IsAlive = false;
                    owner.UnitsLost++;
                }

                unit.CargoUnits.Clear();
            }

            _units.RemoveAt(i);
        }

        var removedBuilding = false;
        for (var i = _buildings.Count - 1; i >= 0; i--)
        {
            var building = _buildings[i];
            if (building.IsAlive)
            {
                continue;
            }

            removedBuilding = true;
            _buildingById.Remove(building.Id);
            if (building.BoundNodeId is int nodeId &&
                _nodeById.TryGetValue(nodeId, out var node) &&
                node.ExtractorBuildingId == building.Id)
            {
                node.ExtractorBuildingId = null;
            }

            if (_playerById.TryGetValue(building.OwnerId, out var owner))
            {
                owner.BuildingsLost++;
            }

            _buildings.RemoveAt(i);
        }

        if (removedBuilding)
        {
            RebuildBlockedCells();
        }

        for (var i = _standards.Count - 1; i >= 0; i--)
        {
            var standard = _standards[i];
            if (standard.IsAlive)
            {
                continue;
            }

            _standardById.Remove(standard.Id);
            _standards.RemoveAt(i);
        }
    }

    private void StopAndIdle(MatchUnit unit)
    {
        ClearActionState(unit, stopBody: true);
        unit.Order = UnitOrderKind.Idle;
    }

    /// <summary>
    /// Issues a deterministic scripted order (used by the trigger engine) reusing the
    /// same group-move/pathing logic as player commands. Returns the number of units ordered.
    /// </summary>
    public int IssueScriptedOrder(IReadOnlyList<int> unitIds, UnitOrderKind orderKind, Vec2? target, int lockTicks = 300)
    {
        ArgumentNullException.ThrowIfNull(unitIds);
        var units = new List<MatchUnit>(unitIds.Count);
        foreach (var id in unitIds)
        {
            if (_unitById.TryGetValue(id, out var unit) && unit.IsAlive && !unit.IsEcho)
            {
                units.Add(unit);
            }
        }

        if (units.Count == 0)
        {
            return 0;
        }

        switch (orderKind)
        {
            case UnitOrderKind.AttackMove:
                if (target is not Vec2 attackTarget || !TryIssueGroupMove(units, attackTarget))
                {
                    return 0;
                }

                foreach (var unit in units)
                {
                    ClearActionState(unit, stopBody: false);
                    unit.Order = UnitOrderKind.AttackMove;
                    unit.HasAttackMoveGoal = true;
                    unit.AttackMoveGoal = attackTarget;
                    unit.RepathTicks = 0;
                    ApplyScriptedLock(unit, lockTicks);
                }

                return units.Count;
            case UnitOrderKind.Move:
                if (target is not Vec2 moveTarget || !TryIssueGroupMove(units, moveTarget))
                {
                    return 0;
                }

                foreach (var unit in units)
                {
                    ClearActionState(unit, stopBody: false);
                    unit.Order = UnitOrderKind.Move;
                    unit.RepathTicks = 0;
                    ApplyScriptedLock(unit, lockTicks);
                }

                return units.Count;
            case UnitOrderKind.Patrol:
                if (target is not Vec2 patrolTarget || !TryIssueGroupMove(units, patrolTarget))
                {
                    return 0;
                }

                foreach (var unit in units)
                {
                    var origin = unit.Body.Position;
                    ClearActionState(unit, stopBody: false);
                    unit.Order = UnitOrderKind.Patrol;
                    unit.HasPatrolRoute = true;
                    unit.PatrolOrigin = origin;
                    unit.PatrolTarget = patrolTarget;
                    unit.PatrolHeadingToTarget = true;
                    unit.RepathTicks = 0;
                    ApplyScriptedLock(unit, lockTicks);
                }

                return units.Count;
            case UnitOrderKind.Hold:
                foreach (var unit in units)
                {
                    ClearActionState(unit, stopBody: true);
                    unit.Order = UnitOrderKind.Hold;
                    ApplyScriptedLock(unit, lockTicks);
                }

                return units.Count;
            default:
                foreach (var unit in units)
                {
                    ClearActionState(unit, stopBody: true);
                    unit.Order = UnitOrderKind.Idle;
                    unit.ScriptedOrderLockUntilTick = 0;
                }

                return units.Count;
        }
    }

    private void ApplyScriptedLock(MatchUnit unit, int lockTicks)
    {
        unit.ScriptedOrderLockUntilTick = lockTicks > 0 ? Tick + lockTicks : 0;
    }

    public MatchUnit? SpawnScriptedUnitWithTag(
        int ownerId,
        string unitTypeId,
        Vec2 near,
        string? tag,
        float searchRadius = 0.85f)
    {
        if (!_playerById.TryGetValue(ownerId, out var player) ||
            !_catalog.Units.TryGetValue(unitTypeId, out var definition) ||
            definition.RaceId != player.RaceId)
        {
            return null;
        }

        var spawn = FindSpawnPoint(near, MathF.Max(0.25f, searchRadius), definition);
        if (spawn is null)
        {
            return null;
        }

        var unit = SpawnUnit(ownerId, definition, spawn.Value, countAsTrained: false);
        unit.Tag = tag;
        return unit;
    }

    public MatchBuilding? SpawnScriptedBuilding(int ownerId, string buildingTypeId, Vec2 position, bool isComplete, string? tag)
    {
        if (!_playerById.TryGetValue(ownerId, out var player) ||
            !_catalog.Buildings.TryGetValue(buildingTypeId, out var definition) ||
            definition.RaceId != player.RaceId)
        {
            return null;
        }

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !CanPlaceBuilding(definition, position, null, null))
        {
            return null;
        }

        var building = SpawnBuilding(
            ownerId,
            definition,
            position,
            isComplete,
            isComplete ? definition.BuildTicks : 0,
            isComplete ? definition.MaxHp : Math.Max(1, definition.MaxHp / 10),
            boundNode: null);
        building.Tag = tag;
        return building;
    }

    public void RemoveScriptedUnit(int unitId, bool kill)
    {
        if (!_unitById.TryGetValue(unitId, out var unit) || !unit.IsAlive)
        {
            return;
        }

        if (kill)
        {
            unit.IsAlive = false;
            RecordDeadUnit(unit);
            _unitById.Remove(unit.Id);
            RemoveUnitFromTeamList(unit);
            _units.Remove(unit);
            if (_playerById.TryGetValue(unit.OwnerId, out var owner))
            {
                owner.UnitsLost++;
            }
        }
        else
        {
            RemoveUnitSilently(unit);
        }
    }

    public void GrantScriptedResources(int ownerId, int loamDelta, int lumenDelta)
    {
        if (!_playerById.TryGetValue(ownerId, out var player))
        {
            return;
        }

        player.Loam = Math.Max(0, player.Loam + loamDelta);
        player.Lumen = Math.Max(0, player.Lumen + lumenDelta);
    }

    public void ForceTriggerOutcome(int winnerTeamId, string? reason)
    {
        if (Outcome != MatchOutcome.Ongoing)
        {
            return;
        }

        Outcome = MatchOutcome.Winner;
        WinnerTeamId = winnerTeamId;
        WinnerId = _players
            .Where(player => player.TeamId == winnerTeamId)
            .OrderBy(player => player.Id)
            .Select(player => (int?)player.Id)
            .FirstOrDefault();
        TriggerOutcomeReason = reason;
    }
}
