using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed partial class MatchSimulation
{
    private void ApplyCommands()
    {
        var commands = new List<PlayerCommand>();
        while (_commands.TryDequeue(out var command))
        {
            if (command is not null)
            {
                commands.Add(command);
            }
        }

        // Commands submitted in the same tick were chosen from the same observation.
        // Snapshot which attack targets were visible before any queued command can
        // transpose/reposition a scout, so a valid same-tick AttackCommand is not
        // rejected merely because an earlier command changed vision.
        HashSet<(int PlayerId, int TargetId)>? visibleAttackTargets = null;
        foreach (var command in commands)
        {
            if (command is AttackCommand attack &&
                (visibleAttackTargets is null || !visibleAttackTargets.Contains((attack.PlayerId, attack.TargetId))) &&
                IsEntityVisibleTo(attack.PlayerId, attack.TargetId))
            {
                visibleAttackTargets ??= new HashSet<(int, int)>();
                visibleAttackTargets.Add((attack.PlayerId, attack.TargetId));
            }
        }

        foreach (var command in commands)
        {
            var priorDetail = LastRejectedCommandDetail;
            LastRejectedCommandDetail = null;
            var wasVisibleAtTickStart = command is AttackCommand attack &&
                visibleAttackTargets is not null &&
                visibleAttackTargets.Contains((attack.PlayerId, attack.TargetId));
            if (ApplyCommand(command, wasVisibleAtTickStart))
            {
                AcceptedCommands++;
                if (_playerById.TryGetValue(command.PlayerId, out var acceptedPlayer))
                {
                    acceptedPlayer.CommandsAccepted++;
                }

                LastRejectedCommandDetail = priorDetail;
            }
            else
            {
                RejectedCommands++;
                if (_playerById.TryGetValue(command.PlayerId, out var rejectedPlayer))
                {
                    rejectedPlayer.CommandsRejected++;
                }

                LastRejectedCommand = command;
                LastRejectedCommandTick = Tick;
            }
        }
    }

    private bool ApplyCommand(PlayerCommand command, bool attackTargetVisibleAtTickStart = false)
    {
        if (_storyDirector.IsInputLocked &&
            command is not (AdvanceStoryCommand or SkipStorySequenceCommand or ChooseStoryOptionCommand))
        {
            LastRejectedCommandDetail = "input locked";
            return false;
        }

        return command switch
        {
            AdvanceStoryCommand advanceStory => ApplyAdvanceStory(advanceStory),
            SkipStorySequenceCommand skipStory => ApplySkipStorySequence(skipStory),
            ChooseStoryOptionCommand chooseStory => ApplyChooseStoryOption(chooseStory),
            MoveUnitsCommand move => ApplyMove(move),
            StopUnitsCommand stop => ApplyStop(stop),
            HoldUnitsCommand hold => ApplyHold(hold),
            PatrolUnitsCommand patrol => ApplyPatrol(patrol),
            RallyPointCommand rally => ApplyRally(rally),
            GatherCommand gather => ApplyGather(gather),
            BuildCommand build => ApplyBuild(build),
            ResumeBuildCommand resumeBuild => ApplyResumeBuild(resumeBuild),
            TrainUnitCommand train => ApplyTrain(train),
            AttackCommand attack => ApplyAttack(attack, attackTargetVisibleAtTickStart),
            AttackMoveCommand attackMove => ApplyAttackMove(attackMove),
            ResearchUpgradeCommand research => ApplyResearch(research),
            CastAbilityCommand cast => ApplyCastAbility(cast),
            MorphUnitCommand morph => ApplyMorph(morph),
            LoadTransportCommand load => ApplyLoad(load),
            UnloadTransportCommand unload => ApplyUnload(unload),
            CancelTrainingCommand cancelTraining => ApplyCancelTraining(cancelTraining),
            CancelBuildCommand cancelBuild => ApplyCancelBuild(cancelBuild),
            CancelResearchCommand cancelResearch => ApplyCancelResearch(cancelResearch),
            BuildAddonCommand addon => ApplyBuildAddon(addon),
            SetEdictCommand edict => ApplySetEdict(edict),
            CallBannersCommand banners => ApplyCallBanners(banners),
            PlantStandardCommand plant => ApplyPlantStandard(plant),
            DecampBuildingCommand decamp => ApplyDecamp(decamp),
            EncampBuildingCommand encamp => ApplyEncamp(encamp),
            CensusCommand census => ApplyCensus(census),
            SurveyCommand survey => ApplySurvey(survey),
            SetSuccessionCommand succession => ApplySetSuccession(succession),
            HatchBroodCommand hatch => ApplyHatchBrood(hatch),
            WarpInCommand warp => ApplyWarpIn(warp),
            IntegrateUnitCommand integrate => ApplyIntegrate(integrate),
            SandboxGrantCommand grant => ApplySandboxGrant(grant),
            TransposeEchoCommand transpose => ApplyTransposeEcho(transpose),
            ConsolidateEchoCommand consolidate => ApplyConsolidateEcho(consolidate),
            AdvanceCommand advance => ApplyAdvance(advance),
            SwapReadingCommand swapReading => ApplySwapReading(swapReading),
            RevisionCommand revision => ApplyRevision(revision),
            _ => false
        };
    }

    private bool ApplyAdvanceStory(AdvanceStoryCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!_storyDirector.TryAdvanceDialogue())
        {
            LastRejectedCommandDetail = "no active dialogue";
            return false;
        }

        return true;
    }

    private bool ApplySkipStorySequence(SkipStorySequenceCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!_storyDirector.TrySkipSequence(command.SequenceId, this))
        {
            LastRejectedCommandDetail = "sequence not skippable";
            return false;
        }

        return true;
    }

    private bool ApplyChooseStoryOption(ChooseStoryOptionCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!_storyDirector.TryChooseOption(command.OptionId))
        {
            LastRejectedCommandDetail = "invalid story option";
            return false;
        }

        return true;
    }

    private bool ApplyMove(MoveUnitsCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _) ||
            !TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units) ||
            !TryIssueGroupMove(units, command.Target))
        {
            return false;
        }

        foreach (var unit in units)
        {
            ClearActionState(unit, stopBody: false);
            unit.Order = UnitOrderKind.Move;
        }

        return true;
    }

    private bool ApplyStop(StopUnitsCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _) ||
            !TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units))
        {
            return false;
        }

        foreach (var unit in units)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Idle;
        }

        return true;
    }

    private bool ApplyTransposeEcho(TransposeEchoCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "unwritten" ||
            !_unitById.TryGetValue(command.UnitId, out var unit) ||
            !unit.IsAlive ||
            unit.OwnerId != player.Id ||
            unit.IsEcho ||
            unit.TransposeCooldownTicks > 0)
        {
            return false;
        }

        var echo = GetEcho(unit);
        if (echo is null)
        {
            return false;
        }

        var unitPosition = unit.Body.Position;
        var echoPosition = echo.Body.Position;
        unit.Body.Position = echoPosition;
        echo.Body.Position = unitPosition;
        unit.Body.Stop();
        echo.Body.Stop();
        unit.HasPathTarget = false;
        echo.HasPathTarget = false;
        unit.RepathTicks = 0;
        echo.RepathTicks = 0;
        unit.TransposeCooldownTicks = 120;
        return true;
    }

    private bool ApplyConsolidateEcho(ConsolidateEchoCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "unwritten" ||
            !_unitById.TryGetValue(command.UnitId, out var unit) ||
            !unit.IsAlive ||
            unit.OwnerId != player.Id ||
            unit.IsEcho)
        {
            return false;
        }

        var echo = GetEcho(unit);
        if (echo is null)
        {
            return false;
        }

        var heal = Math.Max(10, unit.MaxHp / 3);
        unit.Hp = Math.Min(unit.MaxHp, unit.Hp + heal);
        if (_catalog.StatusEffects.TryGetValue("unwritten.consolidated", out var consolidated))
        {
            ApplyStatusToUnit(unit, consolidated, player.Id);
        }

        RemoveUnitSilently(echo);
        unit.EchoUnitId = null;
        unit.EchoReformTicks = GetEchoReformTicks(player.Id);
        return true;
    }

    private bool ApplyAdvance(AdvanceCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "unwritten" ||
            player.AdvanceLockTicks > 0 ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.OwnerId != player.Id ||
            building.Definition.RaceId != "unwritten")
        {
            return false;
        }

        AdvanceAssetKind kind;
        int costLoam;
        int costLumen;
        string assetId;
        UnitDefinition? unitDefinition = null;
        Vec2? spawn = null;
        if (!building.IsComplete)
        {
            kind = AdvanceAssetKind.Building;
            costLoam = building.Definition.Loam;
            costLumen = building.Definition.Lumen;
            assetId = building.TypeId;
        }
        else if (building.ResearchQueue.Count > 0)
        {
            var entry = building.ResearchQueue[0];
            if (!_catalog.Upgrades.TryGetValue(entry.UpgradeId, out var upgrade))
            {
                return false;
            }

            kind = AdvanceAssetKind.Research;
            costLoam = upgrade.Loam;
            costLumen = upgrade.Lumen;
            assetId = upgrade.Id;
        }
        else if (building.Queue.Count > 0)
        {
            var entry = building.Queue[0];
            if (!_catalog.Units.TryGetValue(entry.UnitTypeId, out var definition) || definition.IsWorker)
            {
                return false;
            }

            spawn = FindSpawnPoint(building.Position, building.Radius, definition);
            if (spawn is null)
            {
                return false;
            }

            kind = AdvanceAssetKind.Unit;
            costLoam = definition.Loam;
            costLumen = definition.Lumen;
            assetId = definition.Id;
            unitDefinition = definition;
        }
        else
        {
            return false;
        }

        var surchargePercent = Math.Max(0, 25 - GetAdvanceSurchargeReductionPercent(player.Id));
        var loamDebt = (int)MathF.Ceiling(costLoam * surchargePercent / 100f);
        var lumenDebt = (int)MathF.Ceiling(costLumen * surchargePercent / 100f);
        if (loamDebt == 0 && lumenDebt == 0)
        {
            loamDebt = 1;
        }

        var currentDebt = GetAdvanceDebtLoam(player.Id) + GetAdvanceDebtLumen(player.Id);
        if (currentDebt + loamDebt + lumenDebt > GetMaxAdvanceDebt(player.Id))
        {
            return false;
        }

        int? specificUnitId = null;
        switch (kind)
        {
            case AdvanceAssetKind.Building:
                CompleteBuilding(building);
                break;
            case AdvanceAssetKind.Research:
                building.ResearchQueue.RemoveAt(0);
                player.AddUpgrade(assetId);
                break;
            case AdvanceAssetKind.Unit:
                building.Queue.RemoveAt(0);
                var spawned = SpawnUnit(player.Id, unitDefinition!, spawn!.Value, countAsTrained: true);
                specificUnitId = spawned.Id;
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
                break;
        }

        _advanceRecords.Add(new MatchAdvanceRecord(
            _nextEntityId++,
            player.Id,
            kind,
            building.Id,
            specificUnitId,
            assetId,
            loamDebt,
            lumenDebt,
            Tick + 1200));
        return true;
    }

    private bool ApplySwapReading(SwapReadingCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_unitById.TryGetValue(command.UnitId, out var unit) ||
            !CanSwapReading(player.Id, unit))
        {
            return false;
        }

        var next = unit.Reading == UnitReading.A ? UnitReading.B : UnitReading.A;
        unit.Reading = next;
        unit.ReadingSwapCooldownTicks = 20;
        var echo = GetEcho(unit);
        if (echo is not null)
        {
            echo.Reading = next;
        }

        return true;
    }

    private bool ApplyRevision(RevisionCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "unwritten" ||
            player.RevisionCooldownTicks > 0 ||
            player.Insight < RevisionInsightCost ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            !building.IsComplete ||
            building.OwnerId != player.Id ||
            building.TypeId != "unwritten.palimpsest_hall")
        {
            return false;
        }

        var rewound = RewindWithRevision(player, building);
        if (rewound == 0)
        {
            return false;
        }

        player.Insight -= RevisionInsightCost;
        player.RevisionCooldownTicks = RevisionCooldownTicks;
        return true;
    }

    private bool ApplySandboxGrant(SandboxGrantCommand command)
    {
        if (!IsSandbox || !TryGetActivePlayer(command.PlayerId, out var player))
        {
            return false;
        }

        player.Loam += command.Loam;
        player.Lumen += command.Lumen;
        return true;
    }

    private bool ApplyWarpIn(WarpInCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            return false;
        }

        if (!IsUnitRosterAllowed(player.Id, command.UnitTypeId))
        {
            LastRejectedCommandDetail = "Not available in this mission";
            return false;
        }

        if (player.RaceId != "rorgh" ||
            player.WarpCooldownTicks > 0 ||
            !_catalog.Units.TryGetValue(command.UnitTypeId, out var unitDefinition) ||
            unitDefinition.RaceId != "rorgh" ||
            !unitDefinition.Warpable ||
            player.Loam < unitDefinition.Loam ||
            player.Lumen < unitDefinition.Lumen ||
            GetSupplyUsed(player.Id) + unitDefinition.Supply > GetSupplyCap(player.Id) ||
            !IsInProcessionField(player.Id, command.Target) ||
            !_buildings.Any(building =>
                building.IsAlive &&
                building.IsComplete &&
                building.OwnerId == player.Id &&
                building.TypeId == "rorgh.procession_gate"))
        {
            return false;
        }

        var cell = GridGeometry.CellOf(command.Target);
        if (!_grid.InBounds(cell) ||
            !_grid.IsPassable(cell, unitDefinition.MovementClass, _table) ||
            IsMovementBlocked(cell, unitDefinition.MovementClass) ||
            !CrowdMover.CanOccupy(command.Target, _grid, _table, unitDefinition.MovementClass, unitDefinition.Radius))
        {
            return false;
        }

        player.Loam -= unitDefinition.Loam;
        player.Lumen -= unitDefinition.Lumen;
        player.WarpCooldownTicks = 40;
        SpawnUnit(player.Id, unitDefinition, command.Target, countAsTrained: true);
        return true;
    }

    private bool ApplyIntegrate(IntegrateUnitCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "rorgh" ||
            !_unitById.TryGetValue(command.CasterUnitId, out var caster) ||
            !caster.IsAlive ||
            caster.OwnerId != player.Id ||
            caster.TypeId is not ("rorgh.cantor" or "rorgh.shepherd") ||
            !_unitById.TryGetValue(command.TargetEntityId, out var target) ||
            !target.IsAlive ||
            target.OwnerId == player.Id ||
            !ArePlayersHostile(player.Id, target.OwnerId) ||
            !IsEntityVisibleTo(player.Id, target.Id) ||
            !IsIntegratableTarget(target) ||
            player.HasIntegratedType(target.TypeId) ||
            target.Hp * 100 > target.MaxHp * 35 ||
            !target.StatusEffects.Any(status => status.Definition.Id == "rorgh.welcomed") ||
            Vec2.Distance(caster.Body.Position, target.Body.Position) > 5.5f)
        {
            return false;
        }

        ClearActionState(caster, stopBody: true);
        caster.Order = UnitOrderKind.Integrate;
        caster.IntegrationTargetId = target.Id;
        caster.IntegrationRemainingTicks = 60;
        caster.IntegrationStartedTick = Tick;
        return true;
    }

    private bool ApplySetSuccession(SetSuccessionCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "choir" ||
            command.BiomeId is not ("bloom" or "mire" or "ember") ||
            player.SuccessionBiomeId == command.BiomeId ||
            player.PendingSuccessionBiomeId is not null ||
            player.Biomass < GetSuccessionCost(player.Id) ||
            !_buildings.Any(building =>
                building.IsAlive &&
                building.IsComplete &&
                building.OwnerId == player.Id &&
                building.TypeId == "choir.hearttree"))
        {
            return false;
        }

        player.Biomass -= GetSuccessionCost(player.Id);
        player.PendingSuccessionBiomeId = command.BiomeId;
        player.SuccessionTransitionTicks = GetSuccessionTransitionTicks(player.Id);
        return true;
    }

    private bool ApplyHatchBrood(HatchBroodCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "choir" ||
            player.SeedCharges <= 0 ||
            !_catalog.Units.TryGetValue(command.UnitTypeId, out var unitDefinition) ||
            unitDefinition.RaceId != "choir" ||
            !unitDefinition.Hatchable ||
            player.Loam < unitDefinition.Loam ||
            player.Lumen < unitDefinition.Lumen ||
            GetSupplyUsed(player.Id) + unitDefinition.Supply > GetSupplyCap(player.Id))
        {
            return false;
        }

        var hearthroot = _buildings
            .Where(building =>
                building.IsAlive &&
                building.IsComplete &&
                building.OwnerId == player.Id &&
                building.Definition.Role == BuildingRole.Headquarters)
            .OrderBy(building => building.Id)
            .FirstOrDefault();
        if (hearthroot is null)
        {
            return false;
        }

        var spawn = FindSpawnPoint(hearthroot.Position, hearthroot.Radius, unitDefinition);
        if (spawn is null)
        {
            return false;
        }

        player.Loam -= unitDefinition.Loam;
        player.Lumen -= unitDefinition.Lumen;
        player.SeedCharges--;
        SpawnUnit(player.Id, unitDefinition, spawn.Value, countAsTrained: true);
        return true;
    }

    private bool ApplyCensus(CensusCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "earthans" ||
            player.CensusCooldownTicks > 0 ||
            player.Loam < 50)
        {
            return false;
        }

        var hq = _buildings.FirstOrDefault(building =>
            building.IsAlive &&
            building.IsComplete &&
            building.OwnerId == player.Id &&
            building.Definition.Role == BuildingRole.Headquarters);
        if (hq is null)
        {
            return false;
        }

        var workerDefinition = _catalog.GetUnit(_catalog.GetRace("earthans").WorkerUnitId);
        if (GetSupplyUsed(player.Id) + workerDefinition.Supply > GetSupplyCap(player.Id))
        {
            return false;
        }

        var spawn = FindSpawnPoint(hq.Position, hq.Radius, workerDefinition);
        if (spawn is null)
        {
            return false;
        }

        player.Loam -= 50;
        player.CensusCooldownTicks = Math.Max(20, 800 - GetCensusSurveyCooldownReductionTicks(player.Id));
        var worker = SpawnUnit(player.Id, workerDefinition, spawn.Value, countAsTrained: false);
        worker.ExpiresAtTick = Tick + 500;
        return true;
    }

    private bool ApplySurvey(SurveyCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "earthans" ||
            player.SurveyCooldownTicks > 0 ||
            !_grid.InBounds(GridGeometry.CellOf(command.Target)) ||
            !_buildings.Any(building =>
                building.IsAlive &&
                building.IsComplete &&
                building.OwnerId == player.Id &&
                building.Definition.Role == BuildingRole.Headquarters))
        {
            return false;
        }

        player.SurveyCooldownTicks = Math.Max(20, 400 - GetCensusSurveyCooldownReductionTicks(player.Id));
        _scans.Add(new MatchScan(player.Id, command.Target, 6f, 100));
        return true;
    }

    private bool ApplyDecamp(DecampBuildingCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            !building.IsComplete ||
            building.IsRelocating ||
            building.OwnerId != player.Id ||
            !building.Definition.CanDecamp ||
            building.Queue.Count > 0 ||
            building.ResearchQueue.Count > 0 ||
            (building.AddonId is not null && !building.AddonComplete) ||
            Vec2.DistanceSquared(building.Position, command.Target) < 0.04f ||
            !CanPlaceBuilding(building.Definition, command.Target, null, building))
        {
            return false;
        }

        var start = GridGeometry.CellOf(building.Position);
        var goal = GridGeometry.CellOf(command.Target);
        var ownCells = ComputeFootprintCells(building.Position, building.Radius).ToHashSet();
        var path = GridPathfinder.FindPath(
            _grid,
            _table,
            start,
            goal,
            MovementClass.Terrestrial,
            cell => _blockedCells.Contains(cell) && !ownCells.Contains(cell));
        if (path is null)
        {
            return false;
        }

        building.RelocationWaypoints.Clear();
        for (var i = 1; i < path.Positions.Count; i++)
        {
            building.RelocationWaypoints.Add(GridGeometry.CellCenter(path.Positions[i]));
        }

        if (building.RelocationWaypoints.Count == 0 ||
            Vec2.DistanceSquared(building.RelocationWaypoints[^1], command.Target) > 1e-6f)
        {
            building.RelocationWaypoints.Add(command.Target);
        }

        building.RelocationIndex = 0;
        building.RelocationTarget = command.Target;
        building.IsRelocating = true;
        return true;
    }

    private bool ApplyEncamp(EncampBuildingCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            !building.IsRelocating ||
            building.OwnerId != player.Id ||
            !CanPlaceBuilding(building.Definition, building.Position, null, building))
        {
            return false;
        }

        building.IsRelocating = false;
        building.RelocationTarget = null;
        building.RelocationWaypoints.Clear();
        building.RelocationIndex = 0;
        return true;
    }

    private bool ApplyPlantStandard(PlantStandardCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_unitById.TryGetValue(command.UnitId, out var unit) ||
            !unit.IsAlive ||
            unit.OwnerId != player.Id ||
            unit.TypeId != "earthans.banner_guard" ||
            unit.IsCarried ||
            unit.StandardCooldownTicks > 0 ||
            _standards.Any(standard => standard.IsAlive && standard.SourceUnitId == unit.Id))
        {
            return false;
        }

        unit.StandardCooldownTicks = 400;
        var maxHp = 150 + GetStandardHpBonus(player.Id);
        var auraRadius = 4f + GetStandardAuraRadiusBonus(player.Id);
        if (_doctrineModifiers is not null && IsDoctrineBeneficiary(player.Id))
        {
            maxHp = Math.Max(1, (int)MathF.Round(maxHp * GetDoctrineModifier("standard_hp_multiplier", 1f)));
            auraRadius *= GetDoctrineModifier("standard_aura_radius_multiplier", 1f);
        }
        var standard = new MatchStandard(
            _nextEntityId++,
            player.Id,
            unit.Id,
            unit.Body.Position,
            maxHp,
            auraRadius);
        _standards.Add(standard);
        _standardById.Add(standard.Id, standard);
        return true;
    }

    private bool ApplySetEdict(SetEdictCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "earthans" ||
            command.EdictId is not ("mountain" or "river" or "hearth") ||
            player.EdictId == command.EdictId ||
            player.EdictCooldownTicks > 0 ||
            !_buildings.Any(building =>
                building.IsAlive &&
                building.IsComplete &&
                building.OwnerId == player.Id &&
                building.Definition.Role == BuildingRole.Headquarters))
        {
            return false;
        }

        player.EdictId = command.EdictId;
        player.EdictCooldownTicks = Math.Max(20, 200 - GetEdictCooldownReductionTicks(player.Id));
        return true;
    }

    private bool ApplyCallBanners(CallBannersCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            player.RaceId != "earthans" ||
            player.CallBannersCooldownTicks > 0 ||
            !_buildings.Any(building =>
                building.IsAlive &&
                building.IsComplete &&
                building.OwnerId == player.Id &&
                building.Definition.Role == BuildingRole.Headquarters))
        {
            return false;
        }

        var workers = _units
            .Where(unit => unit.IsAlive && unit.OwnerId == player.Id && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .Take(8)
            .ToArray();
        if (workers.Length == 0)
        {
            return false;
        }

        var militia = _catalog.GetStatusEffect("earthans.militia");
        foreach (var worker in workers)
        {
            ApplyStatusToUnit(worker, militia, player.Id);
        }

        player.CallBannersCooldownTicks = 1200;
        return true;
    }

    private bool ApplyBuildAddon(BuildAddonCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            return false;
        }

        if (!IsAddonRosterAllowed(player.Id, command.AddonId))
        {
            LastRejectedCommandDetail = "Not available in this mission";
            return false;
        }

        if (!_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            !building.IsComplete ||
            building.IsRelocating ||
            building.OwnerId != player.Id ||
            building.AddonId is not null ||
            !_catalog.Addons.TryGetValue(command.AddonId, out var addon) ||
            addon.RaceId != player.RaceId ||
            addon.AttachesToBuildingId != building.TypeId ||
            !building.Definition.Addons.Contains(addon.Id, StringComparer.Ordinal) ||
            player.Loam < addon.Loam ||
            player.Lumen < addon.Lumen)
        {
            return false;
        }

        player.Loam -= addon.Loam;
        player.Lumen -= addon.Lumen;
        building.AddonId = addon.Id;
        building.AddonComplete = false;
        building.AddonProgressTicks = 0;
        building.AddonWorkAccumulator = 0;
        return true;
    }

    private bool ApplyMorph(MorphUnitCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            return false;
        }

        if (_catalog.Morphs.TryGetValue(command.MorphId, out var rosterMorph) &&
            !IsMorphRosterAllowed(player.Id, rosterMorph))
        {
            LastRejectedCommandDetail = "Not available in this mission";
            return false;
        }

        if (!_unitById.TryGetValue(command.UnitId, out var unit) ||
            !unit.IsAlive ||
            unit.OwnerId != player.Id ||
            unit.Order == UnitOrderKind.Morph ||
            !_catalog.Morphs.TryGetValue(command.MorphId, out var morph) ||
            morph.RaceId != player.RaceId ||
            morph.FromUnitId != unit.TypeId ||
            (morph.RequiresUpgradeId is not null && !player.HasUpgrade(morph.RequiresUpgradeId)) ||
            player.Loam < morph.Loam ||
            player.Lumen < morph.Lumen)
        {
            return false;
        }

        player.Loam -= morph.Loam;
        player.Lumen -= morph.Lumen;
        ClearActionState(unit, stopBody: true);
        unit.Order = UnitOrderKind.Morph;
        unit.MorphId = morph.Id;
        unit.MorphRemainingTicks = morph.MorphTicks;
        return true;
    }

    private bool ApplyLoad(LoadTransportCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_unitById.TryGetValue(command.TransportUnitId, out var transport) ||
            !transport.IsAlive ||
            transport.OwnerId != player.Id ||
            transport.Definition.TransportCapacity <= 0)
        {
            return false;
        }

        var passengers = new List<MatchUnit>(command.PassengerUnitIds.Count);
        var requiredCapacity = transport.CargoUsedCapacity;
        foreach (var id in command.PassengerUnitIds)
        {
            if (!_unitById.TryGetValue(id, out var passenger) ||
                !passenger.IsAlive ||
                passenger.OwnerId != player.Id ||
                passenger.Definition.TransportCapacity > 0 ||
                !passengers.All(existing => existing.Id != id) ||
                Vec2.Distance(transport.Body.Position, passenger.Body.Position) >
                6f + transport.Definition.Radius + passenger.Definition.Radius)
            {
                return false;
            }

            requiredCapacity += Math.Max(1, passenger.Definition.Supply);
            passengers.Add(passenger);
        }

        if (requiredCapacity > Math.Max(1, transport.Definition.TransportCapacity))
        {
            return false;
        }

        foreach (var passenger in passengers)
        {
            ClearActionState(passenger, stopBody: true);
            passenger.IsCarried = true;
            _units.Remove(passenger);
            _unitById.Remove(passenger.Id);
            transport.CargoUnits.Add(passenger);
        }

        return passengers.Count > 0;
    }

    private bool ApplyUnload(UnloadTransportCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_unitById.TryGetValue(command.TransportUnitId, out var transport) ||
            !transport.IsAlive ||
            transport.OwnerId != player.Id ||
            transport.CargoUnits.Count == 0)
        {
            return false;
        }

        var unloaded = 0;
        foreach (var passenger in transport.CargoUnits.ToArray())
        {
            var spawn = FindSpawnPoint(transport.Body.Position, transport.Definition.Radius + 0.15f, passenger.Definition);
            if (spawn is null)
            {
                continue;
            }

            passenger.Body = new UnitBody(
                passenger.Id,
                spawn.Value,
                passenger.Definition.Radius,
                passenger.Definition.Mass,
                passenger.Definition.Speed,
                passenger.Definition.MovementClass);
            passenger.IsCarried = false;
            ClearActionState(passenger, stopBody: true);
            passenger.Order = UnitOrderKind.Idle;
            var index = _units.FindIndex(unit => unit.Id > passenger.Id);
            _units.Insert(index < 0 ? _units.Count : index, passenger);
            _unitById.Add(passenger.Id, passenger);
            transport.CargoUnits.Remove(passenger);
            unloaded++;
        }

        return unloaded > 0;
    }

    private bool ApplyCancelTraining(CancelTrainingCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.OwnerId != player.Id ||
            building.Queue.Count == 0)
        {
            return false;
        }

        var entry = building.Queue[^1];
        var definition = _catalog.GetUnit(entry.UnitTypeId);
        building.Queue.RemoveAt(building.Queue.Count - 1);
        player.Loam += definition.Loam;
        player.Lumen += definition.Lumen;
        return true;
    }

    private bool ApplyCancelResearch(CancelResearchCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.IsRelocating ||
            building.OwnerId != player.Id ||
            building.ResearchQueue.Count == 0)
        {
            return false;
        }

        var entry = building.ResearchQueue[^1];
        var definition = _catalog.GetUpgrade(entry.UpgradeId);
        building.ResearchQueue.RemoveAt(building.ResearchQueue.Count - 1);
        player.Loam += definition.Loam;
        player.Lumen += definition.Lumen;
        return true;
    }

    private bool ApplyHold(HoldUnitsCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _) ||
            !TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units))
        {
            return false;
        }

        foreach (var unit in units)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Hold;
        }

        return true;
    }

    private bool ApplyPatrol(PatrolUnitsCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _) ||
            !TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units) ||
            !TryIssueGroupMove(units, command.Target))
        {
            return false;
        }

        foreach (var unit in units)
        {
            var origin = unit.Body.Position;
            ClearActionState(unit, stopBody: false);
            unit.Order = UnitOrderKind.Patrol;
            unit.HasPatrolRoute = true;
            unit.PatrolOrigin = origin;
            unit.PatrolTarget = command.Target;
            unit.PatrolHeadingToTarget = true;
            unit.RepathTicks = 0;
        }

        return true;
    }

    private bool ApplyRally(RallyPointCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.OwnerId != player.Id ||
            !_grid.InBounds(GridGeometry.CellOf(command.Target)))
        {
            return false;
        }

        building.RallyPoint = command.Target;
        return true;
    }

    private bool ApplyGather(GatherCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _) ||
            !TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units) ||
            !_nodeById.TryGetValue(command.NodeId, out var node) ||
            !IsNodeAvailableTo(command.PlayerId, node))
        {
            return false;
        }

        if (units.Any(unit => !unit.Definition.IsWorker))
        {
            return false;
        }

        foreach (var unit in units)
        {
            if (unit.CarriedAmount > 0 && FindNearestDropOff(unit.OwnerId, unit.Body.Position) is null)
            {
                return false;
            }
        }

        var movingIds = units.Select(unit => unit.Id).ToHashSet();
        var candidates = _nodes
            .Where(candidate =>
                candidate.Kind == node.Kind &&
                !candidate.IsDepleted &&
                IsNodeAvailableTo(command.PlayerId, candidate) &&
                Vec2.DistanceSquared(candidate.Position, node.Position) <=
                GatherSplitRadius * GatherSplitRadius)
            .Select(candidate => new GatherCandidate(
                candidate,
                GatherCapacity(candidate.Kind),
                CountAssignedGatherers(candidate.Id, movingIds),
                Vec2.DistanceSquared(candidate.Position, node.Position)))
            .OrderBy(candidate => candidate.DistanceSquared)
            .ThenBy(candidate => candidate.Node.Id)
            .ToList();
        if (candidates.All(candidate => candidate.Node.Id != node.Id))
        {
            candidates.Insert(0, new GatherCandidate(node, GatherCapacity(node.Kind), 0, 0f));
        }

        foreach (var unit in units.OrderBy(unit => unit.Id))
        {
            var choice = candidates
                .Where(candidate => candidate.Load < candidate.Capacity)
                .OrderBy(candidate => candidate.DistanceSquared)
                .ThenBy(candidate => candidate.Load)
                .ThenBy(candidate => candidate.Node.Id)
                .FirstOrDefault();
            choice ??= candidates
                .OrderBy(candidate => candidate.Load)
                .ThenBy(candidate => candidate.DistanceSquared)
                .ThenBy(candidate => candidate.Node.Id)
                .First();
            choice.Load++;

            var targetNode = choice.Node;
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Gather;
            unit.GatherTargetNodeId = targetNode.Id;
            unit.HarvestProgressTicks = 0;
            if (unit.CarriedAmount > 0)
            {
                unit.GatherPhase = GatherPhase.ToDropOff;
                var dropOff = FindNearestDropOff(unit.OwnerId, unit.Body.Position);
                if (dropOff is not null && !SetUnitPathToPoint(unit, dropOff.Position))
                {
                    unit.RepathTicks = 20;
                }
            }
            else
            {
                unit.GatherPhase = GatherPhase.ToNode;
                if (!SetUnitPathToPoint(unit, targetNode.Position))
                {
                    unit.RepathTicks = 20;
                }
            }
        }

        return true;
    }

    internal static int GatherCapacity(ResourceKind kind) =>
        kind == ResourceKind.Loam ? LoamGatherCapacity : LumenGatherCapacity;

    internal int CountAssignedGatherers(int nodeId, IReadOnlySet<int>? excludeUnitIds = null)
    {
        var count = 0;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive ||
                unit.Order != UnitOrderKind.Gather ||
                unit.GatherTargetNodeId != nodeId ||
                (excludeUnitIds is not null && excludeUnitIds.Contains(unit.Id)))
            {
                continue;
            }

            count++;
        }

        return count;
    }

    private sealed class GatherCandidate
    {
        public GatherCandidate(ResourceNode node, int capacity, int load, float distanceSquared)
        {
            Node = node;
            Capacity = capacity;
            Load = load;
            DistanceSquared = distanceSquared;
        }

        public ResourceNode Node { get; }

        public int Capacity { get; }

        public int Load { get; set; }

        public float DistanceSquared { get; }
    }

    /// <summary>
    /// Validates a candidate building placement without mutating the match. Mirrors
    /// ApplyBuild's terrain/footprint/overlap/resource rules and snaps Hearthtaps to
    /// a nearby free Hearthwell, for green/red client placement previews.
    /// </summary>
    public BuildingPlacementCheck CheckBuildingPlacement(int playerId, string buildingTypeId, Vec2 target)
    {
        if (!TryGetActivePlayer(playerId, out var player))
        {
            return new BuildingPlacementCheck(false, "Player is inactive", target);
        }

        if (string.IsNullOrWhiteSpace(buildingTypeId) ||
            !_catalog.Buildings.TryGetValue(buildingTypeId, out var definition) ||
            definition.RaceId != player.RaceId)
        {
            return new BuildingPlacementCheck(false, "Building unavailable", target);
        }

        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y))
        {
            return new BuildingPlacementCheck(false, "Invalid location", target);
        }

        if (definition.RequiresBuildingId is string requiredBuilding &&
            !HasCompletedBuilding(playerId, requiredBuilding))
        {
            return new BuildingPlacementCheck(
                false,
                $"Requires completed {_catalog.GetBuilding(requiredBuilding).Name}",
                target);
        }

        var effectiveLoam = GetEffectiveBuildLoam(definition);
        if (player.Loam < effectiveLoam || player.Lumen < definition.Lumen)
        {
            return new BuildingPlacementCheck(
                false,
                $"Need {effectiveLoam} Loam / {definition.Lumen} Lumen",
                target);
        }

        ResourceNode? boundNode = null;
        var center = target;
        if (definition.Role == BuildingRole.Hearthtap)
        {
            const float tapSnapRangeSquared = 1.5f * 1.5f;
            boundNode = _nodes
                .Where(node => node.Kind == ResourceKind.Lumen &&
                               node.ExtractorBuildingId is null &&
                               Vec2.DistanceSquared(node.Position, target) <= tapSnapRangeSquared)
                .OrderBy(node => Vec2.DistanceSquared(node.Position, target))
                .ThenBy(node => node.Id)
                .FirstOrDefault();
            if (boundNode is null)
            {
                return new BuildingPlacementCheck(false, "Place on a free Hearthwell", target);
            }

            center = boundNode.Position;
        }

        if (!ValidateConstructionPlacement(playerId, definition, center, out var constructionRejection))
        {
            return new BuildingPlacementCheck(false, constructionRejection, center);
        }

        if (!IsLandFootprint(center, definition.Radius))
        {
            return new BuildingPlacementCheck(false, "Needs clear land", center);
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive)
            {
                continue;
            }

            var minDistance = definition.Radius + building.Radius + 0.1f;
            if (Vec2.DistanceSquared(center, building.Position) < minDistance * minDistance)
            {
                return new BuildingPlacementCheck(false, "Too close to a building", center);
            }
        }

        foreach (var node in _nodes)
        {
            if (ReferenceEquals(node, boundNode))
            {
                continue;
            }

            var minDistance = definition.Radius + 0.55f;
            if (Vec2.DistanceSquared(center, node.Position) < minDistance * minDistance)
            {
                return new BuildingPlacementCheck(false, "Too close to a resource node", center);
            }
        }

        return new BuildingPlacementCheck(true, null, center);
    }

    private bool ApplyBuild(BuildCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!_catalog.Buildings.TryGetValue(command.BuildingTypeId, out var definition) ||
            definition.RaceId != player.RaceId)
        {
            LastRejectedCommandDetail = "unknown building";
            return false;
        }

        if (!IsBuildingRosterAllowed(player.Id, definition.Id))
        {
            LastRejectedCommandDetail = "Not available in this mission";
            return false;
        }

        if (!TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units))
        {
            LastRejectedCommandDetail = "missing units";
            return false;
        }

        if (definition.RequiresBuildingId is string requiredBuilding &&
            !HasCompletedBuilding(player.Id, requiredBuilding))
        {
            LastRejectedCommandDetail = "missing prerequisite";
            return false;
        }

        if (units.Any(unit => !unit.Definition.IsWorker))
        {
            LastRejectedCommandDetail = "not worker";
            return false;
        }

        var effectiveLoam = GetEffectiveBuildLoam(definition);
        if (player.Loam < effectiveLoam || player.Lumen < definition.Lumen)
        {
            LastRejectedCommandDetail = "cost";
            return false;
        }

        ResourceNode? boundNode = null;
        Vec2 center;
        if (definition.Role == BuildingRole.Hearthtap)
        {
            const float tapSnapRangeSquared = 0.75f * 0.75f;
            boundNode = _nodes
                .Where(node => node.Kind == ResourceKind.Lumen &&
                               node.ExtractorBuildingId is null &&
                               Vec2.DistanceSquared(node.Position, command.Target) <= tapSnapRangeSquared)
                .OrderBy(node => Vec2.DistanceSquared(node.Position, command.Target))
                .ThenBy(node => node.Id)
                .FirstOrDefault();
            if (boundNode is null)
            {
                LastRejectedCommandDetail = "tap node unavailable";
                return false;
            }

            center = boundNode.Position;
        }
        else
        {
            center = command.Target;
        }

        if (!ValidateConstructionPlacement(player.Id, definition, center, out var constructionRejection))
        {
            LastRejectedCommandDetail = constructionRejection;
            return false;
        }

        if (!CanPlaceBuilding(definition, center, boundNode, null))
        {
            if (!IsLandFootprint(center, definition.Radius))
            {
                LastRejectedCommandDetail = "placement blocked: land";
            }
            else if (_buildings.FirstOrDefault(building =>
                         building.IsAlive &&
                         Vec2.DistanceSquared(center, building.Position) <
                         (definition.Radius + building.Radius + 0.1f) *
                         (definition.Radius + building.Radius + 0.1f)) is { } blocker)
            {
                LastRejectedCommandDetail =
                    $"placement blocked: building {blocker.TypeId}@{blocker.Position} owner={blocker.OwnerId} target={center}";
            }
            else
            {
                LastRejectedCommandDetail = "placement blocked: resource";
            }
            return false;
        }

        var autonomousSingleInitiator = definition.ConstructionMode is
            ConstructionMode.WorkerMutate or
            ConstructionMode.AutonomousWarp or
            ConstructionMode.EchoDraft or
            ConstructionMode.CanopySeed or
            ConstructionMode.FrameRemote;
        var orderedUnits = units.OrderBy(unit => unit.Id).ToArray();
        var assignedUnits = autonomousSingleInitiator
            ? new[] { orderedUnits[0] }
            : orderedUnits;

        if (!TryIssueGroupMove(assignedUnits, center))
        {
            LastRejectedCommandDetail = "path failed";
            return false;
        }

        player.Loam -= effectiveLoam;
        player.Lumen -= definition.Lumen;
        var building = SpawnBuilding(
            player.Id,
            definition,
            center,
            isComplete: false,
            buildProgressTicks: 0,
            hp: Math.Max(1, definition.MaxHp / 10),
            boundNode: boundNode);
        building.InitChannelTicksRemaining = GetEffectiveInitChannelTicks(definition);
        building.DraftingEchoHp = 0;
        building.ForagerConsumed = false;
        building.IsPowerStalled = false;
        building.ActiveAssistWorkers = 0;
        building.AssistWorkAccumulator = 0;
        building.AssignedWorkerId = assignedUnits.Length == 1 ? assignedUnits[0].Id : null;
        if (definition.ConstructionMode == ConstructionMode.AutonomousWarp &&
            definition.RequiresProcessionPower &&
            !IsInProcessionPowerField(player.Id, center))
        {
            building.IsPowerStalled = true;
        }

        foreach (var unit in assignedUnits)
        {
            ClearActionState(unit, stopBody: false);
            unit.Order = UnitOrderKind.Build;
            unit.BuildBuildingId = building.Id;
        }

        return true;
    }

    private bool ApplyResumeBuild(ResumeBuildCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.OwnerId != player.Id ||
            building.IsRelocating)
        {
            LastRejectedCommandDetail = "invalid building";
            return false;
        }

        if (building.IsComplete)
        {
            LastRejectedCommandDetail = "already complete";
            return false;
        }

        switch (building.ConstructionMode)
        {
            case ConstructionMode.WorkerMutate:
            case ConstructionMode.AutonomousWarp:
                LastRejectedCommandDetail = "construction is autonomous";
                return false;
            case ConstructionMode.CanopySeed:
                LastRejectedCommandDetail = "construction is autonomous";
                return false;
            case ConstructionMode.EchoDraft:
                if (!building.IsDraftStalled)
                {
                    LastRejectedCommandDetail = "construction is autonomous";
                    return false;
                }

                break;
            case ConstructionMode.FrameRemote:
                if (IsInOwnFrame(building.OwnerId, building.Position))
                {
                    LastRejectedCommandDetail = "construction is autonomous";
                    return false;
                }

                break;
        }

        if (!TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units))
        {
            LastRejectedCommandDetail = "missing units";
            return false;
        }

        if (units.Any(unit => !unit.Definition.IsWorker))
        {
            LastRejectedCommandDetail = "not worker";
            return false;
        }

        var orderedUnits = units.OrderBy(unit => unit.Id).ToArray();
        var assignedUnits = building.ConstructionMode is
            ConstructionMode.EchoDraft or
            ConstructionMode.FrameRemote
            ? new[] { orderedUnits[0] }
            : orderedUnits;

        if (building.ConstructionMode == ConstructionMode.EchoDraft)
        {
            building.InitChannelTicksRemaining = GetEffectiveInitChannelTicks(building.Definition);
            building.AssignedWorkerId = assignedUnits[0].Id;
        }
        else if (assignedUnits.Length == 1)
        {
            building.AssignedWorkerId = assignedUnits[0].Id;
        }

        foreach (var unit in assignedUnits)
        {
            ClearActionState(unit, stopBody: false);
            unit.Order = UnitOrderKind.Build;
            unit.BuildBuildingId = building.Id;
            unit.RepathTicks = 0;
            var buildRange = building.Radius + unit.Definition.Radius + _catalog.Harvest.BuildRangeBuffer;
            if (Vec2.Distance(unit.Body.Position, building.Position) <= buildRange)
            {
                unit.Body.Stop();
            }
            else if (!SetUnitPathToPoint(unit, building.Position))
            {
                unit.RepathTicks = 0;
            }
        }

        return true;
    }

    private bool ApplyTrain(TrainUnitCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            return false;
        }

        if (!IsUnitRosterAllowed(player.Id, command.UnitTypeId))
        {
            LastRejectedCommandDetail = "Not available in this mission";
            return false;
        }

        if (!_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            !building.IsComplete ||
            building.IsRelocating ||
            building.OwnerId != player.Id ||
            !building.Definition.Trains.Contains(command.UnitTypeId, StringComparer.Ordinal) ||
            !_catalog.Units.TryGetValue(command.UnitTypeId, out var unitDefinition))
        {
            LastRejectedCommandDetail = "invalid production building";
            return false;
        }

        if ((unitDefinition.RequiresUpgradeId is not null &&
             !player.HasUpgrade(unitDefinition.RequiresUpgradeId)) ||
            player.Loam < unitDefinition.Loam ||
            player.Lumen < unitDefinition.Lumen ||
            GetSupplyUsed(player.Id) + unitDefinition.Supply > GetSupplyCap(player.Id))
        {
            LastRejectedCommandDetail =
                $"resources, tech, or supply (loam {player.Loam}/{unitDefinition.Loam}, " +
                $"lumen {player.Lumen}/{unitDefinition.Lumen}, supply {GetSupplyUsed(player.Id)}/{GetSupplyCap(player.Id)} need {unitDefinition.Supply})";
            return false;
        }

        player.Loam -= unitDefinition.Loam;
        player.Lumen -= unitDefinition.Lumen;
        building.Queue.Add(new TrainingQueueEntry(unitDefinition.Id, unitDefinition.TrainTicks));
        return true;
    }

    private bool ApplyAttack(AttackCommand command, bool targetVisibleAtTickStart = false)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units))
        {
            LastRejectedCommandDetail = "missing units";
            return false;
        }

        if (!TryGetEntityInfo(command.TargetId, out var targetInfo))
        {
            LastRejectedCommandDetail = "target missing";
            return false;
        }

        if (targetInfo.Kind != EntityKind.Destructible && !ArePlayersHostile(player.Id, targetInfo.OwnerId))
        {
            LastRejectedCommandDetail = "target not hostile";
            return false;
        }

        if (!targetVisibleAtTickStart && !IsEntityVisibleTo(player.Id, command.TargetId))
        {
            LastRejectedCommandDetail = "target not visible";
            return false;
        }

        foreach (var unit in units)
        {
            ClearActionState(unit, stopBody: true);
            unit.Order = UnitOrderKind.Attack;
            unit.AttackTargetId = command.TargetId;
            unit.RepathTicks = 0;
        }

        return true;
    }

    private bool ApplyCastAbility(CastAbilityCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player) ||
            !_unitById.TryGetValue(command.CasterUnitId, out var caster) ||
            !caster.IsAlive ||
            caster.OwnerId != player.Id ||
            !_catalog.Abilities.TryGetValue(command.AbilityId, out var ability) ||
            ability.RaceId != player.RaceId ||
            !caster.Definition.Abilities.Contains(ability.Id, StringComparer.Ordinal) ||
            IsUnitSilenced(caster) ||
            caster.GetAbilityCooldownRemaining(ability.Id) > 0 ||
            (caster.StatusEffects.Any(status => status.Definition.Id == "unwritten.observed") &&
             IsBlockedByObservationAbility(ability)))
        {
            return false;
        }

        MatchUnit? targetUnit = null;
        if (ability.TargetMode == AbilityTargetMode.Self)
        {
            targetUnit = caster;
        }
        else if (ability.TargetMode is AbilityTargetMode.FriendlyUnit or AbilityTargetMode.EnemyUnit)
        {
            if (command.TargetEntityId < 0 ||
                !_unitById.TryGetValue(command.TargetEntityId, out targetUnit) ||
                !targetUnit.IsAlive)
            {
                return false;
            }

            if (ability.TargetMode == AbilityTargetMode.FriendlyUnit &&
                ArePlayersHostile(player.Id, targetUnit.OwnerId))
            {
                return false;
            }

            if (ability.TargetMode == AbilityTargetMode.EnemyUnit &&
                (!ArePlayersHostile(player.Id, targetUnit.OwnerId) ||
                 !IsEntityVisibleTo(player.Id, targetUnit.Id)))
            {
                return false;
            }

            var maxRange = ability.Range + targetUnit.Definition.Radius + 0.25f;
            if (Vec2.Distance(caster.Body.Position, targetUnit.Body.Position) > maxRange)
            {
                return false;
            }
        }

        if (ability.Id == "unwritten.actualize")
        {
            if (player.Insight < 5)
            {
                return false;
            }

            player.Insight -= 5;
        }

        caster.AbilityCooldowns[ability.Id] = ability.CooldownTicks;
        if (ability.ChannelTicks > 0)
        {
            ClearActionState(caster, stopBody: true);
            caster.Order = UnitOrderKind.Channel;
            caster.ChannelAbilityId = ability.Id;
            caster.ChannelTicksRemaining = ability.ChannelTicks;
            caster.ChannelTotalTicks = ability.ChannelTicks;
            caster.ChannelStartedTick = Tick;
            caster.ChannelTargetEntityId = targetUnit?.Id ?? -1;
            caster.ChannelDamageBaselineTick = caster.LastDamagedTick;
            return true;
        }

        ApplyAbilityEffect(caster, ability, targetUnit);
        return true;
    }

    private void ApplyAbilityEffect(MatchUnit caster, AbilityDefinition ability, MatchUnit? targetUnit)
    {
        switch (ability.Effect)
        {
            case AbilityEffectKind.Heal:
                targetUnit!.Hp = Math.Min(targetUnit.MaxHp, targetUnit.Hp + ability.Amount);
                break;
            case AbilityEffectKind.RestoreShield:
                targetUnit!.Shield = Math.Min(targetUnit.MaxShield, targetUnit.Shield + ability.Amount);
                break;
            case AbilityEffectKind.Damage:
                DealAbilityDamage(targetUnit!, ScaleAbilityDamage(caster, ability.Amount));
                break;
            case AbilityEffectKind.AreaDamage:
                if (ability.Id == "earthans.fireburst")
                {
                    TryClearCanopyAt(caster.OwnerId, caster.Body.Position, 3.5f, 150);
                }

                foreach (var victim in _units.ToArray())
                {
                    if (!victim.IsAlive || !ArePlayersHostile(caster.OwnerId, victim.OwnerId))
                    {
                        continue;
                    }

                    if (Vec2.Distance(caster.Body.Position, victim.Body.Position) <=
                        ability.Radius + victim.Definition.Radius)
                    {
                        DealAbilityDamage(victim, ScaleAbilityDamage(caster, ability.Amount));
                    }
                }
                break;
            case AbilityEffectKind.Reveal:
                _scans.Add(new MatchScan(caster.OwnerId, caster.Body.Position, ability.Radius, ability.Amount));
                break;
            case AbilityEffectKind.DeployProcessionField:
                _processionFields.RemoveAll(field => field.SourceUnitId == caster.Id);
                _processionFields.Add(new MatchProcessionField(
                    _nextEntityId++,
                    caster.OwnerId,
                    caster.Id,
                    caster.Body.Position,
                    ability.Radius,
                    ability.Amount));
                break;
            case AbilityEffectKind.ApplyStatus:
                var statusDefinition = _catalog.GetStatusEffect(ability.StatusEffectId!);
                var statusDurationBonus = statusDefinition.Id == "rorgh.welcomed"
                    ? GetWelcomeDurationBonusTicks(caster.OwnerId)
                    : 0;
                if (ability.TargetMode is AbilityTargetMode.Self or AbilityTargetMode.FriendlyUnit or AbilityTargetMode.EnemyUnit)
                {
                    ApplyStatusToUnit(targetUnit!, statusDefinition, caster.OwnerId, statusDurationBonus);
                }
                else
                {
                    var affectAllies = ability.TargetMode == AbilityTargetMode.AlliedArea;
                    foreach (var victim in _units.ToArray())
                    {
                        if (!victim.IsAlive)
                        {
                            continue;
                        }

                        var hostile = ArePlayersHostile(caster.OwnerId, victim.OwnerId);
                        if (affectAllies ? hostile : !hostile)
                        {
                            continue;
                        }

                        if (Vec2.Distance(caster.Body.Position, victim.Body.Position) <=
                            ability.Radius + victim.Definition.Radius)
                        {
                            ApplyStatusToUnit(victim, statusDefinition, caster.OwnerId, statusDurationBonus);
                        }
                    }
                }
                break;
        }
    }

    private void DealAbilityDamage(MatchUnit target, int amount)
    {
        if (!target.IsAlive || amount <= 0 || IsUnitInvulnerable(target))
        {
            return;
        }

        var damage = Math.Max(1, amount - GetUnitArmorTotal(target));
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
            target.Hp = Math.Max(0, target.Hp - damage);
            if (target.Hp == 0)
            {
                target.IsAlive = false;
            }
        }

        target.LastDamagedTick = Tick;
        target.LastCombatTick = Tick;
    }

    private bool ApplyResearch(ResearchUpgradeCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out var player))
        {
            LastRejectedCommandDetail = "inactive player";
            return false;
        }

        if (!_buildingById.TryGetValue(command.BuildingId, out var building) ||
            !building.IsAlive ||
            building.OwnerId != player.Id)
        {
            LastRejectedCommandDetail = "missing building";
            return false;
        }

        if (!building.IsComplete || building.IsRelocating)
        {
            LastRejectedCommandDetail = "building unavailable";
            return false;
        }

        if (!_catalog.Upgrades.TryGetValue(command.UpgradeId, out var upgrade) ||
            upgrade.RaceId != player.RaceId)
        {
            LastRejectedCommandDetail = "unknown upgrade";
            return false;
        }

        if (!IsUpgradeRosterAllowed(player.Id, upgrade.Id))
        {
            LastRejectedCommandDetail = "Not available in this mission";
            return false;
        }

        if (!building.Definition.Researches.Contains(upgrade.Id, StringComparer.Ordinal))
        {
            LastRejectedCommandDetail = "not researched here";
            return false;
        }

        if (upgrade.RequiresUpgradeId is not null && !player.HasUpgrade(upgrade.RequiresUpgradeId))
        {
            LastRejectedCommandDetail = "missing prerequisite upgrade";
            return false;
        }

        if (upgrade.RequiredAddonId is not null &&
            (building.AddonId != upgrade.RequiredAddonId || !building.AddonComplete))
        {
            LastRejectedCommandDetail = "missing required addon";
            return false;
        }

        if (player.HasUpgrade(upgrade.Id))
        {
            LastRejectedCommandDetail = "already researched";
            return false;
        }

        if (_buildings.Any(candidate =>
                candidate.OwnerId == player.Id &&
                candidate.ResearchQueue.Any(entry => entry.UpgradeId == upgrade.Id)))
        {
            LastRejectedCommandDetail = "already queued";
            return false;
        }

        if (player.Loam < upgrade.Loam || player.Lumen < upgrade.Lumen)
        {
            LastRejectedCommandDetail = "cost";
            return false;
        }

        player.Loam -= upgrade.Loam;
        player.Lumen -= upgrade.Lumen;
        building.ResearchQueue.Add(new ResearchQueueEntry(upgrade.Id, upgrade.ResearchTicks));
        return true;
    }

    private bool ApplyAttackMove(AttackMoveCommand command)
    {
        if (!TryGetActivePlayer(command.PlayerId, out _) ||
            !TryGetOwnedUnits(command.PlayerId, command.UnitIds, out var units) ||
            !TryIssueGroupMove(units, command.Target))
        {
            return false;
        }

        foreach (var unit in units)
        {
            ClearActionState(unit, stopBody: false);
            unit.Order = UnitOrderKind.AttackMove;
            unit.HasAttackMoveGoal = true;
            unit.AttackMoveGoal = command.Target;
            unit.RepathTicks = 0;
        }

        return true;
    }

    private bool TryGetActivePlayer(int playerId, out MatchPlayer player)
    {
        return _playerById.TryGetValue(playerId, out player!) && !player.IsEliminated;
    }

    private bool TryGetOwnedUnits(int playerId, IReadOnlyList<int> unitIds, out List<MatchUnit> units)
    {
        units = new List<MatchUnit>(unitIds.Count);
        foreach (var id in unitIds)
        {
            if (!_unitById.TryGetValue(id, out var unit) ||
                !unit.IsAlive || unit.OwnerId != playerId || unit.IsEcho)
            {
                units.Clear();
                return false;
            }

            units.Add(unit);
        }

        return units.Count > 0;
    }

    private bool TryIssueGroupMove(IReadOnlyList<MatchUnit> units, Vec2 target)
    {
        var bodies = units.Where(unit => unit.IsAlive).Select(unit => unit.Body).ToArray();
        if (bodies.Length == 0)
        {
            return false;
        }

        try
        {
            GroupMoveIssuer.IssueMove(
                bodies,
                target,
                _grid,
                _table,
                _movementSettings,
                IsMovementBlocked);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static void ClearActionState(MatchUnit unit, bool stopBody)
    {
        if (stopBody)
        {
            unit.Body.Stop();
        }

        unit.GatherTargetNodeId = null;
        unit.GatherPhase = GatherPhase.None;
        unit.HarvestProgressTicks = 0;
        unit.BuildBuildingId = null;
        unit.AttackTargetId = null;
        unit.HasAttackMoveGoal = false;
        unit.AttackMoveGoal = Vec2.Zero;
        unit.HasPatrolRoute = false;
        unit.PatrolOrigin = Vec2.Zero;
        unit.PatrolTarget = Vec2.Zero;
        unit.PatrolHeadingToTarget = false;
        unit.MorphId = null;
        unit.MorphRemainingTicks = 0;
        unit.IntegrationTargetId = null;
        unit.IntegrationRemainingTicks = 0;
        unit.IntegrationStartedTick = 0;
        unit.ChannelAbilityId = null;
        unit.ChannelTicksRemaining = 0;
        unit.ChannelTotalTicks = 0;
        unit.ChannelStartedTick = 0;
        unit.ChannelTargetEntityId = -1;
        unit.ChannelDamageBaselineTick = 0;
        unit.RepathTicks = 0;
        unit.HasPathTarget = false;
        unit.PathTarget = Vec2.Zero;
    }

    private bool SetUnitPathToPoint(MatchUnit unit, Vec2 target)
    {
        var start = GridGeometry.CellOf(unit.Body.Position);
        var goal = GridGeometry.CellOf(target);
        var movementClass = unit.Definition.MovementClass;
        var path = IsMovementBlocked(goal, movementClass)
            ? FindPathToBlockedTarget(start, goal, target, movementClass, unit.Definition.Radius)
            : GridPathfinder.FindPath(
                _grid,
                _table,
                start,
                goal,
                movementClass,
                cell => IsMovementBlocked(cell, movementClass),
                unit.Definition.Radius);
        if (path is null)
        {
            unit.Body.Stop();
            unit.HasPathTarget = true;
            unit.PathTarget = target;
            return false;
        }

        var waypoints = new List<Vec2>(path.Positions.Count + 1);
        for (var i = 1; i < path.Positions.Count; i++)
        {
            waypoints.Add(GridGeometry.CellCenter(path.Positions[i]));
        }

        if (waypoints.Count == 0 || Vec2.DistanceSquared(waypoints[^1], target) > 1e-8f)
        {
            waypoints.Add(target);
        }

        unit.Body.SetPath(waypoints);
        unit.HasPathTarget = true;
        unit.PathTarget = target;
        return true;
    }

    private GridPathfinder.GridPath? FindPathToBlockedTarget(
        GridPos start,
        GridPos targetCell,
        Vec2 targetPosition,
        MovementClass movementClass,
        float clearance)
    {
        const int maxCellRadius = 4;
        var candidates = new List<(GridPos Cell, float DistanceSquared)>();
        for (var dy = -maxCellRadius; dy <= maxCellRadius; dy++)
        {
            for (var dx = -maxCellRadius; dx <= maxCellRadius; dx++)
            {
                var cell = new GridPos(targetCell.X + dx, targetCell.Y + dy);
                if (!_grid.InBounds(cell) ||
                    IsMovementBlocked(cell, movementClass) ||
                    !_grid.IsPassable(cell, movementClass, _table))
                {
                    continue;
                }

                candidates.Add((cell, Vec2.DistanceSquared(GridGeometry.CellCenter(cell), targetPosition)));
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
            var path = GridPathfinder.FindPath(
                _grid,
                _table,
                start,
                candidate.Cell,
                movementClass,
                cell => IsMovementBlocked(cell, movementClass),
                clearance);
            if (path is not null)
            {
                return path;
            }
        }

        return null;
    }

    private bool CanPlaceBuilding(
        BuildingDefinition definition,
        Vec2 center,
        ResourceNode? boundNode,
        MatchBuilding? ignore)
    {
        if (boundNode is not null &&
            (boundNode.Kind != ResourceKind.Lumen || boundNode.ExtractorBuildingId is not null))
        {
            return false;
        }

        if (!IsLandFootprint(center, definition.Radius))
        {
            return false;
        }

        foreach (var building in _buildings)
        {
            if (!building.IsAlive || ReferenceEquals(building, ignore))
            {
                continue;
            }

            var minDistance = definition.Radius + building.Radius + 0.1f;
            if (Vec2.DistanceSquared(center, building.Position) < minDistance * minDistance)
            {
                return false;
            }
        }

        foreach (var node in _nodes)
        {
            if (ReferenceEquals(node, boundNode))
            {
                continue;
            }

            var minDistance = definition.Radius + 0.55f;
            if (Vec2.DistanceSquared(center, node.Position) < minDistance * minDistance)
            {
                return false;
            }
        }

        return true;
    }

    private bool HasCompletedBuilding(int playerId, string buildingTypeId) =>
        _buildings.Any(building =>
            building.IsAlive &&
            building.IsComplete &&
            building.OwnerId == playerId &&
            building.TypeId == buildingTypeId);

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
        if (!_grid.InBounds(centerCell))
        {
            return false;
        }

        var centerElevation = _grid.GetElevation(centerCell);
        if (_grid.IsRamp(centerCell))
        {
            return false;
        }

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

    private bool IsMovementBlocked(GridPos cell, MovementClass movementClass)
    {
        return movementClass != MovementClass.Air && _blockedCells.Contains(cell);
    }

    private static List<GridPos> ComputeFootprintCells(Vec2 center, float radius)
    {
        var cells = new List<GridPos>();
        var minX = (int)MathF.Floor(center.X - radius);
        var maxX = (int)MathF.Floor(center.X + radius);
        var minY = (int)MathF.Floor(center.Y - radius);
        var maxY = (int)MathF.Floor(center.Y + radius);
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
                    cells.Add(new GridPos(x, y));
                }
            }
        }

        return cells;
    }

    private void RebuildBlockedCells()
    {
        _blockedCells.Clear();
        foreach (var building in _buildings)
        {
            if (building.IsAlive)
            {
                _blockedCells.UnionWith(ComputeFootprintCells(building.Position, building.Radius));
            }
        }

        foreach (var destructible in _destructibles)
        {
            if (destructible.IsAlive)
            {
                _blockedCells.UnionWith(ComputeFootprintCells(destructible.Position, destructible.Radius));
            }
        }
    }

    private MatchBuilding? FindNearestDropOff(int ownerId, Vec2 position)
    {
        MatchBuilding? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var building in _buildings)
        {
            if (!building.IsAlive || !building.IsComplete || building.OwnerId != ownerId ||
                !building.Definition.DropOff)
            {
                continue;
            }

            var distance = Vec2.DistanceSquared(position, building.Position);
            if (distance < bestDistance - 1e-6f ||
                (MathF.Abs(distance - bestDistance) <= 1e-6f && best is not null && building.Id < best.Id))
            {
                best = building;
                bestDistance = distance;
            }
        }

        return best;
    }

    private bool IsNodeAvailableTo(int playerId, ResourceNode node)
    {
        if (!node.IsAliveNode())
        {
            return false;
        }

        if (node.Kind == ResourceKind.Loam)
        {
            return true;
        }

        return node.ExtractorBuildingId is int buildingId &&
               _buildingById.TryGetValue(buildingId, out var building) &&
               building.IsAlive &&
               building.IsComplete &&
               building.OwnerId == playerId &&
               building.Definition.Role == BuildingRole.Hearthtap;
    }

    private Vec2? FindSpawnPoint(Vec2 center, float baseRadius, UnitDefinition definition)
    {
        var start = baseRadius + definition.Radius + 0.25f;
        var max = start + 8f;
        var angleOffset = ((_nextEntityId * 7) % 24) * (MathF.PI * 2f / 24f);
        for (var radius = start; radius <= max; radius += 0.35f)
        {
            var steps = Math.Max(12, (int)MathF.Ceiling(MathF.PI * 2f * radius / 0.5f));
            for (var i = 0; i < steps; i++)
            {
                var angle = angleOffset + i * (MathF.PI * 2f / steps);
                var candidate = center + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                if (!CrowdMover.CanOccupy(candidate, _grid, _table, definition.MovementClass))
                {
                    continue;
                }

                if (candidate.X < definition.Radius || candidate.Y < definition.Radius ||
                    candidate.X > _grid.Width - definition.Radius ||
                    candidate.Y > _grid.Height - definition.Radius)
                {
                    continue;
                }

                var blocked = false;
                foreach (var building in _buildings)
                {
                    if (!building.IsAlive)
                    {
                        continue;
                    }

                    var minDistance = building.Radius + definition.Radius + 0.05f;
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

                foreach (var unit in _units)
                {
                    if (!unit.IsAlive)
                    {
                        continue;
                    }

                    var minDistance = unit.Definition.Radius + definition.Radius + 0.05f;
                    if (Vec2.DistanceSquared(candidate, unit.Body.Position) < minDistance * minDistance)
                    {
                        blocked = true;
                        break;
                    }
                }

                if (!blocked)
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}

internal static class ResourceNodeExtensions
{
    public static bool IsAliveNode(this ResourceNode node) => node.Remaining > 0;
}
