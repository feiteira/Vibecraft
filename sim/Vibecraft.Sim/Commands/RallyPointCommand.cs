namespace Vibecraft.Sim.Commands;

public sealed record RallyPointCommand : PlayerCommand
{
    public RallyPointCommand(int playerId, int buildingId, Vec2 target)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
        Target = CommandValidation.ValidatePoint(target, nameof(target));
    }

    public int BuildingId { get; }

    public Vec2 Target { get; }
}
