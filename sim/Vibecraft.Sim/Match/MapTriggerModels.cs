namespace Vibecraft.Sim.Match;

/// <summary>Shape of a named map area used by triggers and the editor.</summary>
public enum MapAreaShape
{
    Rect,
    Circle
}

/// <summary>
/// A named rectangular or circular region on the map. Areas are referenced by
/// trigger conditions and tasks (for example "unit in Area X").
/// </summary>
public sealed record MapAreaDefinition(
    string Id,
    string Name,
    MapAreaShape Shape,
    Vec2 Min,
    Vec2 Max,
    Vec2 Center,
    float Radius,
    string Color = "#55d6ff")
{
    /// <summary>Inclusive AABB check for rectangles and squared-distance check for circles.</summary>
    public bool Contains(Vec2 point) => Shape switch
    {
        MapAreaShape.Rect => point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y,
        _ => Vec2.DistanceSquared(point, Center) <= Radius * Radius
    };

    /// <summary>Representative point used as an order/spawn/ping target.</summary>
    public Vec2 TargetPoint => Shape == MapAreaShape.Rect
        ? new Vec2((Min.X + Max.X) * 0.5f, (Min.Y + Max.Y) * 0.5f)
        : Center;
}

/// <summary>How a scenario player slot is controlled.</summary>
public enum ScenarioSlotController
{
    Default,
    Human,
    Ai,
    Scripted
}

/// <summary>
/// Per-slot defaults for custom scenarios and playtesting. <see cref="SpawnDefaultHeadquarters"/>
/// can be disabled for pure tactical/escort/ambush maps that rely on pre-placed entities.
/// </summary>
public sealed record ScenarioPlayerSlotDefinition(
    int Slot,
    string? DefaultRace = null,
    int? TeamId = null,
    ScenarioSlotController Controller = ScenarioSlotController.Default,
    int? StartingLoam = null,
    int? StartingLumen = null,
    bool SpawnDefaultHeadquarters = true,
    ScenarioRosterRestriction? Roster = null);

/// <summary>A unit placed directly on the map at load time.</summary>
public sealed record PreplacedUnitDefinition(
    string Id,
    int OwnerSlot,
    string UnitTypeId,
    Vec2 Position,
    string? Tag = null,
    string InitialOrder = "idle",
    string? DisplayName = null,
    StoryUnitRole? StoryRole = null,
    bool Invulnerable = false,
    StoryRevivePolicy? RevivePolicy = null,
    float HpMultiplier = 1f,
    float DamageMultiplier = 1f,
    float FacingDeg = 0f,
    IReadOnlyList<BossPhaseDefinition>? BossPhases = null);

/// <summary>A building placed directly on the map at load time.</summary>
public sealed record PreplacedBuildingDefinition(
    string Id,
    int OwnerSlot,
    string BuildingTypeId,
    Vec2 Position,
    bool IsComplete = true,
    string? Tag = null);

/// <summary>
/// Selects a subset of alive units/buildings relative to the reference human
/// player (the lowest player id). Owner tokens: any, player, ally, enemy,
/// slot:N, team:N.
/// </summary>
public sealed record UnitSelectorFilter(
    string Owner = "any",
    string? AreaId = null,
    string? UnitTypeId = null,
    string? Tag = null,
    bool ExcludeEchoes = true,
    bool OnlyIdle = false);

public enum ComparisonOperator
{
    GreaterOrEqual,
    Greater,
    Equal,
    NotEqual,
    LessOrEqual,
    Less
}

/// <summary>The eighteen deterministic condition kinds supported by the trigger engine.</summary>
public enum TriggerConditionKind
{
    UnitInArea,
    BuildingInArea,
    ElapsedTicks,
    UnitCount,
    BuildingCount,
    PlayerResources,
    WatchtowerControlled,
    DestructibleDestroyed,
    VariableCompare,
    TriggerFired,
    ObjectiveState,
    StorySequenceFinished,
    UnitHealthPercentBelow,
    UnitDead,
    StoryChoiceSelected,
    CampaignFlagCompare,
    DifficultyCompare,
    QuietZoneState
}

/// <summary>
/// A single trigger condition. Only the fields relevant to <see cref="Kind"/> are
/// read; every condition supports <see cref="Negate"/>.
/// </summary>
public sealed record TriggerConditionDefinition(
    TriggerConditionKind Kind,
    string Owner = "any",
    string? AreaId = null,
    string? UnitTypeId = null,
    string? BuildingTypeId = null,
    string? Tag = null,
    ComparisonOperator Operator = ComparisonOperator.GreaterOrEqual,
    int Count = 1,
    int Ticks = 0,
    string? ResourceKind = null,
    int Amount = 0,
    string? TargetId = null,
    string? VariableName = null,
    int Value = 1,
    bool Negate = false,
    bool ExcludeEchoes = true,
    bool OnlyIdle = false,
    string? StateToken = null);

