namespace Vibecraft.Sim.Commands;

public sealed record ResearchUpgradeCommand : PlayerCommand
{
    public ResearchUpgradeCommand(int playerId, int buildingId, string upgradeId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
        UpgradeId = CommandValidation.ValidateTypeId(upgradeId, nameof(upgradeId));
    }

    public int BuildingId { get; }

    public string UpgradeId { get; }
}
