namespace Vibecraft.Sim.Commands;

public sealed record RevisionCommand : PlayerCommand
{
    public RevisionCommand(int playerId, int buildingId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }

    public int BuildingId { get; }
}
