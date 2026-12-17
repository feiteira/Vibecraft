namespace Vibecraft.Sim.Commands;

public sealed record TrainUnitCommand : PlayerCommand
{
    public TrainUnitCommand(int playerId, int buildingId, string unitTypeId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
        UnitTypeId = CommandValidation.ValidateTypeId(unitTypeId, nameof(unitTypeId));
    }

    public int BuildingId { get; }

    public string UnitTypeId { get; }
}
