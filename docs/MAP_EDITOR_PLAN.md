# Vibecraft In-Game Map Editor, Trigger System & MCP Integration Plan

> **Goal:** Build a full-featured **in-game 3D Map Editor** for Vibecraft backed by a **unified v2 map format**, a deterministic **Conditions & Tasks (Trigger) Engine** (e.g., *"if any unit enters Area X, order enemy units in Area Y to attack-move to Area Z"*), lossless support for opening/migrating **all 49 existing maps** (skirmish, solo campaign, and co-op campaign), and a **Model Context Protocol (MCP) server** supporting both **headless AI map authoring/playtesting** and a **live in-game 3D editor bridge**.
>
> **Core Engineering Constraints:**
> - **Pure .NET 8 BCL** — **zero new external NuGet packages** across `Vibecraft.Sim`, `Vibecraft.Client`, `Vibecraft.Ai`, `Vibecraft.Net`, and the new `tools/Vibecraft.MapEditor.Mcp` project.
> - **Engine-independent core** — `MapDocument`, `MapEditorSession`, `MapValidator`, and `MapTriggerRuntime` live entirely in `sim/Vibecraft.Sim` with **zero Godot references**, so the in-game Godot editor, headless MCP server, replays, saves, and unit tests all execute the exact same code.
> - **Deterministic gameplay** — pre-placed entities, named areas, trigger state, variables, and scripted unit order locks are 100% deterministic and included in `MatchSimulation.DeterminismHash()` so replays (`.vcreplay`), saves (`.vcsave`), and multiplayer stay bit-for-bit reproducible.
> - **All current maps openable** — every existing skirmish, PvE/FFA, solo campaign, and co-op map opens cleanly in the editor and via MCP, and can be edited, validated, saved, and playtested.
> - **Zero regressions** — `./test.sh`, `./smoke.sh`, `Vibecraft.DataValidator`, `CampaignPlaytestTests` (31/31), and `CoopCampaignTests` (10/10) must all pass cleanly.

---

## 1. Unified Map Format v2 (`formatVersion: 2`, `.vcmap.json`)

Currently, a single Vibecraft map is split across 3 files (`scenario.json` + `.txt` + `.elev.txt`), biomes are hardcoded by scenario ID in `WorldShaders.ResolveBiomeId()`, and there is no map-level support for pre-placed units/buildings, named areas, or condition/task triggers.

### 1.1 Format v2 Schema

A v2 map is a single self-contained, human-readable JSON file (`.vcmap.json` for custom/user maps; existing `data/match/scenarios/*.json` and `data/campaign/coop_scenarios/*.json` can either migrate in-place to v2 JSON or coexist with legacy v1).

```jsonc
{
  "formatVersion": 2,
  "id": "ambush_crossing",
  "name": "Ambush at Hearthline Crossing",
  "biome": "origin_land",                // origin_land | heartgrove | chorus_sanctum | thin_margin | hearthline_meadow | drowned_terrace | highland_canal | glass_flats | ember_basin | ninefold_sanctum
  "width": 52,
  "height": 32,
  "terrain": [                           // height strings of length width ('.' land, 'b' bridge, 's' shallow, 'd' deep, '#' cliff)
    ".......................sddss........................",
    "..."
  ],
  "elevation": [                         // optional; height strings of length width ('.'/'0', '^'/'1', '2', '3', 'r' ramp)
    "....................................................",
    "..."
  ],
  "metadata": {                          // optional competitive/authoring metadata
    "layout": "custom",                  // competitive | pve_4p | campaign | coop | custom
    "symmetry": "none",                  // none | rotational_180 | rotational_90 | mirror_x | mirror_y
    "author": "Player",
    "description": "Custom tactical scenario with bridge ambush triggers.",
    "basesPerPlayer": 4,
    "loamPerPlayer": 14400,
    "lumenPerPlayer": 4800,
    "pathingTiles": 43,
    "waterRoutes": 2
  },
  "players": [                           // optional per-slot defaults for custom scenarios & playtesting
    {
      "slot": 0,
      "defaultRace": "earthans",
      "team": 0,
      "controller": "human",             // default | human | ai | scripted (passive AI that obeys triggers without EconomyBot overrides)
      "startingLoam": 200,
      "startingLumen": 0,
      "spawnDefaultHeadquarters": true
    },
    {
      "slot": 1,
      "defaultRace": "rorgh",
      "team": 1,
      "controller": "scripted",
      "startingLoam": 200,
      "startingLumen": 0,
      "spawnDefaultHeadquarters": true
    }
  ],
  "starts": [
    { "slot": 0, "center": [11.578, 16.0] },
    { "slot": 1, "center": [40.422, 16.0] }
  ],
  "baseSites": [
    { "center": [9.5, 16.0] }
  ],
  "nodes": [
    { "kind": "loam", "position": [15.119, 13.38], "amount": 900 },
    { "kind": "lumen", "position": [13.955, 20.455], "amount": 1200 }
  ],
  "watchtowers": [
    { "id": "crossing_watch_0", "position": [18.5, 16.0], "vision": 10.0, "captureRadius": 3.0 }
  ],
  "destructibles": [
    { "id": "crossing_rock_0", "position": [22.0, 25.5], "radius": 0.55, "hp": 240 }
  ],
  "preplacedUnits": [
    {
      "id": "ambush_guard_1",
      "ownerSlot": 1,
      "unitType": "rorgh.willbearer",
      "position": [30.5, 10.5],
      "tag": "ridge_ambush",
      "initialOrder": "hold"             // idle | hold
    }
  ],
  "preplacedBuildings": [
    {
      "id": "outpost_turret_1",
      "ownerSlot": 1,
      "buildingType": "rorgh.sanctum_spire",
      "position": [32.0, 12.0],
      "isComplete": true,
      "tag": "forward_post"
    }
  ],
  "areas": [
    {
      "id": "area_x",
      "name": "Area X — Bridge Approach",
      "shape": "rect",                   // rect | circle
      "min": [17.0, 8.0],                // for rect
      "max": [23.0, 14.0],               // for rect
      "color": "#55d6ff"
    },
    {
      "id": "area_y",
      "name": "Area Y — Ridge Staging",
      "shape": "circle",
      "center": [30.5, 10.5],            // for circle
      "radius": 4.0,                     // for circle
      "color": "#f5c45b"
    },
    {
      "id": "area_z",
      "name": "Area Z — Bridge Strike Target",
      "shape": "circle",
      "center": [20.0, 11.0],
      "radius": 3.0,
      "color": "#ff7568"
    }
  ],
  "triggers": [
    {
      "id": "trig_bridge_ambush",
      "name": "Bridge Ambush Counterattack",
      "enabled": true,
      "repeatable": false,
      "cooldownTicks": 0,
      "maxExecutions": 1,
      "conditionLogic": "all",           // all (AND) | any (OR)
      "conditions": [
        {
          "kind": "unit_in_area",
          "owner": "player",             // any | player | ally | enemy | slot:0..8 | team:0..8
          "areaId": "area_x",
          "operator": ">=",              // >= | > | == | != | <= | <
          "count": 1,
          "negate": false
        }
      ],
      "tasks": [
        {
          "kind": "show_message",
          "speaker": "Scout Report",
          "text": "Enemy flankers spotted on the northern ridge!"
        },
        {
          "kind": "ping_minimap",
          "targetAreaId": "area_y",
          "pingKind": "attack"
        },
        {
          "kind": "order_units_attack_move",
          "owner": "enemy",
          "sourceAreaId": "area_y",
          "targetAreaId": "area_z",
          "lockTicks": 300
        }
      ]
    }
  ]
}
```

