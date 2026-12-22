using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

// ---------------------------------------------------------------------------
// Shared enums (RFC §2)
// ---------------------------------------------------------------------------

public enum StoryUnitRole
{
    Hero,
    Guest,
    Boss,
    Escort,
    QuietAnomaly
}

public enum StoryRevivePolicy
{
    FailMission,
    RetreatAndRecover,
    BleedoutRescue
}

public sealed record BossPhaseDefinition(
    string Name,
    float HealthPercentThreshold);

public enum QuietZoneEffect
{
    SlowAndMute,
    UnhappeningDot,
    VisionBlind,
    AnchorDrain
}

public sealed record QuietZoneDefinition(
    string Id,
    string Name,
    MapAreaShape Shape,
    Vec2 Center,
    Vec2 Min,
    Vec2 Max,
    float Radius,
    bool EnabledInitially = true,
    QuietZoneEffect Effect = QuietZoneEffect.SlowAndMute,
    float Severity = 0f,
    float ExpandPerTick = 0f,
    float? MaxRadius = null,
    string? AnchorTag = null)
{
    public bool Contains(Vec2 point, float? overrideRadius = null) => Shape switch
    {
        MapAreaShape.Rect => point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y,
        _ => Vec2.DistanceSquared(point, Center) <= (overrideRadius ?? Radius) * (overrideRadius ?? Radius)
    };

    public Vec2 TargetPoint => Shape == MapAreaShape.Rect
        ? new Vec2((Min.X + Max.X) * 0.5f, (Min.Y + Max.Y) * 0.5f)
        : Center;
}

public enum StoryObjectiveKind
{
    DestroyEnemyHeadquarters,
    DestroyAllEnemyBuildings,
    SurviveTicks,
    KillEnemyUnits,
    Escort,
    Capture,
    Boss,
    DestroyTaggedBuildings,
    DefendTaggedBuildings,
    ReachArea,
    ProtectTaggedUnits,
    ProduceEntity,
    CustomCounter
}

public enum StoryObjectiveState
{
    Locked,
    Active,
    Completed,
    Failed
}

public sealed record StoryObjectiveDefinition(
    string Id,
    string Description,
    StoryObjectiveKind Kind,
    bool Primary = true,
    int TargetTicks = 0,
    int TargetCount = 0,
    string? UnitTypeId = null,
    string? BuildingTypeId = null,
    string? UpgradeId = null,
    string? TargetTag = null,
    string? AreaId = null,
    Vec2? RegionCenter = null,
    float RegionRadius = 0f,
    string? VariableName = null,
    string? CounterLabel = null,
    IReadOnlyList<string>? Requires = null,
    bool FailOnLoss = false,
    bool RequireBothPlayers = false,
    int? AssignedPlayerSlot = null,
    bool Hidden = false,
    bool ShowProgressBar = true)
{
    public bool HasRegion => RegionCenter is not null && RegionRadius > 0f;

    public IReadOnlyList<string> RequirementIds => Requires ?? Array.Empty<string>();
}

public enum CameraShotMode
{
    TacticalFocus,
    Establishing,
    Orbit,
    Dolly,
    Spline,
    OverShoulder,
    UnitPov,
    Fixed
}

public enum StoryCameraTargetKind
{
    Unit,
    Tag,
    Area,
    Prop,
    Point
}

public enum CameraEase
{
    Linear,
    EaseInOut,
    Cubic
}

public sealed record StoryCameraTarget(
    StoryCameraTargetKind Kind,
    string? UnitId = null,
    string? Tag = null,
    string? AreaId = null,
    string? PropId = null,
    Vec2? Point = null);

public sealed record CameraKeyframeDefinition(
    float T,
    Vec3 Position,
    Vec3 LookAt,
    float Fov,
    float Roll = 0f);

