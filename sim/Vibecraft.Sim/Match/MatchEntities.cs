using Vibecraft.Sim.Movement;

namespace Vibecraft.Sim.Match;

public sealed record PlayerSetup(
    int PlayerId,
    string RaceId,
    int StartSlot,
    int TeamId = -1,
    IReadOnlyList<string>? StartingUnits = null,
    int? StartingLoam = null,
    int? StartingLumen = null,
    bool SpawnDefaultHeadquarters = true);

public enum UnitReading
{
    A,
    B
}

public enum UnitOrderKind
{
    Idle,
    Move,
    Gather,
    Build,
    Attack,
    AttackMove,
    Hold,
    Patrol,
    Morph,
    Integrate,
    Channel
}

public enum GatherPhase
{
    None,
    ToNode,
    Harvesting,
    ToDropOff
}

public sealed class MatchPlayer
{
    private readonly HashSet<string> _upgrades = new(StringComparer.Ordinal);

    internal MatchPlayer(int id, string raceId, int startSlot, int teamId)
    {
        Id = id;
        RaceId = raceId;
        StartSlot = startSlot;
        TeamId = teamId;
    }

    public int Id { get; }

    public string RaceId { get; }

    public int StartSlot { get; }

    public int TeamId { get; }

    public int Loam { get; internal set; }

    public int Lumen { get; internal set; }

    public bool IsEliminated { get; internal set; }

    public bool IsActive => !IsEliminated;

    public int UnitsTrained { get; internal set; }

    public int WorkersTrained { get; internal set; }

    public int UnitsLost { get; internal set; }

    public int BuildingsCompleted { get; internal set; }

    public int BuildingsLost { get; internal set; }

    public int LoamGathered { get; internal set; }

    public int LumenGathered { get; internal set; }

    /// <summary>Successfully applied player commands (used for APM/score comparison).</summary>
    public long CommandsAccepted { get; internal set; }

    /// <summary>Rejected player commands (invalid attempts; not counted toward APM).</summary>
    public long CommandsRejected { get; internal set; }

    public IReadOnlyCollection<string> Upgrades => _upgrades;

    public bool HasUpgrade(string upgradeId) => _upgrades.Contains(upgradeId);

    internal bool AddUpgrade(string upgradeId) => _upgrades.Add(upgradeId);

    public string? EdictId { get; internal set; }

    public int EdictCooldownTicks { get; internal set; }

    public int CallBannersCooldownTicks { get; internal set; }

    public int CensusCooldownTicks { get; internal set; }

    public int SurveyCooldownTicks { get; internal set; }

    public int Biomass { get; internal set; }

    public int BiomassTrickleTimer { get; internal set; }

    public int SeedCharges { get; internal set; }

    public int SeedChargeTimer { get; internal set; }

    public string? SuccessionBiomeId { get; internal set; }

    public string? PendingSuccessionBiomeId { get; internal set; }

    public int SuccessionTransitionTicks { get; internal set; }

    public int TestimonyEarthans { get; internal set; }

    public int TestimonyChoir { get; internal set; }

    public int TestimonyUnwritten { get; internal set; }

    public bool PerspectiveEarthans { get; internal set; }

    public bool PerspectiveChoir { get; internal set; }

    public bool PerspectiveUnwritten { get; internal set; }

    public int WarpCooldownTicks { get; internal set; }

    internal HashSet<string> IntegratedUnitTypes { get; } = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> IntegratedTypes => IntegratedUnitTypes;

    public bool HasPerspective(string raceId) => raceId switch
    {
        "earthans" => PerspectiveEarthans,
        "choir" => PerspectiveChoir,
        "unwritten" => PerspectiveUnwritten,
        _ => false
    };

    public bool HasIntegratedType(string unitTypeId) => IntegratedUnitTypes.Contains(unitTypeId);

    public int Insight { get; internal set; }

    public int InsightTrickleTimer { get; internal set; }

    public int ExplorationProgress { get; internal set; }

    public int AdvanceLockTicks { get; internal set; }

    public int RevisionCooldownTicks { get; internal set; }

