using Vibecraft.Sim.Commands;

namespace Vibecraft.Sim.Replays;

/// <summary>
/// Deterministic JSON DTO codec for every simulation PlayerCommand. Decoding goes
/// through the command constructors so malformed values are rejected consistently.
/// </summary>
public static class ReplayCommandCodec
{
    public static ReplayCommandDto Encode(PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var dto = new ReplayCommandDto { PlayerId = command.PlayerId };
        switch (command)
        {
            case AdvanceCommand advance:
                dto.Kind = "advance";
                dto.BuildingId = advance.BuildingId;
                break;
            case AdvanceStoryCommand:
                dto.Kind = "advance_story";
                break;
            case AttackCommand attack:
                dto.Kind = "attack";
                dto.UnitIds = attack.UnitIds.ToArray();
                dto.TargetId = attack.TargetId;
                break;
            case AttackMoveCommand attackMove:
                dto.Kind = "attack_move";
                dto.UnitIds = attackMove.UnitIds.ToArray();
                dto.X = attackMove.Target.X;
                dto.Y = attackMove.Target.Y;
                break;
            case BuildAddonCommand buildAddon:
                dto.Kind = "build_addon";
                dto.BuildingId = buildAddon.BuildingId;
                dto.AddonId = buildAddon.AddonId;
                break;
            case BuildCommand build:
                dto.Kind = "build";
                dto.UnitIds = build.UnitIds.ToArray();
                dto.BuildingTypeId = build.BuildingTypeId;
                dto.X = build.Target.X;
                dto.Y = build.Target.Y;
                break;
            case CallBannersCommand:
                dto.Kind = "call_banners";
                break;
            case CancelBuildCommand cancelBuild:
                dto.Kind = "cancel_build";
                dto.BuildingId = cancelBuild.BuildingId;
                break;
            case CancelResearchCommand cancelResearch:
                dto.Kind = "cancel_research";
                dto.BuildingId = cancelResearch.BuildingId;
                break;
            case CancelTrainingCommand cancelTraining:
                dto.Kind = "cancel_training";
                dto.BuildingId = cancelTraining.BuildingId;
                break;
            case CastAbilityCommand cast:
                dto.Kind = "cast_ability";
                dto.CasterUnitId = cast.CasterUnitId;
                dto.AbilityId = cast.AbilityId;
                dto.TargetEntityId = cast.TargetEntityId;
                break;
            case CensusCommand:
                dto.Kind = "census";
                break;
            case ChooseStoryOptionCommand chooseStoryOption:
                dto.Kind = "choose_story_option";
                dto.OptionId = chooseStoryOption.OptionId;
                dto.StoryOptionId = chooseStoryOption.OptionId;
                break;
            case ConsolidateEchoCommand consolidate:
                dto.Kind = "consolidate_echo";
                dto.UnitId = consolidate.UnitId;
                break;
            case DecampBuildingCommand decamp:
                dto.Kind = "decamp_building";
                dto.BuildingId = decamp.BuildingId;
                dto.X = decamp.Target.X;
                dto.Y = decamp.Target.Y;
                break;
            case EncampBuildingCommand encamp:
                dto.Kind = "encamp_building";
                dto.BuildingId = encamp.BuildingId;
                break;
            case GatherCommand gather:
                dto.Kind = "gather";
                dto.UnitIds = gather.UnitIds.ToArray();
                dto.NodeId = gather.NodeId;
                break;
            case HatchBroodCommand hatch:
                dto.Kind = "hatch_brood";
                dto.UnitTypeId = hatch.UnitTypeId;
                break;
            case HoldUnitsCommand hold:
                dto.Kind = "hold_units";
                dto.UnitIds = hold.UnitIds.ToArray();
                break;
            case IntegrateUnitCommand integrate:
                dto.Kind = "integrate_unit";
                dto.CasterUnitId = integrate.CasterUnitId;
                dto.TargetEntityId = integrate.TargetEntityId;
                break;
            case LoadTransportCommand load:
                dto.Kind = "load_transport";
                dto.TransportUnitId = load.TransportUnitId;
                dto.PassengerUnitIds = load.PassengerUnitIds.ToArray();
                break;
            case MorphUnitCommand morph:
                dto.Kind = "morph_unit";
                dto.UnitId = morph.UnitId;
                dto.MorphId = morph.MorphId;
                break;
            case MoveUnitsCommand move:
                dto.Kind = "move_units";
                dto.UnitIds = move.UnitIds.ToArray();
                dto.X = move.Target.X;
                dto.Y = move.Target.Y;
                break;
            case PatrolUnitsCommand patrol:
                dto.Kind = "patrol_units";
                dto.UnitIds = patrol.UnitIds.ToArray();
                dto.X = patrol.Target.X;
                dto.Y = patrol.Target.Y;
                break;
            case PlantStandardCommand plant:
                dto.Kind = "plant_standard";
                dto.UnitId = plant.UnitId;
                break;
            case RallyPointCommand rally:
                dto.Kind = "rally_point";
                dto.BuildingId = rally.BuildingId;
                dto.X = rally.Target.X;
                dto.Y = rally.Target.Y;
                break;
            case ResearchUpgradeCommand research:
                dto.Kind = "research_upgrade";
                dto.BuildingId = research.BuildingId;
                dto.UpgradeId = research.UpgradeId;
                break;
            case ResumeBuildCommand resumeBuild:
                dto.Kind = "resume_build";
                dto.UnitIds = resumeBuild.UnitIds.ToArray();
                dto.BuildingId = resumeBuild.BuildingId;
                break;
            case RevisionCommand revision:
                dto.Kind = "revision";
                dto.BuildingId = revision.BuildingId;
                break;
            case SandboxGrantCommand grant:
                dto.Kind = "sandbox_grant";
                dto.Loam = grant.Loam;
                dto.Lumen = grant.Lumen;
                break;
            case SetEdictCommand edict:
                dto.Kind = "set_edict";
                dto.EdictId = edict.EdictId;
                break;
            case SetSuccessionCommand succession:
                dto.Kind = "set_succession";
                dto.BiomeId = succession.BiomeId;
                break;
            case SkipStorySequenceCommand skipStory:
                dto.Kind = "skip_story_sequence";
                dto.SequenceId = skipStory.SequenceId;
                dto.StorySequenceId = skipStory.SequenceId;
                break;
            case StopUnitsCommand stop:
                dto.Kind = "stop_units";
                dto.UnitIds = stop.UnitIds.ToArray();
                break;
            case SwapReadingCommand swapReading:
                dto.Kind = "swap_reading";
                dto.UnitId = swapReading.UnitId;
                break;
            case SurveyCommand survey:
                dto.Kind = "survey";
                dto.X = survey.Target.X;
                dto.Y = survey.Target.Y;
                break;
            case TrainUnitCommand train:
                dto.Kind = "train_unit";
                dto.BuildingId = train.BuildingId;
                dto.UnitTypeId = train.UnitTypeId;
                break;
            case TransposeEchoCommand transpose:
                dto.Kind = "transpose_echo";
                dto.UnitId = transpose.UnitId;
                break;
            case UnloadTransportCommand unload:
                dto.Kind = "unload_transport";
                dto.TransportUnitId = unload.TransportUnitId;
                break;
            case WarpInCommand warp:
                dto.Kind = "warp_in";
                dto.UnitTypeId = warp.UnitTypeId;
                dto.X = warp.Target.X;
                dto.Y = warp.Target.Y;
                break;
            default:
                throw new NotSupportedException($"Unsupported command type '{command.GetType().Name}'.");
        }

        return dto;
    }

