namespace Vibecraft.Sim.Commands;

public sealed record PatrolUnitsCommand : PlayerCommand
{
    public PatrolUnitsCommand(int playerId, IEnumerable<int> unitIds, Vec2 target)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
        Target = CommandValidation.ValidatePoint(target, nameof(target));
    }

    public IReadOnlyList<int> UnitIds { get; }

    public Vec2 Target { get; }
}
