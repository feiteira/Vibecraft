namespace Vibecraft.Sim.Commands;

public sealed record AdvanceCommand : PlayerCommand
{
    public AdvanceCommand(int playerId, int buildingId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }

    public int BuildingId { get; }
}
