# Vibecraft In-Game Map Editor, Triggers & MCP Bridge

The map editor is a full 3D authoring suite built directly into the Godot client and backed by the same engine-independent core used by the headless MCP server. Every map — skirmish, solo campaign, co-op campaign, and custom — opens cleanly, validates with `MapValidator`, can be played immediately, and saves to the unified self-contained **Map Format v3** (`.vcmap.json`, backward-compatible with v1/v2).

## 1. Opening the Editor

- **Main Menu → MAP EDITOR** opens the editor with your current/blank map.
- CLI flags (pass after `--` to Godot or through the launcher):
  - `--editor` opens a blank editable map.
  - `--editor=<map-id-or-path>` opens a built-in or custom map by catalog id or file path (for example `--editor=hearthline_crossing` or `--editor=campaign_earthans_01`).
  - `--editor-bridge` starts the live loopback TCP MCP bridge on default port `47710`.
  - `--editor-bridge=<port>` starts the bridge on an explicit port (use `0` for an ephemeral port).
  - `--custom-maps-dir=<path>` overrides the custom maps folder (default `user://maps/`; Linux: `~/.local/share/godot/app_userdata/Vibecraft/maps/`).
  - `--verify-editor` runs the headless editor self-test (used by `./smoke.sh`).

Custom maps saved in the editor appear automatically in the **Skirmish Lobby** map cycler and the **Open Map** dialog.

## 2. Editor UI Tour

The editor UI is a `1280×720` Hearthline-styled overlay. Its root passes mouse input through to the 3D viewport; docked panels consume input. The 3D world sits behind the UI with all-visible fog of war.

### Top Toolbar (48px)

`NEW`, `OPEN`, `SAVE`, `SAVE AS`, `UNDO`, `REDO`, symmetry cycler (`OFF / 180° / 90° / MIR-X / MIR-Y`), overlay toggles (`GRID`, `ELEV`, `AREAS`, `TRIGGERS`), live `VALIDATE` badge (`OK` or `N ERR / M WARN`), `MCP` bridge toggle pill (`MCP: OFF` / `MCP: :47710`), primary gold `PLAYTEST` CTA, and `MENU`.

Saving a built-in map writes a custom copy into `user://maps/<map-id>.vcmap.json` so built-in data is never overwritten accidentally. Custom maps save in place; `SAVE AS` accepts an explicit path.

### Left Tool Dock (268px, 7 tabs)

1. **Terrain** — `Land`, `Shallow`, `Deep`, `Bridge`, `Cliff`; brush mode `Brush / Rect / Line / Fill`; radius `1..5`. Symmetry is applied to every stroke.
2. **Elevation** — `Tier 0..3`, `Raise +1`, `Lower -1`, `Ramp`, `Clear Ramp`; radius `1..4`. Only Land cells are affected; ramps auto-infer their base elevation.
3. **Objects** — `Select / Move`, `Start Slot 0..8`, `Loam Bed`, `Hearthwell`, `Stamp Main Base`, `Stamp Expansion`, `Watchtower`, `Destructible Rock`, `Eraser`; configurable node amount, watchtower vision and rock HP. Stamp Main Base / Stamp Expansion create legal **8 Loam + 2 Hearthwells** bases (8/2; `stamp_base` can also request the **12 Loam + 3 Hearthwells** profile), flatten the 5.4/2.7 pad and node footprints, record `baseSites`, and place a main start at the offset HQ position. Select/Move drags starts, nodes, towers, rocks, units, buildings, and named areas (including area corner/edge handles).
4. **Units & Buildings** — owner slot `0..8`, race filter, `Unit / Building` toggle, scrollable catalog list, optional trigger `Tag`, initial order `Idle / Hold`. Click the 3D map to pre-place the selected entity.
5. **Areas** — draw `Rect` or `Circle` areas by dragging on the map; list existing areas with click-to-focus, rename, color swatches, coordinate/radius editors, and delete.
6. **Triggers (Conditions & Tasks)** — trigger list with `+ NEW`, `DUP`, `DEL`, enable toggles, `▲`/`▼` reorder; selected trigger name, repeatable, cooldown ticks, max executions, `ALL (AND) / ANY (OR)` logic; visual Conditions builder (`+ ADD CONDITION` with kind, owner, operator, area picker + `PICK`, unit/building/variable/target ID, count/ticks/value, `NOT`, remove) and visual Tasks builder (`+ ADD TASK` with all 15 task kinds, owner, source/target area + `PICK`, unit/building type, count/lock ticks, speaker/text, remove).
7. **Map & Players** — map ID/name, biome dropdown with live 3D swap, width/height + Resize, and per-slot player configuration for slots `0..8` (`Race`, `Team`, `Controller: Default / Human / AI / Scripted`, starting Loam/Lumen, `Spawn HQ / starting workers` toggle).