### 1.2 Backward Compatibility & Migration of All 49 Existing Maps

1. **Dual-version loader in `MatchScenario.LoadFromFile(string path, string dataRoot)`**:
   - Detects `formatVersion >= 2` (or inline `"terrain"` array) and parses the unified v2 format directly — zero external `.txt` files required!
   - Still supports legacy v1 (`mapFile` + optional `elevationFile`) seamlessly so any older mod/test map opens without error.
   - Adds optional properties to `MatchScenario` (with backward-compatible constructor defaults):
     - `string? Biome`
     - `IReadOnlyList<Vec2> BaseSites`
     - `IReadOnlyList<ScenarioPlayerSlotDefinition> PlayerSlots`
     - `IReadOnlyList<PreplacedUnitDefinition> PreplacedUnits`
     - `IReadOnlyList<PreplacedBuildingDefinition> PreplacedBuildings`
     - `IReadOnlyList<MapAreaDefinition> Areas`
     - `IReadOnlyList<MapTriggerDefinition> Triggers`
     - `MapMetadata? Metadata`
2. **Lossless Migration of All 49 Built-in Maps (`tools/migrate_maps_v2.py`)**:
   - Converts all **8 skirmish/PvE/FFA maps** (`data/match/scenarios/*.json`), **31 solo campaign maps** (`data/match/scenarios/campaign_*.json`), and **10 co-op maps** (`data/campaign/coop_scenarios/*.json`) into self-contained v2 JSON files (preserving exact `terrain`, `elevation`, `starts`, `nodes`, `baseSites`, `watchtowers`, `destructibles`, `metadata`, and populating explicit `biome` from `WorldShaders.ResolveBiomeId` rules).
   - Removes the now-redundant external `.txt` and `.elev.txt` files for migrated maps (keeping `data/maps/test_water_crossing.txt` because `TerrainGridTests` loads it directly as a pathfinding fixture).
   - Updates `tools/generate_skirmish_maps.py` and `tools/generate_campaign_data.py` so re-running them emits v2 format directly.
   - Updates `DataValidator` (`sim/Vibecraft.Sim/Data/DataValidator.cs`) to validate v2 fields (`biome`, `players`, `preplacedUnits`, `preplacedBuildings`, `areas`, `triggers`) and refreshes `data/validation/golden_snapshot.json` via `Vibecraft.DataValidator --write-golden`.
   - Verifies that `gridSha256` and `elevationSha256` in `DataValidator` remain **identical** for all 39 main scenarios, so `CampaignPlaytestTests` (31/31) and showcase replays stay 100% intact.
3. **Custom User Map Discovery**:
   - Maps saved by the user in the editor default to `user://maps/<id>.vcmap.json` (on Linux `~/.local/share/godot/app_userdata/Vibecraft/maps/`, overridable via `--custom-maps-dir=<path>` for headless tests & MCP).
   - `MatchLibrary` gains `WithAdditionalScenarios(IEnumerable<MatchScenario>)` / `LoadCustomMapsFromDirectory(string dir, MovementTable table)` so custom maps immediately appear in both the **Editor Open dialog** and the **Skirmish Lobby**!

---

## 2. Deterministic Conditions & Tasks Engine (`sim/Vibecraft.Sim/Match/MapTriggers.cs`)

### 2.1 Data Model (`sim/Vibecraft.Sim/Match/MapTriggerModels.cs`)

1. **`MapAreaDefinition`**:
   - `string Id`, `string Name`, `MapAreaShape Shape` (`Rect` | `Circle`), `Vec2 Min`, `Vec2 Max`, `Vec2 Center`, `float Radius`, `string Color`.
   - `bool Contains(Vec2 point)` — inclusive AABB check for `Rect`, squared-distance check for `Circle`.
   - `Vec2 TargetPoint` — `(Min + Max) * 0.5f` for `Rect`, `Center` for `Circle`.
2. **`ScenarioPlayerSlotDefinition`**:
   - `int Slot`, `string? DefaultRace`, `int? TeamId`, `ScenarioSlotController Controller` (`Default` | `Human` | `Ai` | `Scripted`), `int? StartingLoam`, `int? StartingLumen`, `bool SpawnDefaultHeadquarters = true`.
3. **`PreplacedUnitDefinition` & `PreplacedBuildingDefinition`**:
   - `PreplacedUnitDefinition(string Id, int OwnerSlot, string UnitTypeId, Vec2 Position, string? Tag = null, string InitialOrder = "idle")`
   - `PreplacedBuildingDefinition(string Id, int OwnerSlot, string BuildingTypeId, Vec2 Position, bool IsComplete = true, string? Tag = null)`
   - Spawned deterministically in `MatchSimulation` constructor (ordered by `Id`, validating `OwnerSlot` maps to an active player; skips silently or fails validation if `UnitTypeId`/`BuildingTypeId` is invalid).
   - Note on `SpawnDefaultHeadquarters`: when `PlayerSetup` or `ScenarioPlayerSlotDefinition` has `SpawnDefaultHeadquarters == false`, `MatchSimulation` skips spawning the default HQ & starting workers for that slot, enabling pure tactical/escort/ambush custom maps! (Elimination check still works because a player with alive pre-placed units OR buildings is not eliminated when `AllowUnitOnlySurvival` / pre-placed units exist, or via `end_match` trigger.)
4. **`UnitSelectorFilter`**:
   - `string Owner` (`"any"`, `"player"`, `"ally"`, `"enemy"`, `"slot:0"`..`"slot:8"`, `"team:0"`..`"team:8"` — resolved relative to reference human player 0)
   - `string? AreaId`
   - `string? UnitTypeId`
   - `string? Tag`
   - `bool ExcludeEchoes = true`
   - `bool OnlyIdle = false`
5. **`ComparisonOperator`**: `GreaterOrEqual` (`>=`), `Greater` (`>`), `Equal` (`==`), `NotEqual` (`!=`), `LessOrEqual` (`<=`), `Less` (`<`).
6. **`TriggerConditionKind`** (10 condition types, each supporting `bool Negate = false`):
   - `UnitInArea` (`"unit_in_area"`): count of alive units matching `Filter` (`Owner`, `AreaId`, `UnitTypeId`, `Tag`, `ExcludeEchoes`, `OnlyIdle`) compares to `Count` (default `>= 1`).
   - `BuildingInArea` (`"building_in_area"`): count of alive buildings matching `Owner`, `AreaId`, optional `BuildingTypeId`, optional `Tag` compares to `Count`.
   - `ElapsedTicks` (`"elapsed_ticks"`): `match.Tick` compares to `Ticks` (default `>=`).
   - `UnitCount` (`"unit_count"`): map-wide (or area-filtered) alive unit count matching `Filter` compares to `Count`.
   - `BuildingCount` (`"building_count"`): map-wide alive building count matching `Owner` + optional `BuildingTypeId` compares to `Count`.
   - `PlayerResources` (`"player_resources"`): resolved player's `Loam` or `Lumen` (`ResourceKind`) compares to `Amount`.
   - `WatchtowerControlled` (`"watchtower_controlled"`): watchtower `TargetId` is controlled by `Owner`'s team (uncontested).
   - `DestructibleDestroyed` (`"destructible_destroyed"`): destructible `TargetId` is no longer alive.
   - `VariableCompare` (`"variable_compare"`): named integer/boolean variable `VariableName` compares to `Value` (default `== 1`).
   - `TriggerFired` (`"trigger_fired"`): trigger `TargetId` has `ExecutionCount >= Math.Max(1, Count)`.
