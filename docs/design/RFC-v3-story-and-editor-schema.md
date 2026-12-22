# RFC — Map Format v3, Dual-Clock `StoryDirector`, Campaign Manifest v2, Progress Schema v2 & `.vccamp` Pack Security

> **Status:** Phase 0 concrete schema & runtime architecture RFC.
> **Source of truth:** `docs/CAMPAIGN_STORY_AND_EDITOR_PLAN.md` §§4, 5, 6, 8 and Appendices A & B.
> **Audience:** `/sim` implementers (Phase 1), editor/MCP implementers (Phase 3), content authors (Phase 4–6).
> **Scope:** This RFC locks **exact** C# type names, namespaces, JSON `camelCase` schemas, defaults, enum token maps, and v1/v2 backward-compatibility rules. It does **not** modify code.

---

## 1. Conventions & cross-cutting rules

### 1.1 Namespaces

| Namespace | Contents |
|---|---|
| `Vibecraft.Sim` | `Vec2` (existing `readonly record struct Vec2(float X, float Y)`), new `Vec3`, internal `EnumParsing`. |
| `Vibecraft.Sim.Match` | `MatchScenario`, `MapTriggerModels` types, `MapTriggerRuntime`, `CampaignMission*`, `CampaignProgress*`, and the new `StoryModels`, `StoryDirector`, `ObjectiveTracker`, `DynamicWorldRuntime`, `CampaignDoctrine` types. |
| `Vibecraft.Sim.Commands` | `PlayerCommand` and all commands, including the new story commands and `CancelBuildCommand`. |
| `Vibecraft.Sim.Replays` | `ReplayCommandCodec`, `ReplayCommandDto`, `ReplayMetadata`. |
| `Vibecraft.Sim.Editor` | `MapDocument`, `MapValidator`, `MapCatalogDiscovery`, and the new `CampaignPackArchive`. |
| `Vibecraft.Sim.Terrain` | `TerrainGrid`, `TerrainKind`, `GridGeometry`, `MovementTable`. |

### 1.2 Naming & shape rules (match the existing code exactly)

- **Records are `sealed record` positional types** with optional trailing parameters carrying defaults, e.g. `public sealed record MapAreaDefinition(string Id, string Name, MapAreaShape Shape, Vec2 Min, Vec2 Max, Vec2 Center, float Radius, string Color = "#55d6ff")`.
- **Enums are PascalCase**; token serialization follows one of two styles (both already exist in the codebase and are preserved verbatim):
  - **`lower_snake_case`** tokens — used by `TriggerConditionKind`, `TriggerTaskKind`, `ResourceKind`, and all new "small" enums (`storyRole`, `revivePolicy`, quiet-zone `effect`, bark `eventKind`, music `mood`, objective `state`, `terrainKind`, `strandedPolicy`). Produced by `EnumParsing.ToSnake` / `ParseSnake`.
  - **`camelCase` tokens** — used by **camera shot modes** (`unitPov`, `overShoulder`, `tacticalFocus`) and **sequence step kinds** (`cameraShot`, `endCameraShot`, `unitFace`, `setAiPaused`, …). These are **explicit switch maps** (like the existing `ParseConditionKind` / `ConditionKindToken` in `MatchScenario.cs` and `MapDocument.cs`), **not** `EnumParsing`, because `EnumParsing.ToSnake` would incorrectly emit `over_shoulder` / `unit_pov`.
- **Positions serialize as `[x, y]` arrays** (`WritePosition`), exactly like `starts[].center`, `nodes[].position`, `preplacedUnits[].position`. **Camera 3D points** (`keyframes[].position` / `lookAt`) serialize as `[x, y, z]` arrays via a new `Vec3`.
- **Omitted/`null` means "default"** everywhere; writers omit default-valued fields (same rule as the existing `ToJson` writers, e.g. `if (condition.Ticks != 0) …`).
- **`null` collection means "empty/unrestricted"** for roster and other optional lists.

### 1.3 New shared value type

```csharp
namespace Vibecraft.Sim;

/// <summary>Engine-independent 3D vector used by camera shot/keyframe data only.</summary>
public readonly record struct Vec3(float X, float Y, float Z)
{
    public static Vec3 Zero => new(0f, 0f, 0f);
    public float LengthSquared => X * X + Y * Y + Z * Z;
    public float Length => MathF.Sqrt(LengthSquared);
    public override string ToString() => $"({X:0.###},{Y:0.###},{Z:0.###})";
}
```

### 1.4 Determinism hashing (conditional)

`MatchSimulation` already hashes trigger/scripted state **conditionally** so maps with no triggers/scripted state keep legacy hashes. v3 extends this rule:

- Story state (dialogue queue, active sequences, choices, choreography overrides, boss phase bars), dynamic-world state (terrain mutations, quiet-zone states), and the active `CampaignDoctrineModifierSet` are included in `DeterminismHash` **only when** the scenario uses v3 story/trigger/dynamic-world features **or** a doctrine set is injected.
- A legacy skirmish/replay (no triggers, no story, no doctrines) must produce a **bit-for-bit identical** hash to today. Old skirmish map hashes and untouched replays **must not change**.

### 1.5 v1 / v2 backward-compatibility rules

1. `MatchScenario.CurrentFormatVersion` becomes `3`.
2. `MatchScenario.LoadFromFile` continues to dispatch on `formatVersion`:
   - `formatVersion == 1` (and no inline `terrain`) → `LoadV1` (external `mapFile` + optional `elevationFile`).
   - `formatVersion >= 2` (or inline `terrain` present) → `LoadV2`/`LoadV3`.
3. **All v2 fields are retained unchanged** in v3. Every built-in v2 map stays valid v2 until individually re-authored; a v2 map must round-trip byte-stable (except the `formatVersion` bump only when explicitly upgraded).
4. **Unknown-field preservation (v3-only behavior change).** `MapDocument.ToJson`/`MatchScenario` serializers today silently drop unknown JSON fields. For `formatVersion >= 3`, the loader and `MapDocument` must **preserve unknown fields** (via a `JsonExtensionData`-style passthrough on each v3 block) so forward-compatible v4 additions and out-of-band authoring metadata survive an editor round-trip losslessly. v1/v2 loading keeps its current lenient ignore behavior.
5. **Legacy campaign JSON (`data/campaign/poc_campaign.json`) keeps loading** through `CampaignCatalog.LoadFromDataRoot`; `CampaignMissionState` becomes a thin adapter over `ObjectiveTracker` so the 9 existing `CampaignObjectiveKind`s map 1:1 onto the 13-kind story objective model.

---

## 2. Map Format v3

> v3 = v2 + optional narrative/story/choreography/living-world layer. New top-level JSON keys: `story`, `props`, `quietZones`, `objectives`, `cameraShots`, `storySequences`, `storyBarks`; plus `players[].roster` and story extensions on `preplacedUnits`/`preplacedBuildings`/`triggers`.

### 2.1 `story` object — `StoryMissionDefinition` (`Vibecraft.Sim.Match`)

```csharp
public sealed record StoryMissionDefinition(
    string MissionId,                       // "missionId"
    string CampaignGroup,                   // "campaignGroup"
    string Act,                             // "act"
    int Order,                              // "order"
    string Title,                           // "title"
    string Briefing,                        // "briefing"
    string Race,                            // "race"
    string EnemyRace,                       // "enemyRace"
    string? Subtitle = null,                // "subtitle"
    string? StoryRecap = null,              // "storyRecap"
    string? LevelKind = null,               // "levelKind"
    string? HingeEventId = null,            // "hingeEventId"
    int? ParTicks = null,                   // "parTicks"
    string? AllyRace = null,                // "allyRace"
    string? EnemyRace2 = null,              // "enemyRace2"
    IReadOnlyList<string>? AlliedAi = null, // "alliedAi"
    string AiDifficulty = "easy",           // "aiDifficulty"  (validated: easy|normal|hard)
    int EnemyAiCount = 1,                   // "enemyAiCount"
    bool AllowRaceChoice = false,           // "allowRaceChoice"
    CampaignDifficultyScaling? DifficultyScaling = null, // "difficultyScaling"
    StoryStartingResources? StartingResources = null,   // "startingResources"
    StoryStartingForces? StartingForces = null,         // "startingForces"
    bool FailOnHeadquartersLoss = false,    // "failOnHeadquartersLoss"
    IReadOnlyList<StoryOutcomeDefinition>? Outcomes = null,   // "outcomes"
    IReadOnlyList<string>? RequiresMissions = null,           // "requiresMissions"
    IReadOnlyList<CampaignStoryCastMember>? Cast = null,      // "cast"
    StoryMasteryDefinition? Mastery = null);                  // "mastery"
```