public sealed record CameraShotDefinition(
    string Id,
    string Name,
    CameraShotMode Mode,
    StoryCameraTarget? Target = null,
    StoryCameraTarget? LookAt = null,
    IReadOnlyList<CameraKeyframeDefinition>? Keyframes = null,
    float? Yaw = null,
    float? Pitch = null,
    float? Roll = null,
    Vec3? Offset = null,
    float? Distance = null,
    float EyeHeightRatio = 0.82f,
    float? EyeHeightOverride = null,
    float ForwardOffset = 0f,
    float? Fov = null,
    int DurationTicks = 0,
    int BlendTicks = 0,
    CameraEase Ease = CameraEase.EaseInOut,
    bool Follow = false,
    bool Shake = false,
    bool IgnoreFog = false,
    bool Letterbox = false,
    bool SuppressHud = false,
    bool PipInset = false,
    string? DialogueAnchor = null,
    string? FallbackShotId = null);

public enum StorySequenceStepKind
{
    Dialogue,
    EndCameraShot,
    CameraShot,
    Choice,
    Letterbox,
    Fade,
    Hud,
    Sfx,
    MusicMood,
    Atmosphere,
    VfxCue,
    UnitFace,
    UnitAnimate,
    UnitMovePath,
    SetUnitInvulnerable,
    TransferOwnership,
    SetAiPaused,
    ObjectiveAdd,
    ObjectiveComplete,
    ObjectiveFail,
    SetVariable,
    SetCampaignFlag,
    UnlockRoster,
    ModifyTerrain,
    SetQuietZone,
    Wait
}

public enum StoryStepConditionKind
{
    IfVariable,
    IfCampaignFlag,
    IfObjectiveState,
    IfDifficulty
}

public sealed record StoryStepCondition(
    StoryStepConditionKind Kind,
    string? VariableName = null,
    int Value = 0,
    string? FlagName = null,
    string? ObjectiveId = null,
    StoryObjectiveState? ObjectiveState = null,
    CampaignDifficulty? Difficulty = null);

public enum StoryAnimationClip
{
    Idle,
    Move,
    Attack,
    Cast,
    Death
}

public enum StoryMusicMood
{
    Calm,
    Tension,
    Battle,
    Cinematic,
    Quiet,
    Victory
}

public enum StoryVfxKind
{
    Burst,
    Beam,
    Warp,
    RiftPulse
}

public enum StrandedUnitPolicy
{
    Rescue,
    Kill
}

public sealed record StoryVariableAssignment(string VariableName, int Value);

public sealed record StoryFlagAssignment(string FlagName, int Value);

public sealed record StoryChoiceOption(
    string Id,
    string Label,
    string? Description = null,
    StoryVariableAssignment? SetVariable = null,
    StoryFlagAssignment? SetCampaignFlag = null,
    string? JumpToSequenceId = null);

public sealed record StorySequenceStepDefinition(
    StorySequenceStepKind Kind,
    int AtTick = 0,
    StoryStepCondition? Condition = null,
    string? Speaker = null,
    string? Text = null,
    string? PortraitOrFlipbookId = null,
    int DurationTicks = 0,
    string? ShotId = null,
    bool Enabled = true,
    string? Color = null,
    string? SfxId = null,
    StoryMusicMood? Mood = null,
    string? Biome = null,
    float QuietIntensity = 0f,
    StoryVfxKind? VfxKind = null,
    string? TargetId = null,
    string? TargetTag = null,
    string? UnitId = null,
    string? LookAtAreaId = null,
    Vec2? LookAtPoint = null,
    StoryAnimationClip? Clip = null,
    IReadOnlyList<Vec2>? Path = null,
    bool Invulnerable = false,
    string? Owner = null,
    bool Paused = false,
    string? ObjectiveId = null,
    string? VariableName = null,
    string? Op = null,
    int Value = 0,
    string? FlagName = null,
    string? AreaId = null,
    TerrainKind? TerrainKind = null,
    StrandedUnitPolicy StrandedPolicy = StrandedUnitPolicy.Rescue,
    string? QuietZoneId = null,
    string? Action = null,
    IReadOnlyList<string>? OptionsIds = null,
    IReadOnlyList<string>? RosterIds = null,
    string? RosterKind = null,
    IReadOnlyList<StoryChoiceOption>? Options = null);

public sealed record StorySequenceDefinition(
    string Id,
    string Name,
    bool Skippable = true,
    bool LockInput = false,
    bool HoldSimulation = false,
    bool PauseAi = false,
    IReadOnlyList<StorySequenceStepDefinition>? Steps = null)
{
    public IReadOnlyList<StorySequenceStepDefinition> StepList =>
        Steps ?? Array.Empty<StorySequenceStepDefinition>();
}