    internal HashSet<int> SeenEnemyIds { get; } = new();

    internal bool RemoveUpgrade(string upgradeId) => _upgrades.Remove(upgradeId);
}

public enum AdvanceAssetKind
{
    Unit,
    Building,
    Research
}

public sealed class MatchAdvanceRecord
{
    internal MatchAdvanceRecord(
        int id,
        int ownerId,
        AdvanceAssetKind kind,
        int targetBuildingId,
        int? specificUnitId,
        string assetId,
        int loamDebt,
        int lumenDebt,
        int dueTick)
    {
        Id = id;
        OwnerId = ownerId;
        Kind = kind;
        TargetBuildingId = targetBuildingId;
        SpecificUnitId = specificUnitId;
        AssetId = assetId;
        LoamDebt = loamDebt;
        LumenDebt = lumenDebt;
        DueTick = dueTick;
    }

    public int Id { get; }

    public int OwnerId { get; }

    public AdvanceAssetKind Kind { get; }

    public int TargetBuildingId { get; }

    public int? SpecificUnitId { get; }

    public string AssetId { get; }

    public int LoamDebt { get; }

    public int LumenDebt { get; }

    public int DueTick { get; }
}

public sealed class MatchCanopyClearZone
{
    internal MatchCanopyClearZone(
        int id,
        int sourcePlayerId,
        Vec2 position,
        float radius,
        int remainingTicks)
    {
        Id = id;
        SourcePlayerId = sourcePlayerId;
        Position = position;
        Radius = radius;
        RemainingTicks = remainingTicks;
    }

    public int Id { get; }

    public int SourcePlayerId { get; }

    public Vec2 Position { get; }

    public float Radius { get; }

    public int RemainingTicks { get; internal set; }
}

public sealed class MatchRemains
{
    internal MatchRemains(int id, Vec2 position, int amount, int expiresAtTick)
    {
        Id = id;
        Position = position;
        InitialAmount = amount;
        Remaining = amount;
        ExpiresAtTick = expiresAtTick;
    }

    public int Id { get; }

    public Vec2 Position { get; }

    public int InitialAmount { get; }

    public int Remaining { get; internal set; }

    public int ExpiresAtTick { get; internal set; }
}

public sealed class ResourceNode
{
    internal ResourceNode(int id, ResourceKind kind, Vec2 position, int amount)
    {
        Id = id;
        Kind = kind;
        Position = position;
        InitialAmount = amount;
        Remaining = amount;
    }

    public int Id { get; }

    public ResourceKind Kind { get; }

    public Vec2 Position { get; }

    public int InitialAmount { get; }

    public int Remaining { get; internal set; }

    public int? ExtractorBuildingId { get; internal set; }

    public bool IsDepleted => Remaining <= 0;
}

public sealed class TrainingQueueEntry
{
    internal TrainingQueueEntry(string unitTypeId, int remainingTicks)
    {
        UnitTypeId = unitTypeId;
        RemainingTicks = remainingTicks;
    }

    public string UnitTypeId { get; }

    public int RemainingTicks { get; internal set; }
}

public sealed class ResearchQueueEntry
{
    internal ResearchQueueEntry(string upgradeId, int remainingTicks)
    {
        UpgradeId = upgradeId;
        RemainingTicks = remainingTicks;
    }

    public string UpgradeId { get; }

    public int RemainingTicks { get; internal set; }
}

public sealed class MatchBuilding
{
    internal MatchBuilding(
        int id,
        int ownerId,
        BuildingDefinition definition,
        Vec2 position,
        int hp,
        bool isComplete,
        int buildProgressTicks,
        UnitBody body)
    {
        Id = id;
        OwnerId = ownerId;
        TypeId = definition.Id;
        Definition = definition;
        Position = position;
        Radius = definition.Radius;
        Hp = hp;
        IsComplete = isComplete;
        BuildProgressTicks = buildProgressTicks;
        Body = body;
    }

    public int Id { get; }

    public int OwnerId { get; }

    public string TypeId { get; }

    public BuildingDefinition Definition { get; }