Sub-records (all `Vibecraft.Sim.Match`):

```csharp
public sealed record CampaignDifficultyScaling(
    CampaignDifficultyTierScaling? Story = null,      // "story"
    CampaignDifficultyTierScaling? Standard = null,   // "standard"
    CampaignDifficultyTierScaling? Veteran = null,    // "veteran"
    CampaignDifficultyTierScaling? Master = null);    // "master"

public sealed record CampaignDifficultyTierScaling(
    float WaveIntervalMultiplier = 1f,   // "waveIntervalMultiplier"
    float EnemyHpMultiplier = 1f,        // "enemyHpMultiplier"
    float EnemyDamageMultiplier = 1f,    // "enemyDamageMultiplier"
    float BonusTimerMultiplier = 1f,     // "bonusTimerMultiplier"
    float HeroDurabilityMultiplier = 1f);// "heroDurabilityMultiplier"

public sealed record StoryStartingResources(
    int Loam = 0,          // "loam"
    int Lumen = 0,         // "lumen"
    int? AllyLoam = null,  // "allyLoam"
    int? AllyLumen = null);// "allyLumen"

public sealed record StoryStartingForces(
    IReadOnlyList<string>? Player = null,   // "player"
    IReadOnlyList<string>? Enemy = null,    // "enemy"
    IReadOnlyList<string>? Ally = null,     // "ally"
    IReadOnlyList<string>? Enemy2 = null);  // "enemy2"

public sealed record StoryOutcomeDefinition(
    string Id,                                 // "id"
    string Name,                               // "name"
    string Description,                        // "description"
    IReadOnlyList<string> RequiresObjectiveIds,// "requiresObjectives"
    string? NextMissionId = null,              // "nextMission"
    IReadOnlyDictionary<string, int>? GrantLedgerFlags = null); // "grantLedgerFlags"

public sealed record CampaignStoryCastMember(
    string Id,                       // "id"
    string DisplayName,              // "displayName"
    string? PortraitId = null,       // "portraitId"
    string? FlipbookId = null,       // "flipbookId"
    string? Role = null,             // "role"
    string? FactionAccent = null);   // "factionAccent"

public sealed record StoryMasteryDefinition(
    int ParTicks,                          // "parTicks"
    string? UnbrokenObjectiveId = null,    // "unbrokenObjectiveId"
    bool IdealRequiresAllBonus = false);   // "idealRequiresAllBonus"
```

**Default/validation notes:** `parTicks` may appear both at the top level of `story` and inside `mastery`; the top-level value is canonical and the validator warns if `mastery.parTicks` disagrees. `outcomes` must include a fallback with empty `requiresObjectives` (same rule as `CampaignOutcomeDefinition` today). `requiresMissions` entries must reference earlier missions. `grantLedgerFlags` keys are written to the Hearthline Ledger on outcome resolution.

### 2.2 `players[].roster` — `ScenarioRosterRestriction`

```csharp
public sealed record ScenarioRosterRestriction(
    IReadOnlyList<string>? Units = null,     // "units"
    IReadOnlyList<string>? Buildings = null, // "buildings"
    IReadOnlyList<string>? Upgrades = null,  // "upgrades"
    IReadOnlyList<string>? Addons = null);   // "addons"
```

`ScenarioPlayerSlotDefinition` gains a trailing optional positional parameter:

```csharp
public sealed record ScenarioPlayerSlotDefinition(
    int Slot,
    string? DefaultRace = null,
    int? TeamId = null,
    ScenarioSlotController Controller = ScenarioSlotController.Default,
    int? StartingLoam = null,
    int? StartingLumen = null,
    bool SpawnDefaultHeadquarters = true,
    ScenarioRosterRestriction? Roster = null); // JSON "roster"
```

- JSON: `"roster": { "units": [...], "buildings": [...], "upgrades": [...], "addons": [...] }`.
- `null`/omitted = **unrestricted** (all skirmish maps and all legacy maps unchanged).
- Enforcement (§4.5 of plan): `TrainUnitCommand`, `BuildCommand`, `ResearchUpgradeCommand`, `BuildAddonCommand`, `MorphUnitCommand`, `WarpInCommand` reject disallowed entries with `"Not available in this mission"`. Pre-placed story/guest heroes spawn regardless; `unlock_roster` expands allowlists deterministically mid-mission.

### 2.3 `preplacedUnits` / `preplacedBuildings` story extensions

`PreplacedUnitDefinition` gains trailing optional parameters (existing params unchanged):

```csharp
public sealed record PreplacedUnitDefinition(
    string Id,
    int OwnerSlot,
    string UnitTypeId,
    Vec2 Position,
    string? Tag = null,
    string InitialOrder = "idle",
    string? DisplayName = null,                    // "displayName"
    StoryUnitRole? StoryRole = null,               // "storyRole"
    bool Invulnerable = false,                     // "invulnerable"
    StoryRevivePolicy? RevivePolicy = null,        // "revivePolicy"
    float HpMultiplier = 1f,                       // "hpMultiplier"
    float DamageMultiplier = 1f,                   // "damageMultiplier"
    float FacingDeg = 0f,                          // "facingDeg"
    IReadOnlyList<BossPhaseDefinition>? BossPhases = null); // "bossPhases"
```

`PreplacedBuildingDefinition` is unchanged in v3 (no new required fields); optional `displayName`/`tag` already suffice for tagged-building objectives. If a story landmark building needs a label, `tag` + a matching `props[]` label is the authoring path.

New enums/records:

```csharp
public enum StoryUnitRole { Hero, Guest, Boss, Escort, QuietAnomaly }   // hero|guest|boss|escort|quiet_anomaly
public enum StoryRevivePolicy { FailMission, RetreatAndRecover, BleedoutRescue } // fail_mission|retreat_and_recover|bleedout_rescue

public sealed record BossPhaseDefinition(
    string Name,                    // "name"
    float HealthPercentThreshold);  // "healthPercentThreshold"  (0.75 / 0.50 / 0.25)
```

- `storyRole: "hero"` drives `revivePolicy`; `storyRole: "boss"` drives `bossPhases[]` + the HUD boss phase bar; `storyRole: "quiet_anomaly"` applies Quiet shader tinting (pre-Summons threats).
- `revivePolicy` semantics: `fail_mission` (hero death = defeat), `retreat_and_recover` (respawns at HQ/rally after cooldown), `bleedout_rescue` (allied unit must reach within N ticks or fail).

### 2.4 `props[]` — `MapPropDefinition`

```csharp
public sealed record MapPropDefinition(
    string Id,                 // "id"
    string PropKind,           // "propKind"  (WorldDressing / manifest prop/wreck/monolith/shrine/rift/beacon set)
    Vec2 Position,             // "position"
    float YawDeg = 0f,         // "yawDeg"
    float Scale = 1f,          // "scale"
    bool Blocking = false,     // "blocking"
    string? Tag = null,        // "tag"
    string? Label = null,      // "label"
    string? GlowColor = null); // "glowColor"
```

### 2.5 `quietZones[]` — `QuietZoneDefinition`