### Right Dock (220px)

- A live 4× topographic minimap; click or drag to pan the 3D camera. It overlays areas and the white camera frustum.
- A context Inspector for the selected start, node, watchtower, destructible, pre-placed unit/building, or area, with editable values and delete.
- A collapsible `VALIDATION` issue list. Clicking an issue focuses the camera on its `FocusPoint`.

### Modals

- **Open Map**: categorized tabs `Skirmish / Campaign / Co-op / Custom` with counts, search filter, and every built-in map openable in one click.
- **New Map**: ID, name, width/height (`24..128` supported range), biome, symmetry preset, and optional `Auto-Stamp 2P Main Bases`.
- **Save As**: destination path for `.vcmap.json`.

### Editor Overlays

- Optional crisp cell grid and elevation tier badges (`1`, `2`, `3`, `R`).
- Brush footprint and glowing symmetry mirror ghosts.
- Translucent named area shapes with readable labels and drag handles.
- Trigger Flow Overlay: cyan condition-area pulses (`COND`), amber task source areas (`SRC`), and directional arrows from source area to target area — **red** for Attack-Move, **blue** for Move, **green** for Patrol.
- Start banners (`P0`, `P1`, …), base pad rings (`r=5.4` main / `r=2.7` expansion), and validation pins.

## 3. Hotkeys

| Shortcut | Action |
|---|---|
| `Ctrl+Z` | Undo (stroke-batched) |
| `Ctrl+Y` / `Ctrl+Shift+Z` | Redo |
| `Ctrl+S` | Save |
| `Ctrl+Shift+S` | Save As |
| `Ctrl+N` | New Map modal |
| `Ctrl+O` | Open Map modal |
| `Delete` | Delete selected object/entity/area |
| `Escape` | Close modal / cancel pick / cancel drag / clear selection |
| `F5` | Playtest |
| `Q` / `E` | Rotate 3D camera |
| `WASD` / arrows | Pan camera |
| `+` / `-` (or mouse wheel) | Zoom camera |
| Middle or right mouse drag | Pan camera |
| Left mouse drag | Paint brush / draw area / drag selected object or area handle |

## 4. In-Editor Playtest

`PLAYTEST` (or `F5`) validates the map and blocks only on validation errors. It builds a real `MatchSimulation` from the current `MapDocument.ToScenario()`:

- Slot controllers from `players[]` are respected: `human` (primary local player), `ai` / `default` (EconomyBot), and `scripted` (no bot — units obey triggers and idle auto-acquire).
- `show_message` tasks appear in the Battle HUD dialogue banner; `ping_minimap` tasks ping the minimap and 3D world.
- A prominent **RETURN TO EDITOR (Esc)** button (or `Escape`) returns to the exact editing session, camera and undo history.

## 5. Unified Map Format v2 (`.vcmap.json`)

A v2 map is one self-contained JSON file (`formatVersion: 2`). Legacy v1 maps (`mapFile` + optional `elevationFile`) still open seamlessly.

