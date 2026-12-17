namespace Vibecraft.Sim.Commands;

public sealed record HoldUnitsCommand : PlayerCommand
{
    public HoldUnitsCommand(int playerId, IEnumerable<int> unitIds)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
    }

    public IReadOnlyList<int> UnitIds { get; }
}
