namespace Vibecraft.Sim.Commands;

public sealed record CancelBuildCommand : PlayerCommand
{
    public CancelBuildCommand(int playerId, int buildingId) : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }

    public int BuildingId { get; }
}
