using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed partial class MatchSimulation
{
    public MatchObservation Observe(int playerId)
    {
        if (!_playerById.TryGetValue(playerId, out var player))
        {
            throw new ArgumentOutOfRangeException(nameof(playerId), "Unknown player id.");
        }

        var ownUnits = new List<ObservedUnit>();
        foreach (var unit in _units)
        {
            if (unit.IsAlive && unit.OwnerId == playerId && !unit.IsEcho)
            {
                ownUnits.Add(new ObservedUnit(
                    unit.Id,
                    unit.TypeId,
                    unit.Body.Position,
                    unit.Definition.MovementClass,
                    unit.Definition.Radius,
                    unit.IsIdle,
                    unit.GatherNodeId,
                    unit.Hp,
                    unit.MaxHp,
                    unit.StandardCooldownTicks,
                    _standards.Any(standard => standard.IsAlive && standard.SourceUnitId == unit.Id),
                    unit.Reading == UnitReading.B ? "B" : "A",
                    unit.Shield,
                    unit.MaxShield,
                    IsUnitSilenced(unit),
                    unit.StatusEffects.Any(status => status.Definition.Id == "unwritten.observed"),
                    unit.AbilityCooldowns.Count == 0
                        ? null
                        : new Dictionary<string, int>(unit.AbilityCooldowns, StringComparer.Ordinal),
                    unit.ScriptedOrderLockUntilTick > Tick && unit.Order != UnitOrderKind.Idle,
                    unit.BuildTargetBuildingId,
                    unit.Tag,
                    unit.DisplayName,
                    unit.StoryRole,
                    IsUnitInvulnerable(unit)));
            }
        }

        var ownBuildings = new List<ObservedBuilding>();
        foreach (var building in _buildings)
        {
            if (building.IsAlive && building.OwnerId == playerId)
            {
                ownBuildings.Add(new ObservedBuilding(
                    building.Id,
                    building.TypeId,
                    building.Definition.Role,
                    building.Position,
                    building.Radius,
                    building.IsComplete,
                    building.QueueCount,
                    building.IsIdle,
                    building.Hp,
                    building.MaxHp,
                    building.BoundNodeId,
                    building.Queue.Select(entry => entry.UnitTypeId).ToArray(),
                    building.ResearchQueue.Select(entry => entry.UpgradeId).ToArray(),
                    building.ResearchQueue.Count,
                    building.Queue.Select(entry => entry.RemainingTicks).ToArray(),
                    building.ResearchQueue.Select(entry => entry.RemainingTicks).ToArray(),
                    building.AddonId,
                    building.AddonComplete,
                    building.RallyPoint,
                    building.ConstructionMode,
                    building.IsPowerStalled,
                    building.IsDraftStalled,
                    building.DraftingEchoHp,
                    building.DraftingEchoMaxHp,
                    IsBuildingPowered(building),
                    building.InitChannelTicksRemaining,
                    building.ForagerConsumed));
            }
        }

        var nodes = new List<ObservedNode>(_nodes.Count);
        foreach (var node in _nodes)
        {
            var hasOwnTap = node.ExtractorBuildingId is int buildingId &&
                            _buildingById.TryGetValue(buildingId, out var building) &&
                            building.IsAlive &&
                            building.IsComplete &&
                            building.OwnerId == playerId &&
                            building.Definition.Role == BuildingRole.Hearthtap;
            nodes.Add(new ObservedNode(
                node.Id,
                node.Kind,
                node.Position,
                node.Remaining,
                hasOwnTap));
        }

        var visibleEnemies = GetVisibleEnemies(playerId);
        var ownProcessionFields = _processionFields
            .Where(field => field.OwnerId == playerId && field.RemainingTicks > 0)
            .Select(field => new ObservedProcessionField(
                field.OwnerId,
                field.Position,
                field.Radius,
                field.RemainingTicks))
            .ToArray();
        var canopyClearZones = _canopyClearZones
            .Where(zone => zone.RemainingTicks > 0)
            .Select(zone => new ObservedCanopyClearZone(
                zone.SourcePlayerId,
                zone.Position,
                zone.Radius,
                zone.RemainingTicks))
            .ToArray();
        return new MatchObservation(
            playerId,
            Tick,
            new MatchEconomyObservation(
                player.Loam,
                player.Lumen,
                GetSupplyUsed(playerId),
                GetSupplyCap(playerId),
                player.EdictId,
                player.EdictCooldownTicks,
                player.CallBannersCooldownTicks,
                player.CensusCooldownTicks,
                player.SurveyCooldownTicks,
                player.Biomass,
                player.SeedCharges,
                GetSeedChargeCap(player.Id),
                player.SuccessionBiomeId,
                player.PendingSuccessionBiomeId,
                player.SuccessionTransitionTicks,
                player.TestimonyEarthans,
                player.TestimonyChoir,
                player.TestimonyUnwritten,
                player.PerspectiveEarthans,
                player.PerspectiveChoir,
                player.PerspectiveUnwritten,
                player.WarpCooldownTicks,
                player.Insight,
                GetAdvanceDebtLoam(player.Id),
                GetAdvanceDebtLumen(player.Id),
                GetAdvanceDueTicks(player.Id),
                player.AdvanceLockTicks,
                player.RevisionCooldownTicks,
                player.Upgrades.OrderBy(id => id, StringComparer.Ordinal).ToArray()),
            ownUnits,
            ownBuildings,
            nodes,
            visibleEnemies,
            ownProcessionFields,
            canopyClearZones,
            StoryObservation,
            GetAllowedUnits(playerId),
            GetAllowedBuildings(playerId),
            GetAllowedUpgrades(playerId),
            GetAllowedAddons(playerId),
            IsAiPausedForPlayer(playerId),
            _campaignDifficulty);
    }

    /// <summary>
    /// Full-information observation used by replay/spectator presentation. Every
    /// alive unit and building is reported as visible and PlayerId is -1.
    /// </summary>
    public MatchObservation ObserveSpectator()
    {
        var visible = new List<VisibleEntity>(_units.Count + _buildings.Count);
        foreach (var unit in _units)
        {
            if (unit.IsAlive)
            {
                visible.Add(new VisibleEntity(
                    unit.Id,
                    unit.TypeId,
                    unit.Body.Position,
                    IsBuilding: false,
                    unit.Hp,
                    unit.MaxHp,
                    unit.Shield,
                    unit.MaxShield));
            }
        }

        foreach (var building in _buildings)
        {
            if (building.IsAlive)
            {
                visible.Add(new VisibleEntity(
                    building.Id,
                    building.TypeId,
                    building.Position,
                    IsBuilding: true,
                    building.Hp,
                    building.MaxHp));
            }
        }

        visible.Sort((left, right) => left.EntityId.CompareTo(right.EntityId));
        var nodes = new List<ObservedNode>(_nodes.Count);
        foreach (var node in _nodes)
        {
            nodes.Add(new ObservedNode(node.Id, node.Kind, node.Position, node.Remaining, HasOwnHearthtap: false));
        }

        return new MatchObservation(
            -1,
            Tick,
            new MatchEconomyObservation(0, 0, 0, 0),
            Array.Empty<ObservedUnit>(),
            Array.Empty<ObservedBuilding>(),
            nodes,
            visible,
            StoryObservation: StoryObservation,
            Difficulty: _campaignDifficulty);
    }

    public IReadOnlyList<VisibleEntity> GetVisibleEnemies(int playerId)
    {
        if (!_playerById.ContainsKey(playerId))
        {
            throw new ArgumentOutOfRangeException(nameof(playerId), "Unknown player id.");
        }

        var visible = new List<VisibleEntity>();
        foreach (var unit in _units)
        {
            if (unit.IsAlive && ArePlayersHostile(playerId, unit.OwnerId) &&
                IsUnitVisibleTo(playerId, unit))
            {
                visible.Add(new VisibleEntity(
                    unit.Id,
                    unit.TypeId,
                    unit.Body.Position,
                    IsBuilding: false,
                    unit.Hp,
                    unit.MaxHp,
                    unit.Shield,
                    unit.MaxShield));
            }
        }

        foreach (var building in _buildings)
        {
            if (building.IsAlive && ArePlayersHostile(playerId, building.OwnerId) &&
                IsPositionVisibleTo(playerId, building.Position))
            {
                visible.Add(new VisibleEntity(
                    building.Id,
                    building.TypeId,
                    building.Position,
                    IsBuilding: true,
                    building.Hp,
                    building.MaxHp));
            }
        }

        return visible.OrderBy(entity => entity.EntityId).ToArray();
    }

    public string DeterminismHash()
    {
        var hasher = new StateHasher();
        hasher.AddInt(Tick);
        hasher.AddInt((int)Outcome);
        hasher.AddInt(WinnerId ?? -1);
        hasher.AddInt(WinnerTeamId ?? -1);
        hasher.AddInt(_nextEntityId);

        foreach (var player in _players)
        {
            hasher.AddInt(player.Id);
            hasher.AddString(player.RaceId);
            hasher.AddInt(player.StartSlot);
            hasher.AddInt(player.TeamId);
            hasher.AddInt(player.Loam);
            hasher.AddInt(player.Lumen);
            hasher.AddBool(player.IsEliminated);
            hasher.AddInt(player.UnitsTrained);
            hasher.AddInt(player.UnitsLost);
            hasher.AddInt(player.BuildingsCompleted);
            hasher.AddInt(player.BuildingsLost);
            hasher.AddInt(player.LoamGathered);
            hasher.AddInt(player.LumenGathered);
            hasher.AddString(player.EdictId ?? string.Empty);
            hasher.AddInt(player.EdictCooldownTicks);
            hasher.AddInt(player.CallBannersCooldownTicks);
            hasher.AddInt(player.CensusCooldownTicks);
            hasher.AddInt(player.SurveyCooldownTicks);
            hasher.AddInt(player.Biomass);
            hasher.AddInt(player.BiomassTrickleTimer);
            hasher.AddInt(player.SeedCharges);
            hasher.AddInt(player.SeedChargeTimer);
            hasher.AddString(player.SuccessionBiomeId ?? string.Empty);
            hasher.AddString(player.PendingSuccessionBiomeId ?? string.Empty);
            hasher.AddInt(player.SuccessionTransitionTicks);
            hasher.AddInt(player.TestimonyEarthans);
            hasher.AddInt(player.TestimonyChoir);
            hasher.AddInt(player.TestimonyUnwritten);
            hasher.AddBool(player.PerspectiveEarthans);
            hasher.AddBool(player.PerspectiveChoir);
            hasher.AddBool(player.PerspectiveUnwritten);
            hasher.AddInt(player.WarpCooldownTicks);
            hasher.AddInt(player.Insight);
            hasher.AddInt(player.InsightTrickleTimer);
            hasher.AddInt(player.ExplorationProgress);
            hasher.AddInt(player.AdvanceLockTicks);
            hasher.AddInt(player.RevisionCooldownTicks);
            if (_revisionHistory.TryGetValue(player.Id, out var history))
            {
                hasher.AddInt(history.Count);
                foreach (var frame in history)
                {
                    hasher.AddInt(frame.Tick);
                    hasher.AddInt(frame.Units.Length);
                    foreach (var state in frame.Units)
                    {
                        hasher.AddInt(state.UnitId);
                        hasher.AddFloat(state.Position.X);
                        hasher.AddFloat(state.Position.Y);
                        hasher.AddInt(state.Hp);
                        hasher.AddInt(state.Shield);
                    }
                }
            }
            else
            {
                hasher.AddInt(-1);
            }
            var seenEnemyIds = player.SeenEnemyIds.OrderBy(id => id).ToArray();
            hasher.AddInt(seenEnemyIds.Length);
            foreach (var seenId in seenEnemyIds)
            {
                hasher.AddInt(seenId);
            }

            if (player.RaceId == "unwritten" && _exploredByPlayer.TryGetValue(player.Id, out var explored))
            {
                hasher.AddInt(explored.Length);
                for (var i = 0; i < explored.Length; i++)
                {
                    if (explored[i])
                    {
                        hasher.AddInt(i);
                    }
                }
            }

            var integratedTypes = player.IntegratedUnitTypes.OrderBy(id => id, StringComparer.Ordinal).ToArray();
            hasher.AddInt(integratedTypes.Length);
            foreach (var integratedType in integratedTypes)
            {
                hasher.AddString(integratedType);
            }
            var upgrades = player.Upgrades.OrderBy(id => id, StringComparer.Ordinal).ToArray();
            hasher.AddInt(upgrades.Length);
            foreach (var upgradeId in upgrades)
            {
                hasher.AddString(upgradeId);
            }
        }

        foreach (var node in _nodes)
        {
            hasher.AddInt(node.Id);
            hasher.AddInt((int)node.Kind);
            hasher.AddFloat(node.Position.X);
            hasher.AddFloat(node.Position.Y);
            hasher.AddInt(node.Remaining);
            hasher.AddInt(node.ExtractorBuildingId ?? -1);
        }

        foreach (var building in _buildings)
        {
            hasher.AddInt(building.Id);
            hasher.AddInt(building.OwnerId);
            hasher.AddString(building.TypeId);
            hasher.AddFloat(building.Position.X);
            hasher.AddFloat(building.Position.Y);
            hasher.AddInt(building.Hp);
            hasher.AddBool(building.IsAlive);
            hasher.AddBool(building.IsComplete);
            hasher.AddBool(building.IsRelocating);
            hasher.AddFloat(building.RelocationTarget?.X ?? 0f);
            hasher.AddFloat(building.RelocationTarget?.Y ?? 0f);
            hasher.AddInt(building.RelocationIndex);
            hasher.AddInt(building.RelocationWaypoints.Count);
            hasher.AddInt(building.BuildProgressTicks);
            hasher.AddInt(building.BoundNodeId ?? -1);
            hasher.AddBool(building.RallyPoint.HasValue);
            hasher.AddFloat(building.RallyPoint?.X ?? 0f);
            hasher.AddFloat(building.RallyPoint?.Y ?? 0f);
            hasher.AddString(building.AddonId ?? string.Empty);
            hasher.AddBool(building.AddonComplete);
            hasher.AddInt(building.AddonProgressTicks);
            hasher.AddInt(building.AddonWorkAccumulator);
            hasher.AddInt((int)building.ConstructionMode);
            hasher.AddInt(building.InitChannelTicksRemaining);
            hasher.AddInt(building.ActiveAssistWorkers);
            hasher.AddInt(building.AssistWorkAccumulator);
            hasher.AddBool(building.ForagerConsumed);
            hasher.AddBool(building.IsPowerStalled);
            hasher.AddInt(building.DraftingEchoHp);
            hasher.AddInt(building.AssignedWorkerId ?? -1);
            hasher.AddInt(building.Queue.Count);
            foreach (var entry in building.Queue)
            {
                hasher.AddString(entry.UnitTypeId);
                hasher.AddInt(entry.RemainingTicks);
            }

            hasher.AddInt(building.ResearchQueue.Count);
            foreach (var entry in building.ResearchQueue)
            {
                hasher.AddString(entry.UpgradeId);
                hasher.AddInt(entry.RemainingTicks);
            }
        }

        hasher.AddInt(_advanceRecords.Count);
        foreach (var record in _advanceRecords.OrderBy(record => record.Id))
        {
            hasher.AddInt(record.Id);
            hasher.AddInt(record.OwnerId);
            hasher.AddInt((int)record.Kind);
            hasher.AddInt(record.TargetBuildingId);
            hasher.AddInt(record.SpecificUnitId ?? -1);
            hasher.AddString(record.AssetId);
            hasher.AddInt(record.LoamDebt);
            hasher.AddInt(record.LumenDebt);
            hasher.AddInt(record.DueTick);
        }

        hasher.AddInt(_canopyClearZones.Count);
        foreach (var zone in _canopyClearZones)
        {
            hasher.AddInt(zone.Id);
            hasher.AddInt(zone.SourcePlayerId);
            hasher.AddFloat(zone.Position.X);
            hasher.AddFloat(zone.Position.Y);
            hasher.AddFloat(zone.Radius);
            hasher.AddInt(zone.RemainingTicks);
        }

        hasher.AddInt(_remains.Count);
        foreach (var remains in _remains)
        {
            hasher.AddInt(remains.Id);
            hasher.AddFloat(remains.Position.X);
            hasher.AddFloat(remains.Position.Y);
            hasher.AddInt(remains.Remaining);
            hasher.AddInt(remains.ExpiresAtTick);
        }

        hasher.AddInt(_scans.Count);
        foreach (var scan in _scans)
        {
            hasher.AddInt(scan.OwnerId);
            hasher.AddFloat(scan.Position.X);
            hasher.AddFloat(scan.Position.Y);
            hasher.AddFloat(scan.Radius);
            hasher.AddInt(scan.RemainingTicks);
        }

        foreach (var standard in _standards)
        {
            hasher.AddInt(standard.Id);
            hasher.AddInt(standard.OwnerId);
            hasher.AddInt(standard.SourceUnitId);
            hasher.AddFloat(standard.Position.X);
            hasher.AddFloat(standard.Position.Y);
            hasher.AddInt(standard.Hp);
            hasher.AddInt(standard.MaxHp);
            hasher.AddFloat(standard.AuraRadius);
            hasher.AddBool(standard.IsAlive);
        }

        hasher.AddInt(_watchtowers.Count);
        foreach (var tower in _watchtowers)
        {
            hasher.AddString(tower.Id);
            hasher.AddFloat(tower.Position.X);
            hasher.AddFloat(tower.Position.Y);
            hasher.AddFloat((float)tower.Vision);
            hasher.AddFloat(tower.CaptureRadius);
            hasher.AddInt(tower.ControllingTeamId ?? -1);
            hasher.AddBool(tower.IsContested);
        }

        hasher.AddInt(_destructibles.Count);
        foreach (var destructible in _destructibles)
        {
            hasher.AddInt(destructible.Id);
            hasher.AddString(destructible.DefinitionId);
            hasher.AddFloat(destructible.Position.X);
            hasher.AddFloat(destructible.Position.Y);
            hasher.AddFloat(destructible.Radius);
            hasher.AddInt(destructible.Hp);
            hasher.AddInt(destructible.MaxHp);
            hasher.AddBool(destructible.IsAlive);
        }

        hasher.AddInt(_processionFields.Count);
        foreach (var field in _processionFields)
        {
            hasher.AddInt(field.Id);
            hasher.AddInt(field.OwnerId);
            hasher.AddInt(field.SourceUnitId);
            hasher.AddFloat(field.Position.X);
            hasher.AddFloat(field.Position.Y);
            hasher.AddFloat(field.Radius);
            hasher.AddInt(field.InitialDurationTicks);
            hasher.AddInt(field.RemainingTicks);
        }

        foreach (var projectile in _projectiles)
        {
            hasher.AddInt(projectile.Id);
            hasher.AddInt(projectile.OwnerId);
            hasher.AddInt(projectile.SourceUnitId);
            hasher.AddInt(projectile.TargetEntityId);
            hasher.AddFloat(projectile.Position.X);
            hasher.AddFloat(projectile.Position.Y);
            hasher.AddInt(projectile.RemainingTicks);
            hasher.AddBool(projectile.IsAlive);
        }

        foreach (var unit in _units)
        {
            hasher.AddInt(unit.Id);
            hasher.AddInt(unit.OwnerId);
            hasher.AddString(unit.TypeId);
            hasher.AddFloat(unit.Body.Position.X);
            hasher.AddFloat(unit.Body.Position.Y);
            hasher.AddInt(unit.Hp);
            hasher.AddInt(unit.MaxHp);
            hasher.AddInt(unit.Shield);
            hasher.AddInt(unit.LastDamagedTick);
            hasher.AddInt(unit.LastCombatTick);
            hasher.AddInt(unit.AbilityCooldowns.Count);
            foreach (var pair in unit.AbilityCooldowns.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                hasher.AddString(pair.Key);
                hasher.AddInt(pair.Value);
            }
            hasher.AddFloat(unit.Body.SpeedMultiplier);
            hasher.AddInt(unit.ActiveStatuses.Count);
            foreach (var status in unit.ActiveStatuses.OrderBy(status => status.Definition.Id, StringComparer.Ordinal))
            {
                hasher.AddString(status.Definition.Id);
                hasher.AddInt(status.SourceOwnerId);
                hasher.AddInt(status.RemainingTicks);
            }
            hasher.AddBool(unit.IsAlive);
            hasher.AddBool(unit.ConsumedSilently);
            hasher.AddInt((int)unit.Order);
            hasher.AddInt(unit.GatherTargetNodeId ?? -1);
            hasher.AddInt((int)unit.GatherPhase);
            hasher.AddInt(unit.CarriedKind is null ? -1 : (int)unit.CarriedKind.Value);
            hasher.AddInt(unit.CarriedAmount);
            hasher.AddInt(unit.HarvestProgressTicks);
            hasher.AddInt(unit.BuildBuildingId ?? -1);
            hasher.AddInt(unit.AttackTargetId ?? -1);
            hasher.AddBool(unit.HasAttackMoveGoal);
            hasher.AddFloat(unit.AttackMoveGoal.X);
            hasher.AddFloat(unit.AttackMoveGoal.Y);
            hasher.AddString(unit.MorphId ?? string.Empty);
            hasher.AddInt(unit.MorphRemainingTicks);
            hasher.AddBool(unit.IsCarried);
            hasher.AddInt(unit.StandardCooldownTicks);
            hasher.AddInt(unit.ExpiresAtTick ?? -1);
            hasher.AddBool(unit.IsWilling);
            hasher.AddBool(unit.DecoyAvailable);
            hasher.AddBool(unit.IsEcho);
            hasher.AddInt(unit.EchoUnitId ?? -1);
            hasher.AddInt(unit.EchoOfUnitId ?? -1);
            hasher.AddInt(unit.EchoReformTicks);
            hasher.AddInt(unit.TransposeCooldownTicks);
            hasher.AddInt((int)unit.Reading);
            hasher.AddInt(unit.ReadingSwapCooldownTicks);
            hasher.AddInt(unit.IntegrationTargetId ?? -1);
            hasher.AddInt(unit.IntegrationRemainingTicks);
            hasher.AddString(unit.ChannelAbilityId ?? string.Empty);
            hasher.AddInt(unit.ChannelTicksRemaining);
            hasher.AddInt(unit.ChannelTotalTicks);
            hasher.AddInt(unit.ChannelStartedTick);
            hasher.AddInt(unit.ChannelTargetEntityId);
            hasher.AddInt(unit.ChannelDamageBaselineTick);
            hasher.AddInt(unit.CargoUnits.Count);
            foreach (var cargo in unit.CargoUnits.OrderBy(cargo => cargo.Id))
            {
                hasher.AddInt(cargo.Id);
                hasher.AddString(cargo.TypeId);
                hasher.AddInt(cargo.Hp);
                hasher.AddInt(cargo.Shield);
            }
            hasher.AddBool(unit.HasPatrolRoute);
            hasher.AddFloat(unit.PatrolOrigin.X);
            hasher.AddFloat(unit.PatrolOrigin.Y);
            hasher.AddFloat(unit.PatrolTarget.X);
            hasher.AddFloat(unit.PatrolTarget.Y);
            hasher.AddBool(unit.PatrolHeadingToTarget);
            hasher.AddInt(unit.CooldownTicks);
            hasher.AddInt(unit.RepathTicks);
            hasher.AddBool(unit.HasPathTarget);
            hasher.AddFloat(unit.PathTarget.X);
            hasher.AddFloat(unit.PathTarget.Y);
            hasher.AddBool(unit.Body.HasWaypoints);
            var remaining = unit.Body.RemainingWaypoints;
            hasher.AddInt(remaining.Count);
            foreach (var waypoint in remaining)
            {
                hasher.AddFloat(waypoint.X);
                hasher.AddFloat(waypoint.Y);
            }

            hasher.AddBool(unit.Body.HasHoldPosition);
            if (unit.Body.HasHoldPosition)
            {
                hasher.AddFloat(unit.Body.HoldPosition.X);
                hasher.AddFloat(unit.Body.HoldPosition.Y);
            }
        }

        if (HasScriptedState)
        {
            hasher.AddInt(_triggerRuntime?.ExecutionLog.Count ?? 0);
            if (_triggerRuntime is not null)
            {
                foreach (var entry in _triggerRuntime.ExecutionLog)
                {
                    hasher.AddInt(entry.Tick);
                    hasher.AddString(entry.TriggerId);
                    hasher.AddInt(entry.TasksExecuted.Count);
                }

                var states = _triggerRuntime.States.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
                hasher.AddInt(states.Length);
                foreach (var pair in states)
                {
                    hasher.AddString(pair.Key);
                    hasher.AddBool(pair.Value.Enabled);
                    hasher.AddInt(pair.Value.ExecutionCount);
                    hasher.AddInt(pair.Value.LastExecutedTick);
                    hasher.AddInt(pair.Value.CooldownUntilTick);
                }

                var variables = _triggerRuntime.Variables.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
                hasher.AddInt(variables.Length);
                foreach (var pair in variables)
                {
                    hasher.AddString(pair.Key);
                    hasher.AddInt(pair.Value);
                }

                hasher.AddInt(_triggerRuntime.ActiveReveals.Count);
                foreach (var reveal in _triggerRuntime.ActiveReveals)
                {
                    hasher.AddInt(reveal.TeamId);
                    hasher.AddFloat(reveal.Position.X);
                    hasher.AddFloat(reveal.Position.Y);
                    hasher.AddFloat(reveal.Radius);
                    hasher.AddInt(reveal.RemainingTicks);
                }
            }

            foreach (var unit in _units)
            {
                hasher.AddInt(unit.Id);
                hasher.AddString(unit.Tag ?? string.Empty);
                hasher.AddInt(unit.ScriptedOrderLockUntilTick);
            }

            foreach (var building in _buildings)
            {
                hasher.AddInt(building.Id);
                hasher.AddString(building.Tag ?? string.Empty);
            }
        }

        if (HasActiveStoryOrWorldState)
        {
            hasher.AddString(_storyDirector.DeterminismHash());
            hasher.AddString(_objectiveTracker?.DeterminismHash() ?? string.Empty);
            hasher.AddString(_dynamicWorld.DeterminismHash());
            hasher.AddString(_doctrineModifiers?.DeterministicHash() ?? string.Empty);
            if (_activeTrials is not null && !_activeTrials.IsEmpty)
            {
                hasher.AddString("trials");
                hasher.AddString(_activeTrials.DeterministicHash());
            }

            hasher.AddInt((int)_campaignDifficulty);
            hasher.AddInt(_deadUnitHistory.Count);
            foreach (var dead in _deadUnitHistory)
            {
                hasher.AddInt(dead.UnitId);
                hasher.AddInt(dead.OwnerId);
                hasher.AddString(dead.TypeId);
                hasher.AddString(dead.Tag ?? string.Empty);
                hasher.AddString(dead.AuthoredId ?? string.Empty);
            }
        }

        return hasher.Finish();
    }

    /// <summary>
    /// True when the scenario carries trigger/area/pre-placed/scripted state. The
    /// scripted hash section is only appended in that case so existing replays keep
    /// their exact <see cref="DeterminismHash"/>.
    /// </summary>
    private bool HasScriptedState =>
        _scenario.Triggers.Count > 0 ||
        _scenario.Areas.Count > 0 ||
        _scenario.PreplacedUnits.Count > 0 ||
        _scenario.PreplacedBuildings.Count > 0 ||
        _units.Any(unit => !string.IsNullOrEmpty(unit.Tag) || unit.ScriptedOrderLockUntilTick != 0) ||
        _buildings.Any(building => !string.IsNullOrEmpty(building.Tag));

    private sealed class StateHasher
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong _hash = Offset;

        public void AddInt(int value)
        {
            _hash ^= (uint)value;
            _hash *= Prime;
        }

        public void AddBool(bool value) => AddInt(value ? 1 : 0);

        public void AddFloat(float value) => AddInt(BitConverter.SingleToInt32Bits(value));

        public void AddString(string value)
        {
            foreach (var character in value)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        public string Finish() => _hash.ToString("x16");
    }
}
