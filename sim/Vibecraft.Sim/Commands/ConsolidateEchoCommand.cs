namespace Vibecraft.Sim.Commands;

public sealed record ConsolidateEchoCommand : PlayerCommand
{
    public ConsolidateEchoCommand(int playerId, int unitId)
        : base(playerId)
    {
        UnitId = CommandValidation.ValidateEntityId(unitId, nameof(unitId));
    }

    public int UnitId { get; }
}
