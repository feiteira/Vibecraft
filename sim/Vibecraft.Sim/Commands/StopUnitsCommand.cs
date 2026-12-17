namespace Vibecraft.Sim.Commands;

public sealed record StopUnitsCommand : PlayerCommand
{
    public StopUnitsCommand(int playerId, IEnumerable<int> unitIds)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
    }

    public IReadOnlyList<int> UnitIds { get; }
}