```csharp
public enum QuietZoneEffect { SlowAndMute, UnhappeningDot, VisionBlind, AnchorDrain }
// slow_and_mute | unhappening_dot | vision_blind | anchor_drain

public sealed record QuietZoneDefinition(
    string Id,                  // "id"
    string Name,                // "name"
    MapAreaShape Shape,         // "shape"  (reuses existing enum; "circle" | "rect")
    Vec2 Center,                // "center" (circle)
    Vec2 Min,                   // "min"    (rect)
    Vec2 Max,                   // "max"    (rect)
    float Radius,               // "radius" (circle)
    bool EnabledInitially = true, // "enabledInitially"
    QuietZoneEffect Effect = QuietZoneEffect.SlowAndMute, // "effect"
    float Severity = 0f,        // "severity"  (0.0–1.0)
    float ExpandPerTick = 0f,   // "expandPerTick"
    float? MaxRadius = null,    // "maxRadius"
    string? AnchorTag = null);  // "anchorTag"  (units holding this tag pause/shrink the zone)
```

Geometry serializes with the same rect/circle convention as `MapAreaDefinition` (`min`/`max` for rect, `center`/`radius` for circle).

### 2.6 `objectives[]` — `StoryObjectiveDefinition` (13 kinds)

```csharp
public enum StoryObjectiveKind
{
    DestroyEnemyHeadquarters,   // destroy_enemy_headquarters   (legacy)
    DestroyAllEnemyBuildings,   // destroy_all_enemy_buildings  (legacy)
    SurviveTicks,               // survive_ticks                (legacy)
    KillEnemyUnits,             // kill_enemy_units             (legacy)
    Escort,                     // escort                       (legacy)
    Capture,                    // capture                      (legacy)
    Boss,                       // boss                         (legacy)
    DestroyTaggedBuildings,     // destroy_tagged_buildings     (legacy)
    DefendTaggedBuildings,      // defend_tagged_buildings      (legacy)
    ReachArea,                  // reach_area                   (new)
    ProtectTaggedUnits,         // protect_tagged_units         (new)
    ProduceEntity,              // produce_entity               (new)
    CustomCounter               // custom_counter               (new)
}

public enum StoryObjectiveState { Locked, Active, Completed, Failed } // locked|active|completed|failed

public sealed record StoryObjectiveDefinition(
    string Id,                       // "id"
    string Description,              // "description"
    StoryObjectiveKind Kind,         // "kind"
    bool Primary = true,             // "primary"
    int TargetTicks = 0,             // "targetTicks"
    int TargetCount = 0,             // "targetCount"
    string? UnitTypeId = null,       // "unitType"
    string? BuildingTypeId = null,   // "buildingType"
    string? UpgradeId = null,        // "upgradeId"
    string? TargetTag = null,        // "targetTag"
    string? AreaId = null,           // "areaId"   (preferred; references a named area)
    Vec2? RegionCenter = null,       // "region.center"  (legacy campaign compat)
    float RegionRadius = 0f,         // "region.radius"  (legacy campaign compat)
    string? VariableName = null,     // "variableName"  (custom_counter)
    string? CounterLabel = null,     // "counterLabel"  (custom_counter)
    IReadOnlyList<string>? Requires = null, // "requires" (acyclic; earlier objectives in same mission)
    bool FailOnLoss = false,         // "failOnLoss"
    bool RequireBothPlayers = false, // "requireBothPlayers"
    int? AssignedPlayerSlot = null,  // "assignedPlayerSlot"
    bool Hidden = false,             // "hidden"
    bool ShowProgressBar = true);    // "showProgressBar"
```

- `region` uses the legacy shape `{ "center": [x,y], "radius": n }` (identical to `CampaignObjectiveDefinition` parsing). `areaId` is the new preferred form (matches Appendix A).
- New kind semantics:
  - `reach_area` — move any/N qualifying units (or a tagged squad via `targetTag`) into `areaId`/`region`.
  - `protect_tagged_units` — keep ≥ `targetCount` tagged units/heroes alive until another objective completes or `targetTicks` expires.
  - `produce_entity` — train `targetCount` of `unitType`, construct `buildingType`, or complete `upgradeId`.
  - `custom_counter` — trigger-driven `current / targetCount` bar bound to `variableName` (`update_objective_counter` drives it); `counterLabel` is the HUD label.

The existing 9-kind `CampaignObjectiveKind` maps 1:1 onto `StoryObjectiveKind` (same member names) via the `CampaignMissionState` adapter.

### 2.7 `cameraShots[]` — `CameraShotDefinition` (8 modes)

```csharp
public enum CameraShotMode { TacticalFocus, Establishing, Orbit, Dolly, Spline, OverShoulder, UnitPov, Fixed }
// camelCase tokens: tacticalFocus | establishing | orbit | dolly | spline | overShoulder | unitPov | fixed

public enum StoryCameraTargetKind { Unit, Tag, Area, Prop, Point } // unit|tag|area|prop|point
public enum CameraEase { Linear, EaseInOut, Cubic }                // linear|easeInOut|cubic

public sealed record StoryCameraTarget(
    StoryCameraTargetKind Kind,   // "kind"
    string? UnitId = null,        // "unitId"
    string? Tag = null,           // "tag"
    string? AreaId = null,        // "areaId"
    string? PropId = null,        // "propId"
    Vec2? Point = null);          // "point"

public sealed record CameraKeyframeDefinition(
    float T,            // "t"  (0..1)
    Vec3 Position,      // "position"  [x,y,z]
    Vec3 LookAt,        // "lookAt"    [x,y,z]
    float Fov,          // "fov"
    float Roll = 0f);   // "roll"

public sealed record CameraShotDefinition(
    string Id,                              // "id"
    string Name,                            // "name"
    CameraShotMode Mode,                    // "mode"
    StoryCameraTarget? Target = null,       // "target"
    StoryCameraTarget? LookAt = null,       // "lookAt"
    IReadOnlyList<CameraKeyframeDefinition>? Keyframes = null, // "keyframes"
    float? Yaw = null,                      // "yaw"
    float? Pitch = null,                    // "pitch"
    float? Roll = null,                     // "roll"
    Vec3? Offset = null,                    // "offset"  [x,y,z]
    float? Distance = null,                 // "distance"
    float EyeHeightRatio = 0.82f,           // "eyeHeightRatio"  (unitPov default 0.82)
    float? EyeHeightOverride = null,        // "eyeHeightOverride"
    float ForwardOffset = 0f,               // "forwardOffset"
    float? Fov = null,                      // "fov"
    int DurationTicks = 0,                  // "durationTicks"
    int BlendTicks = 0,                     // "blendTicks"  (0 = hard cut)
    CameraEase Ease = CameraEase.EaseInOut, // "ease"
    bool Follow = false,                    // "follow"
    bool Shake = false,                     // "shake"
    bool IgnoreFog = false,                 // "ignoreFog"
    bool Letterbox = false,                 // "letterbox"
    bool SuppressHud = false,               // "suppressHud"
    bool PipInset = false,                  // "pipInset"
    string? DialogueAnchor = null,          // "dialogueAnchor"
    string? FallbackShotId = null);         // "fallbackShotId"
```

- `keyframes[]` required for `spline`/`dolly` (≥2 keyframes; validator enforces ≥2 for `spline`).
- `unitPov`/`overShoulder` must resolve to a valid unit/tag target; `eyeHeightRatio` is the normalized rig-derived `Head` anchor (`manifest.bounds.size.y * modelScale * eyeHeightRatio`, default `0.82`) plus `forwardOffset` near-plane clearance.

### 2.8 `storySequences[]` — `StorySequenceDefinition` (26 step kinds)

