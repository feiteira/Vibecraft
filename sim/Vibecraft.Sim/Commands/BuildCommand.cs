namespace Vibecraft.Sim.Commands;

public sealed record BuildCommand : PlayerCommand
{
    public BuildCommand(int playerId, IEnumerable<int> unitIds, string buildingTypeId, Vec2 target)
        : base(playerId)
    {
        UnitIds = CommandValidation.CopyUnitIds(unitIds);
        BuildingTypeId = CommandValidation.ValidateTypeId(buildingTypeId, nameof(buildingTypeId));
        Target = CommandValidation.ValidatePoint(target, nameof(target));
    }

    public IReadOnlyList<int> UnitIds { get; }

    public string BuildingTypeId { get; }

    public Vec2 Target { get; }
}