    public Vec2 Position { get; internal set; }

    public float Radius { get; }

    public int Hp { get; internal set; }

    public int MaxHp => Definition.MaxHp;

    public bool IsAlive { get; internal set; } = true;

    public bool IsComplete { get; internal set; }

    public bool IsRelocating { get; internal set; }

    public Vec2? RelocationTarget { get; internal set; }

    internal List<Vec2> RelocationWaypoints { get; } = new();

    internal int RelocationIndex { get; set; }

    internal float RelocationSpeed { get; set; } = 0.8f;

    public int BuildProgressTicks { get; internal set; }

    public int BuildTicksRequired => Definition.BuildTicks;

    public int? BoundNodeId { get; internal set; }

    public UnitBody Body { get; }

    internal List<TrainingQueueEntry> Queue { get; } = new();

    internal List<ResearchQueueEntry> ResearchQueue { get; } = new();

    public int QueueCount => Queue.Count;

    public int ResearchQueueCount => ResearchQueue.Count;

    public bool IsIdle => IsComplete && !IsRelocating && Queue.Count == 0 && ResearchQueue.Count == 0;

    public Vec2? RallyPoint { get; internal set; }

    /// <summary>Optional authoring tag used by trigger selectors and pre-placed entities.</summary>
    public string? Tag { get; internal set; }

    public string? AddonId { get; internal set; }

    public bool AddonComplete { get; internal set; }

    public int AddonProgressTicks { get; internal set; }

    internal int AddonWorkAccumulator { get; set; }

    public ConstructionMode ConstructionMode => Definition.ConstructionMode;

    public int InitChannelTicksRemaining { get; internal set; }

    public int ActiveAssistWorkers { get; internal set; }

    internal int AssistWorkAccumulator { get; set; }

    public bool ForagerConsumed { get; internal set; }

    public bool IsPowerStalled { get; internal set; }

    public int DraftingEchoHp { get; internal set; }

    public int DraftingEchoMaxHp => Definition.DraftingEchoMaxHp;

    public bool IsDraftStalled => !IsComplete &&
        Definition.ConstructionMode == ConstructionMode.EchoDraft && DraftingEchoHp <= 0;

    public int? AssignedWorkerId { get; internal set; }

    /// <summary>Alias kept for callers using the shorter construction channel name.</summary>
    public int InitChannelRemainingTicks => InitChannelTicksRemaining;
}

public sealed class ActiveStatusEffect
{
    internal ActiveStatusEffect(StatusEffectDefinition definition, int sourceOwnerId, int durationBonus = 0)
    {
        Definition = definition;
        SourceOwnerId = sourceOwnerId;
        RemainingTicks = definition.DurationTicks + durationBonus;
    }

    public StatusEffectDefinition Definition { get; }

    public int SourceOwnerId { get; }

    public int RemainingTicks { get; internal set; }
}

public sealed class MatchStandard
{
    internal MatchStandard(
        int id,
        int ownerId,
        int sourceUnitId,
        Vec2 position,
        int maxHp,
        float auraRadius)
    {
        Id = id;
        OwnerId = ownerId;
        SourceUnitId = sourceUnitId;
        Position = position;
        MaxHp = maxHp;
        Hp = maxHp;
        AuraRadius = auraRadius;
    }

    public int Id { get; }

    public int OwnerId { get; }

    public int SourceUnitId { get; }

    public Vec2 Position { get; internal set; }

    public float Radius => 0.24f;

    public int MaxHp { get; }

    public int Hp { get; internal set; }

    public float AuraRadius { get; }

    public bool IsAlive { get; internal set; } = true;
}

public sealed class MatchWatchtower
{
    internal MatchWatchtower(string id, Vec2 position, double vision, float captureRadius)
    {
        Id = id;
        Position = position;
        Vision = vision;
        CaptureRadius = captureRadius;
    }

    public string Id { get; }

    public Vec2 Position { get; }

    public double Vision { get; }

    public float CaptureRadius { get; }

    public int? ControllingTeamId { get; internal set; }

    public bool IsContested { get; internal set; }
}

