namespace Vibecraft.Sim.Commands;

public sealed record ResumeBuildCommand : PlayerCommand
{
    public ResumeBuildCommand(int playerId, IEnumerable<int> unitIds, int buildingId)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }

    public IReadOnlyList<int> UnitIds { get; }

    public int BuildingId { get; }
}
