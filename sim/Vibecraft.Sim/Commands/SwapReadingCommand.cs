namespace Vibecraft.Sim.Commands;

public sealed record SwapReadingCommand : PlayerCommand
{
    public SwapReadingCommand(int playerId, int unitId)
        : base(playerId)
    {
        UnitId = CommandValidation.ValidateEntityId(unitId, nameof(unitId));
    }

    public int UnitId { get; }
}