```csharp
public enum StorySequenceStepKind
{
    Dialogue, EndCameraShot, CameraShot, Choice, Letterbox, Fade, Hud, Sfx, MusicMood, Atmosphere, VfxCue,
    UnitFace, UnitAnimate, UnitMovePath, SetUnitInvulnerable, TransferOwnership, SetAiPaused,
    ObjectiveAdd, ObjectiveComplete, ObjectiveFail, SetVariable, SetCampaignFlag, UnlockRoster, ModifyTerrain, SetQuietZone, Wait
}
// camelCase tokens (explicit switch map): dialogue | cameraShot | endCameraShot | choice | letterbox | fade | hud
// | sfx | musicMood | atmosphere | vfxCue | unitFace | unitAnimate | unitMovePath | setUnitInvulnerable
// | transferOwnership | setAiPaused | objectiveAdd | objectiveComplete | objectiveFail | setVariable
// | setCampaignFlag | unlockRoster | modifyTerrain | setQuietZone | wait
```

> Note: the plan headlines "24 step kinds" but Appendix B's authoritative list contains **26**; this RFC canonicalizes 26.

```csharp
public enum StoryStepConditionKind { IfVariable, IfCampaignFlag, IfObjectiveState, IfDifficulty }
// ifVariable | ifCampaignFlag | ifObjectiveState | ifDifficulty

public sealed record StoryStepCondition(
    StoryStepConditionKind Kind,          // "kind"
    string? VariableName = null,          // "variableName"  (ifVariable / ifCampaignFlag)
    int Value = 0,                        // "value"
    string? FlagName = null,              // "flagName"      (ifCampaignFlag)
    string? ObjectiveId = null,           // "objectiveId"   (ifObjectiveState)
    StoryObjectiveState? ObjectiveState = null, // "objectiveState"
    CampaignDifficulty? Difficulty = null);     // "difficulty"

public enum StoryAnimationClip { Idle, Move, Attack, Cast, Death } // idle|move|attack|cast|death
public enum StoryMusicMood { Calm, Tension, Battle, Cinematic, Quiet, Victory }
public enum StoryVfxKind { Burst, Beam, Warp, RiftPulse } // burst|beam|warp|rift_pulse
public enum StrandedUnitPolicy { Rescue, Kill }            // rescue|kill

public sealed record StoryVariableAssignment(string VariableName, int Value);   // "setVariable" { variableName, value }
public sealed record StoryFlagAssignment(string FlagName, int Value);           // "setCampaignFlag" { flagName, value }

public sealed record StoryChoiceOption(
    string Id,                                      // "id"
    string Label,                                   // "label"
    string? Description = null,                     // "description"
    StoryVariableAssignment? SetVariable = null,    // "setVariable"
    StoryFlagAssignment? SetCampaignFlag = null,    // "setCampaignFlag"
    string? JumpToSequenceId = null);               // "jumpToSequenceId"

public sealed record StorySequenceStepDefinition(
    StorySequenceStepKind Kind,        // "kind"
    int AtTick = 0,                    // "atTick"  (relative StoryTick)
    StoryStepCondition? Condition = null, // "condition"
    // — union of kind-specific fields (see mapping table below) —
    string? Speaker = null,            // "speaker"
    string? Text = null,               // "text"
    string? PortraitOrFlipbookId = null, // "portraitOrFlipbookId" (also accepts "flipbookId" shorthand)
    int DurationTicks = 0,             // "durationTicks"
    string? ShotId = null,             // "shotId"
    bool Enabled = true,               // "enabled"
    string? Color = null,              // "color"          (fade)
    string? SfxId = null,              // "sfxId"
    StoryMusicMood? Mood = null,       // "mood"
    string? Biome = null,              // "biome"          (atmosphere)
    float QuietIntensity = 0f,         // "quietIntensity"
    StoryVfxKind? VfxKind = null,      // "vfxKind"
    string? TargetId = null,           // "targetId"       (generic ref)
    string? TargetTag = null,          // "targetTag"
    string? UnitId = null,             // "unitId"
    string? LookAtAreaId = null,       // "lookAtAreaId"
    Vec2? LookAtPoint = null,          // "lookAtPoint"
    StoryAnimationClip? Clip = null,   // "clip"
    IReadOnlyList<Vec2>? Path = null,  // "path"
    bool Invulnerable = false,         // "invulnerable"
    string? Owner = null,              // "owner"
    bool Paused = false,               // "paused"
    string? ObjectiveId = null,        // "objectiveId"
    string? VariableName = null,       // "variableName"
    string? Op = null,                 // "op"  (set|add|sub)
    int Value = 0,                     // "value"
    string? FlagName = null,           // "flagName"
    string? AreaId = null,             // "areaId"
    TerrainKind? TerrainKind = null,   // "terrainKind"  (land|bridge|shallow|deep|cliff)
    StrandedUnitPolicy StrandedPolicy = StrandedUnitPolicy.Rescue, // "strandedPolicy"
    string? QuietZoneId = null,        // "quietZoneId"
    string? Action = null,             // "action"  (setQuietZone: enable|disable|expand|shrink|anchor)
    IReadOnlyList<string>? OptionsIds = null, // "options"  (choice) — see §2.8.1
    IReadOnlyList<string>? RosterIds = null,  // "ids"      (unlockRoster) — see §2.8.2
    string? RosterKind = null);         // "rosterKind" (unlockRoster: units|buildings|upgrades|addons)
```

**Kind → field mapping (canonical):**

| Step kind | Fields used |
|---|---|
| `dialogue` | `speaker`, `text`, `durationTicks`, `portraitOrFlipbookId` |
| `choice` | `text` (prompt), `options` (structured `StoryChoiceOption[]`) |
| `cameraShot` | `shotId` |
| `endCameraShot` | (none; optional `shotId`) |
| `letterbox` | `enabled` |
| `fade` | `enabled`, `color`, `durationTicks` |
| `hud` | `enabled` (`visible`) |
| `sfx` | `sfxId` |
| `musicMood` | `mood` |
| `atmosphere` | `biome`, `quietIntensity`, `durationTicks` |
| `vfxCue` | `vfxKind`, `targetId`/`targetTag`/`areaId` |
| `unitFace` | `targetTag`/`unitId`, `lookAtAreaId`/`lookAtPoint` |
| `unitAnimate` | `targetTag`/`unitId`, `clip`, `durationTicks` |
| `unitMovePath` | `targetTag`/`unitId`, `path` |
| `setUnitInvulnerable` | `targetTag`/`unitId`, `invulnerable` |
| `transferOwnership` | `targetTag`/`unitId`, `owner` |
| `setAiPaused` | `owner`, `paused` |
| `objectiveAdd` | `objectiveId` |
| `objectiveComplete` | `objectiveId` |
| `objectiveFail` | `objectiveId` |
| `setVariable` | `variableName`, `op`, `value` |
| `setCampaignFlag` | `flagName`, `value` |
| `unlockRoster` | `rosterKind`, `ids` (and optional `owner` = slot) |
| `modifyTerrain` | `areaId`, `terrainKind`, `strandedPolicy` |
| `setQuietZone` | `quietZoneId`, `action`, optional `value` (amount) |
| `wait` | `durationTicks` |

#### 2.8.1 Structured choices

`choice` options are **never JSON-in-string**. They serialize as `"options": [ { "id", "label", "description"?, "setVariable"?, "setCampaignFlag"?, "jumpToSequenceId"? } ]`. Choosing an option applies its `setVariable`/`setCampaignFlag`, then optionally `jumpToSequenceId`.

#### 2.8.2 `unlockRoster`

`unlockRoster` carries `rosterKind` (`units|buildings|upgrades|addons`) plus `ids` (the catalog ids to reveal) and optional `owner` (`slot:N`) to scope the unlock. It appends deterministically to that slot's allowlist.

### 2.9 `storyBarks[]` — `StoryBarkDefinition`

```csharp
public enum StoryBarkEventKind
{
    FirstUnitTrained, FirstBuildingBuilt, HeroLowHp, ObjectiveHalfway,
    BossSpotted, QuietSurge, AllyUnderAttack, IdleNudge
}
// first_unit_trained | first_building_built | hero_low_hp | objective_halfway
// | boss_spotted | quiet_surge | ally_under_attack | idle_nudge

public sealed record StoryBarkDefinition(
    string Id,                          // "id"
    StoryBarkEventKind EventKind,       // "eventKind"
    string Speaker,                     // "speaker"
    string Text,                        // "text"
    string? TargetFilter = null,        // "targetFilter"
    string? PortraitOrFlipbookId = null,// "portraitOrFlipbookId"
    int DurationTicks = 140,            // "durationTicks"
    int CooldownTicks = 400,            // "cooldownTicks"
    int MaxPlays = 1,                   // "maxPlays"
    StoryStepCondition? Condition = null); // "condition"
```

