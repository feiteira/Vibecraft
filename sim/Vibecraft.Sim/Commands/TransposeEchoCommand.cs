namespace Vibecraft.Sim.Commands;

public sealed record TransposeEchoCommand : PlayerCommand
{
    public TransposeEchoCommand(int playerId, int unitId)
        : base(playerId)
    {
        UnitId = CommandValidation.ValidateEntityId(unitId, nameof(unitId));
    }

    public int UnitId { get; }
}
