namespace Vibecraft.Sim.Commands;

public sealed record EncampBuildingCommand : PlayerCommand
{
    public EncampBuildingCommand(int playerId, int buildingId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }

    public int BuildingId { get; }
}