/// <summary>The forty deterministic task kinds supported by the trigger engine.</summary>
public enum TriggerTaskKind
{
    OrderUnitsAttackMove,
    OrderUnitsMove,
    OrderUnitsPatrol,
    OrderUnitsHold,
    OrderUnitsStop,
    SpawnUnits,
    SpawnBuilding,
    RemoveUnits,
    GrantResources,
    ShowMessage,
    PingMinimap,
    RevealArea,
    SetVariable,
    SetTriggerEnabled,
    EndMatch,
    PlayStorySequence,
    ShowDialogue,
    ShowStoryChoice,
    PlayBark,
    CameraShot,
    EndCameraShot,
    Letterbox,
    FadeScreen,
    SetHudVisible,
    PlayAudio,
    SetMusicMood,
    SetAtmosphere,
    SpawnVfxCue,
    LockInput,
    UnlockInput,
    AddObjective,
    CompleteObjective,
    FailObjective,
    UpdateObjectiveCounter,
    ChoreographUnits,
    SetAiPaused,
    UnlockRoster,
    SetCampaignFlag,
    ModifyTerrain,
    SetQuietZone
}

/// <summary>
/// A single trigger task. Only the fields relevant to <see cref="Kind"/> are read.
/// </summary>
public sealed record TriggerTaskDefinition(
    TriggerTaskKind Kind,
    string Owner = "any",
    string? SourceAreaId = null,
    string? TargetAreaId = null,
    Vec2? TargetPosition = null,
    string? UnitTypeId = null,
    string? BuildingTypeId = null,
    string? Tag = null,
    int Count = 1,
    int LockTicks = 300,
    string? PostSpawnOrder = null,
    string? OrderTargetAreaId = null,
    Vec2? OrderTargetPosition = null,
    string? KillMode = null,
    int Loam = 0,
    int Lumen = 0,
    string? Speaker = null,
    string? Text = null,
    int DurationTicks = 0,
    string? PingKind = null,
    float Radius = 0f,
    string? VariableName = null,
    string? VariableOp = null,
    int Value = 0,
    string? TargetTriggerId = null,
    bool EnabledValue = true,
    bool ExcludeEchoes = true,
    bool OnlyIdle = false,
    string? TargetId = null,
    string? PortraitOrFlipbookId = null,
    string? StateToken = null,
    float Intensity = 0f,
    IReadOnlyList<StoryChoiceOption>? Options = null,
    IReadOnlyList<string>? Ids = null,
    string? DisplayName = null,
    StoryUnitRole? StoryRole = null,
    float FacingDeg = 0f,
    StoryRevivePolicy? RevivePolicy = null);

public enum TriggerConditionLogic
{
    All,
    Any
}

/// <summary>
/// A condition/task trigger. Conditions are evaluated with ALL (AND) or ANY (OR)
/// logic; when satisfied the tasks run in order.
/// </summary>
public sealed record MapTriggerDefinition(
    string Id,
    string Name,
    bool Enabled = true,
    bool Repeatable = false,
    int CooldownTicks = 0,
    int MaxExecutions = 0,
    TriggerConditionLogic ConditionLogic = TriggerConditionLogic.All,
    IReadOnlyList<TriggerConditionDefinition>? Conditions = null,
    IReadOnlyList<TriggerTaskDefinition>? Tasks = null)
{
    public IReadOnlyList<TriggerConditionDefinition> ConditionList => Conditions ?? Array.Empty<TriggerConditionDefinition>();

    public IReadOnlyList<TriggerTaskDefinition> TaskList => Tasks ?? Array.Empty<TriggerTaskDefinition>();
}

/// <summary>Optional competitive/authoring metadata carried by a v2 map.</summary>
public sealed record MapMetadata(
    string? Layout = null,
    string? Symmetry = null,
    string? Author = null,
    string? Description = null,
    int? BasesPerPlayer = null,
    int? LoamPerPlayer = null,
    int? LumenPerPlayer = null,
    int? PathingTiles = null,
    int? WaterRoutes = null);

/// <summary>Deterministic per-trigger runtime state.</summary>
public sealed class TriggerRuntimeState
{
    internal TriggerRuntimeState(bool enabled)
    {
        Enabled = enabled;
    }

    public bool Enabled { get; internal set; }

    public int ExecutionCount { get; internal set; }

    public int LastExecutedTick { get; internal set; } = -1;

    public int CooldownUntilTick { get; internal set; }
}

/// <summary>A single trigger execution, useful for editor playtest logs and MCP.</summary>
public sealed record MapTriggerExecutionRecord(
    int Tick,
    string TriggerId,
    IReadOnlyList<string> TasksExecuted);

/// <summary>A dialogue/banner message pushed by a show_message task.</summary>
public sealed record MapTriggerMessage(
    int Tick,
    string Speaker,
    string Text,
    int DurationTicks);

/// <summary>A minimap/3D ping pushed by a ping_minimap task.</summary>
public sealed record MapTriggerPing(
    int Tick,
    Vec2 Position,
    string PingKind);

/// <summary>A temporary or permanent vision reveal created by a reveal_area task.</summary>
public sealed class MapRevealZone
{
    internal MapRevealZone(int teamId, Vec2 position, float radius, int remainingTicks)
    {
        TeamId = teamId;
        Position = position;
        Radius = radius;
        RemainingTicks = remainingTicks;
        Permanent = remainingTicks <= 0;
    }

    public int TeamId { get; }

    public Vec2 Position { get; }

    public float Radius { get; }

    public int RemainingTicks { get; internal set; }

    public bool Permanent { get; }
}