public enum StoryBarkEventKind
{
    FirstUnitTrained,
    FirstBuildingBuilt,
    HeroLowHp,
    ObjectiveHalfway,
    BossSpotted,
    QuietSurge,
    AllyUnderAttack,
    IdleNudge
}

public sealed record StoryBarkDefinition(
    string Id,
    StoryBarkEventKind EventKind,
    string Speaker,
    string Text,
    string? TargetFilter = null,
    string? PortraitOrFlipbookId = null,
    int DurationTicks = 140,
    int CooldownTicks = 400,
    int MaxPlays = 1,
    StoryStepCondition? Condition = null);

// ---------------------------------------------------------------------------
// Map Format v3 models (RFC §2)
// ---------------------------------------------------------------------------

public sealed record CampaignDifficultyScaling(
    CampaignDifficultyTierScaling? Story = null,
    CampaignDifficultyTierScaling? Standard = null,
    CampaignDifficultyTierScaling? Veteran = null,
    CampaignDifficultyTierScaling? Master = null)
{
    public CampaignDifficultyTierScaling? ForDifficulty(CampaignDifficulty difficulty) => difficulty switch
    {
        CampaignDifficulty.Story => Story,
        CampaignDifficulty.Standard => Standard,
        CampaignDifficulty.Veteran => Veteran,
        CampaignDifficulty.Master => Master,
        _ => Standard
    };
}

public sealed record CampaignDifficultyTierScaling(
    float WaveIntervalMultiplier = 1f,
    float EnemyHpMultiplier = 1f,
    float EnemyDamageMultiplier = 1f,
    float BonusTimerMultiplier = 1f,
    float HeroDurabilityMultiplier = 1f);

public sealed record StoryStartingResources(
    int Loam = 0,
    int Lumen = 0,
    int? AllyLoam = null,
    int? AllyLumen = null);

public sealed record StoryStartingForces(
    IReadOnlyList<string>? Player = null,
    IReadOnlyList<string>? Enemy = null,
    IReadOnlyList<string>? Ally = null,
    IReadOnlyList<string>? Enemy2 = null);

public sealed record StoryOutcomeDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> RequiresObjectiveIds,
    string? NextMissionId = null,
    IReadOnlyDictionary<string, int>? GrantLedgerFlags = null)
{
    public IReadOnlyList<string> RequirementIds => RequiresObjectiveIds ?? Array.Empty<string>();
}

public sealed record CampaignStoryCastMember(
    string Id,
    string DisplayName,
    string? PortraitId = null,
    string? FlipbookId = null,
    string? Role = null,
    string? FactionAccent = null);

public sealed record StoryMasteryDefinition(
    int ParTicks,
    string? UnbrokenObjectiveId = null,
    bool IdealRequiresAllBonus = false);

public sealed record StoryMissionDefinition(
    string MissionId,
    string CampaignGroup,
    string Act,
    int Order,
    string Title,
    string Briefing,
    string Race,
    string EnemyRace,
    string? Subtitle = null,
    string? StoryRecap = null,
    string? LevelKind = null,
    string? HingeEventId = null,
    int? ParTicks = null,
    string? AllyRace = null,
    string? EnemyRace2 = null,
    IReadOnlyList<string>? AlliedAi = null,
    string AiDifficulty = "easy",
    int EnemyAiCount = 1,
    bool AllowRaceChoice = false,
    CampaignDifficultyScaling? DifficultyScaling = null,
    StoryStartingResources? StartingResources = null,
    StoryStartingForces? StartingForces = null,
    bool FailOnHeadquartersLoss = false,
    IReadOnlyList<StoryOutcomeDefinition>? Outcomes = null,
    IReadOnlyList<string>? RequiresMissions = null,
    IReadOnlyList<CampaignStoryCastMember>? Cast = null,
    StoryMasteryDefinition? Mastery = null)
{
    public IReadOnlyList<StoryOutcomeDefinition> OutcomeList =>
        Outcomes ?? Array.Empty<StoryOutcomeDefinition>();

    public IReadOnlyList<string> RequiredMissionIds =>
        RequiresMissions ?? Array.Empty<string>();

    public IReadOnlyList<CampaignStoryCastMember> CastList =>
        Cast ?? Array.Empty<CampaignStoryCastMember>();
}

