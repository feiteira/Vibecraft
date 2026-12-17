namespace Vibecraft.Sim.Commands;

public sealed record AttackCommand : PlayerCommand
{
    public AttackCommand(int playerId, IEnumerable<int> unitIds, int targetId)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
        TargetId = CommandValidation.ValidateEntityId(targetId, nameof(targetId));
    }

    public IReadOnlyList<int> UnitIds { get; }

    public int TargetId { get; }
}
