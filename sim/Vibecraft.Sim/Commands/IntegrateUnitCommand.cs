namespace Vibecraft.Sim.Commands;

public sealed record IntegrateUnitCommand : PlayerCommand
{
    public IntegrateUnitCommand(int playerId, int casterUnitId, int targetEntityId)
        : base(playerId)
    {
        CasterUnitId = CommandValidation.ValidateEntityId(casterUnitId, nameof(casterUnitId));
        TargetEntityId = CommandValidation.ValidateEntityId(targetEntityId, nameof(targetEntityId));
    }

    public int CasterUnitId { get; }

    public int TargetEntityId { get; }
}