Barks run on the **non-blocking lane** with global minimum spacing `>= 180` ticks and automatically yield while a primary story dialogue is active.

### 2.10 `triggers[]` extensions (8 new conditions + 25 new tasks)

`TriggerConditionDefinition` gains one new optional field; `TriggerTaskDefinition` gains ten. All existing v2 fields/kinds stay valid.

#### 2.10.1 New condition kinds — extend `TriggerConditionKind` (final total 18)

| Enum member | Token | Reuses |
|---|---|---|
| `ObjectiveState` | `objective_state` | `targetId` (objective id), `state` (completed\|failed\|active\|locked) |
| `StorySequenceFinished` | `story_sequence_finished` | `targetId`, optional `count` (execution count) |
| `UnitHealthPercentBelow` | `unit_health_percent_below` | `owner`/`tag`/`unitTypeId`, `amount` (percent) |
| `UnitDead` | `unit_dead` | `targetId`/`tag`/`unitTypeId`, `count` |
| `StoryChoiceSelected` | `story_choice_selected` | `variableName`, `value` |
| `CampaignFlagCompare` | `campaign_flag_compare` | `variableName` (flag name), `operator`, `value` |
| `DifficultyCompare` | `difficulty_compare` | `state` (Story\|Standard\|Veteran\|Master), `operator`, `value` |
| `QuietZoneState` | `quiet_zone_state` | `targetId` (zone id), `state` (active\|anchored\|expanded), `operator`, `amount` |

New field on `TriggerConditionDefinition`:

```csharp
string? StateToken = null   // JSON "state"
```

#### 2.10.2 New task kinds — extend `TriggerTaskKind` (final total 40)

| Category | Enum member | Token |
|---|---|---|
| Narrative & UI | `PlayStorySequence` | `play_story_sequence` |
| | `ShowDialogue` | `show_dialogue` |
| | `ShowStoryChoice` | `show_story_choice` |
| | `PlayBark` | `play_bark` |
| Camera & Presentation | `CameraShot` | `camera_shot` |
| | `EndCameraShot` | `end_camera_shot` |
| | `Letterbox` | `letterbox` |
| | `FadeScreen` | `fade_screen` |
| | `SetHudVisible` | `set_hud_visible` |
| | `PlayAudio` | `play_audio` |
| | `SetMusicMood` | `set_music_mood` |
| | `SetAtmosphere` | `set_atmosphere` |
| | `SpawnVfxCue` | `spawn_vfx_cue` |
| Input & Objectives | `LockInput` | `lock_input` |
| | `UnlockInput` | `unlock_input` |
| | `AddObjective` | `add_objective` |
| | `CompleteObjective` | `complete_objective` |
| | `FailObjective` | `fail_objective` |
| | `UpdateObjectiveCounter` | `update_objective_counter` |
| Actor Choreography | `ChoreographUnits` | `choreograph_units` |
| | `SetAiPaused` | `set_ai_paused` |
| Progression & World | `UnlockRoster` | `unlock_roster` |
| | `SetCampaignFlag` | `set_campaign_flag` |
| | `ModifyTerrain` | `modify_terrain` |
| | `SetQuietZone` | `set_quiet_zone` |

> Note: the plan headlines "20 new task kinds" but Appendix B's authoritative list contains **25**; this RFC canonicalizes 25 (so `TriggerTaskKind` grows from 15 → 40 members).

New fields on `TriggerTaskDefinition`:

```csharp
string? TargetId = null,                 // "targetId"          (sequence/shot/objective/quietZone/bark id)
string? PortraitOrFlipbookId = null,     // "portraitOrFlipbookId"
string? StateToken = null,               // "state"             (mood / vfx kind / audio kind / action)
float Intensity = 0f,                    // "intensity"         (quiet 0–1, quiet-zone amount)
IReadOnlyList<StoryChoiceOption>? Options = null, // "options"  (show_story_choice)
IReadOnlyList<string>? Ids = null,       // "ids"               (unlock_roster)
string? DisplayName = null,              // "displayName"       (spawn_units extension)
StoryUnitRole? StoryRole = null,         // "storyRole"         (spawn_units extension)
float FacingDeg = 0f,                    // "facingDeg"         (spawn_units extension)
StoryRevivePolicy? RevivePolicy = null;  // "revivePolicy"      (spawn_units extension)
```

**Task → field mapping (canonical):**

| Task kind | Fields used |
|---|---|
| `play_story_sequence` | `targetId` |
| `show_dialogue` | `speaker`, `text`, `durationTicks`, `portraitOrFlipbookId` |
| `show_story_choice` | `text` (prompt), `options` |
| `play_bark` | `targetId` (or inline `speaker`/`text`/`portraitOrFlipbookId`/`durationTicks`) |
| `camera_shot` | `targetId` (shot id) |
| `end_camera_shot` | `targetId` (optional) |
| `letterbox` | `enabledValue` |
| `fade_screen` | `durationTicks`, `text` (color `#hex`) |
| `set_hud_visible` | `enabledValue` |
| `play_audio` | `text` (asset id), `state` (`sfx`\|`music`\|`stop_music`) |
| `set_music_mood` | `state` (`calm`\|`tension`\|`battle`\|`cinematic`\|`quiet`\|`victory`) |
| `set_atmosphere` | `state` (biome id), `intensity` (quiet 0–1), `durationTicks` |
| `spawn_vfx_cue` | `state` (`burst`\|`beam`\|`warp`\|`rift_pulse`), `targetId`/`targetAreaId`/`targetPosition` |
| `lock_input` / `unlock_input` | (none) |
| `add_objective` / `complete_objective` / `fail_objective` | `targetId` (objective id) |
| `update_objective_counter` | `targetId` (objective id), `op` + `value` (or `value` = increment) |
| `choreograph_units` | `state` (`face`\|`animate`\|`move_path`\|`set_invulnerable`\|`transfer_ownership`), `owner`/`tag`/`unitTypeId`, `targetId`/`targetAreaId`/`targetPosition`, `enabledValue` (bool), `durationTicks` |
| `set_ai_paused` | `owner`, `enabledValue` (paused) |
| `unlock_roster` | `state` (`units`\|`buildings`\|`upgrades`\|`addons`), `ids`, `owner` (slot) |
| `set_campaign_flag` | `variableName` (flag), `op` + `value` |
| `modify_terrain` | `targetAreaId`, `state` (`land`\|`bridge`\|`shallow`\|`deep`\|`cliff`), `killMode` (`rescue`\|`kill`) |
| `set_quiet_zone` | `targetId` (zone id), `state` (`enable`\|`disable`\|`expand`\|`shrink`\|`anchor`), `intensity` (amount) |
| `spawn_units` (extended) | existing fields + `displayName`, `storyRole`, `facingDeg`, `revivePolicy` |

---

## 3. Dual-Clock `StoryDirector` (deterministic)

New files: `sim/Vibecraft.Sim/Match/StoryModels.cs`, `StoryDirector.cs`, `ObjectiveTracker.cs`, `DynamicWorldRuntime.cs`, `CampaignDoctrine.cs` (all `Vibecraft.Sim.Match`), owned by `MatchSimulation` next to `MapTriggerRuntime`.

### 3.1 Dual clock

