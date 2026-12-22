using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed partial class MatchSimulation
{
    public const int WorkerMutateLoamRebate = 30;
    public const int BloomCanopyGrowthBonusPercent = 15;
    public const int RorghInitChannelTicks = 15;
    public const int UnwrittenInitChannelTicks = 20;
    public const int UnwrittenFrameSpeedBonusPercent = 20;
    public const int DraftingEchoMaxHp = 25;
    public const int CancelBuildRefundPercent = 75;
    public const int CanopySeedInitChannelTicks = 45;
    public static readonly float[] EarthanAssistMultipliers = { 1.00f, 1.50f, 1.85f, 2.00f };
    private static readonly int[] EarthanAssistFixed =
    {
        100,
        150,
        185,
        200
    };

    private int GetEffectiveBuildLoam(BuildingDefinition definition) =>
        definition.ConstructionMode == ConstructionMode.WorkerMutate
            ? Math.Max(0, definition.Loam - WorkerMutateLoamRebate)
            : definition.Loam;

    private int GetEffectiveInitChannelTicks(BuildingDefinition definition)
    {
        if (definition.InitChannelTicks > 0)
        {
            return definition.InitChannelTicks;
        }

        return definition.ConstructionMode switch
        {
            ConstructionMode.AutonomousWarp => RorghInitChannelTicks,
            ConstructionMode.EchoDraft => UnwrittenInitChannelTicks,
            ConstructionMode.CanopySeed => CanopySeedInitChannelTicks,
            _ => 0
        };
    }

    private int GetEffectiveDraftingEchoMaxHp(BuildingDefinition definition) =>
        definition.DraftingEchoMaxHp > 0
            ? definition.DraftingEchoMaxHp
            : definition.ConstructionMode == ConstructionMode.EchoDraft
                ? DraftingEchoMaxHp
                : 0;

    private int GetEffectiveFrameSpeedBonusPercent(BuildingDefinition definition)
    {
        if (definition.FrameSpeedBonusPercent > 0)
        {
            return definition.FrameSpeedBonusPercent;
        }

        return definition.ConstructionMode == ConstructionMode.EchoDraft
            ? UnwrittenFrameSpeedBonusPercent
            : 0;
    }

    private bool IsInProcessionPowerField(int playerId, Vec2 position)
    {
        if (!_playerById.TryGetValue(playerId, out var player) || player.RaceId != "rorgh")
        {
            return false;
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete ||
                building.OwnerId != playerId ||
                building.Definition.ProcessionRadius < 7f)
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

    private bool IsBuildingPowered(MatchBuilding building)
    {
        if (!_playerById.TryGetValue(building.OwnerId, out var owner) ||
            owner.RaceId != "rorgh" ||
            !building.Definition.RequiresProcessionPower)
        {
            return true;
        }

        return IsInProcessionPowerField(building.OwnerId, building.Position);
    }

    private bool IsRorghQueuePaused(MatchBuilding building)
    {
        if (!building.Definition.RequiresProcessionPower ||
            building.Definition.Role is not (BuildingRole.Production or BuildingRole.Tech))
        {
            return false;
        }

        return !IsInProcessionPowerField(building.OwnerId, building.Position);
    }

    private bool ValidateConstructionPlacement(
        int playerId,
        BuildingDefinition definition,
        Vec2 center,
        out string? rejection)
    {
        if (definition.RequiresCanopy && !IsInOwnCanopy(playerId, center))
        {
            rejection = "requires living canopy";
            return false;
        }

        if (definition.RequiresProcessionPower && !IsInProcessionPowerField(playerId, center))
        {
            rejection = "requires procession power";
            return false;
        }

        rejection = null;
        return true;
    }

    private void AdvanceConstructionProgress(MatchBuilding building, int fixedWorkUnits)
    {
        if (!building.IsAlive || building.IsComplete || fixedWorkUnits <= 0)
        {
            return;
        }

        if (_doctrineModifiers is not null && IsDoctrineBeneficiary(building.OwnerId))
        {
            fixedWorkUnits = Math.Max(
                1,
                (int)MathF.Round(fixedWorkUnits * GetDoctrineModifier("build_speed_multiplier", 1f)));
        }

        building.AssistWorkAccumulator += fixedWorkUnits;
        while (building.AssistWorkAccumulator >= 100 && !building.IsComplete)
        {
            building.AssistWorkAccumulator -= 100;
            building.BuildProgressTicks++;
            var proportionalHp = (int)MathF.Ceiling(
                building.MaxHp * (float)building.BuildProgressTicks / building.BuildTicksRequired);
            if (proportionalHp > building.Hp)
            {
                building.Hp = Math.Min(building.MaxHp, proportionalHp);
            }

            if (building.BuildProgressTicks >= building.BuildTicksRequired)
            {
                CompleteBuilding(building);
                break;
            }
        }
    }

    private int CountActiveAssistWorkers(MatchBuilding building)
    {
        var count = 0;
        var range = building.Radius + _catalog.Harvest.BuildRangeBuffer;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.IsCarried ||
                unit.OwnerId != building.OwnerId ||
                unit.Order != UnitOrderKind.Build ||
                unit.BuildBuildingId != building.Id)
            {
                continue;
            }

            var buildRange = range + unit.Definition.Radius;
            if (Vec2.Distance(unit.Body.Position, building.Position) <= buildRange)
            {
                count++;
            }
        }

        return count;
    }

    private void UpdateConstruction(MatchBuilding building)
    {
        switch (building.ConstructionMode)
        {
            case ConstructionMode.WorkerChannel:
            {
                var active = CountActiveAssistWorkers(building);
                building.ActiveAssistWorkers = active;
                if (active <= 0)
                {
                    return;
                }

                int fixedWork;
                if (building.Definition.AllowMultiWorkerAssist)
                {
                    fixedWork = EarthanAssistFixed[Math.Min(active, EarthanAssistFixed.Length) - 1];
                }
                else
                {
                    // Legacy custom buildings without the assist flag keep the original
                    // +1 progress per assigned worker per tick behavior.
                    fixedWork = active * 100;
                }

                AdvanceConstructionProgress(building, fixedWork);
                break;
            }
            case ConstructionMode.WorkerMutate:
            {
                building.ActiveAssistWorkers = 0;
                if (!building.ForagerConsumed)
                {
                    return;
                }

                var bloomBonus = GetActiveBiome(building.OwnerId) == "bloom" &&
                                 IsInOwnCanopy(building.OwnerId, building.Position)
                    ? BloomCanopyGrowthBonusPercent
                    : 0;
                AdvanceConstructionProgress(building, 100 + bloomBonus);
                break;
            }
            case ConstructionMode.CanopySeed:
            {
                building.ActiveAssistWorkers = 0;
                if (building.InitChannelTicksRemaining > 0)
                {
                    return;
                }

                var bloomBonus = GetActiveBiome(building.OwnerId) == "bloom" &&
                                 IsInOwnCanopy(building.OwnerId, building.Position)
                    ? BloomCanopyGrowthBonusPercent
                    : 0;
                AdvanceConstructionProgress(building, 100 + bloomBonus);
                break;
            }
            case ConstructionMode.AutonomousWarp:
            {
                building.ActiveAssistWorkers = 0;
                if (building.InitChannelTicksRemaining > 0)
                {
                    return;
                }

                if (building.Definition.RequiresProcessionPower &&
                    !IsInProcessionPowerField(building.OwnerId, building.Position))
                {
                    building.IsPowerStalled = true;
                    return;
                }

                building.IsPowerStalled = false;
                AdvanceConstructionProgress(building, 100);
                break;
            }
            case ConstructionMode.EchoDraft:
            {
                building.ActiveAssistWorkers = 0;
                building.IsPowerStalled = false;
                if (building.InitChannelTicksRemaining > 0 || building.DraftingEchoHp <= 0)
                {
                    return;
                }

                var frameBonus = IsInOwnFrame(building.OwnerId, building.Position)
                    ? GetEffectiveFrameSpeedBonusPercent(building.Definition)
                    : 0;
                AdvanceConstructionProgress(building, 100 + frameBonus);
                break;
            }
            case ConstructionMode.FrameRemote:
            {
                building.IsPowerStalled = false;
                if (IsInOwnFrame(building.OwnerId, building.Position))
                {
                    building.ActiveAssistWorkers = 0;
                    AdvanceConstructionProgress(building, 100);
                    break;
                }

                var active = CountActiveAssistWorkers(building);
                building.ActiveAssistWorkers = active;
                if (active > 0)
                {
                    AdvanceConstructionProgress(building, active * 100);
                }

                break;
            }
        }
    }

    private void UpdateConstructionBuildings(MatchBuilding[] snapshot)
    {
        foreach (var building in snapshot)
        {
            if (!building.IsAlive || building.IsComplete || building.IsRelocating)
            {
                continue;
            }

            UpdateConstruction(building);
        }
    }

    private void ReleaseBuildInitiator(MatchUnit unit, MatchBuilding building)
    {
        ClearActionState(unit, stopBody: true);
        unit.Order = UnitOrderKind.Idle;
        if (building.AssignedWorkerId == unit.Id)
        {
            building.AssignedWorkerId = null;
        }
    }

    private void ConsumeForagerForBuilding(MatchUnit unit, MatchBuilding building)
    {
        building.ForagerConsumed = true;
        if (building.AssignedWorkerId == unit.Id)
        {
            building.AssignedWorkerId = null;
        }

        ClearActionState(unit, stopBody: true);
        unit.Order = UnitOrderKind.Idle;
        unit.IsAlive = false;
        unit.ConsumedSilently = true;
    }

    private void AnchorDraftingEcho(MatchBuilding building)
    {
        building.DraftingEchoHp = Math.Max(1, GetEffectiveDraftingEchoMaxHp(building.Definition));
    }

    private void UpdateWorkerBuildOrder(MatchUnit unit)
    {
        if (unit.BuildBuildingId is not int buildingId ||
            !_buildingById.TryGetValue(buildingId, out var building) ||
            !building.IsAlive)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
            return;
        }

        if (building.IsComplete)
        {
            if (!TryAutoGatherCompletedHearthtap(unit, building))
            {
                ClearActionState(unit, stopBody: true);
                unit.Order = UnitOrderKind.Idle;
            }

            return;
        }

        var range = building.Radius + unit.Definition.Radius + _catalog.Harvest.BuildRangeBuffer;
        if (Vec2.Distance(unit.Body.Position, building.Position) > range)
        {
            var waypointBlocked = false;
            if (unit.Body.HasWaypoints)
            {
                var nextCell = GridGeometry.CellOf(unit.Body.CurrentWaypoint);
                waypointBlocked = IsMovementBlocked(nextCell, unit.Definition.MovementClass);
            }

            if (waypointBlocked || unit.Body.Velocity.LengthSquared <= 1e-6f)
            {
                unit.BuildStallTicks++;
            }
            else
            {
                unit.BuildStallTicks = 0;
            }

            if (waypointBlocked || unit.BuildStallTicks >= 25)
            {
                unit.BuildStallTicks = 0;
                unit.HasPathTarget = false;
                unit.Body.Stop();
                unit.RepathTicks = 0;
                var direction = unit.Body.Position - building.Position;
                if (direction.LengthSquared <= 1e-8f)
                {
                    direction = new Vec2(1f, 0f);
                }

                var approach = building.Position +
                               direction.Normalized() * (building.Radius + unit.Definition.Radius + 0.35f);
                SetUnitPathToPoint(unit, approach);
                return;
            }

            EnsureUnitPathTo(unit, building.Position);
            return;
        }

        unit.BuildStallTicks = 0;

        unit.Body.Stop();
        switch (building.ConstructionMode)
        {
            case ConstructionMode.WorkerChannel:
                // Progress is accumulated once per building in UpdateBuildings.
                break;
            case ConstructionMode.WorkerMutate:
                if (!building.ForagerConsumed)
                {
                    ConsumeForagerForBuilding(unit, building);
                }
                else
                {
                    ReleaseBuildInitiator(unit, building);
                }

                break;
            case ConstructionMode.AutonomousWarp:
            case ConstructionMode.CanopySeed:
                if (building.InitChannelTicksRemaining > 0)
                {
                    building.InitChannelTicksRemaining--;
                }

                if (building.InitChannelTicksRemaining <= 0)
                {
                    ReleaseBuildInitiator(unit, building);
                }

                break;
            case ConstructionMode.EchoDraft:
                if (building.InitChannelTicksRemaining > 0)
                {
                    building.InitChannelTicksRemaining--;
                    if (building.InitChannelTicksRemaining <= 0)
                    {
                        AnchorDraftingEcho(building);
                        ReleaseBuildInitiator(unit, building);
                    }
                }
                else
                {
                    if (building.DraftingEchoHp <= 0)
                    {
                        AnchorDraftingEcho(building);
                    }

                    ReleaseBuildInitiator(unit, building);
                }

                break;
            case ConstructionMode.FrameRemote:
                if (IsInOwnFrame(building.OwnerId, building.Position))
                {
                    ReleaseBuildInitiator(unit, building);
                }

                break;
        }
    }

    private bool ApplyCancelBuild(CancelBuildCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.OwnerId != player.Id ||
            building.IsComplete ||
            building.IsRelocating)
        {
            return false;
        }

        var refundLoam = building.Definition.Loam * CancelBuildRefundPercent / 100;
        var refundLumen = building.Definition.Lumen * CancelBuildRefundPercent / 100;
        player.Loam += refundLoam;
        player.Lumen += refundLumen;

        var restoreForager = building.ConstructionMode == ConstructionMode.WorkerMutate &&
                             building.ForagerConsumed;
        foreach (var unit in _units)
        {
            if (unit.IsAlive &&
                unit.OwnerId == building.OwnerId &&
                unit.Order == UnitOrderKind.Build &&
                unit.BuildBuildingId == building.Id)
            {
                ClearActionState(unit, stopBody: true);
                unit.Order = UnitOrderKind.Idle;
            }
        }

        building.DraftingEchoHp = 0;
        building.InitChannelTicksRemaining = 0;
        building.IsPowerStalled = false;
        building.ActiveAssistWorkers = 0;
        building.AssistWorkAccumulator = 0;
        building.AssignedWorkerId = null;

        if (building.BoundNodeId is int nodeId &&
            _nodeById.TryGetValue(nodeId, out var node) &&
            node.ExtractorBuildingId == building.Id)
        {
            node.ExtractorBuildingId = null;
        }

        _buildingById.Remove(building.Id);
        _buildings.Remove(building);
        building.IsAlive = false;
        RebuildBlockedCells();

        if (restoreForager)
        {
            var race = _catalog.GetRace(player.RaceId);
            var workerDefinition = _catalog.GetUnit(race.WorkerUnitId);
            Vec2? spawn = null;
            var siteFree = _buildings.All(candidate =>
                    Vec2.DistanceSquared(candidate.Position, building.Position) >=
                    (candidate.Radius + workerDefinition.Radius) * (candidate.Radius + workerDefinition.Radius)) &&
                _units.All(candidate =>
                    !candidate.IsAlive ||
                    Vec2.DistanceSquared(candidate.Body.Position, building.Position) >=
                    (candidate.Definition.Radius + workerDefinition.Radius) * (candidate.Definition.Radius + workerDefinition.Radius)) &&
                CrowdMover.CanOccupy(building.Position, _grid, _table, workerDefinition.MovementClass, workerDefinition.Radius);
            if (siteFree)
            {
                spawn = building.Position;
            }

            spawn ??= FindSpawnPoint(building.Position, building.Radius + 0.1f, workerDefinition);
            if (spawn is null)
            {
                var hq = _buildings
                    .Where(candidate =>
                        candidate.IsAlive &&
                        candidate.IsComplete &&
                        candidate.OwnerId == player.Id &&
                        candidate.Definition.Role == BuildingRole.Headquarters)
                    .OrderBy(candidate => Vec2.DistanceSquared(candidate.Position, building.Position))
                    .ThenBy(candidate => candidate.Id)
                    .FirstOrDefault();
                if (hq is not null)
                {
                    spawn = FindSpawnPoint(hq.Position, hq.Radius, workerDefinition);
                }
            }

            if (spawn is not null)
            {
                SpawnUnit(player.Id, workerDefinition, spawn.Value, countAsTrained: false);
            }
        }

        return true;
    }
}
