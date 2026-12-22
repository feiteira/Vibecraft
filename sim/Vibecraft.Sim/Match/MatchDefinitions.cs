using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public enum BuildingRole
{
    Headquarters,
    Production,
    Supply,
    Hearthtap,
    Tech
}

public enum ResourceKind
{
    Loam,
    Lumen
}

public enum MatchOutcome
{
    Ongoing,
    Winner,
    Draw
}

public enum DamageTag
{
    Light,
    Armored,
    Biological,
    Mechanical,
    Massive
}

public enum ConstructionMode
{
    WorkerChannel,
    WorkerMutate,
    CanopySeed,
    AutonomousWarp,
    EchoDraft,
    FrameRemote
}

public sealed record WaterTraits(
    int DamageBonus,
    double VisionBonus,
    int Regen,
    string Summary)
{
    public static WaterTraits None { get; } = new(0, 0.0, 0, "No special water bonus.");
}

public sealed record UnitDefinition(
    string Id,
    string RaceId,
    string Name,
    string Role,
    bool IsWorker,
    MovementClass MovementClass,
    float Radius,
    float Mass,
    float Speed,
    double Vision,
    int MaxHp,
    int AttackDamage,
    float AttackRange,
    int AttackCooldownTicks,
    int TrainTicks,
    int Loam,
    int Lumen,
    int Supply,
    int Armor,
    int Shields,
    IReadOnlyList<DamageTag> Tags,
    int BonusDamage,
    DamageTag? BonusVs,
    WaterTraits WaterTraits,
    IReadOnlyList<string> Abilities,
    int TransportCapacity,
    bool IsDetector,
    string? RequiresUpgradeId,
    bool Hatchable = false,
    bool Warpable = false);

public enum AbilityTargetMode
{
    Self,
    FriendlyUnit,
    EnemyUnit,
    AlliedArea,
    HostileArea
}

public enum AbilityEffectKind
{
    Heal,
    RestoreShield,
    Damage,
    AreaDamage,
    ApplyStatus,
    Reveal,
    DeployProcessionField
}

public sealed record StatusEffectDefinition(
    string Id,
    string Name,
    string Description,
    int DurationTicks,
    int AttackBonus,
    int ArmorBonus,
    double VisionBonus,
    float SpeedMultiplier,
    bool DisablesMovement,
    int DamagePerSecond,
    int HealPerSecond,
    bool Stealth,
    bool SilencesAbilities = false,
    bool BreaksLattice = false);

public sealed record AbilityDefinition(
    string Id,
    string RaceId,
    string Name,
    string Description,
    string UnitId,
    AbilityTargetMode TargetMode,
    AbilityEffectKind Effect,
    int Amount,
    float Radius,
    float Range,
    int CooldownTicks,
    string? StatusEffectId,
    int ChannelTicks = 0,
    bool InterruptOnDamage = true);

public sealed record AddonDefinition(
    string Id,
    string RaceId,
    string Name,
    string Description,
    string AttachesToBuildingId,
    int Loam,
    int Lumen,
    int BuildTicks,
    int MaxHp,
    int ProductionSpeedBonusPercent);

public sealed record MorphDefinition(
    string Id,
    string RaceId,
    string Name,
    string Description,
    string FromUnitId,
    string ToUnitId,
    int Loam,
    int Lumen,
    int MorphTicks,
    string? RequiresUpgradeId);

public sealed record UpgradeDefinition(
    string Id,
    string RaceId,
    string Name,
    string Description,
    string BuildingId,
    int Loam,
    int Lumen,
    int ResearchTicks,
    int AttackBonus,
    int ArmorBonus,
    double VisionBonus,
    string? RequiresUpgradeId,
    string? RequiredAddonId = null,
    int StandardHpBonus = 0,
    int StandardAuraRadiusBonus = 0,
    int EdictCooldownReductionTicks = 0,
    int CensusSurveyCooldownReductionTicks = 0,
    int ProductionSpeedBonusPercent = 0,
    int PackTacticsCapBonus = 0,
    int SeedChargeCapBonus = 0,
    int SeedRegenReductionTicks = 0,
    int SuccessionCostReduction = 0,
    int SuccessionTransitionReductionTicks = 0,
    int LatticeArmorBonus = 0,
    double LatticeRadiusBonus = 0.0,
    int WelcomeDurationBonusTicks = 0,
    int TestimonyBonus = 0,
    int InsightBonus = 0,
    int EchoReformReductionTicks = 0,
    int MaxDebtBonus = 0,
    int AdvanceSurchargeReductionPercent = 0,
    double FrameRadiusBonus = 0.0);

public sealed record BuildingDefinition(
    string Id,
    string RaceId,
    string Name,
    BuildingRole Role,
    int Loam,
    int Lumen,
    int MaxHp,
    int BuildTicks,
    int Vision,
    float Radius,
    int SupplyProvided,
    bool DropOff,
    IReadOnlyList<string> Trains,
    int Armor,
    IReadOnlyList<string> Researches,
    IReadOnlyList<string> Addons,
    float AuraRadius,
    int AuraAttackBonus,
    int AuraArmorBonus,
    double AuraVisionBonus,
    string AuraName,
    bool CanDecamp,
    float CanopyRadius = 0f,
    float ProcessionRadius = 0f,
    float FrameRadius = 0f,
    string? RequiresBuildingId = null,
    ConstructionMode ConstructionMode = ConstructionMode.WorkerChannel,
    bool RequiresCanopy = false,
    bool RequiresProcessionPower = false,
    int InitChannelTicks = 0,
    bool AllowMultiWorkerAssist = false,
    int FrameSpeedBonusPercent = 0,
    int DraftingEchoMaxHp = 0);

public sealed record RaceDefinition(
    string Id,
    string Name,
    string WorkerUnitId,
    IReadOnlyList<string> UnitIds,
    IReadOnlyList<string> BuildingIds);

public sealed record HarvestRules(
    int LoamCarry,
    int LumenCarry,
    int LoamTicksPerUnit,
    int LumenTicksPerUnit,
    float HarvestRange,
    float DropOffBuffer,
    float BuildRangeBuffer);

public sealed record StartLocation(int Slot, Vec2 Center);

public sealed record ResourceNodeDefinition(ResourceKind Kind, Vec2 Position, int Amount);