public sealed class MatchDestructible
{
    internal MatchDestructible(
        int id,
        string definitionId,
        Vec2 position,
        float radius,
        int maxHp,
        UnitBody body)
    {
        Id = id;
        DefinitionId = definitionId;
        Position = position;
        Radius = radius;
        MaxHp = maxHp;
        Hp = maxHp;
        Body = body;
    }

    public int Id { get; }

    public string DefinitionId { get; }

    public Vec2 Position { get; }

    public float Radius { get; }

    public int Hp { get; internal set; }

    public int MaxHp { get; }

    public bool IsAlive { get; internal set; } = true;

    public UnitBody Body { get; }
}

public sealed class MatchProcessionField
{
    internal MatchProcessionField(
        int id,
        int ownerId,
        int sourceUnitId,
        Vec2 position,
        float radius,
        int durationTicks)
    {
        Id = id;
        OwnerId = ownerId;
        SourceUnitId = sourceUnitId;
        Position = position;
        Radius = radius;
        InitialDurationTicks = durationTicks;
        RemainingTicks = durationTicks;
    }

    public int Id { get; }

    public int OwnerId { get; }

    public int SourceUnitId { get; }

    public Vec2 Position { get; }

    public float Radius { get; }

    public int InitialDurationTicks { get; }

    public int RemainingTicks { get; internal set; }
}

public sealed class MatchProjectile
{
    internal MatchProjectile(
        int id,
        int ownerId,
        MatchUnit source,
        int targetEntityId,
        Vec2 position,
        float speed)
    {
        Id = id;
        OwnerId = ownerId;
        Source = source;
        TargetEntityId = targetEntityId;
        Position = position;
        Speed = speed;
    }

    public int Id { get; }

    public int OwnerId { get; }

    public int SourceUnitId => Source.Id;

    public int TargetEntityId { get; }

    public Vec2 Position { get; internal set; }

    public float Speed { get; }

    internal MatchUnit Source { get; }

    internal int RemainingTicks { get; set; } = 240;

    internal bool IsAlive { get; set; } = true;
}

public sealed class MatchUnit
{
    internal MatchUnit(
        int id,
        int ownerId,
        UnitDefinition definition,
        UnitBody body)
    {
        Id = id;
        OwnerId = ownerId;
        TypeId = definition.Id;
        Definition = definition;
        Body = body;
        MaxHp = definition.MaxHp;
        Hp = definition.MaxHp;
        Shield = definition.Shields;
    }

    public int Id { get; }

    public int OwnerId { get; internal set; }

    public string TypeId { get; internal set; }

    public UnitDefinition Definition { get; internal set; }

    public UnitBody Body { get; internal set; }

    public int Hp { get; internal set; }

    public int MaxHp { get; internal set; }

    public int Shield { get; internal set; }

    public int MaxShield => Definition.Shields;

    public int TransportCapacity => Definition.TransportCapacity;

    public bool IsCarried { get; internal set; }

    internal List<MatchUnit> CargoUnits { get; } = new();

    public IReadOnlyList<MatchUnit> Cargo => CargoUnits;

    public int CargoUsedCapacity => CargoUnits.Sum(unit => unit.Definition.Supply);

    internal string? MorphId { get; set; }

    internal int MorphRemainingTicks { get; set; }

    public bool IsAlive { get; internal set; } = true;

    internal bool ConsumedSilently { get; set; }

    internal Dictionary<string, int> AbilityCooldowns { get; } = new(StringComparer.Ordinal);

    internal List<ActiveStatusEffect> ActiveStatuses { get; } = new();

    public IReadOnlyList<ActiveStatusEffect> StatusEffects => ActiveStatuses;

    public bool IsStealthed => ActiveStatuses.Any(status => status.Definition.Stealth);

    public int StandardCooldownTicks { get; internal set; }

    public int? ExpiresAtTick { get; internal set; }

    public bool IsWilling { get; internal set; }

    public bool DecoyAvailable { get; internal set; }

    public bool IsEcho { get; internal set; }

    public int? EchoUnitId { get; internal set; }