- `MatchSimulation.SimTick` — the existing gameplay tick (world simulation: movement, combat, economy, `elapsed_ticks` gameplay triggers, dynamic world). Frozen while `StoryDirector.IsSimulationHeld` is true.
- `MatchSimulation.StoryTick` — always increments every `Step()` regardless of hold.
- `MatchSimulation.Step` always steps `StoryDirector`; it runs the full simulation body only when `!StoryDirector.IsSimulationHeld`.
- `holdSimulation: true` on a sequence freezes `SimTick` while dialogue/choices/camera advance on `StoryTick`, so cutscenes never skew combat timers, cooldowns, save timestamps, or replay verification.

### 3.2 Public surface

```csharp
public sealed class StoryDirector
{
    public bool IsSimulationHeld { get; }
    public bool IsInputLocked { get; }
    public IReadOnlyList<string> ActiveSequenceIds { get; }
    public StoryLine? CurrentDialogue { get; }
    public StoryChoice? ActiveChoice { get; }
    public IReadOnlyList<StoryEvent> EventsSinceLastTick { get; }
    public void Step(MatchSimulation match);
    public void StartSequence(string sequenceId);
    public void AdvanceDialogue();                    // AdvanceStoryCommand
    public void SkipSequence(string sequenceId);      // SkipStorySequenceCommand
    public void ChooseOption(string optionId);        // ChooseStoryOptionCommand
}
```

Event DTOs (exposed via `StoryObservation` on `MatchObservation`):

```csharp
public sealed record StoryEvent(int StoryTick, int SimTick, string Kind, string? Detail = null);

public sealed record StoryLine(
    string Speaker, string? PortraitOrFlipbookId, string Text, int DurationTicks, int Priority);

public sealed record StoryChoice(
    string SequenceId, string Prompt, IReadOnlyList<StoryChoiceOption> Options, int DueStoryTick);

public sealed record StoryObservation(
    IReadOnlyList<string> ActiveSequenceIds,
    int SimTick, int StoryTick,
    bool InputLocked, bool SimulationHeld,
    StoryLine? CurrentDialogue,
    StoryChoice? ActiveChoice,
    IReadOnlyList<StoryBarkState> ActiveBarks,
    IReadOnlyList<StoryObjectiveProgress> Objectives,
    IReadOnlyList<QuietZoneState> QuietZones,
    StoryMusicMood MusicMood,
    IReadOnlyList<string> RosterUnlocks,
    IReadOnlyList<StoryEvent> EventsSinceLastTick);
```

### 3.3 Dialogue queue + non-blocking bark lane

- **Primary Story Lane:** ordered FIFO `Queue<StoryLine>`; lines never overwrite each other; history recorded separately (drives the `F7` story log).
- **Reactive Bark Lane:** independent, cooldown-gated, non-blocking; global minimum spacing `>= 180` ticks; yields automatically while a primary dialogue line is active; `maxPlays`/`cooldownTicks` per bark.

### 3.4 Actor choreography

`StoryDirector` issues deterministic `StoryActorOverride` entries stored on `MatchUnit` state and auto-cleared when the sequence ends or is skipped:

```csharp
public sealed record StoryActorOverride(
    int UnitId,
    float? ForcedFacingDeg = null,
    StoryAnimationClip? ForcedClip = null,
    IReadOnlyList<Vec2>? Waypoints = null,
    bool Invulnerable = false,
    int? TransferToOwnerId = null);
```

### 3.5 Logic-safe skip fast-forward commit table

Skipping a sequence (`SkipStorySequenceCommand`) executes a deterministic fast-forward commit of every **non-presentational** step (in `(atTick, declarationIndex)` order), snaps final choreography, and emits `CameraShotEnded` + `Letterbox(false)` + `Hud(true)` + `InputUnlocked` + `setAiPaused(false)` so skipping never breaks mission logic in solo, co-op, or replays.

| Step kind | Skip behavior |
|---|---|
| `dialogue` | **Drop.** (presentational) |
| `choice` | **Commit default option** (index 0): apply its `setVariable`/`setCampaignFlag`; follow `jumpToSequenceId`. |
| `cameraShot` | **Drop** → emit `CameraShotEnded`. |
| `endCameraShot` | **Drop** → emit `CameraShotEnded`. |
| `letterbox` | **Drop** → emit `Letterbox(false)`. |
| `fade` | **Drop.** |
| `hud` | **Drop** → emit `Hud(true)`. |
| `sfx` | **Drop.** |
| `musicMood` | **Drop** (revert to heuristic mood). |
| `atmosphere` | **Drop** (revert to base atmosphere). |
| `vfxCue` | **Drop.** |
| `unitFace` | **Commit** final facing (snap to look-at). |
| `unitAnimate` | **Commit** final clip state (then release to idle). |
| `unitMovePath` | **Commit** endpoint (teleport to path end). |
| `setUnitInvulnerable` | **Commit** final `invulnerable` value. |
| `transferOwnership` | **Commit** ownership swap. |
| `setAiPaused` | **Commit** `paused = false` (never leave AI frozen). |
| `objectiveAdd` | **Commit.** |
| `objectiveComplete` | **Commit.** |
| `objectiveFail` | **Commit.** |
| `setVariable` | **Commit.** |
| `setCampaignFlag` | **Commit.** |
| `unlockRoster` | **Commit.** |
| `modifyTerrain` | **Commit** terrain mutation + pathing rebuild + stranded-unit policy. |
| `setQuietZone` | **Commit** zone state change. |
| `wait` | **Drop** (no-op). |

### 3.6 Story commands & `ReplayCommandCodec`

Commands in `Vibecraft.Sim.Commands` (follow the `sealed record XxxCommand : PlayerCommand` pattern):

```csharp
public sealed record AdvanceStoryCommand : PlayerCommand
{
    public AdvanceStoryCommand(int playerId) : base(playerId) { }
}

public sealed record SkipStorySequenceCommand : PlayerCommand
{
    public SkipStorySequenceCommand(int playerId, string sequenceId) : base(playerId)
    {
        SequenceId = CommandValidation.ValidateTypeId(sequenceId, nameof(sequenceId));
    }
    public string SequenceId { get; }
}

public sealed record ChooseStoryOptionCommand : PlayerCommand
{
    public ChooseStoryOptionCommand(int playerId, string optionId) : base(playerId)
    {
        OptionId = CommandValidation.ValidateTypeId(optionId, nameof(optionId));
    }
    public string OptionId { get; }
}

public sealed record CancelBuildCommand : PlayerCommand
{
    public CancelBuildCommand(int playerId, int buildingId) : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }
    public int BuildingId { get; }
}
```

`ReplayCommandDto` gains two fields (existing `BuildingId` reused for `cancel_build`):

```csharp
public string? StorySequenceId { get; set; }  // new
public string? StoryOptionId { get; set; }    // new
```

`ReplayCommandCodec.Encode`/`Decode` additions:

| Command | `Kind` | DTO fields |
|---|---|---|
| `AdvanceStoryCommand` | `advance_story` | `playerId` |
| `SkipStorySequenceCommand` | `skip_story_sequence` | `playerId`, `storySequenceId` |
| `ChooseStoryOptionCommand` | `choose_story_option` | `playerId`, `storyOptionId` |
| `CancelBuildCommand` | `cancel_build` | `playerId`, `buildingId` |

When input is locked, `MatchSimulation` rejects tactical commands with a clear reason while accepting the three story commands (plus pause/menu/chat). The replay header gains an initial campaign Ledger/Doctrine snapshot (`ReplayMetadata` gets `InitialLedgerFlags` / `SelectedDoctrineIds`) so campaign replays verify identically.

---

## 4. `DynamicWorldRuntime`

New `sim/Vibecraft.Sim/Match/DynamicWorldRuntime.cs`.

### 4.1 `modify_terrain` — pathing rebuild & stranded-unit policy

```csharp
public sealed record TerrainMutation(int StoryTick, string AreaId, TerrainKind To, StrandedUnitPolicy StrandedPolicy);
```

