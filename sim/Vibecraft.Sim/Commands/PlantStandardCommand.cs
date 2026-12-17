namespace Vibecraft.Sim.Commands;

public sealed record PlantStandardCommand : PlayerCommand
{
    public PlantStandardCommand(int playerId, int unitId)
        : base(playerId)
    {
        UnitId = CommandValidation.ValidateEntityId(unitId, nameof(unitId));
    }

    public int UnitId { get; }
}