7. **`TriggerTaskKind`** (14 task types):
   - `OrderUnitsAttackMove` (`"order_units_attack_move"`): selects alive units matching `SourceFilter` (`Owner`, `SourceAreaId`, `UnitTypeId`, `Tag`, `OnlyIdle`) and issues deterministic **Attack-Move** toward `TargetAreaId` center (or `TargetPosition`), setting `ScriptedOrderLockUntilTick = match.Tick + LockTicks` (default `300`, `0` = no lock).
   - `OrderUnitsMove` (`"order_units_move"`): issues **Move** to `TargetAreaId` / `TargetPosition` + order lock.
   - `OrderUnitsPatrol` (`"order_units_patrol"`): issues **Patrol** between unit's current position and `TargetAreaId` / `TargetPosition` + order lock.
   - `OrderUnitsHold` (`"order_units_hold"`): issues **Hold Position** + order lock.
   - `OrderUnitsStop` (`"order_units_stop"`): issues **Stop** and clears order lock.
   - `SpawnUnits` (`"spawn_units"`): spawns `Count` (`1..30`) units of `UnitTypeId` for `Owner` at `TargetAreaId` / `TargetPosition`, tags them with optional `Tag`, and if `PostSpawnOrder` (`attack_move` | `move` | `patrol` | `hold`) + `OrderTargetAreaId`/`OrderTargetPosition` are provided, immediately issues that order!
   - `SpawnBuilding` (`"spawn_building"`): spawns a completed (or constructing) building of `BuildingTypeId` for `Owner` at `TargetAreaId` / `TargetPosition` with optional `Tag`.
   - `RemoveUnits` (`"remove_units"`): removes/kills alive units matching `SourceFilter` (`KillMode`: `"despawn"` | `"kill"`).
   - `GrantResources` (`"grant_resources"`): adds (or subtracts, clamped ≥ 0) `Loam` and/or `Lumen` for resolved `Owner` player(s).
   - `ShowMessage` (`"show_message"`): pushes a `MapTriggerMessage(Tick, Speaker, Text, DurationTicks)` onto `MatchSimulation.TriggerMessages` (surfaced in the Battle HUD dialogue banner and story log!).
   - `PingMinimap` (`"ping_minimap"`): pushes a `MapTriggerPing(Tick, Position, PingKind)` onto `MatchSimulation.TriggerPings` (rendered on Battle minimap & 3D overlay!).
   - `RevealArea` (`"reveal_area"`): creates a temporary (or permanent when `DurationTicks <= 0`) vision reveal covering `TargetAreaId` / `TargetPosition` (`Radius`) for `Owner`'s team.
   - `SetVariable` (`"set_variable"`): sets (`set`), adds (`add`), or subtracts (`sub`) integer variable `VariableName` by `Value`.
   - `SetTriggerEnabled` (`"set_trigger_enabled"`): enables or disables another trigger `TargetTriggerId` (`EnabledValue`: `true`/`false`).
   - `EndMatch` (`"end_match"`): immediately concludes the match with `Victory` or `Defeat` for `Owner`'s team and optional `Text` banner!

### 2.2 Runtime Execution, AI Cooperation & Determinism (`sim/Vibecraft.Sim/Match/MapTriggers.cs`)

1. **`MapTriggerRuntime`**:
   - Owned directly by `MatchSimulation` (instantiated in `MatchSimulation` constructor when `scenario.Triggers.Count > 0` or `scenario.Areas.Count > 0`).
   - State tracked deterministically:
     - `Dictionary<string, TriggerRuntimeState>` (`Enabled`, `ExecutionCount`, `LastExecutedTick`, `CooldownUntilTick`).
     - `Dictionary<string, int> Variables` (sorted by key when hashed).
     - `List<MapTriggerExecutionRecord> ExecutionLog` (tick, triggerId, tasksExecuted — super useful for editor Playtest log & MCP `simulate_playtest`!).
     - `List<MapTriggerMessage> Messages` & `List<MapTriggerPing> Pings`.
     - `List<MapRevealZone> ActiveReveals` (included in `MatchSimulation.UpdateVisibility()`!).
   - **Step Integration**: Evaluated deterministically inside `MatchSimulation.Step()` right before `_postTickHooks` (ordered by trigger index in `scenario.Triggers`):
     1. Skip if `!state.Enabled` or `match.Tick < state.CooldownUntilTick`.
     2. Skip if `!trigger.Repeatable && state.ExecutionCount >= 1`, or `trigger.Repeatable && trigger.MaxExecutions > 0 && state.ExecutionCount >= trigger.MaxExecutions`.
     3. Evaluate all `trigger.Conditions` (respecting `ConditionLogic`: `All` vs `Any`, and per-condition `Negate`; empty conditions = always true).
     4. If satisfied: increment `ExecutionCount`, set `LastExecutedTick = match.Tick`, set `CooldownUntilTick = match.Tick + trigger.CooldownTicks`, execute `trigger.Tasks` in order, append to `ExecutionLog`.
   - **Determinism Hashing**: `MatchSimulation.DeterminismHash()` incorporates:
     - `unit.Tag` and `unit.ScriptedOrderLockUntilTick` (only when non-empty/non-zero, or unconditionally in a clean backward-compatible way — wait: **IMPORTANT**: to avoid breaking existing showcase replay hashes when a map has NO triggers/tags/locks, only append the trigger/script hash section when `scenario.Triggers.Count > 0 || HasAnyScriptedState`! That guarantees **100% hash compatibility** with existing `data/replays/*.vcreplay`!).
2. **`MatchSimulation` Scripted Order & Entity Helpers**:
   - Add `string? Tag` and `int ScriptedOrderLockUntilTick` to `MatchUnit` (and `string? Tag` to `MatchBuilding`).
   - Add `public int IssueScriptedOrder(IReadOnlyList<int> unitIds, UnitOrderKind orderKind, Vec2? target, int lockTicks = 300)` inside `MatchSimulation.Orders.cs` (reusing the exact same `GroupMoveIssuer` / `ApplyAttackMove` / `ApplyMove` / `ApplyPatrol` / `ApplyHold` / `ApplyStop` pathing logic so scripted armies move in proper multi-class formations!).
   - Add `public MatchUnit? SpawnScriptedUnitWithTag(int ownerId, string unitTypeId, Vec2 near, string? tag)`, `public MatchBuilding? SpawnScriptedBuilding(int ownerId, string buildingTypeId, Vec2 position, bool isComplete, string? tag)`, `public void RemoveScriptedUnit(int unitId, bool kill)`, `public void GrantScriptedResources(int ownerId, int loamDelta, int lumenDelta)`, `public void ForceTriggerOutcome(int winnerTeamId, string? reason)`.