- Mutates cell kind/passability within an area (bridge collapse `bridge→deep`, tidal change `deep↔shallow`, barrier open `cliff→land`).
- After mutation, the affected pathing-grid slice is **invalidated and rebuilt deterministically**.
- Stranded terrestrial units are pushed onto nearest safe land, then **rescued or killed** per `StrandedUnitPolicy` (`rescue` default; `kill` for authored collapses).
- Validator requires `modify_terrain` areas to stay in-bounds and never trap required workers without a fallback.

### 4.2 `quietZones[]` — effects & anchoring

```csharp
public sealed class QuietZoneState
{
    public string ZoneId { get; }
    public bool Enabled { get; }
    public float CurrentRadius { get; }
    public bool Anchored { get; }          // a unit holding AnchorTag is inside
    public float Severity { get; }
    public bool IsExpanding { get; }
}
```

| Effect | Behavior |
|---|---|
| `slow_and_mute` | Movement/attack slow + ability silence, scaled by `severity`. |
| `unhappening_dot` | Periodic hull/HP erosion. |
| `vision_blind` | Vision reduction inside the zone. |
| `anchor_drain` | Drains capture/anchor energy unless defended (an `anchorTag` unit holds the anchor). |

- Expansion: `radius += expandPerTick` per StoryTick (clamped to `maxRadius`). Holding an anchor (`anchorTag`) **pauses or shrinks** the zone deterministically.
- Zone states are included in `DeterminismHash` only when a v3 map declares `quietZones[]`.

---

## 5. `CampaignDoctrineModifierSet` & competitive/skirmish isolation

New `sim/Vibecraft.Sim/Match/CampaignDoctrine.cs`.

```csharp
public sealed record CampaignDoctrineOption(
    string Id, string Name, string Description,
    IReadOnlyDictionary<string, float> Modifiers); // typed multiplier map

public sealed record CampaignDoctrineDefinition(
    string Id, string RaceId, int Tier, string Name, string Description,
    IReadOnlyList<CampaignDoctrineOption> Options,
    string? UnlockCriteria = null);

public sealed record CampaignDoctrineModifierSet(
    IReadOnlyDictionary<string, string> SelectedOptionIds, // doctrineId -> optionId
    IReadOnlyDictionary<string, float> EffectiveModifiers); // flattened, deterministic
```

**Isolation rules (enforced by `MapValidator` and `MatchSimulation`):**

- A `CampaignDoctrineModifierSet` is injected **only** in campaign/trial launches — **never** skirmish, ladder, or multiplayer.
- `MapValidator` **errors** if campaign-only doctrine/story modifiers appear on `layout: competitive` or `layout: pve_4p` maps; competitive 1v1 maps keep 180° rotational symmetry and Fourfold Verge keeps 90° rotational symmetry untouched.
- Effective modifiers are hashed into `DeterminismHash` and stored in the replay header.

---

## 6. Campaign Manifest v2 & Progress Schema v2

### 6.1 Campaign manifest v2 — `CampaignManifestDefinition` (`Vibecraft.Sim.Match`)

Replaces the flat `missions[]`-only `poc_campaign.json` (legacy reader retained). Mission story content lives in v3 map `story` blocks; the manifest stores graph/unlocks/difficulties/doctrines/intermissions/trials/hinge links.

```csharp
public enum CampaignDifficulty { Story, Standard, Veteran, Master }

public sealed record CampaignManifestMission(
    string Id,                                  // "id"
    string MapId,                               // "mapId"
    string Group,                               // "group"
    string Act,                                 // "act"
    int Order,                                  // "order"
    string Race,                                // "race"
    IReadOnlyList<string>? RequiresMissions = null,           // "requiresMissions"
    IReadOnlyList<ManifestOutcomeEdge>? RequiresOutcomes = null, // "requiresOutcomes"
    bool UnlockedByDefault = false);            // "unlockedByDefault"

public sealed record ManifestOutcomeEdge(string MissionId, string OutcomeId); // { missionId, outcomeId }

public sealed record HingeEventPerspective(string MissionId, string Race, string? Label = null);
public sealed record HingeEventDefinition(
    string Id, string Name,
    string? Description = null,
    IReadOnlyList<HingeEventPerspective>? Perspectives = null, // "perspectives"
    IReadOnlyList<string>? SharedAnchors = null);              // "sharedAnchors"

public sealed record CampaignDifficultyPreset(
    CampaignDifficulty Id, string Name,
    float WaveIntervalMultiplier = 1f,
    float EnemyHpMultiplier = 1f,
    float EnemyDamageMultiplier = 1f,
    float BonusTimerMultiplier = 1f,
    float HeroDurabilityMultiplier = 1f);

public sealed record CampaignIntermissionDefinition(
    string Id, string RaceId, string Title,
    StoryStepCondition? Condition = null,       // "condition" (completed missions + Ledger flags)
    IReadOnlyList<string>? ConversationIds = null);

public sealed record CampaignTrialMutator(string Kind, float Amount);
public sealed record CampaignTrialDefinition(
    string Id, string Name, string Description,
    string? UnlockRequirement = null,           // "unlockRequirement"
    IReadOnlyList<CampaignTrialMutator>? Mutators = null);

public sealed record CampaignManifestDefinition(
    int SchemaVersion = 2,                      // "schemaVersion"
    string Title = "",                          // "title"
    string Author = "",                         // "author"
    string Version = "1.0.0",                   // "version"
    string? Description = null,                 // "description"
    string? CoverArtId = null,                  // "coverArtId"
    IReadOnlyList<CampaignManifestMission>? Missions = null,
    IReadOnlyList<HingeEventDefinition>? HingeEvents = null,   // "hingeEvents"
    IReadOnlyList<CampaignDifficultyPreset>? Difficulties = null, // "difficulties"
    IReadOnlyList<CampaignDoctrineDefinition>? Doctrines = null,  // "doctrines"
    IReadOnlyList<CampaignIntermissionDefinition>? Intermissions = null, // "intermissions"
    IReadOnlyList<CampaignTrialDefinition>? Trials = null);      // "trials"
```

Discovery: custom campaigns unpack to `user://campaigns/<campaign-id>/`; `MapCatalogDiscovery` categorizes campaign-referenced maps as `Campaign`.

### 6.2 Progress schema v2 — `CampaignProgress` + `CampaignProgressStore`

`CampaignProgress` (class) gains:

```csharp
public Dictionary<string, int> LedgerFlags { get; } = new(StringComparer.Ordinal);          // "ledgerFlags"
public Dictionary<string, CampaignDifficulty> MissionDifficulties { get; } = new(StringComparer.Ordinal); // "missionDifficulties"
public Dictionary<string, MissionMasteryRecord> MissionMastery { get; } = new(StringComparer.Ordinal);     // "missionMastery"
public Dictionary<string, IReadOnlyList<string>> SelectedDoctrines { get; } = new(StringComparer.Ordinal); // "selectedDoctrines" (raceId -> option ids)
public HashSet<string> SeenIntermissions { get; } = new(StringComparer.Ordinal);            // "seenIntermissions"
public HashSet<string> CompletedTrials { get; } = new(StringComparer.Ordinal);              // "completedTrials"

public sealed record MissionMasteryRecord(
    bool Ideal = false, bool Unbroken = false, bool SwiftDraft = false, int? BestTicks = null);
```

`CampaignProgressStore` v2 JSON:

```jsonc
{
  "schemaVersion": 2,
  "completed": ["..."],
  "outcomes": { "missionId": "outcomeId" },
  "lastMission": "...",
  "ledgerFlags": { "earthans.cores_saved": 2 },
  "missionDifficulties": { "earthans.01": "veteran" },
  "missionMastery": { "earthans.01": { "ideal": true, "unbroken": true, "swiftDraft": false, "bestTicks": 2890 } },
  "selectedDoctrines": { "earthans": ["memory.oathbound_standards"] },
  "seenIntermissions": ["..."],
  "completedTrials": ["..."]
}
```

**v1 → v2 migration rules:**

