namespace Vibecraft.Sim.Commands;

public sealed record GatherCommand : PlayerCommand
{
    public GatherCommand(int playerId, IEnumerable<int> unitIds, int nodeId)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
        NodeId = CommandValidation.ValidateEntityId(nodeId, nameof(nodeId));
    }

    public IReadOnlyList<int> UnitIds { get; }

    public int NodeId { get; }
}