```jsonc
{
  "formatVersion": 2,
  "id": "ambush_crossing",
  "name": "Ambush at Hearthline Crossing",
  "biome": "origin_land", // origin_land | heartgrove | chorus_sanctum | thin_margin | hearthline_meadow | drowned_terrace | highland_canal | glass_flats | ember_basin | ninefold_sanctum
  "width": 40,
  "height": 20,
  "terrain": [
    "........................................"
    // '.' land, 'b' bridge, 's' shallow, 'd' deep, '#' cliff
  ],
  "elevation": [
    "........................................"
    // '.'/'0', '^'/'1', '2', '3', 'r' ramp (optional)
  ],
  "metadata": {
    "layout": "custom", // competitive | pve_4p | campaign | coop | custom
    "symmetry": "none", // none | rotational_180 | rotational_90 | mirror_x | mirror_y
    "author": "Player",
    "description": "Custom tactical scenario with bridge ambush triggers."
  },
  "players": [
    { "slot": 0, "defaultRace": "earthans", "team": 0, "controller": "human", "startingLoam": 200, "startingLumen": 0, "spawnDefaultHeadquarters": true },
    { "slot": 1, "defaultRace": "earthans", "team": 1, "controller": "scripted", "spawnDefaultHeadquarters": false }
  ],
  "starts": [ { "slot": 0, "center": [6.0, 10.0] }, { "slot": 1, "center": [33.0, 10.0] } ],
  "baseSites": [ { "center": [6.0, 10.0] } ],
  "nodes": [ { "kind": "loam", "position": [10.119, 8.8], "amount": 900 } ],
  "watchtowers": [ { "id": "tower_1", "position": [18.5, 16.0], "vision": 10.0, "captureRadius": 3.0 } ],
  "destructibles": [ { "id": "rock_1", "position": [22.0, 12.5], "radius": 0.55, "hp": 240 } ],
  "preplacedUnits": [
    { "id": "ambush_1", "ownerSlot": 1, "unitType": "earthans.banner_guard", "position": [16.0, 4.0], "tag": "ridge_ambush", "initialOrder": "hold" }
  ],
  "preplacedBuildings": [
    { "id": "outpost_1", "ownerSlot": 1, "buildingType": "earthans.banner_fort", "position": [28.0, 4.0], "isComplete": true, "tag": "forward_post" }
  ],
  "areas": [
    { "id": "area_x", "name": "Area X — Bridge Approach", "shape": "circle", "center": [3.0, 10.0], "radius": 1.5, "color": "#55d6ff" },
    { "id": "area_y", "name": "Area Y — Ridge Staging", "shape": "circle", "center": [16.0, 4.0], "radius": 2.5, "color": "#f5c45b" },
    { "id": "area_z", "name": "Area Z — Bridge Strike Target", "shape": "circle", "center": [16.0, 16.0], "radius": 2.5, "color": "#ff7568" }
  ],
  "triggers": [
    {
      "id": "trig_bridge_ambush",
      "name": "Bridge Ambush Counterattack",
      "enabled": true,
      "repeatable": false,
      "cooldownTicks": 0,
      "maxExecutions": 1,
      "conditionLogic": "all", // all | any
      "conditions": [
        { "kind": "unit_in_area", "owner": "player", "areaId": "area_x", "operator": ">=", "count": 1, "negate": false }
      ],
      "tasks": [
        { "kind": "show_message", "speaker": "Scout Report", "text": "Enemy flankers spotted on the northern ridge!" },
        { "kind": "ping_minimap", "targetAreaId": "area_y", "pingKind": "attack" },
        { "kind": "order_units_attack_move", "owner": "enemy", "sourceAreaId": "area_y", "targetAreaId": "area_z", "lockTicks": 300 }
      ]
    }
  ]
}
```

### Owner selectors

`any`, `player` (reference human, usually slot 0), `ally`, `enemy`, `slot:0..8`, `team:0..8`.

### Condition kinds (10)

`unit_in_area`, `building_in_area`, `elapsed_ticks`, `unit_count`, `building_count`, `player_resources`, `watchtower_controlled`, `destructible_destroyed`, `variable_compare`, `trigger_fired`.

Operators: `>=`, `>`, `==`, `!=`, `<=`, `<`. Every condition supports `negate: true`.

### Task kinds (15)

`order_units_attack_move`, `order_units_move`, `order_units_patrol`, `order_units_hold`, `order_units_stop`, `spawn_units`, `spawn_building`, `remove_units`, `grant_resources`, `show_message`, `ping_minimap`, `reveal_area`, `set_variable`, `set_trigger_enabled`, `end_match`.