public sealed record ScenarioRosterRestriction(
    IReadOnlyList<string>? Units = null,
    IReadOnlyList<string>? Buildings = null,
    IReadOnlyList<string>? Upgrades = null,
    IReadOnlyList<string>? Addons = null);

public sealed record MapPropDefinition(
    string Id,
    string PropKind,
    Vec2 Position,
    float YawDeg = 0f,
    float Scale = 1f,
    bool Blocking = false,
    string? Tag = null,
    string? Label = null,
    string? GlowColor = null);

// ---------------------------------------------------------------------------
// Runtime event/observation DTOs (RFC §3)
// ---------------------------------------------------------------------------

public sealed record StoryEvent(int StoryTick, int SimTick, string Kind, string? Detail = null);

public sealed record StoryLine(
    string Speaker,
    string? PortraitOrFlipbookId,
    string Text,
    int DurationTicks,
    int Priority);

public sealed record StoryChoice(
    string SequenceId,
    string Prompt,
    IReadOnlyList<StoryChoiceOption> Options,
    int DueStoryTick);

public sealed record StoryBarkState(
    string BarkId,
    string Speaker,
    string? PortraitOrFlipbookId,
    string Text,
    int StartedStoryTick,
    int ExpiresStoryTick)
{
    public string Id => BarkId;

    public int RemainingTicks(int storyTick) => Math.Max(0, ExpiresStoryTick - storyTick);
}

public sealed record StoryActorOverride(
    int UnitId,
    float? ForcedFacingDeg = null,
    StoryAnimationClip? ForcedClip = null,
    IReadOnlyList<Vec2>? Waypoints = null,
    bool Invulnerable = false,
    int? TransferToOwnerId = null);

public sealed record StoryAtmosphereState(
    string? Biome = null,
    float QuietIntensity = 0f,
    int DurationTicks = 0);

public sealed record BossPhaseState(
    int UnitId,
    string DisplayName,
    string UnitTypeId,
    string PhaseName,
    int PhaseIndex,
    float HealthPercent,
    IReadOnlyList<string> PhaseNames)
{
    public bool IsDefeated => HealthPercent <= 0f;
}

public sealed record StoryHeroState(
    int UnitId,
    StoryRevivePolicy Policy,
    string? DisplayName = null,
    string? Tag = null,
    bool HasFallen = false,
    int FallenStoryTick = -1,
    int PendingReviveStoryTick = -1,
    int RevivedCount = 0)
{
    public bool IsAwaitingRevive => PendingReviveStoryTick >= 0;
}

public sealed record StoryLedgerWrite(string FlagName, int Value, int StoryTick);

public sealed record StoryObjectiveProgress(
    StoryObjectiveDefinition Definition,
    StoryObjectiveState State,
    int Progress = 0,
    int Goal = 0,
    string? Status = null,
    int CompletedTick = -1,
    int FailedTick = -1)
{
    public StoryObjectiveProgress(
        StoryObjectiveDefinition Definition,
        bool Completed,
        int Progress = 0,
        int Goal = 0,
        string? Status = null)
        : this(
            Definition,
            Completed ? StoryObjectiveState.Completed : StoryObjectiveState.Active,
            Progress,
            Goal,
            Status)
    {
    }

    public string Id => Definition.Id;

    public bool Completed => State == StoryObjectiveState.Completed;

    public bool Failed => State == StoryObjectiveState.Failed;

    public bool Active => State == StoryObjectiveState.Active;

    public bool Locked => State == StoryObjectiveState.Locked;

    public bool IsCompleted => Completed;

    public bool IsFailed => Failed;

    public bool IsActive => Active;

    public bool IsLocked => Locked;
}

