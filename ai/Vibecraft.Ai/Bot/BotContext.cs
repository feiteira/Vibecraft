using Vibecraft.Ai.Belief;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Bot;

public sealed record BotContext(
    int PlayerId,
    int Tick,
    IReadOnlyList<OwnUnit> OwnUnits,
    IBeliefState Belief,
    BotEconomy? Economy = null,
    IReadOnlyList<OwnBuilding>? OwnBuildings = null,
    IReadOnlyList<BotResourceNode>? ResourceNodes = null,
    TeamCoordinator? Team = null,
    IReadOnlyList<ObservedProcessionField>? ProcessionFields = null,
    IReadOnlyList<ObservedCanopyClearZone>? CanopyClearZones = null,
    IReadOnlyList<string>? AllowedUnits = null,
    IReadOnlyList<string>? AllowedBuildings = null,
    IReadOnlyList<string>? AllowedUpgrades = null,
    IReadOnlyList<string>? AllowedAddons = null,
    bool AiPaused = false,
    CampaignDifficulty Difficulty = CampaignDifficulty.Standard,
    StoryObservation? StoryObservation = null)
{
    public bool IsUnitAllowed(string unitTypeId) =>
        AllowedUnits is null || AllowedUnits.Contains(unitTypeId, StringComparer.Ordinal);

    public bool IsBuildingAllowed(string buildingTypeId) =>
        AllowedBuildings is null || AllowedBuildings.Contains(buildingTypeId, StringComparer.Ordinal);

    public bool IsUpgradeAllowed(string upgradeId) =>
        AllowedUpgrades is null || AllowedUpgrades.Contains(upgradeId, StringComparer.Ordinal);

    public bool IsAddonAllowed(string addonId) =>
        AllowedAddons is null || AllowedAddons.Contains(addonId, StringComparer.Ordinal);
}
