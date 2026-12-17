namespace Vibecraft.Sim.Commands;

public sealed record MorphUnitCommand : PlayerCommand
{
    public MorphUnitCommand(int playerId, int unitId, string morphId)
        : base(playerId)
    {
        UnitId = CommandValidation.ValidateEntityId(unitId, nameof(unitId));
        MorphId = CommandValidation.ValidateTypeId(morphId, nameof(morphId));
    }

    public int UnitId { get; }

    public string MorphId { get; }
}