## 6. Conditions & Tasks Cookbook

### Recipe: "A unit enters Area X → enemy units in Area Y attack-move to Area Z"

1. Create/open a map and stamp two bases with `addStartSlot=true`.
2. In **Map & Players**, configure slot 0 as `Human` and slot 1 as `Scripted` (and disable `Spawn HQ` for pure pre-placed ambush scenarios if desired).
3. In **Areas**, draw a Rect/Circle area around the bridge approach (`area_x`), the staging ridge (`area_y`), and the strike target (`area_z`).
4. In **Units & Buildings**, place a player scout in/near `area_x`, and two slot-1 `earthans.banner_guard` units inside `area_y` with tag `ridge_ambush` and order `Hold`.
5. In **Triggers**, add a trigger and an `Unit In Area` condition: owner `player`, area `area_x`, operator `>=`, count `1`.
6. Add tasks in order:
   - `Show Message`: speaker `Scout Report`, text `Enemy flankers spotted on the northern ridge!`
   - `Ping Minimap`: target area `area_y`, ping kind `attack`
   - `Attack-Move Units`: owner `enemy`, source area `area_y`, target area `area_z`, lock ticks `300`
7. Select the trigger and verify the cyan `COND` badge on Area X, amber `SRC` badge on Area Y, and red arrow from Area Y to Area Z.
8. Press `PLAYTEST`, order the scout into Area X, and watch the enemy squad march to Area Z; `Esc` returns to editing.

### Other useful patterns

- **Timed reinforcements**: condition `elapsed_ticks >= 600` → `spawn_units` at `area_y` with `count: 4`, `unitTypeId`, `tag: "reinforcements"`, optional `postSpawnOrder: "attack_move"` + `orderTargetAreaId`.
- **Destroy the bridge objective**: condition `destroyed` via `destructible_destroyed` with `targetId` → `end_match` with `owner: "player"` and banner `text`.
- **Dialogue chain**: `set_variable` on trigger A, `variable_compare` on trigger B → `set_trigger_enabled` to enable follow-up.
- **Resource bonus for holding an area**: `building_in_area`/`unit_in_area` → `grant_resources` with `loam`/`lumen`.

## 7. Live In-Game MCP Bridge

The editor can expose a loopback-only (`127.0.0.1`) TCP JSON-RPC 2.0 bridge. Enable it from the top toolbar `MCP` pill or with `--editor --editor-bridge` (`--editor-bridge=<port>` for a specific port, `0` for ephemeral).

Security & discovery:

- A fresh 256-bit random hex session token is generated per run.
- The host, port, token and PID are written to:
  - `<custom-maps-dir>/editor-bridge.json`
  - `<temp>/vibecraft-editor-bridge.json`
- Both discovery files are removed when the bridge stops or the game exits.
- Every request must include `params.token`; wrong or missing tokens are rejected with a JSON-RPC error.
- Requests are queued onto Godot's main thread and drained inside the editor loop, so `paint_terrain`, `upsert_area`, `upsert_trigger`, `place_unit`, etc. mutate the live 3D viewport immediately.

Supported bridge RPC methods:

- `tools/call` with `{ "name": "<MCP tool>", "arguments": { ... } }` for all **64** Map Editor MCP tools (terrain/object/trigger/player CRUD plus Story Studio Tier 1/2 tools, campaign manifest/intermission/doctrine/trial authoring, `.vccamp` pack export/import, live preview controls, and deterministic playtest).
- `editor/control` with `{ "action": "focus_camera", "x": ..., "y": ..., "zoom": ... }`, `start_playtest`, `stop_playtest`, preview scrubbing/mode controls, and live shot capture (`capture_shot_preview`).

### MCP client configuration

The headless MCP server is launched by `scripts/run_map_editor_mcp.sh` (uses the pre-built Release binary for instant startup, otherwise builds once; diagnostics go to stderr, JSON-RPC over stdio).

**OpenCode / Claude / Antigravity (MCP stdio config):**

```json
{
  "mcpServers": {
    "vibecraft-map-editor": {
      "command": "/bin/bash",
      "args": [
        "/absolute/path/to/Vibecraft/scripts/run_map_editor_mcp.sh",
        "--data",
        "/absolute/path/to/Vibecraft/data",
        "--custom-maps-dir",
        "/absolute/path/to/Vibecraft/data/maps/custom"
      ]
    }
  }
}
```

