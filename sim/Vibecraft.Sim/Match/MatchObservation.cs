using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed record MatchEconomyObservation(
    int Loam,
    int Lumen,
    int SupplyUsed,
    int SupplyCap,
    string? EdictId = null,
    int EdictCooldownTicks = 0,
    int CallBannersCooldownTicks = 0,
    int CensusCooldownTicks = 0,
    int SurveyCooldownTicks = 0,
    int Biomass = 0,
    int SeedCharges = 0,
    int SeedChargeCap = 0,
    string? SuccessionBiomeId = null,
    string? PendingSuccessionBiomeId = null,
    int SuccessionTransitionTicks = 0,
    int TestimonyEarthans = 0,
    int TestimonyChoir = 0,
    int TestimonyUnwritten = 0,
    bool PerspectiveEarthans = false,
    bool PerspectiveChoir = false,
    bool PerspectiveUnwritten = false,
    int WarpCooldownTicks = 0,
    int Insight = 0,
    int AdvanceDebtLoam = 0,
    int AdvanceDebtLumen = 0,
    int AdvanceDueTicks = 0,
    int AdvanceLockTicks = 0,
    int RevisionCooldownTicks = 0,
    IReadOnlyList<string>? UpgradeIds = null);

public sealed record ObservedUnit(
    int UnitId,
    string UnitTypeId,
    Vec2 Position,
    MovementClass MovementClass,
    float Radius,
    bool IsIdle,
    int? GatherNodeId,
    int Hp,
    int MaxHp,
    int StandardCooldownTicks = 0,
    bool HasPlantedStandard = false,
    string Reading = "A",
    int Shield = 0,
    int MaxShield = 0,
    bool IsSilenced = false,
    bool IsObserved = false,
    IReadOnlyDictionary<string, int>? AbilityCooldowns = null,
    bool IsScriptedLocked = false,
    int? BuildTargetBuildingId = null,
    string? Tag = null,
    string? DisplayName = null,
    StoryUnitRole? StoryRole = null,
    bool Invulnerable = false);

public sealed record ObservedBuilding(
    int BuildingId,
    string BuildingTypeId,
    BuildingRole Role,
    Vec2 Position,
    float Radius,
    bool IsComplete,
    int QueueCount,
    bool IsIdle,
    int Hp,
    int MaxHp,
    int? BoundNodeId,
    IReadOnlyList<string>? QueueUnitTypeIds = null,
    IReadOnlyList<string>? ResearchQueueUpgradeIds = null,
    int ResearchQueueCount = 0,
    IReadOnlyList<int>? QueueRemainingTicks = null,
    IReadOnlyList<int>? ResearchQueueRemainingTicks = null,
    string? AddonId = null,
    bool AddonComplete = false,
    Vec2? RallyPoint = null,
    ConstructionMode ConstructionMode = ConstructionMode.WorkerChannel,
    bool IsPowerStalled = false,
    bool IsDraftStalled = false,
    int DraftingEchoHp = 0,
    int DraftingEchoMaxHp = 0,
    bool IsPowered = true,
    int InitChannelTicksRemaining = 0,
    bool ForagerConsumed = false);

public sealed record ObservedNode(
    int NodeId,
    ResourceKind Kind,
    Vec2 Position,
    int Remaining,
    bool HasOwnHearthtap);

public sealed record VisibleEntity(
    int EntityId,
    string TypeId,
    Vec2 Position,
    bool IsBuilding,
    int Hp = 0,
    int MaxHp = 0,
    int Shield = 0,
    int MaxShield = 0);

public sealed record ObservedProcessionField(
    int OwnerId,
    Vec2 Position,
    float Radius,
    int RemainingTicks);

public sealed record ObservedCanopyClearZone(
    int SourcePlayerId,
    Vec2 Position,
    float Radius,
    int RemainingTicks);

public sealed record MatchObservation(
    int PlayerId,
    int Tick,
    MatchEconomyObservation Economy,
    IReadOnlyList<ObservedUnit> OwnUnits,
    IReadOnlyList<ObservedBuilding> OwnBuildings,
    IReadOnlyList<ObservedNode> Nodes,
    IReadOnlyList<VisibleEntity> VisibleEnemies,
    IReadOnlyList<ObservedProcessionField>? OwnProcessionFields = null,
    IReadOnlyList<ObservedCanopyClearZone>? CanopyClearZones = null,
    StoryObservation? StoryObservation = null,
    IReadOnlyList<string>? AllowedUnits = null,
    IReadOnlyList<string>? AllowedBuildings = null,
    IReadOnlyList<string>? AllowedUpgrades = null,
    IReadOnlyList<string>? AllowedAddons = null,
    bool AiPaused = false,
    CampaignDifficulty Difficulty = CampaignDifficulty.Standard)
{
    public StoryObservation? Story => StoryObservation;

    public int StoryTick => StoryObservation?.StoryTick ?? 0;

    public IReadOnlyList<string>? RosterUnits => AllowedUnits;

    public IReadOnlyList<string>? RosterBuildings => AllowedBuildings;

    public IReadOnlyList<string>? RosterUpgrades => AllowedUpgrades;

    public IReadOnlyList<string>? RosterAddons => AllowedAddons;
}