1. Add `schemaVersion: 2`; **keep reading v1** seamlessly (v1 has no `schemaVersion`; all new collections default to empty).
2. New `*.00` prologues are unlocked by default (optional for existing saves); **never regress completed progress**.
3. `finale.00` unlocks automatically for any save that already had `finale.01` available.
4. Release B `*.05a2`/`*.05b2` unlock cleanly without locking `*.06`.
5. `CampaignHubView` graph layout becomes fully data-driven from catalog `Act`/`Order`/branch metadata so new suffixes never overlap.

---

## 7. `.vccamp` pack security spec

New `sim/Vibecraft.Sim/Editor/CampaignPackArchive.cs` (pure BCL `System.IO.Compression.ZipArchive`).

### 7.1 Archive structure

```
campaign.json                  manifest v2 (required)
maps/*.vcmap.json              v3 maps (required, >= 1)
codex/*.json                   optional custom Codex entries
strings/<locale>.json          optional localization overlays (en, es, pt, zh, ja, ...)
portraits/*.png                optional custom speaker portraits (sandbox-validated)
```

### 7.2 Strict validation limits (all enforced before any file is extracted/consumed)

| Rule | Value |
|---|---|
| Pack cap | **25 MiB** total unpacked size (and 25 MiB compressed) |
| Path traversal | Reject `..` segments, absolute paths, drive letters, backslashes; all entries normalized to relative POSIX-style paths within their expected folder |
| Whitelisted folders | Only `campaign.json`, `maps/`, `codex/`, `strings/`, `portraits/` may exist |
| Extension whitelist | `.json`, `.vcmap.json`, `.png` only; zero executable code (reject `.dll`/`.exe`/`.sh`/symlinks) |
| PNG magic | Must begin with the 8-byte PNG signature `\x89 P N G \r \n \x1A \n` |
| PNG dimensions | ≤ **512×512** px (read IHDR width/height) |
| PNG file size | ≤ **512 KiB** per file |
| Duplicate / case-collision entries | Reject |
| `campaign.json` | Required, exactly one, valid manifest v2, JSON parse-valid |

### 7.3 `strings/<locale>.json` overlay format

Overlays are **additive** to the authored content, keyed by stable ids (never by human-visible text), so localization never forks logic:

```jsonc
{
  "locale": "en",
  "strings": {
    "earthans.00.story.title": "The Long Watch",
    "earthans.00.objectives.seal_cores.description": "Anchor the 3 Seed-Archive Seals",
    "earthans.00.cast.ye.displayName": "Archivist Ye",
    "earthans.00.sequences.intro.step[1].text": "The seed vault is forgetting itself…",
    "earthans.00.barks.bark_low_hp_ye.text": "Form a ring around the Archivist!",
    "earthans.00.choices.seal_choice.option_a.label": "Hold the line"
  }
}
```

**Key scheme (canonical):**

| Path | Key template |
|---|---|
| Story title / briefing | `{missionId}.story.title` / `{missionId}.story.briefing` |
| Objective description | `{missionId}.objectives.{objectiveId}.description` |
| Objective counter label | `{missionId}.objectives.{objectiveId}.counterLabel` |
| Cast display name | `{missionId}.cast.{castId}.displayName` |
| Dialogue line | `{missionId}.sequences.{sequenceId}.step[{declarationIndex}].text` |
| Choice label | `{missionId}.choices.{choiceId}.{optionId}.label` |
| Bark text | `{missionId}.barks.{barkId}.text` |

The runtime resolves the active `locale` (fallback `en`) at load and applies overlays by exact key; missing keys fall back to authored text. Locale table loading is deterministic and does not affect `DeterminismHash`.

---

## 8. Cross-reference: new type → file → namespace (anticipated)

| Type | File | Namespace |
|---|---|---|
| `StoryMissionDefinition`, `StoryOutcomeDefinition`, `CampaignStoryCastMember`, `CampaignDifficultyScaling`, `StoryStartingResources`, `StoryStartingForces`, `StoryMasteryDefinition` | `Match/StoryModels.cs` (new) | `Vibecraft.Sim.Match` |
| `ScenarioRosterRestriction` | `Match/MapTriggerModels.cs` | `Vibecraft.Sim.Match` |
| `MapPropDefinition`, `QuietZoneDefinition`, `StoryObjectiveDefinition`, `StoryObjectiveKind`, `CameraShotDefinition`, `CameraKeyframeDefinition`, `StoryCameraTarget`, `StorySequenceDefinition`, `StorySequenceStepDefinition`, `StoryChoiceOption`, `StoryBarkDefinition`, `BossPhaseDefinition` | `Match/StoryModels.cs` (new) | `Vibecraft.Sim.Match` |
| `StoryUnitRole`, `StoryRevivePolicy`, `QuietZoneEffect`, `StoryMusicMood`, `StoryVfxKind`, `StoryAnimationClip`, `StrandedUnitPolicy`, `StoryObjectiveState`, `CameraShotMode`, `CameraEase`, `StoryCameraTargetKind`, `StorySequenceStepKind`, `StoryStepConditionKind`, `CampaignDifficulty` | `Match/StoryModels.cs` (new) | `Vibecraft.Sim.Match` |
| `StoryDirector`, `StoryEvent`, `StoryLine`, `StoryChoice`, `StoryObservation`, `StoryActorOverride` | `Match/StoryDirector.cs` (new) | `Vibecraft.Sim.Match` |
| `ObjectiveTracker`, `StoryObjectiveProgress` | `Match/ObjectiveTracker.cs` (new) | `Vibecraft.Sim.Match` |
| `DynamicWorldRuntime`, `TerrainMutation`, `QuietZoneState` | `Match/DynamicWorldRuntime.cs` (new) | `Vibecraft.Sim.Match` |
| `CampaignDoctrineModifierSet`, `CampaignDoctrineDefinition`, `CampaignDoctrineOption`, `CampaignManifestDefinition`, `HingeEventDefinition`, `CampaignDifficultyPreset`, `CampaignIntermissionDefinition`, `CampaignTrialDefinition` | `Match/CampaignDoctrine.cs` (new) | `Vibecraft.Sim.Match` |
| `AdvanceStoryCommand`, `SkipStorySequenceCommand`, `ChooseStoryOptionCommand`, `CancelBuildCommand` | `Commands/*` (new) | `Vibecraft.Sim.Commands` |
| `Vec3` | `Vec3.cs` (new) | `Vibecraft.Sim` |
| `CampaignPackArchive` | `Editor/CampaignPackArchive.cs` (new) | `Vibecraft.Sim.Editor` |
| `TriggerConditionKind` +8, `TriggerTaskKind` +25, `TriggerConditionDefinition` +1 field, `TriggerTaskDefinition` +10 fields | `Match/MapTriggerModels.cs` | `Vibecraft.Sim.Match` |
| `ReplayCommandDto` +2 fields, `ReplayMetadata` +Ledger/Doctrine header | `Replays/ReplayModels.cs` | `Vibecraft.Sim.Replays` |
| `ReplayCommandCodec` +4 kinds | `Replays/ReplayCommandCodec.cs` | `Vibecraft.Sim.Replays` |

---

## 9. Acceptance checklist (Phase 0 exit)

- [ ] Every C# type name, enum member, JSON key, and default above matches the codebase conventions in §1.
- [ ] v1/v2 load unchanged; v3 loads v2 losslessly; unknown v3 fields preserved on round-trip.
- [ ] Dual-clock `SimTick`/`StoryTick` + `holdSimulation` documented; skip fast-forward commit table covers all 26 step kinds.
- [ ] Determinism hashing remains conditional (legacy skirmish/replay hashes bit-identical).
- [ ] `ReplayCommandCodec` encoding for `advance_story`, `skip_story_sequence`, `choose_story_option`, `cancel_build` specified.
- [ ] Campaign manifest v2 + Progress v2 + v1 migration rules specified.
- [ ] `.vccamp` structure, 25 MiB cap, path-traversal rejection, PNG magic/512×512/512 KiB caps, and `strings/<locale>.json` overlay format specified.
- [ ] Competitive/skirmish doctrine isolation and `MapValidator` error rules specified.
