namespace Vibecraft.Sim.Commands;

public sealed record WarpInCommand : PlayerCommand
{
    public WarpInCommand(int playerId, string unitTypeId, Vec2 target)
        : base(playerId)
    {
        UnitTypeId = CommandValidation.ValidateTypeId(unitTypeId, nameof(unitTypeId));
        Target = CommandValidation.ValidatePoint(target, nameof(target));
    }

    public string UnitTypeId { get; }

    public Vec2 Target { get; }
}
