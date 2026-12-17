namespace Vibecraft.Sim.Commands;

public sealed record HatchBroodCommand : PlayerCommand
{
    public HatchBroodCommand(int playerId, string unitTypeId)
        : base(playerId)
    {
        UnitTypeId = CommandValidation.ValidateTypeId(unitTypeId, nameof(unitTypeId));
    }

    public string UnitTypeId { get; }
}