    public int? EchoOfUnitId { get; internal set; }

    public int EchoReformTicks { get; internal set; }

    public int TransposeCooldownTicks { get; internal set; }

    public UnitReading Reading { get; internal set; } = UnitReading.A;

    public int ReadingSwapCooldownTicks { get; internal set; }

    public int? IntegrationTargetId { get; internal set; }

    public int IntegrationRemainingTicks { get; internal set; }

    public int IntegrationStartedTick { get; internal set; }

    public string? ChannelAbilityId { get; internal set; }

    public int ChannelTicksRemaining { get; internal set; }

    public int ChannelTotalTicks { get; internal set; }

    public int ChannelStartedTick { get; internal set; }

    public int ChannelTargetEntityId { get; internal set; } = -1;

    public int ChannelDamageBaselineTick { get; internal set; }

    internal void ApplyStatus(StatusEffectDefinition definition, int sourceOwnerId, int durationBonus = 0)
    {
        var existing = ActiveStatuses.FirstOrDefault(status => status.Definition.Id == definition.Id);
        if (existing is not null)
        {
            existing.RemainingTicks = Math.Max(existing.RemainingTicks, definition.DurationTicks + durationBonus);
            return;
        }

        ActiveStatuses.Add(new ActiveStatusEffect(definition, sourceOwnerId, durationBonus));
    }

    public int GetAbilityCooldownRemaining(string abilityId) =>
        AbilityCooldowns.TryGetValue(abilityId, out var remaining) ? Math.Max(0, remaining) : 0;

    public bool IsIdle => Order == UnitOrderKind.Idle;

    public UnitOrderKind Order { get; internal set; }

    /// <summary>Optional authoring tag used by trigger selectors and pre-placed entities.</summary>
    public string? Tag { get; internal set; }

    /// <summary>Optional stable authored id of a pre-placed unit.</summary>
    public string? AuthoredId { get; internal set; }

    public string? DisplayName { get; internal set; }

    public StoryUnitRole? StoryRole { get; internal set; }

    public StoryRevivePolicy? RevivePolicy { get; internal set; }

    public IReadOnlyList<BossPhaseDefinition>? BossPhases { get; internal set; }

    public bool PreplacedInvulnerable { get; internal set; }

    public bool StoryInvulnerable { get; internal set; }

    internal int BuildStallTicks { get; set; }

    public bool Invulnerable => PreplacedInvulnerable || StoryInvulnerable;

    public float DamageMultiplier { get; internal set; } = 1f;

    public float FacingDeg { get; internal set; }

    public StoryAnimationClip? ForcedClip { get; internal set; }

    /// <summary>
    /// While the current tick is below this value the unit is under scripted
    /// (trigger) control and AI bots must not override its orders.
    /// </summary>
    public int ScriptedOrderLockUntilTick { get; internal set; }

    public int? GatherNodeId => Order == UnitOrderKind.Gather ? GatherTargetNodeId : null;

    internal int? GatherTargetNodeId { get; set; }

    internal GatherPhase GatherPhase { get; set; }

    internal ResourceKind? CarriedKind { get; set; }

    internal int CarriedAmount { get; set; }

    internal int HarvestProgressTicks { get; set; }

    internal int? BuildBuildingId { get; set; }

    public int? BuildTargetBuildingId => Order == UnitOrderKind.Build ? BuildBuildingId : null;

    public int? AttackTargetId { get; internal set; }

    internal bool HasAttackMoveGoal { get; set; }

    internal Vec2 AttackMoveGoal { get; set; }

    internal bool HasPatrolRoute { get; set; }

    internal Vec2 PatrolOrigin { get; set; }

    internal Vec2 PatrolTarget { get; set; }

    internal bool PatrolHeadingToTarget { get; set; }

    internal int CooldownTicks { get; set; }

    internal int LastDamagedTick { get; set; } = -100000;

    internal int LastCombatTick { get; set; } = -100000;

    internal int RepathTicks { get; set; }

    internal bool HasPathTarget { get; set; }

    internal Vec2 PathTarget { get; set; }
}