To auto-connect to a running in-game editor bridge, either let the MCP server discover the temp `vibecraft-editor-bridge.json` file via the `bridge_control` tool (`{ "action": "connect" }`), or pass explicit flags:

```json
{
  "mcpServers": {
    "vibecraft-map-editor": {
      "command": "/bin/bash",
      "args": [
        "/absolute/path/to/Vibecraft/scripts/run_map_editor_mcp.sh",
        "--data", "/absolute/path/to/Vibecraft/data",
        "--bridge", "127.0.0.1:47710",
        "--bridge-token", "<token from editor-bridge.json>"
      ]
    }
  }
}
```

When connected, every MCP tool call is forwarded to the live Godot editor and updates the 3D viewport; when disconnected or unavailable, the MCP server operates on its in-memory `MapEditorSession` headlessly with the exact same editing, validation, and deterministic `simulate_playtest` behavior.

## 8. Story Studio, Director's Mode & Tier 2 Story Architect MCP (Map Format v3)

Map Format v3 extends v2 losslessly with a full narrative layer (`story`, outcomes, 13 objective kinds, roster allowlists, camera shots, story sequences, barks, props, Quiet zones, dynamic terrain triggers, campaign manifest v2). Built-in v1/v2 maps still open and round-trip unchanged.

- **Viewport-first Story Studio (`MapEditorView.StoryStudio*.cs`, `Main.MapEditor.StoryStudio.cs`):** a collapsible viewport workspace with **7 Story Rail pages**: Mission Sheet, Objectives (13-kind builder with primary/bonus/staged `requires`), Roster & Doctrines, Dialogue & Sequences (branching/conditional timeline + structured choice cards), Camera & Director, Story Triggers/Choreography, and Campaign/Pack (intermissions, trials, `.vccamp` export/import). Includes a **Visual Narrative Node Graph** drawer and full stroke/command undo-redo for all story edits.
- **Director's Mode & 3D gizmos:** free-cam keyframe spline recording, unit `Head`/`Shoulder` PoV snap, live atmosphere/Quiet preview, frustum/spline-handle/facing-arrow/waypoint/Quiet-ring 3D direct-manipulation gizmos, and live validation focus points that jump the camera to offending entities.
- **Story-aware Playtest & F3 Debugger:** play from tick 0 or selected sequence, simulated Ledger flags/doctrines/trials, live telemetry overlay (objective progress, story clock, active shot, dialogue queue, hero/boss states, entity counts), speed scrubbing, deterministic convergence, and regression-replay export. `Playtest` now runs the real `ObjectiveTracker`/`StoryDirector` instead of a bare skirmish.
- **AI-native MCP "Story Architect" (64 tools):** Tier 1 full CRUD parity for story/objective/roster/doctrine/spline/PoV/choreography/bark/prop/Quiet zone/manifest/pack operations; **Tier 2 diagnostics** `capture_shot_preview` (live bridge shot frame capture), `simulate_branch_matrix` (difficulty × Ledger × choice-plan matrix with outcome reachability/mastery/invalid-command checks), `analyze_mission_pacing` (engagement windows, downtime gaps, dialogue cadence/pile-up, mastery, telemetry), `audit_campaign_continuity` (graph, roster reveal, Hinge events, Ledger orphan flags, assets, coordinates), and `generate_storyboard_report` (mission/campaign contact sheets).

## 8. Verification

Run:

```bash
./test.sh
./smoke.sh
```

`./smoke.sh` includes the headless `editor_selftest` (`--verify-editor`), which opens built-in skirmish and campaign maps, creates a new map, stamps bases, paints terrain/elevation, adds Area X/Y/Z + pre-placed units + an ambush trigger, verifies undo/redo, saves/reloads a `.vcmap.json`, playtests 80 ticks confirming the trigger fires and orders the Area Y units, returns to the exact editor session/undo stack, and exercises the live loopback bridge including wrong-token rejection and a real TCP `tools/call` mutation.