    public static PlayerCommand Decode(ReplayCommandDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        try
        {
            return dto.Kind switch
            {
                "advance" => new AdvanceCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId")),
                "advance_story" => new AdvanceStoryCommand(dto.PlayerId),
                "attack" => new AttackCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds"), Require(dto.TargetId, "targetId")),
                "attack_move" => new AttackMoveCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds"), RequirePoint(dto)),
                "build_addon" => new BuildAddonCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId"), RequireText(dto.AddonId, "addonId")),
                "build" => new BuildCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds"), RequireText(dto.BuildingTypeId, "buildingTypeId"), RequirePoint(dto)),
                "call_banners" => new CallBannersCommand(dto.PlayerId),
                "cancel_build" => new CancelBuildCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId")),
                "cancel_research" => new CancelResearchCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId")),
                "cancel_training" => new CancelTrainingCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId")),
                "cast_ability" => new CastAbilityCommand(
                    dto.PlayerId,
                    Require(dto.CasterUnitId, "casterUnitId"),
                    RequireText(dto.AbilityId, "abilityId"),
                    dto.TargetEntityId ?? -1),
                "census" => new CensusCommand(dto.PlayerId),
                "choose_story_option" => new ChooseStoryOptionCommand(
                    dto.PlayerId,
                    RequireText(dto.StoryOptionId ?? dto.OptionId, "optionId")),
                "consolidate_echo" => new ConsolidateEchoCommand(dto.PlayerId, Require(dto.UnitId, "unitId")),
                "decamp_building" => new DecampBuildingCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId"), RequirePoint(dto)),
                "encamp_building" => new EncampBuildingCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId")),
                "gather" => new GatherCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds"), Require(dto.NodeId, "nodeId")),
                "hatch_brood" => new HatchBroodCommand(dto.PlayerId, RequireText(dto.UnitTypeId, "unitTypeId")),
                "hold_units" => new HoldUnitsCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds")),
                "integrate_unit" => new IntegrateUnitCommand(
                    dto.PlayerId,
                    Require(dto.CasterUnitId, "casterUnitId"),
                    Require(dto.TargetEntityId, "targetEntityId")),
                "load_transport" => new LoadTransportCommand(
                    dto.PlayerId,
                    Require(dto.TransportUnitId, "transportUnitId"),
                    RequireIds(dto.PassengerUnitIds, "passengerUnitIds")),
                "morph_unit" => new MorphUnitCommand(dto.PlayerId, Require(dto.UnitId, "unitId"), RequireText(dto.MorphId, "morphId")),
                "move_units" => new MoveUnitsCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds"), RequirePoint(dto)),
                "patrol_units" => new PatrolUnitsCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds"), RequirePoint(dto)),
                "plant_standard" => new PlantStandardCommand(dto.PlayerId, Require(dto.UnitId, "unitId")),
                "rally_point" => new RallyPointCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId"), RequirePoint(dto)),
                "research_upgrade" => new ResearchUpgradeCommand(
                    dto.PlayerId,
                    Require(dto.BuildingId, "buildingId"),
                    RequireText(dto.UpgradeId, "upgradeId")),
                "resume_build" => new ResumeBuildCommand(
                    dto.PlayerId,
                    RequireIds(dto.UnitIds, "unitIds"),
                    Require(dto.BuildingId, "buildingId")),
                "revision" => new RevisionCommand(dto.PlayerId, Require(dto.BuildingId, "buildingId")),
                "sandbox_grant" => new SandboxGrantCommand(
                    dto.PlayerId,
                    Require(dto.Loam, "loam"),
                    Require(dto.Lumen, "lumen")),
                "set_edict" => new SetEdictCommand(dto.PlayerId, RequireText(dto.EdictId, "edictId")),
                "set_succession" => new SetSuccessionCommand(dto.PlayerId, RequireText(dto.BiomeId, "biomeId")),
                "skip_story_sequence" => new SkipStorySequenceCommand(
                    dto.PlayerId,
                    RequireText(dto.StorySequenceId ?? dto.SequenceId, "sequenceId")),
                "stop_units" => new StopUnitsCommand(dto.PlayerId, RequireIds(dto.UnitIds, "unitIds")),
                "swap_reading" => new SwapReadingCommand(dto.PlayerId, Require(dto.UnitId, "unitId")),
                "survey" => new SurveyCommand(dto.PlayerId, RequirePoint(dto)),
                "train_unit" => new TrainUnitCommand(
                    dto.PlayerId,
                    Require(dto.BuildingId, "buildingId"),
                    RequireText(dto.UnitTypeId, "unitTypeId")),
                "transpose_echo" => new TransposeEchoCommand(dto.PlayerId, Require(dto.UnitId, "unitId")),
                "unload_transport" => new UnloadTransportCommand(dto.PlayerId, Require(dto.TransportUnitId, "transportUnitId")),
                "warp_in" => new WarpInCommand(dto.PlayerId, RequireText(dto.UnitTypeId, "unitTypeId"), RequirePoint(dto)),
                _ => throw new FormatException($"Unknown replay command kind '{dto.Kind}'.")
            };
        }
        catch (FormatException)
        {
            throw;
        }
        catch (Exception exception) when (exception is ArgumentException or ArgumentOutOfRangeException or NotSupportedException)
        {
            throw new FormatException(
                $"Invalid replay command '{dto.Kind}': {exception.Message}", exception);
        }
    }

    private static int Require(int? value, string name) =>
        value ?? throw new FormatException($"Command is missing '{name}'.");

    private static string RequireText(string? value, string name) =>
        string.IsNullOrWhiteSpace(value) ? throw new FormatException($"Command is missing '{name}'.") : value;

    private static int[] RequireIds(int[]? value, string name)
    {
        if (value is null || value.Length == 0)
        {
            throw new FormatException($"Command is missing '{name}'.");
        }

        return value;
    }

    private static Vec2 RequirePoint(ReplayCommandDto dto)
    {
        if (dto.X is not float x || dto.Y is not float y)
        {
            throw new FormatException("Command is missing target coordinates.");
        }

        return new Vec2(x, y);
    }
}