3. **AI Bot Cooperation (`ai/Vibecraft.Ai/Bot/EconomyBot.cs`)**:
   - Expose `bool IsScriptedLocked` on `ObservedUnit` (true when `unit.ScriptedOrderLockUntilTick > match.Tick && unit.Order != UnitOrderKind.Idle`).
   - In `EconomyBot`, skip issuing movement/attack commands to units where `IsScriptedLocked == true` so trigger-ordered ambush squads reliably march from `areaY` to `areaZ` without the AI bot pulling them back to base!
   - When a player slot has `Controller == ScenarioSlotController.Scripted`, Playtest/Skirmish runs **no** `EconomyBot` for that slot — its units are controlled purely by triggers and idle auto-acquire!

---

## 3. Engine-Independent Map Editor Core (`sim/Vibecraft.Sim/Editor/`)

All editing logic lives in pure .NET 8 under `sim/Vibecraft.Sim/Editor/` so **both** the Godot in-game editor and the MCP server share the exact same operations, symmetry math, validation, and undo/redo history:

### 3.1 Files & Classes

1. **`sim/Vibecraft.Sim/Editor/MapDocument.cs`**:
   - Mutable representation of a v2 map: `Id`, `Name`, `Biome`, `Width`, `Height`, `TerrainKind[] Cells`, `byte[] Elevation`, `bool[] Ramps`, `List<StartLocation> Starts`, `List<Vec2> BaseSites`, `List<ResourceNodeDefinition> Nodes`, `List<WatchtowerDefinition> Watchtowers`, `List<DestructibleDefinition> Destructibles`, `List<PreplacedUnitDefinition> PreplacedUnits`, `List<PreplacedBuildingDefinition> PreplacedBuildings`, `List<MapAreaDefinition> Areas`, `List<MapTriggerDefinition> Triggers`, `List<ScenarioPlayerSlotDefinition> PlayerSlots`, `MapMetadata Metadata`.
   - `static MapDocument CreateBlank(string id, string name, int width, int height, string biome = "hearthline_meadow")`
   - `static MapDocument FromScenario(MatchScenario scenario)` — **converts ANY loaded skirmish, campaign, co-op, or custom `MatchScenario` into an editable `MapDocument`!**
   - `static MapDocument LoadFromFile(string path, string dataRoot)` — supports both v2 and legacy v1!
   - `MatchScenario ToScenario(bool relaxEmptyStartNodeChecks = false)` — builds a `MatchScenario` (with a safe preview fallback when the user is still authoring a brand-new blank map that doesn't have starts/nodes yet, while `Validate()` flags missing starts/nodes!).
   - `string ToJson(bool indented = true)` & `void SaveToFile(string path)`.
   - `MapDocument Clone()` — deep snapshot used for Undo/Redo and Playtest isolation.
   - `string RenderAsciiTerrain()` & `string RenderAsciiElevation()` & `string RenderAsciiRegion(int x, int y, int w, int h)`.
2. **`sim/Vibecraft.Sim/Editor/MapSymmetry.cs`**:
   - `enum MapSymmetryMode { None, Rotational180, Rotational90, MirrorX, MirrorY }`
   - `IReadOnlyList<GridPos> ExpandCell(GridPos cell, int width, int height, MapSymmetryMode mode)`
   - `IReadOnlyList<Vec2> ExpandPoint(Vec2 point, int width, int height, MapSymmetryMode mode)`
   - Automatically skips out-of-bounds or duplicate cells; warns if `Rotational90` is used on non-square maps.
3. **`sim/Vibecraft.Sim/Editor/MapEditorSession.cs`**:
   - Holds current `MapDocument Document`, `string? SourcePath`, `bool IsDirty`, `MapSymmetryMode Symmetry`, bounded Undo/Redo stacks (depth 100, using compact snapshots or command deltas with `BeginStroke()` / `EndStroke()` batching so dragging a terrain brush across 40 tiles creates **1** undo step!).
   - High-level deterministic editing operations (called identically by Godot UI & MCP):
     - `NewMap(id, name, width, height, biome, symmetry)`
     - `LoadFromFile(path, dataRoot)` / `LoadFromScenario(scenario, sourcePath)`
     - `Save(path?)`
     - `Resize(newWidth, newHeight, anchorX, anchorY)`
     - `PaintTerrainCells(IEnumerable<GridPos> cells, TerrainKind kind, bool applySymmetry = true)` (automatically resets `Elevation=0, Ramp=false` on non-Land cells so the `TerrainGrid` invariant is never violated!)
     - `PaintTerrainBrush(GridPos center, int radius, TerrainKind kind, bool applySymmetry = true)`
     - `PaintTerrainRect(GridPos min, GridPos max, TerrainKind kind, bool applySymmetry = true)`
     - `PaintTerrainLine(GridPos from, GridPos to, int brushRadius, TerrainKind kind, bool applySymmetry = true)` (Bresenham/capsule stroke for carving smooth rivers, canals, cliffs, and bridges!)
     - `FloodFillTerrain(GridPos start, TerrainKind kind)`
     - `PaintElevation(IEnumerable<GridPos> cells, ElevationEditOp op, byte targetTier = 0, bool applySymmetry = true)` (`SetTier`, `Raise`, `Lower`, `SetRamp`, `ClearRamp` — enforces Land-only constraint and recalculates inferred ramp base elevations automatically!)
     - `UpsertStart(int slot, Vec2 center)` / `RemoveStart(int slot)`
     - `UpsertResourceNode(int? index, ResourceKind kind, Vec2 position, int amount, bool applySymmetry = false)` / `RemoveResourceNode(int index)`
     - `StampBase(Vec2 center, bool isMainBase, float arcAngleDegrees, int loamCount = 8, int lumenCount = 2, bool addStartSlot = false, bool applySymmetry = true)` — validates the base profile (only 8/2 or 12/3; main bases must be 8/2 or 12/3), flattens a valid same-elevation land pad (`r=5.4` main / `r=2.7` expansion), places a `DataValidator`-compliant Loam arc + Hearthwell(s), records `baseSites`, and optionally places a `StartLocation` at the offset main-building position!
     - `UpsertWatchtower(...)` / `RemoveWatchtower(string id)`
     - `UpsertDestructible(...)` / `RemoveDestructible(string id)`
     - `UpsertPreplacedUnit(...)` / `RemovePreplacedUnit(string id)`
     - `UpsertPreplacedBuilding(...)` / `RemovePreplacedBuilding(string id)`
     - `UpsertArea(MapAreaDefinition area)` / `RemoveArea(string id)`
     - `UpsertTrigger(MapTriggerDefinition trigger)` / `RemoveTrigger(string id)` / `ReorderTrigger(string id, int newIndex)`
     - `ConfigurePlayerSlot(ScenarioPlayerSlotDefinition slot)`
     - `SetMetadata(...)` / `SetBiome(string biome)`
     - `Undo()` / `Redo()`
     - `MapValidationReport Validate(MatchCatalog catalog, MovementTable table)`
4. **`sim/Vibecraft.Sim/Editor/MapValidator.cs`**:
   - Returns `MapValidationReport(bool Ok, IReadOnlyList<MapValidationIssue> Issues)` where each issue carries `Severity` (`Error` | `Warning`), `Code`, `Message`, and optional `Vec2? FocusPoint` (so clicking an issue in the in-game editor jumps the 3D camera straight to the problem!).
   - Checks:
     - Dimensions valid (`16..128`), valid `Biome`.
     - At least 1 start location and 1 resource node (warning for no-economy custom maps with `spawnDefaultHeadquarters=false`, error for standard skirmish maps).
     - All starts, nodes, watchtowers, destructibles on `Land` and in bounds.
     - All ramps sit on `Land` and bridge adjacent land tiers differing by exactly `1`.
     - Terrestrial BFS connectivity from Start 0 to all other starts & resource nodes.
     - Headquarters placement check (`CanPlaceBuilding`) for every start whose slot has `SpawnDefaultHeadquarters == true`.
     - Optional symmetry verification when `Metadata.Layout` is `"competitive"` or `"pve_4p"`.
     - Pre-placed unit/building IDs exist in `MatchCatalog`, owner slots exist, positions in bounds and passable/buildable for the unit's `MovementClass` or building footprint.
     - Areas are in bounds with positive dimensions (`Min < Max` for rect, `Radius > 0` for circle), unique IDs.
     - Triggers have unique IDs, all referenced `AreaId` / `SourceAreaId` / `TargetAreaId` / `OrderTargetAreaId` exist in `Document.Areas`, all referenced `UnitTypeId` / `BuildingTypeId` exist in `MatchCatalog`, `TargetTriggerId` references exist, watchtower/destructible IDs exist, and valid owner/operator tokens.
5. **`sim/Vibecraft.Sim/Editor/MapCatalogDiscovery.cs`**:
   - Scans and returns a unified categorized `IReadOnlyList<MapCatalogEntry>` (`Id`, `Name`, `Category`: `Skirmish` | `Campaign` | `Coop` | `Custom`, `FilePath`, `Width`, `Height`, `Biome`, `MaxPlayers`, `TriggerCount`, `IsReadOnly`) across:
     - `<dataRoot>/match/scenarios/*.json` (separating skirmish vs `campaign_*`)
     - `<dataRoot>/campaign/coop_scenarios/*.json`
     - `<customMapsDir>/*.vcmap.json` (plus `*.json`)
   - Used by both the in-game **Open Map** dialog and MCP `list_maps` / `open_map`!

---

## 4. In-Game 3D Map Editor (`client/Vibecraft.Client/`)

### 4.1 Architecture & Integration Points

1. **`Main.ScreenMode`** (`client/Vibecraft.Client/Main.cs`):
   - Add `ScreenMode.MapEditor` (plus `private bool _isEditorPlaytest;` flag when playtesting from the editor so Battle mode shows a **"RETURN TO EDITOR"** button and restores the exact unsaved `MapEditorSession` on exit!).
2. **`MainMenuView.cs`**:
   - Add `MAP EDITOR` button on the left navigation rail (wiring `Action onMapEditor` in `Configure(...)`).
3. **`Main.MapEditor.cs`** (new partial class of `Main`, mirroring `Main.Multiplayer.cs`):
   - Owns `MapEditorSession? _editorSession`, `MapEditorView? _mapEditorView`, `EditorBridgeServer? _editorBridge`, active tool/brush/selection state, undo/redo shortcut handling (`Ctrl+Z`, `Ctrl+Y`/`Ctrl+Shift+Z`, `Ctrl+S`, `Ctrl+N`, `Ctrl+O`, `Delete`, `Escape`), drag-painting strokes, object/area/handle dragging, "Pick Area on Map" modal state, and Playtest launch/return lifecycle.
   - Integrates cleanly into `Main._Process`, `Main._UnhandledInput`, `Main._Draw`, `Main.DrawWorldOverlays`, `Main.UpdateScreenViews`, `Main.RefreshUiViewsAfterAccessibilityChange`, and `Main._Ready` CLI flags:
     - `--editor` (opens Map Editor on default/blank map)
     - `--editor=<id-or-path>` (opens Map Editor with specified map)
     - `--editor-bridge` or `--editor-bridge=<port>` (starts localhost MCP live bridge, default port `47710`)
     - `--custom-maps-dir=<path>` (override custom maps folder)
     - `--verify-editor` (runs headless Map Editor self-test)
4. **`WorldView3D.cs` Editor Extensions**:
   - Refactor terrain/water/bridge/dressing creation under a dedicated `Node3D _terrainRoot` and editor entity previews under `Node3D _editorObjectsRoot`.
   - Add:
     - `BuildForEditor(MatchCatalog catalog, MapDocument doc)` — sets up lighting, camera, all-visible fog texture, terrain, dressing, and 3D previews of resource nodes, watchtowers, destructibles, start banners, **and pre-placed units & buildings** (using the real imported `.glb` models & team colors!).
     - `RebuildTerrainForEditor(MapDocument doc, bool includeDressing = true)` — frees/recreates only `_terrainRoot` (skipping `WorldDressing` during live mouse-drag brush strokes, then rebuilding dressing on mouse-up for silky 60 FPS painting!).
     - `SyncEditorObjects(MapDocument doc)` — updates `_editorObjectsRoot` cleanly without rebuilding terrain when placing/moving objects, units, or buildings.
     - `UpdateEditorView(float cellSize, Vec2 cameraCenter, double delta)` — updates camera + animated water/nodes without requiring a `MatchSimulation`.
     - **Elevation-aware ray-picking**: `TryScreenToTerrain(Vector2 screen, out Vec2 world)` — marches along the orthographic camera ray from max height (`4.5`) down to `-1.0` testing `rayPoint.Y <= TerrainHeightAt(rayPoint.X, rayPoint.Z)` with binary refinement, falling back to `TryScreenToWorld` (`y = 0`). Ensures cursor painting on Tier 1/2/3 plateaus lands on the exact visible tile!
5. **`UI/MapEditorView.cs` + `UI/MapEditorView.tscn`**:
   - Built with `HearthlineUi` (`UiPalette`, `GameFonts`, `Panel`, `Button`, `Label`, `LineEdit`, `OptionButton`, `SpinBox`, `CheckBox`, `ScrollContainer`), root `MouseFilter = Ignore` so 3D viewport clicks pass directly to `Main.MapEditor.cs`, while docked panels use `MouseFilter = Stop`.
   - **Top Bar (`1280×48`)**:
     - `NEW`, `OPEN`, `SAVE`, `SAVE AS`, `UNDO`, `REDO`
     - Symmetry cycler (`SYM: OFF / 180° / 90° / MIR-X / MIR-Y`)
     - Overlay toggles (`GRID`, `ELEV`, `AREAS`, `TRIGGERS`)
     - Live `VALIDATE` status button (green `OK` or red `N ERR / M WARN` — toggles validation drawer)
     - `MCP` bridge toggle pill (`MCP: OFF` / `MCP: :47710`)
     - `PLAYTEST` (primary gold CTA) and `MENU`
   - **Left Tool Dock (`268px` wide, tabbed)**:
     - **Tab 1: Terrain** — `Land`, `Shallow`, `Deep`, `Bridge`, `Cliff`; Mode (`Brush`, `Rect`, `Line`, `Fill`); Brush radius (`1`..`5`).
     - **Tab 2: Elevation** — `Tier 0`, `Tier 1`, `Tier 2`, `Tier 3`, `Raise +1`, `Lower -1`, `Ramp (r)`, `Clear Ramp`; Brush radius (`1`..`4`).
     - **Tab 3: Objects** — `Select/Move`, `Start Slot (0..8)`, `Loam Bed`, `Hearthwell`, `Stamp Main Base`, `Stamp Expansion`, `Watchtower`, `Destructible Rock`, `Eraser`; configurable node amount / tower vision / rock HP.
     - **Tab 4: Units & Buildings** — Owner Slot (`0..8`), Race filter (`Earthans`/`Choir`/`Rorgh`/`Unwritten`), Entity kind (`Unit` / `Building`), scrollable entity picker, `Tag` text input, Initial Order (`Idle` / `Hold`).
     - **Tab 5: Areas** — Draw `Rect` or `Circle` area on map, list of existing areas (click to focus/select, rename, color swatches, edit coordinates/radius, delete).
     - **Tab 6: Triggers (Conditions & Tasks)** — Full visual Condition/Task editor:
       - Scrollable list of triggers with enable checkbox, `+ NEW TRIGGER`, `DUPLICATE`, `DELETE`, `▲`/`▼` reorder.
       - Selected trigger editor: Name, `Repeatable`, `Cooldown (ticks)`, `Max Execs`, `Logic: ALL (AND) / ANY (OR)`.
       - **Conditions section** (`+ ADD CONDITION`): each row shows Condition Kind dropdown, Owner dropdown, Area dropdown + `[PICK]` map-picker button, optional Unit/Building Type or Variable/Target ID, Operator dropdown (`>=`, `==`, `<=`, etc.), Count/Ticks/Value input, `NOT` checkbox, `×` remove.
       - **Tasks section** (`+ ADD TASK`): each row shows Task Kind dropdown (`Attack-Move Units`, `Move Units`, `Patrol Units`, `Hold Units`, `Stop Units`, `Spawn Units`, `Spawn Building`, `Remove Units`, `Grant Resources`, `Show Message`, `Ping Minimap`, `Reveal Area`, `Set Variable`, `Toggle Trigger`, `End Match`), Owner, Source Area dropdown + `[PICK]`, Target Area dropdown + `[PICK]`, Unit/Building Type, Count / Lock Ticks / Speaker & Text, `×` remove.
     - **Tab 7: Map & Players** — Map ID, Name, Biome dropdown (live 3D swap!), Width/Height + Resize button, per-slot Player table (`Race`, `Team`, `Controller: Human / Economy AI / Scripted`, `Start Loam/Lumen`, `Spawn HQ` toggle).
   - **Right Dock (`220px` wide)**:
     - Live 4× topographic minimap (click/drag pans camera, shows starts, nodes, areas, and camera frustum).
     - Selected object/entity/area Inspector (position, slot, amount, tag, HP, delete button) OR live Validation issue list (click any issue to focus camera on `FocusPoint`!).
   - **Modals**:
     - **Open Map Modal**: Tabs for `Skirmish (8)`, `Campaign (31)`, `Co-op (10)`, `Custom (N)` + search filter + map dimensions/biome/triggers preview! Opening a built-in map loads it cleanly; saving prompts to save a copy to Custom Maps (or lets developers overwrite in-place when explicitly chosen).
     - **New Map Modal**: ID, Name, Width (`24..96`), Height (`24..96`), Biome, Symmetry preset, optional "Auto-Stamp 2P Main Bases" starter checkbox.
6. **`WorldOverlayCanvas` Editor Rendering**:
   - Optional crisp grid lines & elevation tier numerals (`1`, `2`, `3`, `R`) projected onto tile centers.
   - Brush footprint preview circle/square + ghost previews at all active symmetry mirrors!
   - Named Areas drawn as translucent filled/outlined rectangles or circles in world projection with readable label pills (`Area X — Bridge Approach`) and corner/edge drag handles when selected.
   - **Trigger Flow Overlay**: When a trigger is selected (or `TRIGGERS` overlay is ON), draws pulsing badges on referenced condition areas (cyan), task source areas (amber), and directional arrowheads from `SourceArea` → `TargetArea` (red for `Attack-Move`, blue for `Move`, green for `Patrol`) so designers can visually verify *"Area X → Area Y attacks Area Z"* at a glance!
   - Start slot banners (`P0`, `P1`, ...), Base Site pad rings (`r=5.4` / `r=2.7`), and Validation warning/error pins.
7. **In-Editor Playtest**:
   - Clicking **Playtest** validates the map (blocking only on fatal errors like zero starts when `SpawnDefaultHeadquarters` is true, or showing a warning toast), constructs `MatchSimulation` directly from `_editorSession.Document.ToScenario()`, configures players from `Document.PlayerSlots` (with `Human` for slot 0, `EconomyBot` for `Ai` slots, and no bot for `Scripted` slots), and switches to `ScreenMode.Battle` with `_isEditorPlaytest = true`.
   - In Playtest battle mode, `TriggerMessages` display in the Battle HUD dialogue banner, `TriggerPings` appear on the minimap/3D overlay, and a prominent **"RETURN TO EDITOR"** button (plus `Escape` option) brings the player straight back into `ScreenMode.MapEditor` with their exact editing session & undo history intact!

---

## 5. MCP Server & Live In-Game Bridge

### 5.1 Pure .NET 8 Stdio MCP Server (`tools/Vibecraft.MapEditor.Mcp/`)

- New console project `tools/Vibecraft.MapEditor.Mcp/Vibecraft.MapEditor.Mcp.csproj` (`net8.0`, zero NuGet packages, references `Vibecraft.Sim`, added to `Vibecraft.sln`).
- **Transport**: Standard MCP **stdio JSON-RPC 2.0** (newline-delimited single-line JSON messages read from `Console.In` / written to `Console.Out`, diagnostics logged exclusively to `Console.Error`).
- **CLI arguments**:
  - `--data <path>` (auto-discovers repo `data/` directory like `Vibecraft.DataValidator`)
  - `--custom-maps-dir <path>` (defaults to `<data>/maps/custom` or `VIBECRAFT_CUSTOM_MAPS_DIR`)
  - `--bridge <host:port>` / `--bridge-token <token>` (optional auto-connect to a running in-game Godot editor bridge; can also connect dynamically via `bridge_connect`)
- **MCP Protocol Methods**:
  - `initialize` (protocolVersion `"2024-11-05"` / echoed client version, capabilities: `tools`, `resources`, `prompts`)
  - `notifications/initialized`, `ping`
  - `tools/list`, `tools/call`
  - `resources/list`, `resources/read` (`vibecraft://catalog/summary`, `vibecraft://maps/list`, `vibecraft://map/current`, `vibecraft://map/validation`)
  - `prompts/list`, `prompts/get` (`create_competitive_map`, `create_trigger_ambush_scenario`)

### 5.2 Complete MCP Toolset (24 Tools)

| Category | Tool Name | Purpose & Key Arguments |
|---|---|---|
| **Lifecycle** | `list_maps` | List all maps (`category?`: `all\|skirmish\|campaign\|coop\|custom`) with id, name, size, biome, starts, triggers, path |
| | `new_map` | Create blank map (`id`, `name`, `width`, `height`, `biome?`, `symmetry?`) |
| | `open_map` | Open any existing map by `id` or `path` (supports all 49 built-in maps + custom maps + legacy v1) |
| | `save_map` | Save current map (`path?`, `asCustomId?`, `overwrite?`), returns saved path + validation summary |
| | `get_map_summary` | Return metadata, counts, players, starts, areas, triggers, and optional full ASCII terrain+elevation (`includeAscii?`) |
| | `undo` / `redo` | Undo or redo editor mutations (`steps?`, default 1) |
| **Terrain** | `get_terrain_region` | Read ASCII terrain + elevation slice for sub-rectangle (`x`, `y`, `width`, `height`) |
| | `paint_terrain` | Paint `land\|shallow_water\|deep_water\|bridge\|cliff` via `shape`: `cells` (`cells[]`), `rect` (`minX,minY,maxX,maxY`), `circle` (`cx,cy,radius`), or `line` (`points[]`, `brushRadius`), with optional `symmetry` |
| | `paint_elevation` | Edit elevation via `op`: `set_tier\|raise\|lower\|set_ramp\|clear_ramp`, `tier?` (`0..3`), `shape`: `cells\|rect\|circle`, with optional `symmetry` |
| | `set_biome_and_metadata` | Update `id?`, `name?`, `biome?`, `symmetry?`, `author?`, `description?`, `layout?` |
| **Objects** | `upsert_start` / `remove_start` | Add/move/remove start location (`slot`, `x`, `y`) |
| | `upsert_resource_node` / `remove_resource_node` | Add/edit/remove Loam/Lumen node (`kind`, `x`, `y`, `amount`, `index?`, `symmetry?`) |
| | `stamp_base` | Carve flat pad + valid 8/2 or 12/3 Loam/Hearthwell cluster + `baseSites` + optional start (`x`, `y`, `isMainBase`, `arcAngleDeg?`, `loamCount?`, `lumenCount?`, `addStartSlot?`, `symmetry?`) |
| | `upsert_watchtower` / `remove_watchtower` | Add/update/remove watchtower (`id`, `x`, `y`, `vision?`, `captureRadius?`, `symmetry?`) |
| | `upsert_destructible` / `remove_destructible` | Add/update/remove destructible rock (`id`, `x`, `y`, `radius?`, `hp?`, `symmetry?`) |
| **Entities** | `place_unit` / `remove_unit` | Pre-place or remove unit (`id`, `ownerSlot`, `unitType`, `x`, `y`, `tag?`, `initialOrder?`) |
| | `place_building` / `remove_building` | Pre-place or remove building (`id`, `ownerSlot`, `buildingType`, `x`, `y`, `isComplete?`, `tag?`) |
| | `configure_players` | Configure player slots (`players[]`: `slot`, `defaultRace`, `team`, `controller`, `startingLoam`, `startingLumen`, `spawnDefaultHeadquarters`) |
| **Areas** | `upsert_area` / `remove_area` | Create/update/remove named `rect` or `circle` area (`id`, `name`, `shape`, `min?`, `max?`, `center?`, `radius?`, `color?`) |
| **Triggers** | `upsert_trigger` / `remove_trigger` | Create/update/remove Condition→Task trigger (`id`, `name`, `enabled?`, `repeatable?`, `cooldownTicks?`, `maxExecutions?`, `conditionLogic?`, `conditions[]`, `tasks[]`) |
| **Inspect & Test** | `list_catalog` | Return valid races, unit IDs, building IDs, biomes, condition kinds, task kinds, owner tokens |
| | `validate_map` | Run `MapValidator` and return structured `ok`, `errors[]`, `warnings[]` with focus coordinates |
| | `simulate_playtest` | Headless deterministic simulation of the current map for `ticks` (default 200, max 2000), supporting optional synthetic player commands (`commands[]`: `tick`, `playerId`, `kind`: `move\|attack_move`, `unitTag?` or `sourceAreaId?`, `targetX`, `targetY`) and returning `triggerEvents[]`, `messages[]`, `pings[]`, `variables`, `unitSummaries[]`, `outcome`, and `determinismHash`! |
| **Live Bridge** | `bridge_control` | `action`: `status\|connect\|disconnect\|focus_camera\|start_playtest\|stop_playtest` (`host?`, `port?`, `token?`, `x?`, `y?`, `zoom?`) |

### 5.3 Live In-Game Bridge (`client/Vibecraft.Client/EditorBridgeServer.cs`)

- Pure .NET 8 `TcpListener` bound strictly to **`IPAddress.Loopback` (`127.0.0.1`)**, default port `47710` (or ephemeral/specified port).
- **Security**: Generates a 256-bit random session token (`RandomNumberGenerator`) when enabled, writes a local discovery file (`editor-bridge.json` with `{ "host": "127.0.0.1", "port": ..., "token": "...", "pid": ... }`), and rejects any request lacking the matching token.
- **Thread-safe Godot integration**: Background TCP reader thread enqueues newline-delimited JSON-RPC commands onto a `ConcurrentQueue<BridgeRequest>` with `TaskCompletionSource<string>`; `Main.ProcessMapEditor()` drains the queue on Godot's main thread, invokes the exact same `MapEditorSession` methods, triggers `RebuildTerrainForEditor` / `SyncEditorObjects` / `_mapEditorView.Refresh(...)`, and resolves the response immediately!
- When the MCP server is connected to the live bridge, every tool call (`paint_terrain`, `upsert_area`, `upsert_trigger`, `place_unit`, etc.) forwards through the bridge so the human user watches the map transform **live in the 3D Godot viewport** in real time; when not connected, the MCP server operates on its in-memory `MapEditorSession` headlessly!

### 5.4 Launcher Script & Docs

- `scripts/run_map_editor_mcp.sh`: Resolves `dotnet` via `scripts/toolchain.sh` and launches `Vibecraft.MapEditor.Mcp` (pre-built or `--no-build` fast path so MCP startup is instant).
- `docs/MAP_EDITOR.md`: Player & AI agent guide covering the in-game UI, hotkeys, v2 map format, Conditions & Tasks cookbook (including the `Area X -> Area Y attack Area Z` recipe), and MCP configuration snippets for OpenCode / Claude / Antigravity.

---

## 6. Phased Implementation Order (for DeepSeek)

To keep changes clean, incremental, and verifiable at every step, implement in **5 cohesive milestones**:

### Milestone 1 — Unified Map Format v2, Pre-placed Entities & Trigger Engine (`Vibecraft.Sim` + `Vibecraft.Ai`)
1. Add `sim/Vibecraft.Sim/Match/MapTriggerModels.cs` & `sim/Vibecraft.Sim/Match/MapTriggers.cs` (`MapAreaDefinition`, `ScenarioPlayerSlotDefinition`, `PreplacedUnitDefinition`, `PreplacedBuildingDefinition`, `UnitSelectorFilter`, `TriggerConditionDefinition`, `TriggerTaskDefinition`, `MapTriggerDefinition`, `MapTriggerRuntime`).
2. Extend `MatchScenario.cs` with v2 unified JSON loader/serializer (keeping v1 backward-compatible fallback), explicit `Biome`, `BaseSites`, `PlayerSlots`, `PreplacedUnits`, `PreplacedBuildings`, `Areas`, `Triggers`, `Metadata`.
3. Extend `MatchSimulation` (`MatchSimulation.cs`, `MatchSimulation.Orders.cs`, `MatchSimulation.Observation.cs`) with:
   - Pre-placed unit/building spawning & optional `SpawnDefaultHeadquarters`
   - `Unit.Tag`, `Unit.ScriptedOrderLockUntilTick`, `Building.Tag`
   - Scripted order/spawn/remove/resource/reveal/end-match helpers
   - `MapTriggerRuntime` stepping inside `Step()`, active reveal integration in `UpdateVisibility()`, and conditional determinism hashing (zero hash change for maps without triggers/scripted state!)
4. Update `ai/Vibecraft.Ai/Bot/EconomyBot.cs` to respect `ObservedUnit.IsScriptedLocked`.
5. Update `MatchLibrary.cs` to support loading additional custom map directories.
6. Write `tests/Vibecraft.Sim.Tests/MapFormatV2Tests.cs` & `tests/Vibecraft.Sim.Tests/MapTriggerEngineTests.cs` (including an end-to-end deterministic test of *"unit enters Area X → enemy units in Area Y attack-move to Area Z"* with `EconomyBot` active!).

### Milestone 2 — Migrate All 49 Existing Maps to Format v2 & Update Validator
1. Write `tools/migrate_maps_v2.py` to convert all 8 skirmish, 31 solo campaign, and 10 co-op maps into self-contained v2 JSON files with explicit `biome` and remove obsolete migrated `.txt` / `.elev.txt` files (keeping `data/maps/test_water_crossing.txt`).
2. Update `tools/generate_skirmish_maps.py` and `tools/generate_campaign_data.py` to output v2 format.
3. Update `sim/Vibecraft.Sim/Data/DataValidator.cs` to validate v2 maps (areas, pre-placed entities, triggers, biome) and regenerate `data/validation/golden_snapshot.json`.
4. Verify `dotnet test Vibecraft.sln -c Release` (including `CampaignPlaytestTests` 31/31 and `CoopCampaignTests`) and `Vibecraft.DataValidator` pass with 0 errors.

### Milestone 3 — Engine-Independent Editor Core (`sim/Vibecraft.Sim/Editor/`)
1. Implement `MapDocument.cs`, `MapSymmetry.cs`, `MapEditorSession.cs`, `MapValidator.cs`, and `MapCatalogDiscovery.cs`.
2. Add comprehensive unit tests in `tests/Vibecraft.Sim.Tests/MapEditorSessionTests.cs` verifying:
   - Opening EVERY built-in map (all 49 maps across skirmish, campaign, co-op) into `MapEditorSession`, round-tripping `ToJson()` → `LoadFromFile()`, and validating with 0 errors.
   - Terrain/elevation/ramp brushes, flood fill, line strokes, symmetry (180°/90°/MirrorX/MirrorY), `StampBase`, undo/redo stroke batching, area/trigger CRUD, and validation error detection.

### Milestone 4 — MCP Server (`tools/Vibecraft.MapEditor.Mcp`) & Unit Tests
1. Create `tools/Vibecraft.MapEditor.Mcp/Vibecraft.MapEditor.Mcp.csproj` and add it to `Vibecraft.sln`.
2. Implement `McpProtocol.cs` (newline-delimited stdio JSON-RPC 2.0), `McpToolRegistry.cs` (all 24 tools + JSON input schemas + resources + prompts), `BridgeClient.cs` (TCP client to live Godot editor), and `Program.cs`.
3. Add `scripts/run_map_editor_mcp.sh`.
4. Add `tests/Vibecraft.Sim.Tests/MapEditorMcpTests.cs` (or `tests/Vibecraft.Mcp.Tests`) exercising real stdio JSON-RPC requests: `initialize`, `tools/list`, `open_map("hearthline_crossing")`, `new_map`, `stamp_base`, `place_unit`, `upsert_area` (Area X/Y/Z), `upsert_trigger` (unit in Area X → units in Area Y attack-move to Area Z), `validate_map`, `simulate_playtest` (asserting the trigger fires and Area Y units march to Area Z!), and `save_map`.

### Milestone 5 — In-Game 3D Map Editor, Live MCP Bridge & Smoke Tests (`client/Vibecraft.Client/`)
1. Update `WorldShaders.cs` so `LookFor(string? biomeOrScenarioId)` honors explicit v2 `scenario.Biome` first before falling back to `ResolveBiomeId`.
2. Extend `WorldView3D.cs` with `BuildForEditor`, `RebuildTerrainForEditor`, `SyncEditorObjects`, `UpdateEditorView`, and elevation-aware `TryScreenToTerrain`.
3. Build `UI/MapEditorView.cs` + `UI/MapEditorView.tscn` (Hearthline-styled toolbar, 7-tab left tool dock including full visual Condition/Task Trigger builder, right minimap/inspector/validation panel, categorized Open Map modal, New Map modal).
4. Build `EditorBridgeServer.cs` (loopback TCP JSON-RPC server with per-session random token & main-thread command queue).
5. Build `Main.MapEditor.cs` and wire `ScreenMode.MapEditor`, `MainMenuView` (`MAP EDITOR` button), `SkirmishLobbyView` custom map listing, Battle HUD trigger message/ping display + Playtest `"RETURN TO EDITOR"` flow, and CLI flags (`--editor`, `--editor=<map>`, `--editor-bridge`, `--verify-editor`).
6. Add `--verify-editor` headless smoke test in `Main.MapEditor.cs` and register it in `scripts/headless_smoke.sh`.
7. Write `docs/MAP_EDITOR.md` and run full verification: `./test.sh` + `./smoke.sh` + `Vibecraft.DataValidator`.

---

## 7. Verification Checklist (Acceptance Gates)

Before considering the implementation complete, every single gate below must pass:
1. `./test.sh` — 100% green across `Vibecraft.Sim.Tests`, `Vibecraft.Ai.Tests`, `Vibecraft.Net.Tests` (and all new Map v2 / Trigger / Editor / MCP tests).
2. `./smoke.sh` — 100% green including new `editor_selftest` (`--verify-editor`) and `Vibecraft.DataValidator` vs updated `golden_snapshot.json` with 0 errors and 0 warnings.
3. **All 49 existing maps openable**: Automated test loads every skirmish (8), campaign (31), and co-op (10) map into `MapEditorSession`, verifies valid `ToScenario()`, and passes `MapValidator`.
4. **Conditions & Tasks end-to-end**: Automated test + MCP `simulate_playtest` + `--verify-editor` all verify:
   - Pre-placed enemy units in `Area Y` remain stationed until a player unit enters `Area X`.
   - The moment a player unit enters `Area X`, the trigger fires, emits its message/ping, and orders enemy units in `Area Y` to **attack-move** to `Area Z` (and `EconomyBot` does not override them).
5. **Live MCP Bridge**: Test spawns `EditorBridgeServer` (in-process or headless Godot with `--editor-bridge`) and verifies an MCP tool call mutates the live editor document and returns updated validation/summary.
6. **Zero regressions**: `CampaignPlaytestTests` (31/31), `CoopCampaignTests` (10/10), `SaveGameTests`, `ReplayTests`, and `RunUiSelfTest` all remain green.