public sealed record StoryObservation(
    IReadOnlyList<string> ActiveSequenceIds,
    int SimTick,
    int StoryTick,
    bool InputLocked,
    bool SimulationHeld,
    StoryLine? CurrentDialogue,
    StoryChoice? ActiveChoice,
    IReadOnlyList<StoryBarkState> ActiveBarks,
    IReadOnlyList<StoryObjectiveProgress> Objectives,
    IReadOnlyList<QuietZoneState> QuietZones,
    StoryMusicMood MusicMood,
    IReadOnlyList<string> RosterUnlocks,
    IReadOnlyList<StoryEvent> EventsSinceLastTick,
    StoryAtmosphereState? Atmosphere = null,
    string? ActiveCameraShotId = null,
    bool Letterbox = false,
    bool HudVisible = true,
    IReadOnlyList<BossPhaseState>? BossStates = null,
    IReadOnlyList<StoryHeroState>? HeroStates = null,
    IReadOnlyList<StoryLine>? DialogueHistory = null,
    int DialogueQueueCount = 0)
{
    public IReadOnlyList<BossPhaseState> BossPhaseStates => BossStates ?? Array.Empty<BossPhaseState>();

    public IReadOnlyList<StoryHeroState> HeroStatuses => HeroStates ?? Array.Empty<StoryHeroState>();

    public IReadOnlyList<StoryLine> History => DialogueHistory ?? Array.Empty<StoryLine>();

    public bool HasActiveStoryPresentation =>
        CurrentDialogue is not null ||
        ActiveChoice is not null ||
        ActiveBarks.Count > 0 ||
        ActiveSequenceIds.Count > 0 ||
        InputLocked ||
        Letterbox ||
        !HudVisible;
}

// ---------------------------------------------------------------------------
// Campaign Manifest v2 & Progress v2 models (RFC §6.1 / §6.2)
// ---------------------------------------------------------------------------

public enum CampaignDifficulty
{
    Story,
    Standard,
    Veteran,
    Master
}

public sealed record CampaignManifestMission(
    string Id,
    string MapId,
    string Group,
    string Act,
    int Order,
    string Race,
    IReadOnlyList<string>? RequiresMissions = null,
    IReadOnlyList<ManifestOutcomeEdge>? RequiresOutcomes = null,
    bool UnlockedByDefault = false);

public sealed record ManifestOutcomeEdge(string MissionId, string OutcomeId);

public sealed record HingeEventPerspective(string MissionId, string Race, string? Label = null);

public sealed record HingeEventDefinition(
    string Id,
    string Name,
    string? Description = null,
    IReadOnlyList<HingeEventPerspective>? Perspectives = null,
    IReadOnlyList<string>? SharedAnchors = null);

public sealed record CampaignDifficultyPreset(
    CampaignDifficulty Id,
    string Name,
    float WaveIntervalMultiplier = 1f,
    float EnemyHpMultiplier = 1f,
    float EnemyDamageMultiplier = 1f,
    float BonusTimerMultiplier = 1f,
    float HeroDurabilityMultiplier = 1f);

public sealed record CampaignIntermissionDefinition(
    string Id,
    string RaceId,
    string Title,
    StoryStepCondition? Condition = null,
    IReadOnlyList<string>? ConversationIds = null);

public sealed record CampaignConversationLine(string Speaker, string Text);

public sealed record CampaignIntermissionConversation(
    string Id,
    string Title,
    IReadOnlyList<CampaignConversationLine> Lines);

public sealed record CampaignTrialMutator(string Kind, float Amount);

public sealed record CampaignTrialDefinition(
    string Id,
    string Name,
    string Description,
    string? UnlockRequirement = null,
    IReadOnlyList<CampaignTrialMutator>? Mutators = null);

public sealed record CampaignManifestDefinition(
    int SchemaVersion = 2,
    string Title = "",
    string Author = "",
    string Version = "1.0.0",
    string? Description = null,
    string? CoverArtId = null,
    IReadOnlyList<CampaignManifestMission>? Missions = null,
    IReadOnlyList<HingeEventDefinition>? HingeEvents = null,
    IReadOnlyList<CampaignDifficultyPreset>? Difficulties = null,
    IReadOnlyList<CampaignDoctrineDefinition>? Doctrines = null,
    IReadOnlyList<CampaignIntermissionDefinition>? Intermissions = null,
    IReadOnlyList<CampaignTrialDefinition>? Trials = null,
    string? Id = null);

public sealed record MissionMasteryRecord(
    bool Ideal = false,
    bool Unbroken = false,
    bool SwiftDraft = false,
    int? BestTicks = null);
