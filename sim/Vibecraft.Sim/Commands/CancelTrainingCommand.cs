namespace Vibecraft.Sim.Commands;

public sealed record CancelTrainingCommand : PlayerCommand
{
    public CancelTrainingCommand(int playerId, int buildingId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }

    public int BuildingId { get; }
}
