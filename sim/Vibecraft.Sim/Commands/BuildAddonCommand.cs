namespace Vibecraft.Sim.Commands;

public sealed record BuildAddonCommand : PlayerCommand
{
    public BuildAddonCommand(int playerId, int buildingId, string addonId)
        : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
        AddonId = CommandValidation.ValidateTypeId(addonId, nameof(addonId));
    }

    public int BuildingId { get; }

    public string AddonId { get; }
}
