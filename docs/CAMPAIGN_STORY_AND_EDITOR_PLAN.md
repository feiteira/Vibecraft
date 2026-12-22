# Vibecraft Campaign Storytelling, Progressive Missions & Narrative Map Editor Plan

> **Status:** Reviewed & ambitiously extended master plan (research + critical audit + ambitious extension + implementation + review).
> **Companion documents:** [Story — The Hearthline](30-story.md) (updated by this plan), [Map Editor & MCP](MAP_EDITOR.md), [Map Editor Plan](MAP_EDITOR_PLAN.md), [Co-op Campaign Plan](COOP_CAMPAIGN_PLAN.md), [Master Plan](MASTER_PLAN.md), [Tech Architecture](70-tech-architecture.md).
> **Core idea:** Elevate Vibecraft's solo and co-op campaigns into a StarCraft II / Warcraft III–caliber living narrative RTS — with cross-mission consequences, between-mission Command Decks, four-sided Hinge Event chronicles, dynamic Quiet environmental mechanics, actor-choreographed cinematics, and unit point-of-view ("Witness") cinematography — powered by turning the in-game Map Editor + MCP bridge into an AI-native **Story Studio** and community campaign workshop (**The Margin Workshop**).

---

## 1. Executive Summary

### 1.1 The problem

The repo already has a strong story bible and a stronger co-op campaign than solo campaign delivery suggests:

- `docs/30-story.md` defines a compelling setting (**The Hearthline**, the **Curator**, the **Quiet**, four moral registers, solo endings, the Fifth Register, 13 canonical characters).
- The **2-player co-op campaign** (*The Two-Voice Register*) proves what the data can do: 10 handcrafted chapters, 3 acts, 2 forks, 3 endings, 10 distinct level archetypes, ~63 dialogue beats, tagged objectives, pre-placed units/buildings, named areas and the v2 trigger engine.
- The **31-mission solo campaign**, by contrast, is structurally uniform:
  - exactly **2 dialogue lines per mission** (63 lines total across 31 missions; finale has 3 in `finale.03` only);
  - every mission has **one enemy AI**, 26 are `easy`, 5 are `normal`;
  - all 31 maps are **34×18** and cycle through **5 elevation templates**;
  - every capture/escort objective region (36 of them) is centered at **(15, 9)**;
  - all 84 region-based campaign triggers use only **(12, 9)** or **(15, 9)** as their center;
  - full late-game rosters appear as starting forces in early missions; there is no progressive unit/building reveal.
- The **Map Editor** is a full terrain/objects/areas/trigger/playtest suite, but it is **not yet a storytelling tool**:
  - it can edit terrain, elevation, starts, nodes, baseSites, preplaced units/buildings, watchtowers, destructibles, named areas, player slots, metadata and v2 triggers;
  - it cannot author **mission metadata, briefings, dialogue sequences, objectives, outcomes, roster restrictions, camera shots, cutscenes or PoV moments**;
  - triggers fire all tasks synchronously in one tick, there is no dialogue queue/portrait/letterbox/skip, and messages overwrite one banner;
  - campaign mission definitions live only in `data/campaign/*.json`, outside `MapDocument`, outside editor save/serialize, outside MCP, and editor Playtest sets `_campaignState = null`;
  - `MapDocument.ToJson` silently drops unknown fields, so out-of-band story data cannot survive an editor round-trip;
  - the runtime camera is a single orthographic top-down camera with hardcoded pitch and no external pose/follow API; there is no letterbox/fade/HUD-hide system and unit models have `Head`/`Muzzle` hooks but no first-person avatar/camera rig.

### 1.2 What this plan delivers

| Area | Target |
|---|---|
| **Storyline** | Update `docs/30-story.md` with canon-consistent Act 0 prologues (Quiet/pre-Summons threats, not premature faction clashes), progressive roster logic, a Rorgh Finale mission, a third Finale ending aligned with co-op, per-mission beat sheets, character arcs, four-sided Hinge Event cross-links, and delivery standards. |
| **Mission variety** | Re-author the solo campaign into bespoke, mechanically distinct missions with progressive roster unlocks, varied map sizes/layouts, branch-specific gameplay, multi-stage objectives, dynamic terrain/Quiet hazards, reactive battlefield barks, boss phase fights, and authored set-pieces. |
| **Release A — “Voices”** | **36 solo missions** (4 new simple `*.00` Act 0 prologues + 31 re-authored missions + new `finale.00` Rorgh perspective) + existing 10 co-op chapters, running on the v3 `StoryDirector`, dual camera rig with spline/PoV shots, animated flipbook field comms, and 4 difficulty tiers. |
| **Release B — “Branches”** | **44 solo missions** by adding `*.05a2` / `*.05b2` branch-deepening missions (8 new), upgrading co-op with the full v3 story/camera/choreography runtime, and enabling persistent cross-mission **Hearthline Ledger** consequences. |
| **Release C — “The Living Hearthline”** | **Between-Mission Command Decks** (race-specific intermission hubs with optional cast conversations & campaign-only **Register Doctrines** isolated from 1v1 balance), **Cross-Perspective Hinge Chronicle** ("Four Sides of the Same Minute"), **Mastery Commendations & Curator's Trials** (mutator challenge runs), **Witness Mode** (player-accessible unit PoV / follow-cam in replays, spectator, and live battles), and **The Margin Workshop** (validated `.vccamp` community campaign packs with localization & custom codex/portraits). |
| **Map Editor** | A viewport-first **Story Studio** workspace: mission sheet, 13-kind objective builder, roster & campaign-doctrine editor, branching dialogue/sequence timeline, **Director's Mode** keyframe spline camera recorder & **unit PoV preview** (with MultiMesh self-exclusion), 3D manipulation gizmos, narrative node graph, live telemetry playtest debugger, full trigger field editing, `.vccamp` export/import, and **AI-native MCP "Story Architect"** tools (live shot frame capture, branch-matrix simulation, pacing/continuity audits). |
| **Runtime** | A deterministic, dual-clock (`SimTick`/`StoryTick`) `StoryDirector` in `/sim` supporting actor choreography (`unit_face`, `unit_animate`, scripted paths, ownership/alliance swaps), dynamic terrain/Quiet hazards, reactive barks, structured choices, and campaign flags; a client `CameraDirector` with spline perspective rails, PoV self-exclusion, optional PiP inset, dynamic music/soundscape crossfading, animated 24fps flipbook comms, and solo/co-op interactive F7 chronicle. |
| **Format** | **Map format v3** = v2 + optional narrative/story/choreography/dynamic-world layer; **Campaign manifest v2** (graph/unlocks/difficulties/doctrines/intermissions/hinge links); **Progress schema v2** (Hearthline Ledger flags, mastery medals, difficulty records); full backward compatibility for v1/v2 maps and saves via migration. |
| **Asymmetric Construction** | Replace the uniform SCV-style construction loop across all four races with **four distinct, data-driven racial construction rituals** (`ConstructionMode` in `poc_match.json`), selected via a structured Phase 0 option evaluation + external DeepSeek consultation (`docs/design/ADR-asymmetric-construction.md`), taught diegetically in each race's **Mission `01`** and verified via the 16-pairing AI balance matrix. |
| **Review** | Research, critical audit, schema/design (including DeepSeek option evaluation for asymmetric construction), implementation, adversarial, UX, narrative, visual-framing, and performance review gates; automated test/smoke/playtest/branch-matrix/pacing/16-pairing/validator gates at every phase. |

### 1.3 Non-goals and guardrails

- **No voice acting / full 3D character lip-sync avatars.** Dialogue uses the 13 existing 256×256 character portraits (with Hearthline transmission framing/scanline shaders), the **80 existing 24fps animated unit/building headshot flipbook video atlases** for live field comms, the 5 existing 1280×720 keyart backdrops for Command Decks, text, spline/PoV camera work, existing 5-clip unit animations (`idle`/`move`/`attack`/`cast`/`death`), and existing SFX/music.
- **Not a general-purpose video editor or scripting language VM.** Camera and actor storytelling stay data-driven and constrained to deterministic RTS cinematography + choreography primitives that work cleanly with the headless simulation, replays, saves, co-op, and data-oriented MultiMesh renderer.
- **No skirmish map symmetry changes or campaign-doctrine leakage.** Competitive 1v1 maps remain 180° rotational and Fourfold Verge 90° rotational; campaign-only **Register Doctrines** and hero modifiers never leak into skirmish, ladder, or multiplayer rules (`MapValidator` enforces symmetry for `competitive`/`pve_4p` and rejects campaign-only modifiers on competitive maps). By contrast, **Asymmetric Four-Race Construction** (§4.7) is a core Pillar-1 macro identity upgrade (`docs/00-vision.md`) shared by campaign and skirmish alike, and is therefore gated by the full 16-pairing AI balance matrix (`scripts/run_pairing_matrix.sh`), FFA9/1v8 soak, and deliberate replay/golden refresh.
- **No new packages.** `/sim`, `/ai`, `/net`, client, and MCP remain pure .NET 8 BCL (`.vccamp` zip bundles use built-in `System.IO.Compression`); `/sim` stays Godot-free; gameplay never depends on camera or UI.
- **No golden-snapshot roulette.** Any count/hash change from new missions or fields is regenerated deliberately and reviewed; old skirmish map hashes and untouched replays must not change.
- **Preserve existing working-tree changes.** The repo currently has unrelated uncommitted edits (multiplayer/commands/replay/tests); implementation must not overwrite or revert them.

---

## 2. Research Findings — Current State & Gap Analysis

### 2.1 Campaign content baseline

Files examined: `docs/30-story.md`, `data/campaign/poc_campaign.json`, `data/campaign/coop_campaign.json`, `data/match/scenarios/campaign_*.json`, `data/campaign/coop_scenarios/*.json`, `tools/generate_campaign_data.py`, `tools/generate_coop_campaign.py`.

| Metric | Solo campaign (current) | Co-op campaign (current) |
|---|---|---|
| Missions / chapters | 31 (4 race arcs × 7 + 3 finale) | 10 (3 acts, 2 forks, 3 endings) |
| Groups | 5 (`earthans`, `choir`, `rorgh`, `unwritten`, `finale`) | 1 (`coop`) |
| Dialogue lines | **63** (exactly 2 per mission; `finale.03` has 3) | **63** (~6–8 per chapter) |
| Story metadata per mission | Briefing + 2-line dialogue + outcomes | Briefing, `storyRecap`, `commander1Role`, `commander2Role`, `levelKind`, `act` |
| Trigger scripts | 183 simple one-shot triggers (`spawn_wave`, `dialogue`, `region_enter`) | v2 map triggers (10 conditions/15 tasks) + campaign triggers |
| Objective kinds used | 7: capture (30), boss (19), kill units (18), destroy HQ (13), survive (9), escort (6), destroy all buildings (4) | 9 incl. `destroy_tagged_buildings` / `defend_tagged_buildings` (2 tagged kinds used) |
| Objective region centers | **All 36 at `(15,9)`** | Unique per mission |
| Trigger region centers | **All 84 at `(12,9)` or `(15,9)`** | Unique per mission |
| Enemy AI | Always 1; 26 `easy`, 5 `normal` | 2 AIs (`easy`/`normal`/`hard` mix) |
| Maps | 31 unique files, **all 34×18**, 5 cyclic elevation templates, race biomes (7/7/7/7/3) | 10 unique 44×28–48×32 maps with inline terrain/elevation/areas/preplaced/triggers |
| Map v2 trigger/preplaced content | **None** — campaign maps are plain v2 terrain/base maps; all scripting lives in campaign JSON | Rich v2 maps with preplaced units/buildings, destructibles/watchtowers, triggers |
| Level archetypes | Template variants of the same objective/trigger skeleton | 10 distinct `levelKind`s |

**Key narrative findings**

1. The story **bible** is strong: moral symmetry table, four registers, Act I–III, solo endings, the Fifth Register, 13 named characters, hinge events (e.g., Platform Theta shown from four sides), and the co-op premise thesis (“it was not certainty that held the Quiet back — it was company”).
2. The **storyline document stops at the arc level**. It has no per-mission beat sheet for the solo campaign, no progressive onboarding structure, no character-arc continuity between the existing 7 missions, and no Act 0 / final Rorgh perspective.
3. The solo **mission scripts** are too thin to deliver that story: every mission surfaces one line at tick 0 and one mid-mission line; lines auto-expire after a hard-coded 320 ticks; multiple due lines overwrite each other visually; there is no story log in solo play (`F7` is only wired in `HandleOnlineKey`).
4. The **co-op campaign** is the quality bar and technical template for authored narrative maps.
5. The **campaign runtime** cannot restrict rosters or tech:
   - `MatchSimulation` enforces only catalog prerequisites/upgrades (`RequiresBuildingId`, `RequiresUpgradeId`);
   - `Main.StartCampaignMission` builds player setups from `startingForces`/`startingResources` and ignores scenario `players` except for `spawnDefaultHeadquarters`;
   - there is no per-mission allowlist for units/buildings/upgrades/add-ons.
6. **Two separate trigger systems** coexist:
   - `CampaignMissionState` (campaign JSON: objectives, dialogue, 3 simple one-shot trigger kinds, outcomes, progression);
   - `MapTriggerRuntime` (v2 maps: 10 conditions, 15 tasks, variables, cooldowns, repeatability, deterministic scripted order locks).
   Campaign maps do not use the v2 trigger engine today, so narrative scripting done in the editor cannot run as a solo campaign without a bridge layer.

### 2.2 Map editor & format v2 baseline

Files examined: `sim/Vibecraft.Sim/Editor/MapDocument.cs`, `MapEditorSession.cs`, `MapValidator.cs`, `MapCatalogDiscovery.cs`, `sim/Vibecraft.Sim/Match/MapTriggerModels.cs`, `MapTriggers.cs`, `MatchScenario.cs`, `client/Vibecraft.Client/UI/MapEditorView.cs`, `Main.MapEditor.cs`, `EditorBridgeServer.cs`, `tools/Vibecraft.MapEditor.Mcp/*`, `docs/MAP_EDITOR.md`, `docs/MAP_EDITOR_PLAN.md`.

**What exists**

- `MapDocument`/`MapEditorSession`: terrain, elevation/ramps, starts, baseSites, nodes, watchtowers, destructibles, preplaced units/buildings, areas, triggers, player slots, metadata; stroke-batched undo/redo; validation; save/load `.vcmap.json`.
- Editor UI: 7 left tabs (Terrain, Elevation, Objects, Units & Buildings, Areas, Triggers, Map & Players); right minimap/inspector/validation; top toolbar; modals for Open/New/Save As; trigger flow overlay; elevation-aware ray pick; PLAYTEST + Return to Editor.
- Trigger engine: 10 conditions (`unit_in_area`, `building_in_area`, `elapsed_ticks`, `unit_count`, `building_count`, `player_resources`, `watchtower_controlled`, `destructible_destroyed`, `variable_compare`, `trigger_fired`) and 15 tasks (`order_units_*`, `spawn_units`, `spawn_building`, `remove_units`, `grant_resources`, `show_message`, `ping_minimap`, `reveal_area`, `set_variable`, `set_trigger_enabled`, `end_match`).
- MCP server (`tools/Vibecraft.MapEditor.Mcp`): **33 tools** + 4 resources + 2 prompts; stdio JSON-RPC; live loopback bridge (`--editor-bridge`, token-authenticated) forwarding tool calls and `focus_camera`/`start_playtest`/`stop_playtest`.
- Selftests/tests: `MapEditorSessionTests`, `MapEditorMcpTests`, `MapFormatV2Tests`, `MapTriggerEngineTests`, `--verify-editor` smoke.

**Story-relevant gaps**

| Gap | Evidence / impact |
|---|---|
| No story/mission model in map format | `MapDocument`/`MatchScenario` v2 have no fields for campaign metadata, briefing, objectives, dialogue sequences, camera shots, story units, outcomes or roster restrictions; `MapDocument.ToJson` drops unknown JSON fields. |
| Campaign metadata not editable | `CampaignMissionDefinition` lives only in `data/campaign/*.json`; editor can only edit the referenced map. Editor Playtest sets `_campaignState = null` and runs a bare skirmish, so objectives/dialogue/outcomes are not previewed. |
| No camera/cutscene scripting | No camera conditions/tasks, no sequences/waits, no camera presets; every trigger task executes synchronously in the same tick. Only bridge `editor/control focus_camera` moves the editor camera. |
| Dialogue is single-overwrite banner | `show_message` pushes one message; `MapTriggerMessage` banner has no portrait; multiple lines overwrite each other; campaign dialogue has fixed 320-tick auto-display, no queue/advance/skip; story log F7 unavailable in solo. |
| No objectives in editor/runtime | `end_match` only forces outcome text; no primary/bonus objectives, staged `requires`, capture/escort/boss/tagged evaluation in the editor/playtest path. |
| Trigger UI omits fields | `BuildConditionCard` misses `ResourceKind`, `Tag`, `ExcludeEchoes`, `OnlyIdle`; `BuildTaskCard` misses `Loam`/`Lumen` (so `grant_resources` is a UI no-op), `DurationTicks`, `PingKind`, `Radius`, `PostSpawnOrder`/`OrderTargetAreaId`, `KillMode`, `VariableOp`/`Value`, `EnabledValue`, `TargetPosition`. Map metadata author/description/layout not exposed in UI. |
| Story maps blocked by validation | `MatchScenario` ctor requires ≥1 start and ≥1 node; `MapValidator` requires preplaced entity `ownerSlot` to have a `StartLocation`. Pure squad/cinematic maps without bases are awkward. (Base rules already apply only when `baseSites` is non-empty; symmetry is only enforced for `competitive`/`pve_4p`.) |
| No cinematic presentation | Single orthographic camera hardwired through `UpdateView`/`UpdateCamera`; hardcoded pitch/yaw constants; no perspective camera, external pose/follow, smoothing, letterbox, fades, HUD hiding, cinematic overlay, or skip. |
| Rendering constraints for PoV | Data-oriented simulation + batched `MultiMesh` unit views; unit GLBs have `Head`/`Muzzle` nodes but no eye/camera rig or 3D character avatars; death views are removed immediately with a death burst; `WorldToScreen` uses an affine cache that breaks with perspective cameras. |
| Custom campaigns not supported | Custom maps are always discovered as `Custom`; no campaign manifest/export/import for user-authored stories. |
| MCP/doc drift | Docs describe “24 tool rows”; registry registers 33 tools. New story tools and tests must update this surface deliberately. |

### 2.3 Runtime, replay, save & test constraints

Files examined: `sim/Vibecraft.Sim/Match/CampaignMission.cs`, `CampaignProgress.cs`, `CoopCampaignCatalog.cs`, `MatchSimulation*.cs`, `MapTriggers.cs`, `MatchScenario.cs`, `client/Vibecraft.Client/Main.cs`, `UI/CampaignHubView.cs`, `UI/CoopCampaignView.cs`, `UI/BattleHudView.cs`, `tests/...`, `docs/MASTER_PLAN.md`.

**Hard constraints to design around**

- **Solo launch path:** `Main.StartCampaignMission` builds its own `PlayerSetup`s from `PlayerStartingUnits`/`Loam`/`Lumen`; it does not use `mission.CreatePlayerSetups` (co-op does). Scenario `players[]` is only consulted for `spawnDefaultHeadquarters` by the sim. Any roster/story extension must be wired through this path deliberately.
- **Two trigger orders:** `MapTriggerRuntime.Step` runs inside `MatchSimulation.Step` before post-tick hooks (where `CampaignMissionState.Update` runs). Campaign dialogue lines with the same due tick collapse visually (all go to `DialogueHistory`, `CurrentDialogue` overwritten).
- **Determinism hashing:** trigger/scripted state is included only conditionally (maps with no triggers/scripted state keep old hashes). New story runtime state must follow the same conditional-hash rule to leave skirmish/replay hashes untouched.
- **Saves/replays:** `SaveGameService` restores by replaying the deterministic prefix to the saved tick and recreating `CampaignMissionState` from tick 0; mid-cutscene save/restore must be reproducible from simulation state + replay prefix, not serialized UI state. `ReplayPlayer` rebuilds simulations and seeks forward/backward.
- **Co-op online:** host-authoritative command stream; `CampaignMissionState` attached for slots 0/1; reconnect/load re-simulates; story events must be deterministic and replicated; AI partner and both-commander capture already exist. `CoopCampaignOnlineTests` exercise determinism/reconnect/progress sync.
- **Golden snapshot:** `DataValidator` validates solo campaign loading/instantiation and snapshots 31 missions, 39 scenarios, hashes of `poc_match.json` / `poc_campaign.json`, asset counts, etc. Any story-field/mission additions change the golden snapshot and must be regenerated explicitly. Co-op is not in the golden snapshot, but tests validate it.
- **Hard-coded expectations to update intentionally (not silently):**
  - `CampaignTests`: 31 missions, 5 groups, per-race exact suffix order `01,02,03,04,05a,05b,06`, finale ids `finale.01..03`, exact branch outcome graphs, 31 unique 34×18 layouts.
  - `CampaignAdvancedTests`: every mission has ≥1 `region_enter` trigger; specific mission/unit expectations.
  - `CampaignPlaytestTests`: 31/31 victories within 16k ticks, 0 invalid commands, aggregate hash; race-group counts 8/8/7/8; `earthans.05b` and `finale.02` specifics.
  - `CoopCampaignTests`: 10 chapters in exact order, all `LevelKind` distinct, dialogue 5–12, maps 44–48×28–32, 4 starts, ≥12 nodes, triggers/areas/preplaced non-empty, 4 player slots, elevation; exact fork outcomes; objective/tag checks.
  - `MapCatalogMapTests`, `MapFormatV2Tests`, `MapEditorSessionTests`, `MapEditorMcpTests`: 49 built-in maps (8/31/10), 39 library scenarios, exact campaign biome map, v2 round-trip.
  - Client selftests: `--verify-campaign` (missions=31, groups=5, exact outcome ids, hub button count formula), `--verify-ui` (`groups==5`), `--verify-coop-campaign` (missions=10 acts=3), `CampaignHubView` graph hardcodes suffixes `01..06` and `finale.01..03` (unknown suffixes currently land at `(0,0)` and overlap).
  - `scripts/headless_smoke.sh`: 32 cases; new smoke cases for story/camera/editor must be added; expected log lines are matched.

### 2.4 Camera, presentation & asset baseline

Files examined: `client/Vibecraft.Client/WorldView3D.cs`, `Main.cs`, `Main.Multiplayer.cs`, `Main.MapEditor.cs`, `AudioService.cs`, `UI/BattleHudView.cs`, `data/assets/manifest.json`.

- **Camera:** one orthographic `Camera3D` (`ProjectionType.Orthogonal`), yaw default 45°, pitch hardcoded −35.264°, positioned 30 units back from `(center.X, 0, center.Y)`, ortho size calibrated from `_cellSize` (4–64 zoom limits in `Main`). Camera inputs (Q/E rotate, arrow pan, wheel zoom, middle/Ctrl-drag) are hardcoded in `Main._Process`/`_UnhandledInput`, still active while paused/replay/online. `UpdateView` always overwrites the transform; there is no public pose/follow API. Editor has separate `_editorCameraCenter`/`_editorCellSize` and `UpdateEditorView`/`FocusEditorCamera`.
- **Projection:** `WorldToScreen`/`TryScreenToWorld` rely on an affine cache from `Camera3D.UnprojectPosition` — valid for orthographic, **not** for a perspective camera; cinematic mode must bypass/suppress world overlays or update projection paths.
- **Dialogue/overlays:** `Main.DrawCampaignOverlay` draws objective panel + 760×84 dialogue card with 52×52 portrait from `PortraitIdForSpeaker`/`GetPortraitTexture`; auto-hides after 320 ticks; no queue/skip/advance. Trigger banner in `Main.MapEditor.cs` is a separate 740×78 card without portrait. `_worldOverlayClip` z −7 clipped y 72..536, `BattleHudView` z −5, 3D stage z −10; cinematic overlay needs a z-index above HUD and `UpdateScreenViews`/draw gating updates.
- **Story log:** `Main.DrawStoryLog` shows last 8 `DialogueHistory` lines; F7 toggles only in `HandleOnlineKey` (`Main.Multiplayer.cs`).
- **Fog:** normal match renders player visibility; `SetSpectatorPerspective`/`UpdateFog` support all-vision; story shots showing enemy scenes need an explicit vision override or `reveal_area`.
- **Art/audio available (under-leveraged high-impact assets):**
  - **46 animated unit GLBs + 32 building GLBs + 2 resource GLBs** (80 models total), every one carrying **5 animation clips (`idle`, `move`, `attack`, `cast`, `death`)**, named `Head`/`Muzzle`/`Glow`/`Spin`/`LegL`/`LegR`/`WingL`/`WingR` hooks, manifest `bounds` (`min`/`max`/`size`/`center`), scales 0.36–0.70, batched MultiMesh views.
  - **80 approved 24fps 192-frame animated headshot flipbook video atlases** (`portraits/videos/units/`, `buildings/`, `resources/`, 2048×1536, 16×12 @ 128px frames) — currently completely unused by campaign/trigger dialogue, yet ideal for SC2-style animated field-unit radio transmissions at zero asset cost.
  - **13 character portraits (256×256)** in `portraits/characters/` mapped by speaker name, plus 5 faction fallback portraits and 88 entity portraits.
  - **5 full 1280×720 keyart textures** (`keyart_bg_earthans`, `keyart_bg_choir`, `keyart_bg_rorgh`, `keyart_bg_unwritten`, `keyart_bg_hearthline_default`) + **`CodexModelPreview`** 3D turntable — ideal foundations for between-mission Command Decks without building new 3D interior rooms.
  - **10 biome looks & procedural shaders** in `WorldShaders.cs` (`BiomeLook` with lighting, fog color, terrain/water/prop shaders) + procedural prop builders in `WorldDressing.cs` — ready to power runtime atmosphere transitions, Quiet distortion shaders, and placeable narrative landmarks.
  - **26 SFX WAVs + 7 loopable music/ambient WAVs** (`ambient_ember`, `ambient_hearthline`, `ambient_margin`, `battle_theme`, `campaign_theme`, `menu_theme`, `victory_theme`) — ready for a dynamic mood/crossfade soundscape director.
  - No voice audio or 3D character avatars.
- **No cinematic infrastructure:** no letterbox, fades, HUD hiding, external camera poses, camera shake, cinematic pause/skip, PoV MultiMesh self-exclusion, or camera-driven save/restore beyond editor-playtest camera return (`_editorPlaytestReturnCameraCenter`/`_editorPlaytestReturnCellSize`).

### 2.4b Critical Plan Review — Gaps & High-Leverage Extensions Identified

An architectural and narrative audit of the initial plan draft surfaced nine concrete blind spots now resolved directly in Sections 3–11:

1. **Missing between-mission life & meta-consequence:** A linear mission list without persistent cross-mission flags (**Hearthline Ledger**), between-mission **Command Decks**, or campaign-only **Register Doctrines** falls short of the SC2 campaign standard that Vibecraft benchmarks against (`docs/10-sc2-benchmark.md`).
2. **Hinge Events promised in prose only:** Platform Theta, Ashfall Landing, the Understory Cull, and the Forced Welcomes lacked shared landmark blueprints, cross-perspective reactive commentary, and a dedicated **Hinge Chronicle** viewer.
3. **Act 0 canon contradiction:** The initial draft's `earthans.00` example placed `enemyRace: "choir"` on the Ark *River of Stars* before the Earthans even reach the Hearthline. Pre-Summons prologues must feature canon-consistent threats (Quiet anomalies / corrupted wardens, blighted grove parasites, plague-ark security/Quiet distortions, Redactor erasure constructs) using `storyRole: "quiet_anomaly"` / scripted factions.
4. **Static actors & static world:** Camera shots without actor choreography (`unit_face`, `unit_animate`, scripted waypoints, ownership/alliance swaps, AI pause) and without dynamic terrain/Quiet hazards/atmosphere shifts make cutscenes feel stiff and leave the **Quiet** purely verbal instead of mechanical.
5. **Dual-clock requirement for `holdSimulation`:** Pausing gameplay ticks during cutscenes while advancing cutscene timelines requires separating deterministic `SimTick` and `StoryTick` inside `MatchSimulation.Step`, otherwise `elapsed_ticks` triggers, cooldowns, and replay timestamps drift or deadlock.
6. **PoV MultiMesh self-clipping & eye-height scale mismatch:** Placing a perspective camera inside a scaled unit's `Head` clips its own MultiMesh geometry; hardcoded world `eyeHeight: 1.4` overshoots scaled ~0.85-unit models. Solution: PoV instance self-exclusion + normalized rig-derived `Head` anchor ratios (`eyeHeightRatio`) with per-shot override.
7. **9 objective kinds are too narrow for authoring:** Adding `reach_area`, `protect_tagged_units`, `produce_entity`, and `custom_counter` (trigger-driven `X / Y` progress bar) unlocks arbitrary mission mechanics in Story Studio without hardcoding new C# classes per mission.
8. **1280×720 Story Studio overcrowding & manual camera typing:** Solved with a viewport-first collapsible workspace, 3D manipulation gizmos, **Director's Mode** keyframe spline recorder, and a visual narrative node graph.
9. **MCP limited to CRUD misses its biggest force-multiplier:** Adding live bridge `capture_shot_preview`, headless `simulate_branch_matrix`, `analyze_mission_pacing`, and `audit_campaign_continuity` turns MCP into an AI-native **Story Architect** that can visually verify framing and exhaustively test narrative branches.
10. **Uniform four-race construction contradicts Vision Pillar 1 & flattens Mission `01` onboarding:** Today, all four races share one identical SCV-style build loop (`MatchSimulation.Commands.cs::ApplyBuild` spawns an incomplete building at 10% HP and orders workers to `UnitOrderKind.Build`; `MatchSimulation.Orders.cs::UpdateBuild` advances `MatchBuilding.BuildProgressTicks` only while workers stand in build range, pausing when unattended; `ResumeBuildCommand` reassigns workers), even though `BuildingDefinition` (`data/match/poc_match.json` → `MatchCatalog.cs`) and `MatchBuilding` already carry rich racial hooks (`canDecamp`/add-ons for Earthans; `HatchBrood`/Living Canopy/`canopyRadius`/Succession for Choir; `processionRadius`/`WarpInCommand` for Rorgh; `frameRadius`/`AdvanceCommand` Debt+Correction for Unwritten). Differentiating construction across all four races (§4.7) transforms each race's **Mission `01`** base-loop reveal into a memorable mechanical signature.

### 2.5 Gap → requirement → deliverable traceability

| Research finding | Requirement | Deliverable |
|---|---|---|
| 2-line dialogue, overwrites, no solo log | Rich authored dialogue with portraits, queued/sequential beats, skippable presentation, story log usable in solo | Story dialogue sequences + `StoryOverlay`/log + portraits already in manifest |
| Every objective/trigger at fixed map centers; 34×18; 5 elevation templates | Bespoke, diverse maps and objective placements | Story Studio + story map build pipeline; new sizes/layouts; per-mission authored coordinates; objective builder |
| All units available from mission 1; same mission skeleton | Simpler opening missions that introduce only needed units, then grow | Per-mission roster allowlists in player slots + progressive curriculum + bot/UI/HUD gating |
| No camera storytelling / unit PoV | Scripted camera angles, unit PoV, letterbox, restores, editor preview | `StoryDirector` camera events + `CameraDirector`/perspective camera + camera shots + storyboard editor |
| Campaign metadata outside map/editor; editor playtest not campaign-aware | Full story authorable through the map editor, with real playtest | Map format v3 story layer, campaign manifest v2, Story Studio, story-aware playtest & debugger, custom campaign export/import |
| MapDocument drops unknown fields; v2 has no objectives/sequences | Lossless round-trip of all story data; validation | Extend `MapDocument`/`MatchScenario` serializers; `MapValidator` story rules; v2 compatibility |
| Two trigger systems; standalone campaign JSON triggers limited | One deterministic narrative runtime powering solo, co-op, editor playtest, MCP | Shared `StoryRuntime`/`ObjectiveTracker` in `/sim`; new trigger tasks/conditions; campaign loader bridge |
| Hard-coded tests/counts/snapshot | Safe, deliberate expansion | Versioned migration + updated expectations + golden refresh procedure + new test suites |
| Affine projection/fog/batched views/limited HUD states | Camera/cinematics that do not break input, overlays, saves, replay or performance | Dual camera rig, overlay suppression during shots, vision override, pose helper from sim state, restore state |

---

## 3. Storyline v2 — Narrative Architecture & Updated Storyline

> This section is the content specification for the update to [`docs/30-story.md`](30-story.md). The existing canon (premise, four registers, moral symmetry, characters, solo endings, Fifth Register, co-op story) is preserved; the structure, pacing and delivery are expanded.

### 3.1 Narrative pillars and delivery standard

1. **Person before war.** Every race campaign opens with a simple **Act 0 — Before the Summons** chapter that shows the civilization's way of life and its virtue before the Curator's Summons turns virtue into temptation.
2. **Mechanics tell the story.** New units/buildings/abilities are introduced when the story needs them, not in a wall of late-game units at mission 1. Unlocks are diegetic (a character, a threat, a choice) and celebrated in UI/dialogue.
3. **Hinge events from every side.** Existing hinge events (Ashfall Landing / Platform Theta / Understory cull / forced Welcomes) remain cross-shown and are checked against a consistency matrix.
4. **Local three-beat structure per mission:** *Hook* (why we are here, who is speaking) → *Escalation* (set-piece, twist, new mechanic/unlock, mid-mission camera beat) → *Choice/Resolution* (objective outcome, branch cue, ending beat).
5. **Story delivery standard (solo target, matching/exceeding co-op):**
   - **≥ 8 dialogue/transmission beats per mission** (up from 2), including opening, mid-mission escalation, region/objective-triggered lines, branch choice beat and resolution/outcome beat; lines stay subtitle-friendly (recommended ≤ 220 characters, speaker ≤ 40 characters; editor shows counts).
   - **≥ 1 scripted camera sequence** per mission (at least establishing shot + one character/unit-focused or PoV shot), plus optional extra shots triggered by objectives/regions.
   - **≥ 1 authored set-piece** (ambush, convoy, defense wave, boss phase, timed hold, environmental hazard, split route, stealth corridor) using v3/v2 triggers and story sequences.
   - **≥ 1 optional bonus objective** that meaningfully shapes tone/outcome (not just "kill 6 units" filler); branches must differ in story text, next-mission opening, unlocks/focus and ending text.
   - **No duplicate template text.** Each mission's briefing, objectives, triggers, dialogue, outcome copy and map layout are unique and authored.
   - **Outcomes/endings** resolve in declaration order (most specific `requiresObjectives` first, fallback last); finale offers three endings mirroring co-op: **The Fifth Register** (true), **The Unfinished Accord** (mid), **A Costly Dawn** (fallback).
6. **Character continuity.** Each race arc has a clear POV pair/trio (e.g., Wen Sora + Han Rui + Ye; Sable + Mother Thistle + Understory; First Voice + Cantor Ilun + Overchorus; Quill + Draughtsman + Redactor; the Curator across all). Supporting characters cross over in Finale and co-op without contradicting solo outcomes.
7. **Production values within existing assets.** 13 character portraits, race/entity portraits, existing unit GLB animations, 26 SFX, 7 music/ambient tracks. New story beats use these assets; optionally later add a small set of authored music/SFX cues, never ripped/voice assets.

### 3.2 Revised campaign graph

**Per-race campaign (Release A) — 8 missions + shared 4-mission Finale:**

```text
ACT 0 — BEFORE THE SUMMONS        xx.00  (new, simple squad-scale prologue)
ACT I — THE SUMMONS               xx.01 → xx.02 → xx.03 → xx.04
ACT II — THE PRUNING              xx.04 ──outcome A──▶ xx.05a ──▶ xx.06
                                         └─outcome B──▶ xx.05b ──▶ xx.06
ACT III — THE LAST DRAFT          xx.06  (solo ending with ideal/fallback outcomes)

FINALE — THE FIFTH REGISTER
  finale.00  The First Refusal   (NEW — Rorgh perspective)
  finale.01  The Long Garden     (Earthans perspective)
  finale.02  The Unwritten Page  (Choir perspective)
  finale.03  What Shall We Try Next? (Unwritten perspective; 3 endings)
```

- **Release A total: 36 solo missions** (4 × 8 + 4 Finale) + 10 co-op chapters.
- **Release B inserts one extra mission per branch per race:** `xx.05a → xx.05a2 → xx.06` and `xx.05b → xx.05b2 → xx.06` (8 new missions) → **44 solo missions** + 10 co-op chapters.
- **ID compatibility:** all existing 31 IDs stay stable; new IDs are additive (`*.00`, `finale.00`, `*.05a2`, `*.05b2`). Existing completed missions remain completed; progress/migration rules in §4.6.
- **Finale unlock:** `finale.00`–`finale.03` require all four race endings (`*.06` completed), preserving the existing `finale.01` rule; `finale.00` is the entry point for new progression, while migration unlocks `finale.00` whenever a save already had `finale.01` available.

### 3.3 Progressive roster curriculum (“Roster Unfold”)

**Rules**

1. Every mission has an explicit per-slot **roster allowlist** (units, buildings, upgrades, add-ons) in map v3 `players[].roster`; `null`/omitted means unrestricted (skirmish and legacy maps unchanged).
2. **Mission `00` is a squad-scale prologue:** 2 playable unit types (worker + basic combatant), no base building or at most a pre-placed outpost; small bespoke map; teaches core controls + one signature taste (e.g., Echo, Pack, Banner).
3. **Mission `01` unlocks the base loop:** HQ, supply, Lumen extractor, first production building and second core unit; economy + first objective variety.
4. Each later mission unlocks **1–3 new units/buildings/abilities** that the mission actually needs; late units never appear as buildable before their reveal mission. Named story guests/heroes may appear as pre-placed units outside the buildable allowlist (marked `storyUnit`/display name; cannot be trained unless in the allowlist).
5. **Branch pairs grant different specialty unlocks** (e.g., 05a support/air vs 05b heavy/stealth); mission `06` and Finale unlock the remaining branch specialties and full roster so no one permanently misses content.
6. A **Roster Reveal Audit** test validates: every roster unit/building/upgrade/add-on is unlocked by some mission; no mission allows a unit whose story reveal is later; `06`/finale allow full race roster; early missions stay within their declared budgets.

### 3.4 Act 0 — Before the Summons (new prologue missions)

| Mission ID | Title | Map / biome | Cast | Playable units | Story beat | Archetype |
|---|---|---|---|---|---|---|
| `earthans.00` | **The Long Watch** | Ark *River of Stars* seed-deck · `origin_land` · ~28×18 | Chancellor Wen Sora, General Han Rui, Archivist Ye | Artisan, Banner Guard (+ guest hero Ye) | On the ark-fleet's last quiet watch before the Hearthline signal, a **Quiet micro-breach** begins "unremembering" a seed archive, manifesting hostile **Quiet Anomalies & glitched deck wardens** (scripted `quiet_anomaly` slot — *not* Choir, preserving pre-Summons canon). Artisans repair containment seals while Banner Guards hold the deck and escort Ye's memory-cores out as the first impossible distress call arrives. Theme: Memory is a promise to people not yet born. | Squad defense / Quiet-rift containment + escort memory-cores; no base |
| `choir.00` | **Nine Flights Home** | First Heartgrove nursery · `heartgrove` · ~28×18 | Sable-of-Nine-Flights, Mother Thistle, the Understory | Forager, Wolfpack | Before the Rorgh come, a **Quiet-blighted root rot** and frenzied severed-pack stragglers threaten a sleeping nursery. Sable leads a wolfpack and foragers to wake three dormant blooms; the Understory asks the packs to listen before it prunes. Theme: Succession is care, not appetite. | Squad cleanse/capture groves + gather Biomass/Loam; no base |
| `rorgh.00` | **A Ship of the Dying** | Plague ark *Mercy of Tides* · `chorus_sanctum` · ~28×18 | the First Voice, Cantor Ilun | Pilgrim, Willbearer | The Communion answers a plague ship's distress call while malfunctioning quarantine turrets and panicked automated deck drones block the med-bay corridors. Pilgrims and Willbearers escort consenting survivors to a Chorus lens — *with consent*, Ilun insists; one survivor refuses, and First Voice lets them leave. Theme: Communion is compassion that must still ask. | Escort civilians + choice of consent / beacon hold; no base |
| `unwritten.00` | **The Margin Between** | Half-sketched Margin village · `thin_margin` · ~28×18 | Quill, the Draughtsman, the Redactor | Draughtsman, Skirmisher | Quill discovers a possible village the Redactor's automated **Erasure Drafts** have marked redundant. Skirmishers and their Echoes hold the collapsing margin edges (dynamic fading tiles!) long enough for Draughtsman to pin the village's frame and give it one real morning. Theme: Possibility needs someone to choose it. | Stealth/evasion + hold vanishing tiles; no base; Echo intro |

**Act 0 engineering note:** these missions use the v3 story-map relaxations (no base/economy, optional `starts` only when camera focus is needed, pre-placed units owned by configured scripted slots without a `StartLocation`, objectives + sequences without campaign JSON triggers, and `storyRole: "quiet_anomaly"` shader tinting for pre-Summons Quiet phenomena).

### 3.5 Re-authored race arcs (Act I–III) — beats, archetypes, and unlocks

New unlocks are cumulative; “−” means no new unlock that mission. Story beats expand existing briefings into the local three-beat structure; exact dialogue/scripts will be authored in the Story Studio and exported to map v3.

#### Earthans — Memory

| Mission | Title | Story beat (expanded) | Archetype | New player unlocks (units / buildings / tech) |
|---|---|---|---|---|
| `earthans.00` | The Long Watch *(new)* | See §3.4 — seed archive Quiet breach; Ye hears the Hearthline's Summons. | Squad defense / escort | Artisan, Banner Guard (pre-placed squad; no base) |
| `earthans.01` | The Summons | The *River of Stars* answers the distress signal at Ashfall Landing; the Choir grove is already rooted where the Concord must land. Wen Sora orders a landing; Han Rui buys time to establish a beachhead. | Base establishment + assault (existing style, re-authored triggers/camera) | Repeater Crossbow; Chancery, Supply Depot, Lantern Kiln, Drill Hall |
| `earthans.02` | Sanctuary Under Fire | Rorgh rescue ships arrive and begin “welcoming” the wounded; to Han Rui it looks like invasion. Hold the beachhead long enough to evacuate Ark civilians; Ye's beacon draws the Communion's attention. | Defense + escort (Ye as guest hero) | Firecart, Standards Hall (+ Banner/Standard signature) |
| `earthans.03` | The Memory Vault | Archivist Ye finds a Garden archive that remembers Earth's dead. The Unwritten move to edit it “for everyone's safety.” Seize the vault, drive off the Surveyor, and choose what memory is for. | Capture/control network + detection/boss | Sky Dock, Augur (+ Farsight/Oathmark); vision upgrade |
| `earthans.04` | The Protectorate Question | A restored human world was promised to the Choir. Hardliners demand a Protectorate roundup; a quieter path offers protected passage. The bonus objective (holding the open grove) is the mercy route; the fallback is the Protectorate line. | Branching holdout / moral choice | Dragon Cannon (+ Brace), Drill Yard add-on (tier-2 upgrades) |
| `earthans.05a` | The Open Gate | *Open Sanctuary branch.* The Concord opens its gates while the Communion insists on welcoming everyone first. Escort Ye to the open gate and keep it open; refugees pass unbroken. | Escort + timed defense (support route) | Sky Lantern, Sky Kite, Conscription Post add-on |
| `earthans.05b` | Protectorate Line | *Protectorate branch.* The Protectorate clears a “feral” Choir grove and seals the road to the Sanctuary. Break the Mammoth line; safety first, some doors stay closed. | Siege assault + capture (heavy route) | Jade Ox, Censor, Censorate, Signal Bastion |
| `earthans.06` | The Sanctuary | The Concord raises the Sanctuary from Memory. Break the Communion siege and decide what promise the living inherit (**The Sanctuary Restored** vs **The Sanctuary Cost**). | Fortress/boss finale (full roster) | Dragon Junk, missing 05a/05b unlocks, remaining upgrades/add-ons |
| `finale.01` | The Long Garden | At the Long Garden, Wen Sora refuses to claim Memory alone: the Concord opens the gate for all four peoples. Open the Memory Register while allied Choir/Rorgh/Unwritten commanders hold the flanks against the Curator's guardians. | Multi-stage coalition control/boss | Full Earthans roster + allied AI slots |

#### Choir — Succession

| Mission | Title | Story beat (expanded) | Archetype | New player unlocks (units / buildings / tech) |
|---|---|---|---|---|
| `choir.00` | Nine Flights Home *(new)* | See §3.4 — Sable wakes a blighted nursery before the Summons; the Understory learns to ask. | Squad cleanse/capture + gather | Forager, Wolfpack (pre-placed; no base) |
| `choir.01` | A Song for the Dying | Earthan surveyors answer the Garden like a resource to claim and burn outer roots. Sable and Mother Thistle root the first world and drive the Concord from the grove; the Choir calls it defense, the Earthans call it ambush. | Base establishment + assault | Spitter; Hearthroot, Seedpod, Sunwell Bloom, Brood Grove |
| `choir.02` | Bloomhold Stand | The Unwritten try to unwrite the first bloom before it can take root. Hold the grove and its Bloomheart through the pruning; the first Canopy lesson (Bloom) is learned under fire. | Defense / survive + capture | Quillback, Skyherd; Hearttree, Cloud Roost |
| `choir.03` | The Culling Song | The Understory orders a cull to save the whole system; a rebel pack refuses. Mother Thistle confronts the idea that care can override consent. Heal the grove, hold its heart, break the rebel Scythe Mantis chorus. | Control capture + boss (internal Choir conflict) | Scythe Mantis (+ Molt Chamber/morph), Rootweaver |
| `choir.04` | The Pruning Order | The Understory demands pruning before the Earthans burn the bloom; Thistle offers another way. Sparing the grove is the restraint route; culling is the fallback. | Branching holdout / moral choice | Blastcap Beetle, Chorister |
| `choir.05a` | The Listening Grove | *Restraint branch.* Packs have learned to speak; Rorgh arrive to welcome the grove without asking. Escort the Chorister and keep the grove alive while two peoples learn to listen. | Escort + timed defense | Tide Serpent, Storm Owl |
| `choir.05b` | The Red Harvest | *Cull branch.* The arithmetic holds and something living is lost; the Choir carries that cost into open war with the Earthans. Break the Concord chokehold through swamp and root. | Assault / tidal crossing | Hornet Cloud, Mammoth, Elder Glade |
| `choir.06` | The Great Bloom | The Hearthline becomes a living commonwealth. Attack the last barriers to the Bloomheart and choose the cost: **The Great Bloom** vs **The Bloom's Price**. | Fortress/boss finale (full roster) | Missing 05a/05b unlocks (incl. Elder Glade), Spore Spire, remaining upgrades/add-ons |
| `finale.02` | The Unwritten Page | The Understory tells the Curator: *“I will ask before I cut.”* Tending Succession while Quill's Unwritten argue over every edit, hold the page long enough for all four registers to write. | Multi-stage coalition hold/capture | Full Choir roster + allied AI slots |

#### Rorgh — Communion

| Mission | Title | Story beat (expanded) | Archetype | New player unlocks (units / buildings / tech) |
|---|---|---|---|---|
| `rorgh.00` | A Ship of the Dying *(new)* | See §3.4 — First Voice and Cantor Ilun escort plague-ship survivors to a beacon; consent is the line they refuse to cross. | Escort / beacon hold | Pilgrim, Willbearer (pre-placed; no base) |
| `rorgh.01` | The Welcome | The Communion arrives at the Hearthline as a rescue fleet. They welcome the dying of an Earthan plague ship with consent, and are accused of murder. Root the rescue line and secure a landing shrine. | Base establishment + rescue assault | Chanter; Reliquary, Relay, Chorus Lens, Chorus Hall |
| `rorgh.02` | Reliquary Under Siege | Earthan fleets retaliate for the “murder” while the Reliquary holds the first welcomed. Hold the Reliquary and escort survivors to the inner sanctum; Visitors detect the flankers. | Defense + escort (survive) | Visitor, Sanctum |
| `rorgh.03` | The Overchorus | Hardliners in the Communion begin forcing “welcomes” on Earthan holdouts. The First Voice must confront what unity costs. Break the Overchorus broadcast and its guardians. | Control network + boss (internal Rorgh conflict) | Cantor, Censer; Procession Gate (warp-in) |
| `rorgh.04` | The First Voice | An Earthan holdout refuses integration. Ilun argues for toleration; the Overchorus demands unity. Hold the refuge/let the refusal stand (bonus) or fold them in (fallback). | Branching holdout / moral choice | Shepherd, Herald |
| `rorgh.05a` | The Open Hand | *Toleration branch.* The Communion learns to hear a “no” and welcome without erasing. Escort the First Voice's Shepherd to the refuge and shield the liturgy from Overchorus retaliation. | Escort + defense | Seraph, Nexus Beacon |
| `rorgh.05b` | The Overchorus Ascendant | *Overchorus branch.* Unity is preserved by force; some voices are folded in. Break the fortified Overchorus spire with hover artillery and disciplined ranks. | Siege assault / spire boss | Hymn, Radiance Spire |
| `rorgh.06` | The One Choir | The Harvest ends because there is no one left outside to prune. Defeat the last guardians of the old Summons and accept the cost: **The One Choir** vs **The Chorus's Cost**. | Fortress/boss finale (full roster) | Weaver, missing 05a/05b unlocks, Chorus Amplifier, remaining upgrades/add-ons |
| `finale.00` | The First Refusal *(new)* | Before the Long Garden opens, the First Voice returns carrying the Overchorus's shame. The Communion's gift to the coalition is not another Welcome: it is the sacred right to refuse. Hold the Threshold of Refusal against the Curator's forced-unity echo and the Overchorus remnant. | Multi-stage hold/control + boss gauntlet | Full Rorgh roster + allied AI slots |

#### Unwritten — Possibility

| Mission | Title | Story beat (expanded) | Archetype | New player unlocks (units / buildings / tech) |
|---|---|---|---|---|
| `unwritten.00` | The Margin Between *(new)* | See §3.4 — Quill and Draughtsman pin a possible village against the Redactor's erasure; the first Echo chooses a real morning. | Stealth / escort-hol | Draughtsman, Skirmisher (pre-placed; no base) |
| `unwritten.01` | The First Atrocity | To stop a defense platform aimed at the Margin, Quill unwrites Platform Theta — and its Earthan crew with it. It is the first atrocity of the war, committed by the people trying to save everyone. | Base establishment + sabotage/assault | Eraser; Scriptorium, Folio Cache, Margin Siphon, Drafting Hall |
| `unwritten.02` | Open Sea Hold | The Choir and other powers move to claim the Margin while the Unwritten still reel from Platform Theta. Hold the Open Sea redoubt and find out whether a possibility can be defended without becoming a wall. | Defense / survive + capture | Marginal |
| `unwritten.03` | The Thin Places | Saving a world by unwriting the Quiet's advance leaves “thin places” where people and objects randomly stop being actual. Stabilize the thin-place mirrors before the Garden's guardians close them. | Control network + boss | Surveyor, Redactor; Cathedral (Actualize/Insight) |
| `unwritten.04` | The Redactor's Draft | The Redactor argues they should unwrite the other races' certainties; Quill argues that would make them the Curator. Save actual people (bonus) or let the knife cut both ways (fallback). | Branching holdout / moral choice | Revisionist; Observatory, Palimpsest Hall (Readings/Revision) |
| `unwritten.05a` | The Quill's Argument | *Quill branch.* The future stays open without becoming an eraser. Escort the Unwritten delegation through a collapsing margin and hold the frame long enough for actual lives to matter. | Escort + defense | Skyfold, Palewing |
| `unwritten.05b` | The Redactor's Knife | *Redactor branch.* Certainties are cut and the thin places spread. Break Earthan anchor-spires and sabotage the certainty-engines before they pin the Margin. | Split heist / sabotage + boss | Draft Golem, Margin Spire |
| `unwritten.06` | The Open Sea | The Curator's choice is unwritten; the Hearthline becomes a patchwork of coexisting timelines. Break the anchors of the old Summons and accept the cost: **The Open Sea** vs **The Open Sea's Cost**. | Fortress/boss finale (full roster) | Treatise, missing 05a/05b unlocks, Revision Desk, remaining upgrades/add-ons |
| `finale.03` | What Shall We Try Next? | The four registers rewrite the Curator instead of destroying it. Lead the Unwritten and the allied coalition through the final Threshold; the Curator's question changes from *“One may pass. Which?”* to *“What shall we try next?”* Endings: **The Fifth Register** (true), **The Unfinished Accord** (mid), **A Costly Dawn** (fallback). | Multi-stage coalition boss/finale | Full Unwritten roster + allied AI slots |

**Finale roster note:** `finale.00`–`finale.03` each use one race as the player's primary army with the other three present as allied AI slots/characters (using the existing multi-slot scenario support; campaign manifest gains optional `alliedAi` slots). This gives Rorgh a playable Finale perspective for the first time and makes the “all four registers” theme mechanical.

### 3.6 Release B — branch-deepening missions (8 new)

| Mission ID | Title | Story beat | Archetype |
|---|---|---|---|
| `earthans.05a2` | **The Long Table** | Under the Open Sanctuary, Earthan and Choir delegates argue over land and memory while Protectorate hardliners try to burn the accord. Defend the refugee council and keep both envoys alive. | Fortress defense / escort |
| `earthans.05b2` | **The Walled Road** | The Protectorate convoy pushes the “feral” Choir from the road to the Sanctuary. Ambushes, bridges and a Mammoth breakout test whether safety is worth the wall. | Siege escort |
| `choir.05a2` | **The Asking Grove** | The Understory practices asking. When an Overchorus raid tries to “welcome” the grove anyway, Choir and Rorgh hold the listening circle together. | Control network / defense |
| `choir.05b2` | **The Red Canopy** | On the cull path, the Choir carries its grief into the Earthan breadbasket. Cross the drowned terraces and break the granary citadel. | Tidal crossing / assault |
| `rorgh.05a2` | **The Second Voice** | The first refusal pact is tested when Cantor Ilun must escort a holdout who still refuses communion to safety without integrating them. | Escort convoy |
| `rorgh.05b2` | **The Silent Choir** | On the Overchorus path, the First Voice walks into the forced-unity broadcast spire to unmake his own hardliners. | Boss / fortress assault |
| `unwritten.05a2` | **Letters to Tomorrow** | Quill carries actuality anchors to thin places where people flicker out of existence. Hold each frame against the Quiet's pull. | Escort / control network |
| `unwritten.05b2` | **The Clean Page** | The Redactor's campaign reaches a Curator anchor-engine. Split the team to unwrite its certainties before the page turns blank. | Split heist / sabotage |

Release B also adds the story sequences/camera/dialogue upgrades to the 10 co-op chapters and optional epilogue/codex entries, with no changes to co-op mission count or required IDs.

### 3.7 Updated ending matrix

| Campaign | Ideal | Costly / fallback | Alignment |
|---|---|---|---|
| Earthans `06` | The Sanctuary Restored | The Sanctuary Cost | Existing, re-authored |
| Choir `06` | The Great Bloom | The Bloom's Price | Existing, re-authored |
| Rorgh `06` | The One Choir | The Chorus's Cost | Existing, re-authored |
| Unwritten `06` | The Open Sea | The Open Sea's Cost | Existing, re-authored |
| Solo `finale.03` | **The Fifth Register** (primary + both bonus objectives) | **The Unfinished Accord** (primary + one bonus) / **A Costly Dawn** (primary only) | Aligns with co-op `coop.08` three endings |
| Co-op `coop.08` | The Fifth Register | The Unfinished Accord / A Costly Dawn | Existing; re-authored presentation |

### 3.8 Storyline document update (`docs/30-story.md`)

The story bible will carry (and has been updated with) a new **“Progressive Campaign Structure (Storyline v2)”** section covering: Act 0 prologues, the 8-mission per-race + 4-mission Finale structure (Release A), branch-deepening structure (Release B), the progressive roster principle, updated delivery counts, the Rorgh Finale perspective, three Finale endings, and the per-mission beat sheet summary; the existing Delivery section references the new structure and this plan. As Release C systems lock, `docs/30-story.md` also adds the **Hinge-Event Consistency Matrix** and **Command Deck Cast Dossiers**.

### 3.9 The Living Campaign — Meta-Narrative, Command Decks, Consequences & Replayability (Ambitious Extension)

To elevate Vibecraft's campaign from a mission sequence into an unforgettable RTS experience comparable to *StarCraft II* and *Warcraft III* — while staying strictly within Vibecraft's pure-.NET sim + Godot UI architecture and existing art pack — we extend the campaign with five interlocking meta-systems:

#### A. The Hearthline Ledger (Persistent Cross-Mission Consequences)

Every campaign playthrough maintains a typed **Hearthline Ledger** (`CampaignProgress.LedgerFlags: Dictionary<string, int>`) persisted in `campaign_progress.json` v2 and passed into `MatchSimulation` at mission start as read-only initial story variables (`campaign.<flag>`):

- **Moral & Tactical Flags:** Examples include `earthans.cores_saved` (from `00`), `earthans.civilians_evacuated` (`02`), `earthans.grove_spared` (`04`), `choir.consent_pact` (`00`/`04`), `rorgh.first_refusal_honored` (`00`/`04`), `unwritten.village_anchored` (`00`), `unwritten.theta_survivors_warned` (`01`).
- **Tangible Payoffs Inside Later Missions:**
  - *Dialogue & Character Arcs:* Characters remember your earlier choices via conditional sequence steps (`ifCampaignFlag`). Archivist Ye references the seed-cores you saved; Cantor Ilun recalls whether you honored refusal on the *Mercy of Tides*; the Curator quotes your own past choices back to you in the Finale.
  - *Reinforcements & Starting State:* Saving a secondary envoy, shrine, or archive unlocks optional allied squads, extra starting Lumen, pre-revealed watchtowers, or weakened enemy garrisons in downstream missions (and shapes allied coalition strength in `finale.00`–`finale.03`).
  - *Branching without Soft-Locks:* Every mission remains 100% winnable regardless of prior flags; Ledger consequences enrich tone, strategy, and ending epilogues rather than bricking saves.

#### B. Cross-Perspective Hinge-Event Chronicle (“Four Sides of the Same Minute”)

Vibecraft's signature story idea is witnessing the same watershed tragedies from four conflicting viewpoints. We turn this into both a **level-design standard** and a **playable UX feature**:

| Hinge Event | Earthans view | Choir view | Rorgh view | Unwritten view | Shared Canon Anchors |
|---|---|---|---|---|---|
| **Ashfall Landing** | `earthans.01` (beachhead survival) | `choir.01` (root defense against burn) | `rorgh.01` (plague-ark rescue misread) | `unwritten.01` (orbital surveillance / fallout) | Shared crater ridge, landing beacon coordinates, burned eastern grove landmark |
| **Unwriting of Platform Theta** | `earthans.02` / `03` (evacuation under breach) | `choir.02` (tending survivors / grove fallout) | `rorgh.02` (welcoming stranded crew) | `unwritten.01` (Quill's first atrocity) | Shared Platform Theta hull silhouette, distress pylon tag, exact timestamp beat (`T+04:12`) |
| **The Understory Cull** | `earthans.04` (Protectorate sees "feral" surge) | `choir.03` / `04` (rebel packs refuse cull) | `rorgh.05a` (listening grove mediation) | `unwritten.03` (thin-place bleed into culled woods) | Shared Hearttree clearing & rebel chorus marker |
| **Forced Welcomes (Overchorus)** | `earthans.05a` / `05b` (open gate vs sealed border) | `choir.05a2` (asking grove raid) | `rorgh.03` / `04` / `05b` (Overchorus schism) | `unwritten.04` (Redactor cites Overchorus as proof) | Shared Chorus Relay spire & Earthan holdout sanctuary |

- **Cross-Perspective Echoes:** When a player finishes a Hinge Event from one race and later plays the matching mission from another race, `StoryDirector` checks `campaign.completed.<missionId>` and unlocks special **Perspective Echo** dialogue annotations and optional Codex margin notes comparing the two accounts.
- **Hinge Chronicle View (Hub / Codex):** A 4-column synchronized timeline view showing the same event from all unlocked perspectives side by side, with clickable "Launch Perspective" buttons.

#### C. Between-Mission Command Decks & Campaign-Only Register Doctrines (Release C)

Between missions, players can enter their faction's **Command Deck** — an atmospheric, zero-new-3D-room intermission screen composed from Vibecraft's **5 existing 1280×720 keyart textures**, **13 character portraits**, and the live 3D **`CodexModelPreview`** unit turntable:

| Race | Command Deck | Keyart Backdrop | Cast & Intermission Beats | Campaign-Only Register Doctrines (3 tiers, 2 choices each — *never* in 1v1 skirmish) |
|---|---|---|---|---|
| **Earthans** | **The Chancery Deck** (*River of Stars*) | `keyart_bg_earthans` | Wen Sora, Han Rui, Archivist Ye | **Memory Doctrines:** e.g. *Oathbound Standards* (+armor aura radius) vs *Swift Decamp* (faster building relocation); *Archive Optics* vs *Bastion Masonry*; *Living Memory* (Artisan rapid repair) vs *Call of the Ark* (+4 militia). |
| **Choir** | **The Heartgrove Canopy** | `keyart_bg_choir` | Sable, Mother Thistle, the Understory | **Succession Adaptations:** e.g. *Deep Roots* (Bloom regen boost) vs *Ambush Spores* (Mire slow boost); *Pack Chorus* (+1 Pack Tactics cap) vs *Resilient Carapace*; *Gentle Harvest* (extra Biomass) vs *Ember Surge*. |
| **Rorgh** | **The Chorus Sanctum** | `keyart_bg_rorgh` | First Voice, Cantor Ilun, Overchorus envoy | **Communion Perspectives:** e.g. *Wide Lattice* (+link range) vs *Resonant Shields* (faster shield regen); *Consenting Grace* (faster Welcome channel) vs *Forward Procession* (longer relay duration); *Testimony Echoes* (unlock bonus cross-race passives). |
| **Unwritten** | **The Drafting Margin** | `keyart_bg_unwritten` | Quill, the Draughtsman, the Redactor | **Possibility Revisions:** e.g. *Lucid Echoes* (Echoes deal 45% dmg) vs *Quick Transpose* (-cooldown); *Deferred Debt* (+15s Advance grace) vs *Keen Observation* (+Insight gain); *Double Margin* (stronger Readings). |

- **Design rule:** Doctrines are earned by completing **bonus objectives** and choosing between paired options (re-specpable on the Command Deck before launching any mission, so players experiment freely without punishing builds). They apply exclusively via a deterministic `CampaignDoctrineModifierSet` attached to `MatchSimulation` in campaign mode; skirmish/multiplayer never loads them.
- **Optional Cast Conversations:** 2–3 short, authored, choice-reactive conversations unlock on the Command Deck after each mission, deepening character arcs without bloating mission start times.

#### D. Four Campaign Difficulties, Mastery Commendations & Curator's Trials

- **4 Data-Driven Difficulty Tiers** (selectable per mission in Hub/Command Deck; stored per mission in `CampaignProgress` v2):
  1. **Story** — relaxed enemy aggression/wave cadence, +25% hero HP, forgiving survival timers; focused on narrative & learning.
  2. **Standard** — default intended balance and tactical pacing.
  3. **Veteran** — sharper AI macro/micro, tighter wave intervals, enemy casters use abilities actively, bonus objectives require real multitasking.
  4. **Hearthline Master** — relentless multi-prong waves, reduced starting buffer, lethal boss phases, elite enemy upgrades; prestige badge in Campaign Hub.
- **Mission Mastery Commendations** (3 badges per mission, tracked deterministically via sim telemetry):
  - **Register Ideal:** completed all primary + bonus objectives on Standard+.
  - **Unbroken:** zero hero retreats/losses (or zero civilian/escort losses).
  - **Swift Draft (Par Time):** completed under the mission's authored `parTicks`.
- **Curator's Trials (Replayability Mutators — Release C):** After finishing any race arc, unlock optional deterministic **Trial Mutators** on campaign missions (e.g., *Accelerating Quiet* — creeping Quiet rifts shrink the map; *One Draft* — no hero revives & halved starting resources; *Inverted Register* — play a mission with another faction's army; *Speed of the Hearth* — 1.25× wave tempo). Mutators are pure data modifiers in `MatchScenario`/campaign launch and fully compatible with replays and co-op.

#### E. Reactive Battlefield Barks & Ambient Storytelling

Between scripted cutscenes, missions stay alive through **non-blocking, cooldown-gated Reactive Barks** (`storyBarks[]` in v3 maps):

- Triggered by lightweight sim events: *first time building/training a newly unlocked unit*, *hero drops below 35% HP*, *objective hits 50% progress*, *enemy boss spotted*, *Quiet rift expands*, *ally under heavy attack*, *long idle nudge*.
- Presented in a compact corner radio-transmission toast using the **80 existing 24fps animated unit/building flipbook videos** (for squad leaders/scouts/buildings) or character portraits, **never locking input or hijacking the camera**, with per-bark cooldowns and a global minimum spacing (`>= 180` ticks) so radio chatter never spams.

---

## 4. Narrative Runtime Architecture (`/sim` + Data)

### 4.1 Architectural principles

1. **Simulation owns story state; client owns presentation.** `StoryDirector` / `ObjectiveTracker` / `DynamicWorldRuntime` in `/sim` record deterministic state and emit typed events (dialogue cue, reactive bark, camera shot start/end, fade, letterbox, atmosphere/music mood, objective state, input lock, actor choreography cue, VFX cue, SFX cue). Camera transforms, rendering, portrait/flipbook textures, shaders, and audio playback live only in the Godot client.
2. **Dual deterministic clock (`SimTick` + `StoryTick`), replay/save/co-op safe.** No wall-clock timing. `MatchSimulation` maintains both `SimTick` (world simulation ticks; frozen when a blocking sequence sets `holdSimulation: true`) and `StoryTick` (always increments every `Step()`). Sequence steps, dialogue durations, and camera shot progress advance on `StoryTick`, while combat, economy, and `elapsed_ticks` gameplay triggers advance on `SimTick` — guaranteeing that paused cutscenes never skew combat timers, save timestamps, or replay verification! Story runtime state is hashed conditionally (only when the scenario uses story/v3 features) so existing skirmish hashes/replays stay untouched.
3. **Presentational skip/advance/choice are deterministic commands.** Dialogue advance/skip/choice requests enter as typed `PlayerCommand`s (`AdvanceStoryCommand`, `SkipStorySequenceCommand`, `ChooseStoryOptionCommand`) so single-player, co-op host authority, replays, and MCP playtests agree to the exact tick.
4. **Single source of truth in v3 maps + Ledger/Doctrine injection.** Mission story/objectives/sequences/barks/camera shots/rosters/dynamic-world rules live in the map's v3 blocks; the campaign manifest v2 stores graph/unlocks/outcome edges/difficulty presets/doctrines/intermissions/hinge links and references maps. `CampaignProgress` injects read-only `campaign.*` Ledger flags and selected `CampaignDoctrineModifierSet` cleanly at match start. Legacy v2 campaign JSON continues to load via adapters.
5. **Everything editable is validatable and round-trippable.** If the editor can set it, `MapDocument` serializes it, `MapValidator` checks it, MCP exposes it, and tests round-trip it.

### 4.2 Map format v3 — “v2 + story, choreography & living-world layer”

Backward compatibility: `MatchScenario.LoadFromFile` continues loading v1 and v2. `formatVersion: 3` adds optional blocks while retaining all v2 fields. Old v2 loader behavior (`formatVersion >= 2` accepts unknown fields and ignores them) provides graceful degradation for terrain-only maps; story-dependent v3 maps require the new runtime. All built-in v2 maps stay valid v2 until individually re-authored to v3; `MapDocument` reads/writes both.

Proposed new/changed fields (full canon-accurate example in Appendix A):

- **`story` (optional object):**
  - `missionId`, `campaignGroup`, `act`, `order`, `title`, `subtitle?`, `briefing`, `storyRecap?`, `levelKind?`, `hingeEventId?`, `parTicks?`
  - `race`, `allyRace?`, `enemyRace`, `enemyRace2?`, `alliedAi[]?`, `aiDifficulty`, `enemyAiCount`, `allowRaceChoice?`
  - `difficultyScaling?` (optional per-tier overrides for Story/Standard/Veteran/Master: wave interval multiplier, enemy HP/damage scalar, bonus timer scalar, hero durability scalar)
  - `startingResources {loam, lumen, allyLoam?, allyLumen?}`, `startingForces {player[], enemy[], ally[]?, enemy2[]?}`
  - `failOnHeadquartersLoss`
  - `outcomes[]` (`id`, `name`, `description`, `requiresObjectives[]`, `nextMission?`, `grantLedgerFlags?`) and `requiresMissions[]?`
  - `cast[]` (structured speaker records: `id`, `displayName`, `portraitId?`, `flipbookId?`, `role?`, `factionAccent?`)
  - `mastery?` (`parTicks`, `unbrokenObjectiveId?`, `idealRequiresAllBonus`)
- **`players[].roster` (optional):** `units[]?`, `buildings[]?`, `upgrades[]?`, `addons[]?`; omitted/`null` = unrestricted. Named/pre-placed story units are exempt from production restrictions; pre-placed units carry optional `displayName`, `storyRole` (`hero | guest | boss | escort | quiet_anomaly`), `invulnerable?`, `revivePolicy?` (`fail_mission | retreat_and_recover | bleedout_rescue`), `hpMultiplier?`, `damageMultiplier?`, `facingDeg?`, `bossPhases[]?`.
- **`props[]` (top-level v3 field, optional — Narrative Landmarks & Set-Dressing):** `id`, `propKind` (from `WorldDressing` & manifest prop/wreck/monolith/shrine/rift/beacon set), `position`, `yawDeg`, `scale`, `blocking?`, `tag?`, `label?`, `glowColor?`. Lets authors place ruined ark bulkheads, Platform Theta wreckage, Chorus lenses, Memory monoliths, and Quiet scars directly in the editor!
- **`quietZones[]` (top-level v3 field, optional — Dynamic Environmental Hazards):** `id`, `name`, `shape` (`circle | rect`), `center`/`min`/`max`/`radius`, `enabledInitially`, `effect` (`slow_and_mute | unhappening_dot | vision_blind | anchor_drain`), `severity` (`0.0–1.0`), `expandPerTick?`, `maxRadius?`, `anchorTag?` (stabilizing/holding an anchor pauses or shrinks the zone). Gives **the Quiet** a tangible, deterministic tactical presence!
- **`objectives[]` (top-level v3 field, optional — expanded to 13 kinds):** unifies the 9 existing `CampaignObjectiveKind`s (`destroy_enemy_headquarters`, `destroy_all_enemy_buildings`, `survive_ticks`, `kill_enemy_units`, `escort`, `capture`, `boss`, `destroy_tagged_buildings`, `defend_tagged_buildings`) **plus 4 high-leverage narrative kinds**:
  1. `reach_area` — move any/N qualifying units (or tagged squad) into an area without single-hero escort fragility.
  2. `protect_tagged_units` — keep ≥N tagged units/heroes alive until another objective completes or a timer expires.
  3. `produce_entity` — train N units, construct N buildings, or complete an upgrade (essential for progressive Mission `01–04` onboarding).
  4. `custom_counter` — trigger-driven `current / targetCount` progress bar bound to a named story variable (`variableName`, `counterLabel`), unlocking arbitrary bespoke mechanics (repair 3 seals, activate 4 mirrors, evacuate 12 refugees, hold 3 anchors) without adding new C# objective classes!
  Every objective supports `primary`/`optional`, `requires[]`, `failOnLoss`, `targetTicks`, `targetCount`, `unitType`, `buildingType`, `upgradeId`, `targetTag`, `region`/`areaId`, `variableName`, `requireBothPlayers?`, `assignedPlayerSlot?`, `hidden?`, `showProgressBar?`, `description`, `id`.
- **`cameraShots[]` (top-level v3 field — Spline & PoV v2):** `id`, `name`, `mode` (`tacticalFocus | establishing | orbit | dolly | spline | overShoulder | unitPov | fixed`), `target` (`{kind: unit|tag|area|prop|point, ...}`), `lookAt?`, `keyframes[]?` (for `spline`/`dolly`: ordered `{t: 0..1, position, lookAt, fov, roll}`), `offset?`, `yaw/pitch/roll?`, `distance?`, `eyeHeightRatio?` (normalized ratio of scaled model height, default `0.82` for `unitPov`), `eyeHeightOverride?`, `forwardOffset?` (PoV near-plane clearance), `fov?`, `durationTicks`, `blendTicks?` (`0` = hard cut), `ease?`, `follow?`, `shake?`, `ignoreFog?`, `letterbox?`, `suppressHud?`, `pipInset?` (optional non-blocking Picture-in-Picture corner feed), `dialogueAnchor?`, `fallbackShotId?`.
- **`storySequences[]` (top-level v3 field — Branching, Choreographed Sequences):** `id`, `name`, `skippable`, `lockInput`, `holdSimulation?`, `pauseAi?`, `steps[]` — each step has `atTick` (relative `StoryTick`), optional `condition?` (`ifVariable` / `ifCampaignFlag` / `ifObjectiveState` / `ifDifficulty` — enabling reactive lines & cross-perspective Echoes cleanly inside a single sequence!), and `kind`:
  - *Presentation:* `dialogue`, `choice` (structured `options: [{ id, label, description?, setVariable?, setCampaignFlag?, jumpToSequenceId? }]` — never JSON-in-string), `cameraShot`, `endCameraShot`, `letterbox`, `fade`, `hud`, `sfx`, `musicMood`, `atmosphere`, `vfxCue`
  - *Actor Choreography:* `unitFace`, `unitAnimate` (`idle|move|attack|cast|death`), `unitMovePath`, `setUnitInvulnerable`, `transferOwnership`, `setAiPaused`
  - *Gameplay / Meta:* `objectiveAdd`, `objectiveComplete`, `objectiveFail`, `setVariable`, `setCampaignFlag`, `unlockRoster`, `modifyTerrain`, `setQuietZone`, `wait`.
  Steps execute in deterministic order by `(atTick, declarationIndex)`.
- **`storyBarks[]` (top-level v3 field, optional — Reactive Battlefield Chatter):** `id`, `eventKind` (`first_unit_trained | first_building_built | hero_low_hp | objective_halfway | boss_spotted | quiet_surge | ally_under_attack | idle_nudge`), `targetFilter?`, `speaker`, `portraitOrFlipbookId?`, `text`, `durationTicks`, `cooldownTicks`, `maxPlays`, `condition?`.
- **`triggers[]` extended:** all v2 fields + new condition/task kinds in §4.4; `show_message` remains valid and upgrades to the queued, portrait/flipbook-aware story line system.

### 4.3 `StoryDirector` runtime (deterministic)

- New `sim/Vibecraft.Sim/Match/StoryModels.cs`, `StoryDirector.cs`, `ObjectiveTracker.cs`, `DynamicWorldRuntime.cs`, and `CampaignDoctrine.cs` owned by `MatchSimulation` next to `MapTriggerRuntime`.
- **Dual-clock stepping:** `MatchSimulation.Step` always increments `StoryTick` and steps `StoryDirector`. If `StoryDirector.IsSimulationHeld` is false, `SimTick` increments and runs full movement/combat/economy/triggers/dynamic world; if true, gameplay simulation freezes cleanly while cutscenes, choices, and camera shots keep advancing deterministically.
- **Sequence execution & conditional branching:** starting a sequence (`play_story_sequence` or story trigger) schedules its steps on `StoryTick`; each tick evaluates due steps in `(atTick, declarationIndex)` order, skipping steps whose `condition` evaluates false, and appending `StoryEvent`s to `MatchSimulation.StoryEvents` exposed in `StoryObservation` (active sequence ids, `SimTick`/`StoryTick`, input-lock state, `holdSimulation`, current dialogue/choice, active reactive bark, boss phase bar state, objectives, active Quiet zones, atmosphere state, music mood, roster unlocks, story events since last tick).
- **Dialogue queue + non-blocking bark lane:**
  - *Primary Story Lane:* ordered FIFO `StoryLine` queue with speaker, portrait/flipbook key, text, duration, and priority; lines never overwrite each other; history recorded separately.
  - *Reactive Bark Lane:* independent, cooldown-gated non-blocking lane (`>= 180` ticks spacing) that automatically yields while a primary story dialogue is active.
- **Actor choreography:** `StoryDirector` issues deterministic scripted actor overrides (`StoryActorOverride`: forced facing yaw, forced animation clip + loop/hold duration, scripted waypoint path ignoring combat aggro, temporary invulnerability, slot ownership transfer) stored in `MatchUnit` state and automatically cleared when the sequence ends or is skipped (with skip cleanly snapping final choreography state — e.g. ownership transfers, spawns, flags, objective updates — so skipping a cutscene *never* breaks mission logic!).
- **Dynamic world mutations (`DynamicWorldRuntime`):**
  - *Terrain cells:* `modify_terrain` mutates passability/cell kind (e.g., collapsing a bridge `bridge → deep`, raising a tidal ford `deep ↔ shallow`, opening a barrier `cliff → land`), invalidating/rebuilding the deterministic pathing grid slice cleanly and pushing any stranded terrestrial units onto nearest safe land (or killing/rescuing per task flag).
  - *Quiet Zones:* deterministic expanding/pulsing regions applying `slow_and_mute` (movement/attack slow + ability silence), `unhappening_dot` (periodic hull/HP erosion), `vision_blind`, or `anchor_drain` (draining capture/anchor energy unless defended).
- **Hero & Boss lifecycle:** units with `storyRole: "hero"` support configurable `revivePolicy` (`fail_mission`, `retreat_and_recover` after cooldown at HQ/rally, or `bleedout_rescue` where an allied unit must reach them within N ticks). Units with `storyRole: "boss"` expose `BossPhaseState` (name, current HP%, phase thresholds) so HUD renders a dramatic boss bar and triggers fire cleanly on phase breaks.
- **Objectives:** shared `ObjectiveTracker` implements all **13** objective kinds with progress/status (`Locked`, `Active`, `Completed`, `Failed`), capture contention/decay, escort/reach/protect/produce/custom-counter tracking, `requires` gating, mastery checks (`parTicks`, zero hero loss), and outcome resolution (including `grantLedgerFlags`). `CampaignMissionState` becomes a thin adapter calling `ObjectiveTracker`.
- **Input lock & skip safety:** when a sequence locks input, `MatchSimulation` rejects tactical gameplay commands with a clear reason while accepting story commands (`AdvanceStoryCommand`, `SkipStorySequenceCommand`, `ChooseStoryOptionCommand`) and system pause/menu/chat. Skipping a sequence executes a deterministic **fast-forward commit** of all non-presentational steps (`objectiveAdd/Complete/Fail`, `setVariable`, `setCampaignFlag`, `unlockRoster`, `transferOwnership`, `modifyTerrain`, `setQuietZone`, `setAiPaused(false)`) and emits `CameraShotEnded` + `Letterbox(false)` + `Hud(true)` so skipping is 100% logic-safe in solo, co-op, and replays!
- **Determinism:** all story/choreography/dynamic-world state is included in `DeterminismHash` conditionally (only when v3 story/trigger/dynamic-world features are present) so legacy skirmish/replay hashes remain bit-for-bit identical. Replay codec adds story commands + initial campaign Ledger/Doctrine snapshot; save/restore rebuilds deterministically from prefix + commands.

### 4.4 Extended trigger conditions & tasks

All existing v2 fields/kinds stay valid. Proposed additions (added across `MapTriggerModels`, parser/writer, runtime, validator, MCP, and Story Studio UI):

**New condition kinds (8)**

| Kind | Purpose |
|---|---|
| `objective_state` | Check objective status (`completed | failed | active | locked`) by `targetId`. |
| `story_sequence_finished` | Check a named sequence finished (`targetId`, optional execution count). |
| `unit_health_percent_below` | Boss/hero phase triggers by owner/tag/unitType health threshold (`amount` = percent). |
| `unit_dead` | Trigger on specific pre-placed/unique unit or tag/type death count (`targetId`/`tag`/`unitTypeId`, `count`). |
| `story_choice_selected` | Check option selected in a `choice` step (`variableName`/`value`). |
| `campaign_flag_compare` | Read persistent Hearthline Ledger flag (`variableName`, operator, `value`) for cross-mission & cross-perspective payoffs. |
| `difficulty_compare` | Branch wave tuning or bonus twists based on campaign difficulty tier (`Story | Standard | Veteran | Master`). |
| `quiet_zone_state` | Check whether a Quiet zone is active, anchored, or reached a target radius (`targetId`, operator, `amount`). |

**New task kinds (20)**

| Category | Task kinds & purpose |
|---|---|
| **Narrative & UI** | `play_story_sequence` (start named sequence), `show_dialogue` (queued portrait/flipbook line), `show_story_choice` (structured 2–4 option prompt), `play_bark` (non-blocking field radio line). |
| **Camera & Presentation** | `camera_shot` / `end_camera_shot`, `letterbox`, `fade_screen`, `set_hud_visible`, `play_audio` (`sfx | music | stop_music`), `set_music_mood` (`calm | tension | battle | cinematic | quiet | victory`), `set_atmosphere` (biome lighting/fog/Quiet shader blend over `durationTicks`), `spawn_vfx_cue` (deterministic visual burst/beam/warp/rift pulse at area/unit/prop). |
| **Input & Objectives** | `lock_input` / `unlock_input`, `add_objective` / `complete_objective` / `fail_objective` / `update_objective_counter` (increment/set `custom_counter` progress). |
| **Actor Choreography** | `choreograph_units` (structured action: `face | animate | move_path | set_invulnerable | transfer_ownership`), `set_ai_paused` (freeze/resume specific AI slot without pausing cutscene actors). |
| **Progression & World** | `unlock_roster` (reveal unit/building/upgrade/addon mid-mission), `set_campaign_flag` (write Hearthline Ledger flag on mission victory), `modify_terrain` (bridge collapse, tidal change, barrier open in area), `set_quiet_zone` (enable/disable/expand/shrink Quiet hazard region); plus `spawn_units` extensions for `displayName`/`storyRole`/`facingDeg`. |

(Exact enum/DTO names locked in Phase 0 schema RFC; every parser branch, runtime path, and UI card must be covered by round-trip and execution tests.)

### 4.5 Roster restrictions, campaign doctrines & progressive simulation gating

- New record `ScenarioRosterRestriction(IReadOnlyList<string>? Units, Buildings, Upgrades, Addons)` on `ScenarioPlayerSlotDefinition` (JSON: `players[].roster`); `null` = unrestricted (all skirmish maps, all legacy maps).
- New optional `CampaignDoctrineModifierSet` injected only in campaign/trial launches (never skirmish/competitive): pure data multipliers/bonuses applied deterministically inside `MatchSimulation` (e.g., aura radius, regen, Echo damage ratio, Advance debt grace, Pack Tactics cap) and hashed into `DeterminismHash` + stored in replay header so campaign replays verify identically.
- `MatchSimulation` command validation consults the acting player's allowlist (`TrainUnitCommand`, `BuildCommand`, `ResearchUpgradeCommand`, `BuildAddonCommand`, `MorphUnitCommand`, `WarpInCommand`) rejecting disallowed entries with `"Not available in this mission"`. Pre-placed story/guest heroes spawn regardless; `unlock_roster` expands allowlists mid-mission deterministically.
- **AI:** `EconomyBot`/`CampaignBot` read allowed lists from observations and honor difficulty scaling tiers (`Story`/`Standard`/`Veteran`/`Master`), AI pause flags (`set_ai_paused`), and **squad-mode** behavior for no-economy prologues (objective-driven micro, flanking, kiting, escort protection) while keeping tuned behavior for full-base missions.
- **UI:** disallowed build/train/research/addon buttons are hidden (if absent from the mission) or locked with tooltip (if awaiting mid-mission `unlock_roster`); Mission Dossier & Command Deck preview starting roster, “New this mission” unlocks, and active Register Doctrines.
- **Validation:** roster ids exist in catalog; warn if an allowed unit lacks its producer chain or an objective requires an unavailable, non-preplaced type; **forbid** `CampaignDoctrineModifierSet` on competitive/skirmish scenarios.

### 4.6 Campaign manifest v2, Hearthline Ledger & progress migration

- **Campaign manifest v2** (`data/campaign/poc_campaign.json` + custom `campaign.json`; legacy v1 reader retained):
  - Groups/acts/order, mission→map references, unlock edges (`requiresMissions`/`requiresOutcomes`), branch outcomes, finale order.
  - **New v2 sections:** `hingeEvents[]` (linking mission ids across races to canonical Hinge Event timelines), `difficulties[]` (global tier presets), `doctrines[]` (race-specific campaign-only upgrade choices + unlock criteria), `intermissions[]` (Command Deck conversation scripts conditioned on completed missions & Ledger flags), and `trials[]` (Curator's Trial mutator presets).
  - Mission story content lives in v3 map `story` blocks; `tools/build_campaign_content.py` compiles/validates cross-references across all maps and manifest.
- **Discovery & The Margin Workshop:** custom campaigns live in `user://campaigns/<campaign-id>/` (unpacked from `.vccamp` zip or authored directly in Story Studio); `MapCatalogDiscovery` categorizes campaign-referenced maps as `Campaign`; Campaign Hub displays built-in + custom campaigns cleanly.
- **Progress migration (`CampaignProgressStore` v2):**
  - Add `schemaVersion: 2`; keep reading v1 seamlessly.
  - New v2 fields: `ledgerFlags` (`Dictionary<string, int>`), `missionDifficulties` (highest cleared tier per mission), `missionMastery` (`ideal`, `unbroken`, `swiftDraft`, `bestTicks`), `selectedDoctrines` (per race), `seenIntermissions[]`, `completedTrials[]`.
  - New `*.00` prologues are unlocked by default (optional for existing saves; never regress completed progress); `finale.00` unlocks automatically for saves that already unlocked `finale.01`; Release B `*.05a2`/`*.05b2` unlock cleanly without locking `*.06`.
  - `CampaignHubView` graph layout becomes fully data-driven from catalog `Act`/`Order`/branch metadata so new suffixes never overlap.
- **Validation/snapshot:** `DataValidator` validates v3 story blocks, manifest v2 integrity, Hinge Event cross-references, doctrine schema, progression graph, and refreshed golden snapshot.

### 4.7 Asymmetric Four-Race Construction Mechanics — Evaluation, DeepSeek Consultation & Selection

Vibecraft's first design pillar (`docs/00-vision.md`) states: *"Macro identity first. Each race is defined by how it earns, builds, moves, and sees before its unit stats are written."* Just as StarCraft differentiates Terran SCVs (on-site construction), Zerg Drones (morph/consume on creep), and Protoss Probes (warp-in inside pylon power), Vibecraft's **four** races should each express their Register through *how structures enter the world* — making each race's **Mission `01`** base-loop tutorial genuinely distinct.

#### A. Current shared construction baseline (verified in codebase)

- `MatchSimulation.Commands.cs::ApplyBuild` validates one or more workers, deducts `Loam`/`Lumen`, spawns an incomplete `MatchBuilding` at `10%` HP (`BuildProgressTicks = 0`, `IsComplete = false`), and assigns `UnitOrderKind.Build`.
- `MatchSimulation.Orders.cs::UpdateBuild` increments `building.BuildProgressTicks` only while a worker is within build range (multiple assigned workers each add `+1` tick/tick); progress pauses if all workers leave or die; `ResumeBuildCommand` (`ApplyResumeBuild`) reassigns workers to incomplete buildings; completed `Hearthtap` workers auto-transition to Lumen gathering.
- `MatchBuilding` (`MatchEntities.cs`) already holds `BuildProgressTicks`, `BuildTicksRequired`, `IsComplete`, `IsRelocating`, plus `BuildingDefinition` (`MatchDefinitions.cs` / `data/match/poc_match.json` / `MatchCatalog.cs`) already exposes race-specific fields:
  - **Earthans:** `canDecamp: true` on T2/T3 production + add-ons (`Drill Yard`, `Conscription Post`).
  - **Choir:** `HatchBrood` via Seed Charges, Living Canopy (`canopyRadius`), Succession biomes.
  - **Rorgh:** `processionRadius` fields + `WarpInCommand` for units + Shepherd `DeployProcessionField`.
  - **Unwritten:** `frameRadius` + `AdvanceCommand` (instant-finish in-progress building/unit/research for 25% surcharge as Debt, Correction after 1,200 ticks).

#### B. Option evaluation matrix by race

Each candidate is evaluated on seven criteria: **(1) Register Fantasy & Readability**, **(2) Tactical Counterplay**, **(3) Micro/APM Feel**, **(4) Synergy with Existing Racial Hooks**, **(5) AI Bot & 16-Pairing Balance Risk**, **(6) Sim/Replay/Net Complexity**, and **(7) Mission `01` Teaching Value**.

##### 1. Earthans (*Memory* — Craft, Endurance & Field Engineering)

| Option | Mechanic | Pros | Risks / Trade-offs |
|---|---|---|---|
| **E1 *(Recommended)*** — **Artisan On-Site Craft + Diminishing Cooperative Assist** | Keep worker-stays-on-site (`UnitOrderKind.Build`) and `ResumeBuildCommand`, plus formalize **cooperative multi-Artisan assist** with diminishing returns (`1.0×` for 1 Artisan, `1.5×` for 2, `1.85×` for 3, capped at `2.0×`) and **Artisan Repair** of damaged buildings/mechanical units. | Preserves familiar Terran anchor; rewards teamwork/emergency masonry ("Build the Chancery wall faster!"); keeps `ResumeBuildCommand` essential; synergizes with `canDecamp` & `Call the Banners`. | Need diminishing-returns accumulator so 8-worker instant-bunkers cannot break 1v1 timing. |
| **E2** — Strict 1-Worker SCV Model | Only one Artisan may advance a building at a time (extra workers rejected or idle). | Simplest balance math; closest to SC2 Terran. | Loses cooperative diaspora craft flavor and regresses existing multi-worker `UpdateBuild` behavior. |
| **E3** — Frame-Then-Auto-Finish | Artisan builds first 75%, final 25% completes autonomously. | Slightly less worker tie-up. | Blurs identity with Rorgh/Unwritten; awkward to communicate in HUD. |

##### 2. Choir (*Succession* — Living Growth, Sacrifice & Canopy)

| Option | Mechanic | Pros | Risks / Trade-offs |
|---|---|---|---|
| **C1 *(Leading Candidate A)*** — **Forager Root-Mutation on Living Canopy** | Forager travels to site and **mutates into / is consumed by** the growing organism (freeing 1 supply immediately; structure grows autonomously in `UpdateBuildings()` from 10%→100% HP, `+15%` faster on Bloom Canopy). Non-HQ / non-Hearthtap structures **require Living Canopy** (`canopyRadius`); `Hearthroot` (HQ) and `Sunwell Bloom` (Hearthtap) can root on bare land to seed new Canopy. | Iconic Zerg-lineage macro identity; creates deep economic tension between Foragers and Seed Charges; makes `canopyRadius` and Hearttree sniping tactically central; zero `ResumeBuildCommand` clutter. | Higher economy tuning impact (every building costs a 50-Loam worker — Choir building Loam costs may need `-25` to `-50` adjustment); `EconomyBot` must budget extra Foragers and query Canopy footprint before placing. |
| **C2 *(Leading Candidate B)*** — **Canopy Seed Planting + Autonomous Growth (Non-Consuming)** | Forager walks to site, channels a brief planting animation (`~45` ticks), then returns to gathering while a vulnerable **Sprouting Pod** grows autonomously on Living Canopy (optional Biomass speed burst or tending). | Kinder onboarding for new players; zero worker-count balance shock to existing Choir costs/AI. | Closer mechanically to Rorgh warp-in unless sharply differentiated by Canopy restriction + low early HP / Biomass interaction. |
| **C3** — Hybrid (Seed for T1, Mutate for T2/T3) | Basic structures sprout from seeds; advanced structures consume the Forager. | Preserves cheap early economy. | Split mental model; confusing for players and Story Studio onboarding. |

##### 3. Rorgh (*Communion* — Procession Lattice & Shared Power)

| Option | Mechanic | Pros | Risks / Trade-offs |
|---|---|---|---|
| **R1 *(Recommended)*** — **Procession Warp-In Inside Relay Lattice** | Pilgrim reaches site, performs a short harmonic initiation (`~15` ticks, plays `warp` SFX + golden portal VFX), then **immediately returns to work** while the structure warps in autonomously inside `UpdateBuildings()`. Non-`Reliquary` / non-`Relay` / non-`Chorus Lens` buildings must be placed inside a completed `processionRadius` (Reliquary, Relay, or Shepherd's temporary `DeployProcessionField`!). If Lattice power is lost mid-warp, construction **stalls** (preserving progress) until power is restored; unpowered completed production/tech buildings pause queues. | Unmistakable Protoss/Communion identity; directly unifies existing `processionRadius`, `WarpInCommand`, and Shepherd forward-procession; creates crisp counterplay (snipe Relays to unpower/stall warp-ins); frees Pilgrims for crisp macro. | Requires `IsPowered` check in `ApplyBuild` + `UpdateBuildings()` and Relay-field awareness in `EconomyBot` + visual power-grid overlay during placement (`WorldView3D`). |
| **R2** — Fire-and-Forget Warp Without Power Prerequisite | Pilgrim initiates warp anywhere on land; no `processionRadius` requirement. | Minimal AI changes. | Loses signature Protoss counterplay and wastes the existing `processionRadius` field on Relays. |
| **R3** — Pilgrim Conduit (Stay 30%, Then Autonomous) | Pilgrim channels initial 30% then leaves. | Mild harassment window on Pilgrim. | Clunky micro; players constantly forget whether the Pilgrim is still needed. |

##### 4. Unwritten (*Possibility* — Duality, Frames & The Advance — Original 4th-Race Identity)

StarCraft only has 3 races; Vibecraft's **Unwritten** is an opportunity to invent a genuinely original 4th construction paradigm rooted in **Duality (Actual + Echo)**, **Frames (`frameRadius`)**, and **The Advance (Debt)**:

| Option | Mechanic | Pros | Risks / Trade-offs |
|---|---|---|---|
| **U1 *(Leading Candidate A)*** — **Echo-Drafting (Duality Construction)** | Draughtsman walks to site, spends `~20` ticks sketching the **Draft** (deducts full cost, spawns translucent blueprint building at 10% HP), and leaves a tethered **Drafting Echo** on-site to finish drafting autonomously while the Actual Draughtsman immediately returns to mining! Inside a `frameRadius`, drafting runs `+20%` faster. **Signature Counterplay:** enemies can **Observe or kill the fragile Drafting Echo** (`~25` HP) to stall construction (requiring a Draughtsman to return via `ResumeBuildCommand` to re-anchor a fresh Echo); meanwhile, Unwritten can trigger **`AdvanceCommand`** at any moment to snap the Draft to 100% instantly on 25% Debt! | Uniquely Vibecraft — merges Duality, Observation counterplay, Frames, and Debt into one unforgettable ritual; looks incredible visually (cyan wireframe + translucent Echo sketching it); gives `ResumeBuildCommand` a cool counterplay loop without forcing worker babysitting when unharassed. | Slightly higher sim/entity state (`DraftingEchoHp` / targetable echo proxy or tethered sub-entity) and AI awareness (re-anchor stalled Drafts). |
| **U2 *(Leading Candidate B)*** — **Frame-Anchored Remote Drafting (Split Boundary)** | Inside any completed `frameRadius`, a Draughtsman can **begin and complete drafting remotely** (no walk required, autonomous build inside the Frame); **outside** a Frame (proxies, forward expansions), the Draughtsman must walk there and **stay physically anchored** on-site until finished (like Earthans) — unless finished immediately via `AdvanceCommand`! | Zero new Echo entity needed; razor-sharp tactical identity around expanding your `frameRadius`; effortless in-base macro vs high-risk out-of-frame proxies; very clean for `EconomyBot` & replays. | Less visual Duality spectacle inside the base than U1; remote instant-start placement needs clear cast-range/sightline rules so players cannot proxy-block enemy bases across fog. |
| **U3** — Speculative Zero-Upfront Blueprint | Place low-HP Blueprint ghosts at 0 cost; pay full cost when Actualizing (or via `AdvanceCommand`). | Very thematic "possibility vs actuality." | Severe balance/griefing risks (spamming free ghosts to wall ramps or block expansions), complex cancellation/refund edge cases, hard for AI to exploit fairly. |

#### C. Phase 0 External Evaluation Protocol (DeepSeek Consultation & ADR Selection)

Before locking the final combination in Phase 1, run a **structured Phase 0 Design Evaluation** soliciting an independent architectural & balance opinion from **DeepSeek** (alongside maintainer review), using a fixed prompt & scoring rubric and recording the verdict in **`docs/design/ADR-asymmetric-construction.md`**:

1. **Evaluation Packet Given to DeepSeek:**
   - Exact current build code summary (`ApplyBuild`, `UpdateBuild`, `ApplyResumeBuild`, `UpdateBuildings`, `ApplyAdvance`, `ApplyWarpIn`, `BuildingDefinition`, `MatchBuilding`), `docs/20-factions.md`, `docs/55-economy.md`, and the Option Matrix above (`E1–E3`, `C1–C3`, `R1–R3`, `U1–U3`).
2. **Targeted Decision Questions for DeepSeek:**
   - **Choir `C1` (Forager Mutation) vs `C2` (Canopy Seed Planting):** Given Vibecraft's current Seed Charge economy and `EconomyBot` architecture, is the full SC2 worker-consumption trade-off (`C1`) worth the Loam-cost retuning, or does `C2` deliver better 4-race balance and onboarding?
   - **Unwritten `U1` (Echo-Drafting) vs `U2` (Frame-Anchored Remote Drafting):** Which produces cleaner counterplay, clearer visual readability at 30 Hz, and fewer AI/replay edge cases while still feeling truly distinct from Rorgh's `R1` Procession Warp-In?
   - **Earthans `E1` cooperative scaling curve** (`1.0 / 1.5 / 1.85 / 2.0` cap) & **Rorgh `R1` power-loss stall vs cancel rules** (including whether `CancelBuildCommand` with 75% refund should ship alongside asymmetric construction for all four races).
   - **Edge-case stress check:** Hearthtap (`Lumen` extractor) placement rules per race, `AdvanceCommand` interaction with stalled Rorgh/Unwritten buildings, and `CampaignBot` / `EconomyBot` adaptation complexity.
3. **Weighted Selection Rubric (100 pts):** Macro Identity & Fantasy (25), Counterplay & Readability (20), Synergy with Existing Racial Mechanics (15), Balance & 16-Pairing Stability (15), Sim/AI/Net Implementation Cleanliness (15), Campaign Mission `01` Teaching Clarity (10).
4. **Provisional Default Pending DeepSeek Review:** **`E1` (Earthans Cooperative On-Site Craft) + `C1` (Choir Forager Root-Mutation on Canopy) + `R1` (Rorgh Procession Warp-In in Relay Lattice) + `U1` (Unwritten Echo-Drafting; `U2` as lower-complexity fallback)**, plus a universal `CancelBuildCommand` (75% Loam/Lumen refund; frees/restores Choir Forager if canceled before completion).

#### D. Data-Driven Simulation, AI, Client & Editor Integration

To keep `/sim` clean, engine-independent, moddable, and Story Studio–compatible, **do not hardcode race `if/else` ladders** across `ApplyBuild` / `UpdateBuild`. Instead, encode construction behavior cleanly in `data/match/poc_match.json` → `BuildingDefinition` (`MatchDefinitions.cs`):

```csharp
public enum ConstructionMode
{
    WorkerChannel,   // Earthans (E1): worker(s) stay on site; diminishing multi-worker assist; ResumeBuildCommand supported
    WorkerMutate,    // Choir (C1): worker consumed on arrival; autonomous growth in UpdateBuildings(); optional Canopy prerequisite
    CanopySeed,      // Choir (C2 fallback): short channel then autonomous growth on Canopy
    AutonomousWarp,  // Rorgh (R1): short initiation then autonomous warp-in; requires & stalls without processionRadius power
    EchoDraft,       // Unwritten (U1): short sketch spawns targetable Drafting Echo; autonomous draft (+Frame bonus); kill Echo to stall; ResumeBuildCommand re-anchors
    FrameRemote      // Unwritten (U2 fallback): remote autonomous inside frameRadius; worker-channeled outside
}
```

Additional data fields on `BuildingDefinition`: `ConstructionMode`, `RequiresCanopy` (`bool`), `RequiresProcessionPower` (`bool`), `FrameSpeedBonusPercent` (`int`), `InitChannelTicks` (`int`), `AllowMultiWorkerAssist` (`bool`), `DraftingEchoMaxHp` (`int`).

**Integration touchpoints across the codebase:**

- **`/sim` (`MatchSimulation.Commands.cs`, `MatchSimulation.Orders.cs`, `MatchEntities.cs`):**
  - `ApplyBuild` enforces `RequiresCanopy` / `RequiresProcessionPower` placement predicates (returning crisp rejection reasons `"requires living canopy"` / `"requires procession power"`), handles `WorkerMutate` worker consumption on arrival (not at command issue, so the Forager still walks to the site!), and handles `InitChannelTicks` before releasing Pilgrims/Draughtsmen back to gathering or idle.
  - `UpdateBuildings()` advances autonomous progress (`WorkerMutate`, `CanopySeed`, powered `AutonomousWarp`, active `EchoDraft`), proportionally scaling HP (and Rorgh shields once warp completes), emitting deterministic completion/stall events.
  - `ApplyResumeBuild` permits `WorkerChannel` (Earthans) and stalled `EchoDraft` (Unwritten re-anchoring), while cleanly rejecting `WorkerMutate` / `AutonomousWarp` (`"construction is autonomous"`).
  - Add `CancelBuildCommand` (75% resource refund, restores Choir Forager on cancel if `WorkerMutate`, frees bound Lumen Hearthtap node cleanly, included in `ReplayCommandCodec`).
  - `AdvanceCommand` (Unwritten) continues to snap any in-progress `EchoDraft` / `FrameRemote` building to 100% instantly on 25% Debt (and clears any active Drafting Echo cleanly).
- **`/ai` (`EconomyBot.cs`, `CampaignBot.cs`):**
  - Query `RequiresCanopy` / `RequiresProcessionPower` placement rings via `BotObservationAdapter` (Choir places non-HQ/non-tap buildings inside Canopy; Rorgh places Relay first and keeps production/tech inside `processionRadius`; Unwritten prioritizes `frameRadius` coverage and re-anchors stalled `EchoDraft` sites; Choir accounts for consumed Foragers in worker-target replenishment).
- **Client (`WorldView3D.cs`, `BattleHudView.cs`, `Main.cs`):**
  - Distinct in-progress visual states in `WorldView3D`: Earthan lacquer scaffolding + Artisan sparks; Choir pulsing bioluminescent root-pod on Canopy; Rorgh translucent golden Procession warp-in silhouette + power-field placement grid overlay; Unwritten cyan wireframe blueprint + translucent Drafting Echo silhouette (with clickable Echo target if enemy!).
  - Placement ghost preview renders Canopy/Procession/Frame validity tinting and clear tooltip feedback.
- **Campaign Mission `01`, Story Studio & Map Validator:**
  - Each race's **Mission `01`** explicitly showcases its construction ritual via `produce_entity` objectives and reactive flipbook barks (e.g., *Earthans 01*: assign two Artisans to rush a Drill Hall under fire; *Choir 01*: root a Brood Grove on the first Hearthroot's Living Canopy; *Rorgh 01*: drop a Relay to power forward Procession warp-ins; *Unwritten 01*: let a Drafting Echo finish a Drafting Hall while your Draughtsman keeps mining, then `Advance` a crucial structure under pressure).
  - `MapValidator` warns if a mission's roster allowlist enables a `RequiresCanopy` or `RequiresProcessionPower` building without allowing or pre-placing a Canopy/Relay source, or if a pre-placed incomplete building in a story map lacks required power/Canopy.
  - **Balance Gate:** after implementing the selected ADR modes, run the full 16-pairing 1v1 AI matrix (`scripts/run_pairing_matrix.sh`), FFA9/1v8 soak, and campaign playtests, tuning Choir/Rorgh/Unwritten build times or Loam costs as needed before freezing Phase 1.

---

## 5. Client Presentation, Camera & Soundscape System

### 5.1 Dual camera rigs, PoV self-exclusion & rig-derived anchors

| Rig | Purpose | Implementation |
|---|---|---|
| **Tactical camera** | Existing orthographic isometric gameplay camera | Existing `Camera3D` ortho + `UpdateCamera(cellSize, center)`; preserves exact feel and inputs outside cinematic/Witness mode. |
| **Cinematic / PoV camera** | Scripted perspective shots, spline rails, over-shoulder, unit PoV, and player **Witness Mode** | New `CameraDirector` (`client/Vibecraft.Client/CameraDirector.cs` + `Main.Cinematic.cs`) owning a second `Camera3D` (`ProjectionType.Perspective`, FOV 28–75, near 0.08, far ~220) enabled during active shots or Witness Mode. |

`WorldView3D` enhancements:

- **Capture/Restore:** `CapturePlayerCameraState()` / `RestorePlayerCameraState()` (center, cellSize, yaw, active rig) guaranteed on shot end, skip, match end, or Witness exit.
- **Projection & overlay gating:** when the perspective camera is active, bypass the orthographic affine `WorldToScreen` cache (suppressing standard healthbars/selection circles during locked cinematics, or projecting minimal HUD markers via `Camera3D.UnprojectPosition` in unlocked Witness Mode).
- **Rig-derived unit poses (`TryGetUnitPose` / `TryGetTaggedUnitPose`):** computes world position, smoothed facing yaw, terrain height (`TerrainHeightAtPosition`), flight altitude for air units, and **rig-derived `Head` anchor height** using `manifest.bounds.size.y * modelScale * eyeHeightRatio` (default `0.82`) plus `forwardOffset` — ensuring an Artisan, a Wolfpack, a Mammoth, and a Dragon Junk all produce accurate, non-floating eye heights without hand-guessing world meters!
- **MultiMesh PoV self-exclusion (critical fix):** during `unitPov`, `WorldView3D` / `ModelBatch` excludes the camera-host unit's instance from rendering (or scales its instance transform to zero for that frame) so its own helmet/hat/head geometry never clips the near plane! Restored immediately when exiting `unitPov` or cutting to `overShoulder`.
- **Safe terrain/cliff/water collision & death fallback:** ray/height-field clamp keeps the camera ≥0.25 units above terrain/cliffs/water surface; if the tracked unit dies or despawns mid-shot, `CameraDirector` holds the last valid pose for a short beat (`20` ticks), cuts to `fallbackShotId` if authored (or smoothly pulls back to an establishing angle), and never throws.
- **Atmosphere & Quiet shaders (`WorldShaders.cs`):** expose runtime shader uniforms (`u_quiet_intensity`, `u_tint_override`, `u_fog_override`, `u_quiet_zone_centers[]`) driven smoothly by `StoryDirector`'s `set_atmosphere` and `quietZones[]` so Quiet breaches visibly desaturate/warp/flicker tiles at the boundary and biome lighting shifts dramatically during climax beats!
- **Fog override:** shots with `ignoreFog: true` temporarily override client fog rendering cleanly and restore previous visibility state on exit.

### 5.2 Shot grammar v2, spline rails & player “Witness Mode”

Shot evaluation is driven by deterministic `StoryTick` progress (`shotStartTick`, `durationTicks`) plus render-frame interpolation for butter-smooth 60+ FPS motion.

Supported shot modes:

- **`tacticalFocus`** — orthographic glide/zoom/rotate to a point/area/unit without breaking tactical visual language.
- **`establishing`** — perspective wide/high vista with eased push-in or gentle pan.
- **`orbit`** — perspective orbital sweep around a unit, prop, or landmark.
- **`dolly`** — single eased point-to-point camera move looking at a target.
- **`spline`** *(new)* — Catmull-Rom smooth multi-keyframe camera rail (`keyframes[]` with position, lookAt, FOV, roll) for sweeping flyovers of Ashfall Landing, Platform Theta, or the Long Garden!
- **`overShoulder`** — spring-damped perspective camera trailing behind/above a unit (`offset`, distance, height), tracking heading and movement smoothly.
- **`unitPov`** — first-person camera anchored to the unit's rig-derived `Head` eye height with MultiMesh self-exclusion, looking along unit facing or locked onto a `lookAt` target (with optional subtle walk-bob scaled by accessibility settings).
- **`fixed`** — static authored framing for dramatic reveals, landmarks, or dialogue two-shots.

Every shot supports: `blendTicks` (`0` = crisp hard cut, `>0` = eased pose cross-blend), `ease` (`linear | easeInOut | cubic`), `follow`, `shake`, `ignoreFog`, `letterbox`, `suppressHud`, `pipInset` (optional live corner Picture-in-Picture viewport so dramatic moments or hero PoV can play alongside uninterrupted tactical play!), and `fallbackShotId`.

**Player-Accessible “Witness Mode” (Replays, Spectator & Live Battle Bonus):**

- Because `CameraDirector` + MultiMesh self-exclusion already work for *any* unit in `MatchSimulation`, players get an optional **Witness Mode** hotkey (e.g., `Ctrl+V` / HUD camera button) when a single unit is selected in **Replays**, **Spectator Mode**, or **Single-Player Battle / Campaign**:
  - Cycles `Tactical Ortho → Over-Shoulder Follow → Unit PoV (First-Person Witness) → Tactical Ortho`.
  - In Replays & Spectator, lets players ride shotgun inside a Banner Guard charge, soar on a Sky Kite, or stalk through shallow water as a Scythe Mantis — turning Vibecraft's camera engine into a showcase feature across the *entire* game!
  - In live gameplay, Witness Mode never blocks pressing `Esc` or issuing commands (tactical camera snaps back instantly on edge-pan, minimap click, or `Esc`).

**Input, skip & accessibility (`Main.Cinematic.cs`):**

- Input-locked sequences disable tactical orders/selection/minimap clicks while keeping `Space`/`Enter` (advance), `Esc`/Skip button (`SkipStorySequenceCommand` with logic-safe fast-forward commit), choice hotkeys `1–4`, and Pause/Menu/Chat responsive.
- Accessibility settings: `ReduceMotion` (converts orbit/spline/handheld bob into crisp steady cuts/fades), `CameraShakeScale` (`0%–100%`), `DialogueSpeed` (typewriter / instant / auto-advance), `SubtitlesSize` (75–150% UI scale + high-contrast backing), `LetterboxEnabled`, `AllowPipInset`.

### 5.3 Story presentation overlay & animated flipbook comms

New `client/Vibecraft.Client/UI/StoryOverlayView.cs` (z-index above HUD, cleanly coordinating HUD suppression in `UpdateScreenViews`):

- **Letterbox bars & fades:** smooth animated top/bottom cinema bars, black/white/Quiet-indigo fade overlays, subtle vignette during perspective shots.
- **Upgraded Dialogue Card + Animated Portraits:**
  - *Canonical Characters (13):* 112–128px high-res portrait from `portraits/characters/` framed in a race-accented Hearthline comms bezel with subtle transmission scanline/speaking-pulse shader.
  - *Field Units & Buildings (80 existing assets!):* automatically plays the **24fps 192-frame animated headshot flipbook atlas** (`portraits/videos/...`) inside the comms frame! Suddenly a Banner Guard captain, Augur scout, Chanter pilot, or Mammoth matriarch reports live from the front with SC2-grade animated portraits at **zero new asset cost**.
  - Shows speaker nameplate, role subtitle, wrapped text, queue badge (`1/3`), Continue / Choice buttons (`1–4`), and explicit Skip hint.
- **Reactive Bark Toast:** compact, non-blocking upper-right/side transmission card with animated flipbook/portrait for mid-combat field chatter that never obscures command cards or minimap.
- **Boss Phase Bar & Hero Status Strip:** top-center segmented boss HP bar with phase markers (`75% / 50% / 25%`) when a `storyRole: "boss"` unit is revealed, and clickable left-rail hero portraits showing HP/status/bleedout timer.
- **Milestone Toasts & Roster Unlock Fanfare:** “New Objective”, “Bonus Objective Complete”, “Ledger Choice Recorded”, **“New Unit Unlocked”** card (showing icon + role + hotkey tip), and mission title card overlay on opening establishing shot.
- **Interactive Story Log & Hinge Chronicle (`F7` in solo & co-op):** scrollable transcript of all dialogue, choices, and barks with speaker portrait thumbnails, filter by speaker/type, and clickable **"Focus Location"** markers showing where each beat happened.

### 5.4 Dynamic Music & Soundscape Director

Extend `AudioService.cs` with a deterministic, event-driven **Soundscape Director** built on the 7 existing loopable music/ambient tracks + 26 SFX WAVs:

- **Mood State Machine:** `StoryDirector` emits `MusicMoodChanged(calm | tension | battle | cinematic | quiet | victory)` (either explicitly via sequence steps/triggers or via automatic combat-intensity heuristic when not overridden), crossfading cleanly over 1.5–2.5s between `ambient_hearthline`, `ambient_margin`, `ambient_ember`, `campaign_theme`, `battle_theme`, and `victory_theme`.
- **Dialogue Ducking:** smoothly ducks music volume by `-6 dB` while primary story dialogue is active, restoring cleanly after the line finishes.
- **Quiet Audio Cue:** when the camera enters or focuses a `quietZone`, subtly attenuates high frequencies / layers `ambient_margin` hush so the Quiet *sounds* eerie and unmistakable.

### 5.5 Campaign Hub, Command Decks & Hinge Chronicle UI

- **`CampaignHubView`:** fully data-driven graph layout (`Act`/`Order`/branch edges from manifest v2), displaying difficulty selector (Story/Standard/Veteran/Master), Mastery Commendation medals per mission, completion/outcome badges, roster preview + “New this mission”, **Custom Campaigns** switcher (The Margin Workshop), and a **Hinge Chronicle** tab comparing the 4 perspectives of Ashfall Landing, Platform Theta, the Understory Cull, and the Forced Welcomes.
- **`CommandDeckView` (Release C — between-mission intermission):** uses existing race `keyart_bg_*` backdrop + clickable cast portrait buttons for optional choice-reactive conversations + **Register Doctrine** armory selector (with live `CodexModelPreview` 3D unit showcase) + **Launch Next Mission** CTA. Players can jump straight to the next mission in 1 click or stay to talk and tune doctrines.
- **`CodexView`:** dynamically records Ledger choices, Hinge Event side-by-side transcripts, “Unlocked in Mission X” badges, and custom campaign lore entries.

---

## 6. Map Editor Narrative Authoring Suite — “Story Studio”

### 6.1 Design constraints from current editor

- UI is a hardcoded 1280×720 overlay; `MapEditorView.RefreshLeftDock` rebuilds widgets on each refresh; text fields commit on submit/focus-exit; transient state must live in `MapEditorView`/`Main.MapEditor` fields; modal layer uses `BuildModalShell`; root passes mouse input to 3D viewport while panels consume input.
- `MapDocument.ToJson`/`FromScenario`/`ToScenario` and `MatchScenario` loaders must be extended together; `MapEditorChangeKind` and `EditorChangeForMcpTool` drive live refresh; `ShowOpenModal` has categorized tabs.
- Playtest currently constructs a bare skirmish (`_campaignState = null`); story playtest must attach story runtime/objectives from the document.

### 6.2 Viewport-first Story Studio workspace, Director's Mode & 3D Gizmos

Add a top-toolbar **STORY** button (next to VALIDATE/PLAYTEST) that switches into a **viewport-first Story Studio** workspace engineered specifically so `1280×720` never feels cramped:

- **Collapsible layout (viewport always ≥60% screen area):**
  - **Left Story Rail (220px, collapsible `[`):** *Mission*, *Objectives*, *Roster & Doctrines*, *Story Beats & Barks*, *Camera & Director*, *World & Quiet*, *Chapter Flow & Intermissions*.
  - **Center 3D Viewport:** remains live and unobstructed for 3D picking, gizmo dragging, and live cinematic/PoV preview.
  - **Right Context Inspector (240px, collapsible `]`):** edits the currently selected objective, sequence step, camera keyframe, actor directive, prop, Quiet zone, or validation issue.
  - **Bottom Timeline / Node Graph Drawer (collapsible `Tab`, 180px normal / expandable to 75% overlay):** toggles between **Multi-Track Sequence Timeline** (Dialogue, Choices, Camera Splines, Actor Choreography, Audio/Atmosphere, Objectives/World) and **Visual Narrative Node Graph** (wiring Triggers → Sequences → Outcomes → Next Missions with live highlight of unreachable branches or broken refs).

Detailed authoring pages:

1. **Mission Sheet:** mission id/title/act/group/order, Hinge Event link (`hingeEventId`), par time (`parTicks`), briefing, story recap, structured cast list (pick from canonical 13 characters, 80 animated unit/building flipbook speakers, or custom speaker with fallback), race/ally/enemy/alliedAi, 4-tier difficulty scaling curves, starting resources/forces, `failOnHeadquartersLoss`, outcomes (including `grantLedgerFlags` and `nextMission`), mastery criteria.
2. **Objectives (13 kinds):** visual builder for all 13 kinds (incl. `reach_area`, `protect_tagged_units`, `produce_entity`, `custom_counter`), 3D region/area drag handles, `requires[]` dependency picker, primary/bonus toggle, progress-bar label, validation of reachability and producer chains.
3. **Roster & Doctrines:** per-slot allowlist checklist (units/buildings/upgrades/addons) with race filter, “unrestricted” toggle, presets (“Act 0 Squad”, “Act I Base”, “Act II Tech”, “Full Roster”), diff view vs previous mission (“New this mission”), warnings for missing producer chains, pre-placed Hero/Boss Inspector (`displayName`, `storyRole`, `invulnerable`, `revivePolicy`, `bossPhases[]`, `facingDeg`), and campaign-only **Register Doctrine** definition editor (for custom campaigns).
4. **Story Beats, Branching & Reactive Barks:**
   - Sequence list with settings (`skippable`, `lockInput`, `holdSimulation`, `pauseAi`); multi-track timeline with playhead scrubbing (`StoryTick`), drag-to-retime steps, conditional badges (`ifVariable` / `ifCampaignFlag` / `ifDifficulty`), structured `choice` option editor (with live branch preview), and **Actor Choreography** rows (`unitFace`, `unitAnimate` with live preview of all 5 GLB clips, `unitMovePath` drawn directly on the 3D map, `transferOwnership`).
   - **Reactive Barks tab:** author non-blocking field radio lines bound to gameplay events (`first_unit_trained`, `hero_low_hp`, `objective_halfway`, `boss_spotted`, `quiet_surge`) with animated flipbook preview and cooldown/spacing rules.
5. **Camera Storyboard & “Director’s Mode” (Interactive Keyframe Recorder):**
   - Shot list (`tacticalFocus`, `establishing`, `orbit`, `dolly`, `spline`, `overShoulder`, `unitPov`, `fixed`) with 3D direct-manipulation gizmos: **camera frustum pyramids**, **Catmull-Rom spline control points**, **look-at target beams**, and **actor facing arrows** rendered directly in the 3D viewport!
   - **Director’s Mode (`F6`):** fly a free 3D perspective camera with `WASD` + right-mouse look, adjust FOV with wheel, click **`DROP KEYFRAME`** to record a spline point at the current playhead, or click **`SNAP TO UNIT HEAD (PoV)` / `SNAP TO SHOULDER`** on any pre-placed unit!
   - **Live Preview Controls:** **`PREVIEW SHOT`** (switches viewport into perspective camera + letterbox + MultiMesh PoV self-exclusion), **`SCRUB SPLINE`**, **`PREVIEW REDUCE-MOTION`** toggle (verify accessibility fallback in-editor!), and **`TEST DEATH FALLBACK`** button.
6. **World, Props & Quiet Painter:**
   - Place narrative landmarks/props (`props[]` from `WorldDressing` & manifest models: ark bulkheads, monoliths, shrines, beacons, wrecks) with 3D rotate/scale gizmos.
   - Paint & preview **`quietZones[]`** (radius, expansion preview, shader distortion preview) and live **Atmosphere / Lighting presets** (preview `set_atmosphere` biome/fog/Quiet shader blends immediately in the 3D viewport!).
7. **Chapter Flow & Intermissions:**
   - Visual campaign graph editor mirroring `CampaignHubView`: drag/wire mission nodes, outcome edges, Hinge Event cross-links, difficulty presets, **Command Deck Intermission** conversations (conditioned on Ledger flags), and **Curator's Trials** mutators.
   - One-click **`VALIDATE CAMPAIGN`** runs cycle detection, unreachable-branch audit, Ledger flag producer/consumer checks, roster reveal audit, and `.vccamp` export readiness.

Trigger tab upgrades (needed regardless):

- Complete typed field coverage in `BuildConditionCard`/`BuildTaskCard` for all existing v2 fields (`ResourceKind`, `Tag`, `ExcludeEchoes`, `OnlyIdle`, `Loam`/`Lumen`, `DurationTicks`, `PingKind`, `Radius`, `PostSpawnOrder`, `OrderTargetAreaId`/position, `KillMode`, `VariableOp`/`Value`, `EnabledValue`, `TargetPosition`) and all **8 new conditions + 20 new tasks**; catalog/speaker/shot/sequence/objective/flag dropdown pickers instead of raw text strings.
- Extended Trigger Flow Overlay showing Condition → Trigger → Sequence → Camera/Objective/Terrain-Mutation links.

### 6.3 Editor playtest, live telemetry debugger & regression export

- `StartEditorPlaytest` (plus **PLAY STORY**, **PLAY FROM BEAT**, and **PLAY AS DIFFICULTY**) launches a real story-aware `MatchSimulation` wired with `StoryDirector`, `ObjectiveTracker`, `DynamicWorldRuntime`, roster allowlists, optional test Ledger flags (`Simulate Ledger Flags` modal so authors can test alternate past choices!), and optional test Register Doctrines.
- **Playtest Telemetry & Scrubbing Controls:**
  - Speed selector (`0.25×` slow-mo for cinematography inspection, `1×`, `2×`, `4×`), pause/single-tick step, jump-to-sequence/beat, force-skip cutscene, toggle **Witness Mode** on any live unit.
  - **Live Story Debugger (`F3`):** displays `SimTick` vs `StoryTick`, active sequence/step, current camera shot + target pose, queued dialogue + bark cooldowns, all 13 objective trackers, story variables & simulated Ledger flags, active Quiet zones, trigger firing log, AI pause state, and unlocked roster.
  - **“Export Bug as Regression Replay”:** saves the current playtest session (scenario + seed + story commands) into a deterministic replay artifact for one-click automated testing.
- Return to Editor restores exact session, camera, and undo history.
- MCP `simulate_playtest` returns `storyEvents`, `dialogueTranscript`, `barkLog`, `objectives`, `masteryStatus`, `activeSequences`, `cameraShots`, `choreographyLog`, `terrainMutations`, `quietZoneStates`, `inputLockWindows`, `rosterUnlocks`, `variables`, `ledgerWrites`, `triggerEvents`, `outcome`, `determinismHash`, and supports synthetic story commands (`advance_story`, `skip_sequence`, `choose_option`), simulated initial `ledgerFlags`, `difficulty`, and `doctrines`.

### 6.4 Validation rules for story maps (`MapValidator`)

Extend validation with clear Error/Warning codes + clickable 3D `FocusPoint`s:

- **Story schema:** valid mission id/race/group/outcome/hingeEvent references; ≥1 primary objective; `requires` acyclic; unique objective/shot/sequence/bark/prop/quietZone/cast ids; `nextMission` targets exist; cast speakers resolve to character portrait, animated flipbook, or explicit fallback; subtitle length warnings (>220 chars); unknown audio/VFX/prop id errors.
- **References & Choreography:** all objective regions on-map; `custom_counter` references a variable modified by at least one trigger/sequence; boss/hero/unit ids exist and match race (or `quiet_anomaly` role); camera shot targets exist (unit/tag/area/prop/point), `unitPov`/`overShoulder` resolve to valid unit/tag, `spline` has ≥2 keyframes; choreography targets exist; `modify_terrain` areas stay inside bounds and do not trap required workers without fallback; `set_campaign_flag` names match manifest Ledger declarations.
- **Story maps without economy:** relax `MatchScenario`/validator rules: allow zero `nodes` and optional `starts` when a v3 story map declares all slots `spawnDefaultHeadquarters=false` and has pre-placed units + objectives (if `starts` is omitted, camera defaults to the first hero/player unit centroid); allow pre-placed entity `ownerSlot` without a `StartLocation` when configured in `players`; keep 8/2 or 12/3 base rules whenever `baseSites`/economy exist; keep competitive symmetry checks strictly untouched (`layout: competitive | pve_4p` only) and **error** if campaign-only doctrines/story modifiers appear on competitive maps.
- **Roster & Skip Safety:** warn if an allowed unit lacks its producing building/upgrade chain; warn if a sequence uses `lockInput: true` with `skippable: false` exceeding 150 ticks (anti-softlock guardrail); verify skip fast-forward commits state cleanly without dangling `pauseAi` or `inputLock`.
- **Manifest/flow & Continuity:** cycle detection, unreachable missions/outcomes, missing fallback outcome, orphaned Ledger flags (written but never read, or read but never written), broken Hinge Event cross-links, invalid `.vccamp` assets.

### 6.5 The Margin Workshop — Custom Campaigns, Localization & Safe Packs

Elevate custom campaigns into a full community sharing standard (**The Margin Workshop**):

- **`.vccamp` Bundle Format (pure BCL `System.IO.Compression` ZIP):**
  - `campaign.json` (manifest v2: title, author, version, description, cover keyart/thumbnail, missions, intermissions, doctrines, trials, hinge links)
  - `maps/*.vcmap.json` (v3 maps)
  - `codex/*.json` (optional custom lore/character Codex entries)
  - `strings/<locale>.json` (optional localization string tables keyed by stable mission/step/choice IDs — e.g., `en`, `es`, `pt`, `zh`, `ja` — future-proofing full multi-language campaigns!)
  - `portraits/*.png` (optional custom speaker portraits — strictly sandbox-validated on import: PNG magic header check, max 512×512 dimensions, max 512 KiB/file, max pack size 25 MiB, normalized relative paths rejecting `..` traversal, zero executable code).
- **In-Game Browser & Story Studio Export:**
  - Story Studio **Chapter Flow → Export `.vccamp` Pack** validates the entire campaign, computes pack checksums, and writes a shareable `.vccamp` archive (plus optional dev export straight to repo `data/` when `--dev-write` is enabled).
  - Campaign Hub includes a **Custom Campaigns (Margin Workshop)** tab with one-click import from `.vccamp`, pack validation summary, difficulty/mastery tracking (isolated per custom campaign ID so built-in progress is never polluted), and instant launch.
- Modding docs (`docs/MODDING.md`, `docs/MAP_EDITOR.md`) updated with complete v3 schema, Director's Mode camera/PoV guide, actor choreography cookbook, `.vccamp` pack spec, localization guide, and MCP Story Architect workflows.

### 6.6 AI-Native MCP Server — “Story Architect” Tools & Live Visual Review

Keep all existing 33 MCP tools working and add **two tiers** of narrative MCP tools:

**Tier 1 — Complete Narrative Authoring Parity (CRUD + Live Bridge)**
- `get_story` / `set_mission_story` (metadata, briefing, recap, cast, outcomes, difficulty scaling, mastery, Hinge link)
- `set_player_roster` / `get_player_roster`
- `upsert_objective` / `remove_objective` / `list_objectives` (all 13 kinds)
- `upsert_camera_shot` / `remove_camera_shot` / `list_camera_shots` (including spline keyframes & PoV ratios)
- `upsert_story_sequence` / `remove_story_sequence` / `list_story_sequences` (steps, conditions, structured choices, actor choreography)
- `upsert_story_bark` / `remove_story_bark` / `list_story_barks`
- `upsert_narrative_prop` / `remove_narrative_prop` / `upsert_quiet_zone` / `remove_quiet_zone`
- `upsert_campaign_manifest` / `upsert_intermission` / `upsert_doctrine` / `validate_campaign` / `export_campaign_pack` / `import_campaign_pack`
- Extended `upsert_trigger`, `get_map_summary`, `validate_map`, `simulate_playtest`, `place_unit` (hero/boss/facing/revive), `configure_players` (roster).
- Live bridge `editor/control` actions: `preview_camera_shot`, `preview_unit_pov`, `play_selected_sequence`, `scrub_sequence_tick`, `stop_preview`, `preview_atmosphere`, plus existing `focus_camera`/playtest.

**Tier 2 — AI-Native “Story Architect” Diagnostic & Visual-Review Superpowers**
- **`capture_shot_preview`** *(via live Godot bridge)*: frames any authored `cameraShot` (including `unitPov`, `overShoulder`, or any `t` along a `spline`) in the real 3D viewport, renders a crisp PNG snapshot to a scratch path, and returns the path + camera clipping/visibility diagnostics! Enables AI co-authors and CI visual reviews to *literally see* every PoV shot and catch clipped rocks or bad framing before shipping.
- **`simulate_branch_matrix`**: runs deterministic headless simulations across combinations of story choices, difficulty tiers, and Ledger flags, verifying that *every* declared branch outcome and bonus objective is actually reachable with 0 invalid commands.
- **`analyze_mission_pacing`**: analyzes a full simulated playthrough and outputs a structured pacing dossier — dialogue cadence (lines/min), combat engagement intensity curve over time, downtime gaps, roster unit usage distribution, objective completion timestamps vs `parTicks`, and bark frequency — flagging dead zones or dialogue pile-ups automatically!
- **`audit_campaign_continuity`**: scans an entire campaign manifest + all v3 maps to verify Roster Reveal order, Hinge Event shared landmark consistency, Ledger flag producer→consumer coverage, portrait/flipbook/audio existence, and unique map/region coordinates.
- **`generate_storyboard_report`**: exports a complete reviewable Markdown dossier (beat sheet, dialogue script, shot list with optional captured frames, objective tree, roster delta) for any mission or full campaign.

Live bridge `EditorChangeForMcpTool` maps every new tool to granular change kinds (`Story`, `Objectives`, `Camera`, `Sequences`, `Barks`, `Props`, `QuietZones`, `Roster`, `Manifest`) so the 3D viewport, gizmos, timeline, and validation refresh live. Update `McpToolRegistry` definitions, resources, prompts, and tests intentionally.

---

## 7. Content Pipeline & Authoring Workflow

### 7.1 Replace template-generated solo content with authored source + automated telemetry audits

- Current `tools/generate_campaign_data.py` synthesizes 23 missions from shared helper templates and 5 elevation templates with fixed centers/dialogue lines. **Do not extend that template generator for Release A story content.** Instead:
  - Author each mission's layout, props, Quiet zones, objectives, sequences, barks, camera splines/PoV shots, choreography, and roster in **Story Studio** (or paired with MCP Story Architect tools) and commit the canonical v3 `.vcmap.json` files.
  - Build a deterministic Python compiler & verifier **`tools/build_campaign_content.py`** that: assembles/validates `poc_campaign.json` (manifest v2) from authored mission story blocks + intermissions/doctrines/hinge links, validates 8/2 or 12/3 base pads via `base_layout.py` whenever economy exists, canonicalizes v3 JSON formatting (idempotent), runs cross-mission continuity checks, and optionally emits storyboard dossiers for human review.
  - Keep `generate_coop_campaign.py` working for co-op and upgrade it to emit v3 story/camera/choreography blocks while preserving all 10 chapter IDs and invariants.
- **Authoring & Verification Loop per Mission:**
  1. Lock beat sheet + Hinge anchors + roster delta + Ledger flags in `docs/30-story.md`.
  2. Build terrain, elevation, landmarks (`props[]`), Quiet zones, pre-placed heroes/forces, objectives, roster allowlist, reactive barks, choreographed sequences, and Director's Mode camera splines/PoV shots in **Story Studio**.
  3. Run `MapValidator` + `capture_shot_preview` (visual check of every shot/PoV) + `simulate_branch_matrix` (all outcomes reachable across Story/Standard/Veteran/Master) + `analyze_mission_pacing` (confirm steady dialogue/combat rhythm).
  4. Run `CampaignPlaytestRunner` with restricted bot; confirm victory, 0 invalid commands, branch outcomes exercised, deterministic hash recorded.
  5. Narrative/UX/framing review against §3.1 + §3.9; update golden snapshot/tests intentionally.
- **Automated Content Audits:**
  - **Roster Reveal Audit:** asserts every catalog unit/building/upgrade/addon is revealed ≤ mission `06`/Finale; no mission allows a unit before its narrative reveal; Act 0 `00` ≤ 2 trainable unit types & no base HQ; branch specialties distinct; `06`/Finale full roster.
  - **Canon & Continuity Audit:** asserts Act 0 prologues use pre-Summons enemies (no premature cross-faction clashes before the Summons), Hinge Event landmarks exist in all linked perspectives, every Ledger flag has both a writer and a reader, and every speaker maps to a valid character portrait or animated flipbook.

---

## 8. Phased Implementation Roadmap

Structured so **Release A ships cleanly with zero feature bloat blocking it**, while Phases 1–3 lay down forward-compatible v3 foundations that unlock Releases B and C without rework.

### Phase 0 — Research, Critical Audit & Design Lock (~1 week)

**Tasks**
- Freeze this extended plan and align `docs/30-story.md` (including fixed Act 0 pre-Summons threats and the Hinge-Event Consistency Matrix).
- **Run the Asymmetric Construction Option Evaluation & DeepSeek Consultation (§4.7.C):** evaluate `E1–E3`, `C1–C3`, `R1–R3`, and `U1–U3` with DeepSeek + maintainer review, and freeze the final per-race `ConstructionMode` selection + `CancelBuildCommand` rules in `docs/design/ADR-asymmetric-construction.md`.
- Write concrete schema RFCs: Map Format v3 (story, 13 objectives, spline/PoV camera shots, conditional sequences, actor choreography, barks, props, Quiet zones, roster), Campaign Manifest v2 (graph, difficulties, doctrines, intermissions, hinge links, trials), Dual-Clock `StoryDirector` (`SimTick`/`StoryTick`) & Skip Fast-Forward spec, Progress Schema v2 (Hearthline Ledger + Mastery), and `.vccamp` pack security spec.
- Lock beat sheets, Ledger flags, Hinge anchors, Mission `01` construction-ritual beats, and roster unlock schedules for all 36 Release A + 8 Release B missions.
- Record baseline: `./test.sh`, `./smoke.sh`, golden snapshot, noting untouched working-tree edits.

**Exit gate:** approved RFCs, `ADR-asymmetric-construction.md`, & storyline; baseline green; zero unintended hash/test changes.

### Phase 1 — Sim, Asymmetric Construction, Dual-Clock StoryDirector & Living-World Foundations (~3 weeks)

**Tasks**
- **Implement Asymmetric Four-Race Construction per `ADR-asymmetric-construction.md` (§4.7.D):** add data-driven `ConstructionMode` + placement/power/canopy/echo fields to `poc_match.json`, `BuildingDefinition`, `MatchCatalog`, `MatchBuilding`, `ApplyBuild`, `ApplyResumeBuild`, `UpdateBuild`, `UpdateBuildings`, and `CancelBuildCommand` (incl. `ReplayCommandCodec`); update `EconomyBot`/`CampaignBot` for Canopy/Procession/Frame placement, worker-mutation replenishment, and stalled-Draft re-anchoring; run `scripts/run_pairing_matrix.sh` 16-pairing balance verification & retune if needed.
- Implement Map Format v3 models/serializers/round-trip in `MatchScenario.cs` and `MapDocument.cs` (retaining v1/v2 compatibility and fixing unknown-field drops).
- Implement `StoryDirector` (dual clock `SimTick`/`StoryTick`, conditional steps, structured choices, FIFO dialogue queue + non-blocking bark lane, logic-safe skip fast-forward commit, actor choreography overrides, hero revive policies, boss phase tracking), shared `ObjectiveTracker` (all 13 kinds + mastery tracking + `CampaignMissionState` adapter), `DynamicWorldRuntime` (`modify_terrain` + pathing rebuild + `quietZones[]`), and `CampaignDoctrineModifierSet`.
- Implement deterministic story commands (`AdvanceStoryCommand`, `SkipStorySequenceCommand`, `ChooseStoryOptionCommand`), conditional `DeterminismHash`, `ReplayCommandCodec` + `SaveGameService` support (including Ledger/Doctrine replay header).
- Implement roster allowlist enforcement + difficulty scaling in `MatchSimulation`; upgrade `EconomyBot`/`CampaignBot` for allowlists, difficulty tiers, `set_ai_paused`, and no-economy **squad-mode**.
- Extend `MapTriggerRuntime` with the 8 new conditions and 20 new tasks; extend `MapValidator` for v3 rules, no-economy story maps, skip-safety guardrails, Canopy/Relay roster-chain checks, and competitive doctrine isolation; upgrade `CampaignProgressStore` to v2 with v1 migration.
- Full test suite: `AsymmetricConstructionTests` (all 4 modes, Canopy/Procession power stall, Drafting Echo kill/re-anchor, `CancelBuildCommand` refunds, `AdvanceCommand` interaction, AI 16-pairing sanity), `MapFormatV3StoryTests`, `StoryDirectorTests`, `DynamicWorldTests`, `ObjectiveTrackerTests`, `RosterAndDoctrineTests`, `MapTriggerStoryTests`, `ProgressMigrationTests`, save/replay/co-op determinism tests, and v2 compatibility tests.

**Exit gate:** all tests + 16-pairing AI matrix green; existing 31 missions run through adapter cleanly; synthetic v3 story map passes choreographed cutscene, `holdSimulation` dual-clock, dynamic bridge collapse + Quiet zone, skip fast-forward, mid-shot save/load, replay verify, and two-peer co-op sync.

### Phase 2 — Client Presentation, Camera/PoV, Flipbook Comms & Soundscape (~2–3 weeks)

**Tasks**
- Implement `CameraDirector` + second perspective `Camera3D` in `WorldView3D`: all 8 shot modes (incl. `spline` Catmull-Rom rails, `overShoulder`, `unitPov`), rig-derived `Head` anchor ratios, **MultiMesh PoV self-exclusion**, terrain/cliff clamp, death/missing-target fallback, fog override, optional PiP inset, and exact player camera capture/restore.
- Implement **Witness Mode** (`Ctrl+V`) in Replays, Spectator, and optional live gameplay camera toggle.
- Wire runtime atmosphere/Quiet shader uniforms in `WorldShaders.cs`, narrative landmark rendering in `WorldDressing.cs` / `WorldView3D.cs`, and **per-race construction visual states** (Earthan scaffolding, Choir pulsing Canopy root-pod, Rorgh golden Procession warp-in + power-grid placement overlay, Unwritten cyan wireframe blueprint + Drafting Echo silhouette + Frame bonus indicator).
- Implement `Main.Cinematic.cs` (input gating, skip/advance/choice routing, accessibility: `ReduceMotion`, `CameraShakeScale`, subtitle scaling/contrast).
- Implement `StoryOverlayView.cs` (letterbox, fades, character portrait comms with transmission bezel, **80 existing 24fps animated headshot flipbook atlases** for field comms/barks, structured choice cards, boss phase bar, hero strip, milestone & roster-unlock fanfares, interactive solo+co-op `F7` story log with jump-to-location).
- Implement Dynamic Music & Soundscape Director in `AudioService.cs` (mood crossfades, dialogue ducking, Quiet audio cue).
- Update `BattleHudView` for roster gating; add `--verify-cinematic`, `--verify-story`, `--verify-witness` headless selftests and smoke cases.

**Exit gate:** synthetic v3 mission plays full spline + unit PoV (zero self-clipping) + actor choreography + animated flipbook field barks + boss bar + Quiet visual distortion + dynamic music + skip/restore + mid-shot F5/F9 + replay seek + Witness Mode cleanly across 75–150% UI scales and high contrast.

### Phase 3 — Viewport-First Story Studio, Director's Mode & AI-Native MCP (~3 weeks)

**Tasks**
- Extend `MapEditorSession`/`MapDocument` with full stroke/command undo/redo for all v3 story, objective, roster, choreography, bark, camera spline/shot, prop, Quiet zone, and manifest edits.
- Build viewport-first collapsible **Story Studio** in `MapEditorView.cs` + `Main.MapEditor.cs`: all 7 Story Rail pages, multi-track timeline + **Visual Narrative Node Graph** drawer, **3D direct-manipulation gizmos** (frustum, spline handles, facing arrows, waypoints, Quiet rings), **Director’s Mode** free-cam keyframe recorder & unit Head/Shoulder snap, live atmosphere/Quiet preview, complete typed trigger condition/task editors, and live `F3` telemetry playtest debugger (with simulated Ledger flags, speed scrubbing, and regression-replay export).
- Implement Tier 1 + Tier 2 MCP tools in `tools/Vibecraft.MapEditor.Mcp`: full CRUD parity + live bridge preview controls + **`capture_shot_preview`**, **`simulate_branch_matrix`**, **`analyze_mission_pacing`**, **`audit_campaign_continuity`**, **`generate_storyboard_report`**.
- Extend `--verify-editor` headless selftest to author a complete mini v3 mission (objectives, roster, spline + PoV shot, choreography, bark, Quiet zone, playtest, save/reload, MCP round-trip + bridge preview).

**Exit gate:** an author (or AI via MCP) can create, visually inspect via `capture_shot_preview`, branch-test via `simulate_branch_matrix`, validate, and playtest a full narrative mission entirely through Story Studio without touching raw JSON; all built-in v2 maps round-trip cleanly.

### Phase 4 — Release A “Voices” (36 Authored Solo Missions + Prologues + `finale.00`) (~3–4 weeks)

**Tasks**
- Author 4 canon-consistent Act 0 prologues (`*.00`, pre-Summons threats, 2-unit squad scale, no base) and `finale.00` (“The First Refusal”, Rorgh Finale with allied coalition).
- Re-author all 31 existing missions into bespoke v3 maps: varied sizes/biomes/layouts, unique objective/trigger coordinates, progressive rosters, ≥8 dialogue beats + reactive flipbook barks, choreographed camera/PoV sequences, landmarks & Quiet zones, meaningful bonus objectives, branch divergences, 4 difficulty tiers, and `parTicks` mastery targets.
- Update `CampaignHubView` (data-driven graph, difficulty selector, mastery badges, roster preview), `DataValidator` + golden snapshot, `docs/30-story.md`, `docs/MAP_EDITOR.md`, `CHANGELOG.md`, `README.md`.
- Run `CampaignPlaytestRunner` (36/36 victories, 0 invalid commands), `simulate_branch_matrix`, `analyze_mission_pacing`, Roster Reveal Audit, Canon/Continuity Audit, and visual framing audit across all 36 missions.

**Exit gate:** 36/36 solo missions verified across difficulties & branches; all automated audits/tests/smoke green; golden snapshot refreshed deliberately.

### Phase 5 — Release B “Branches” + Co-op v3 Upgrade + Hearthline Ledger (~2–3 weeks)

**Tasks**
- Author 8 new branch-deepening missions (`*.05a2` / `*.05b2`, including dynamic tidal crossing in `choir.05b2`, split heist in `unwritten.05b2`, council defense in `earthans.05a2`, spire assault in `rorgh.05b2`) → **44 solo missions**.
- Wire persistent **Hearthline Ledger** cross-mission consequences across all 44 solo missions (conditional dialogue, reinforcements, Finale coalition strength & epilogue callbacks) with v1→v2 progress migration tests.
- Upgrade all 10 Co-op chapters to v3 story blocks, spline/PoV camera sequences, animated flipbook comms, and choreography while preserving exact chapter IDs, `LevelKind`s, outcomes, and online host-authoritative determinism (`CoopCampaignOnlineTests`).

**Exit gate:** 44/44 solo + 10/10 co-op verified; branch-matrix & Ledger continuity audits pass; online co-op skip/choice/reconnect determinism green.

### Phase 6 — Release C “The Living Hearthline” (Command Decks, Doctrines, Hinge Chronicle, Trials & Margin Workshop) (~2–3 weeks)

**Tasks**
- Implement **`CommandDeckView`** between-mission intermission hubs for all 4 races using existing `keyart_bg_*` backdrops, 13 portraits, and live `CodexModelPreview` 3D turntables, with authored optional cast conversations and re-specpable **Register Doctrines** (3 tiers × 2 choices per race, isolated from 1v1 skirmish).
- Implement the **Cross-Perspective Hinge Chronicle** view in Campaign Hub/Codex ("Four Sides of the Same Minute") + Perspective Echo unlocks when replaying Hinge Events across races.
- Implement **Curator's Trials** (unlockable deterministic mutator challenges) and **The Margin Workshop** (`.vccamp` ZIP export/import, strict asset/portrait sandbox validation, localization string table loader `strings/<locale>.json`, Custom Campaign Browser in Hub, Story Studio intermission/doctrine authoring).
- Ship 1 showcase community-style sample `.vccamp` mini-campaign built purely in Story Studio to prove the end-to-end modding workflow.

**Exit gate:** Command Decks, Doctrines, Hinge Chronicle, Curator's Trials, and `.vccamp` Workshop pack import/export/playtest all pass automated tests & smoke gates with zero skirmish contamination.

### Phase 7 — Adversarial Hardening, Final Balance Review, Visual Polish & Acceptance Sign-Off (~1–2 weeks)

- Dedicated adversarial code/design/UX/narrative/visual-framing review passes (§9), 400+ unit performance benchmarks, accessibility & motion-comfort audit, replay/save/co-op/skip/Witness-mode edge-case matrix, **full end-to-end Skirmish + Campaign + Co-op + Doctrine Balance Review (§12)** (including 16-pairing AI matrix, FFA9/1v8 soak, progressive-roster counter audits, 4-difficulty calibration, and DeepSeek/maintainer balance sign-off), full documentation pass, and final acceptance scorecard.

---

## 9. Review & Quality Plan

### 9.1 Review cadence & hats

| Review | When | Focus |
|---|---|---|
| **Design/Schema review** | End of Phase 0 | v3 schema, `ADR-asymmetric-construction.md` (DeepSeek + maintainer), determinism/event model, camera spec, roster/tests impact; reject ambiguity before coding. |
| **Narrative review** | Beat sheets (Phase 0) and per-mission content (Phase 4/5) | Pillars §3.1, beat counts, character voice, hinge-event matrix, branch/outcome consequence, roster-reveal story justification, spoiler/consistency check. |
| **Technical code review** | Each phase gate | Engine-independent `/sim`, conditional hashing, serializers/round-trip, no Godot in sim, validation parity, no hidden allocations/perf regressions, replay/save/co-op correctness. |
| **Editor UX review** | Phase 3 and before Release A | Can an author build a full mission without editing JSON? 3D picking, Director's Mode, timeline/storyboard usability, validation messages/focus points, undo/redo, 1280×720 + scaling. |
| **Playtest/QA review** | Phase 2 onward and pre-release | Camera/PoV readability/clipping/motion comfort, skip/advance, dialogue readability, HUD/roster gating, save/load/replay/co-op, bot completion. |
| **Balance review (§12)** | End of Phase 1 (asymmetric construction), Phase 4/5 (campaign), and **final Phase 7 sign-off** | 16-pairing 1v1 AI matrix, FFA9/1v8 soaks, asymmetric construction economy parity, progressive-roster fairness, 4-difficulty scaling, Register Doctrine parity & skirmish isolation, Co-op pacing, and tuning sign-off. |
| **Final acceptance review** | Phase 7 | Scorecard against every gate in §9.5 and §12; known issues/risks sign-off. |

### 9.2 Automated gates & commands

```bash
./test.sh                              # full .NET test suite (Sim + AI + Net, incl. RosterMatrixTests & AsymmetricConstructionTests)
./smoke.sh                             # headless client smoke (incl. story/cinematic/witness/editor cases) + DataValidator
./scripts/run_pairing_matrix.sh        # all-16 ordered 1v1 AI pairing matrix balance gate
dotnet run --project tools/Vibecraft.DataValidator -c Release -- --data data
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --campaign-playtest --max-ticks 16000 --require-complete --verify --data data
# (Release A expects 36/36; Release B expects 44/44)
```

Smoke selftests to add/update in `scripts/headless_smoke.sh` (expected marker lines maintained): `story_selftest` (`--verify-story`), `cinematic_selftest` (`--verify-cinematic`), extended `editor_selftest` (`--verify-editor` authoring story/camera/roster/objectives), updated `campaign_selftest` (`--verify-campaign`), `coop_campaign_selftest` (`--verify-coop-campaign`), `ui_selftest` (`--verify-ui`).

### 9.3 Test inventory (new/updated)

| Suite/file | Coverage |
|---|---|
| `AsymmetricConstructionTests` | Data-driven `ConstructionMode` for all 4 races: Earthans diminishing cooperative assist + `ResumeBuildCommand`, Choir Canopy prerequisite + Forager root-mutation (or selected ADR mode) + cancel refund/restore, Rorgh `processionRadius` placement + Relay-loss stall/resume + Shepherd forward-procession warp, Unwritten `EchoDraft` (kill Echo -> stall -> `ResumeBuildCommand` re-anchor + Frame speedup + `AdvanceCommand` snap) or `FrameRemote`, `CancelBuildCommand` + replay codec, and `EconomyBot` placement across all 16 race pairings. |
| `MapFormatV3StoryTests` | v1/v2/v3 load/round-trip, unknown fields preserved in v3, story/objective/camera-spline/sequence/choreography/bark/prop/quietZone/roster serialization, every condition/task kind (old+new), no-economy/zero-start story map relaxation, built-in v2 maps still load, old map hashes unchanged. |
| `StoryDirectorTests` | Dual-clock (`SimTick`/`StoryTick`) `holdSimulation` determinism, conditional steps (`ifVariable`/`ifCampaignFlag`/`ifDifficulty`), structured choices, FIFO dialogue queue + non-blocking bark lane spacing, actor choreography (`face`/`animate`/`move_path`/`transfer_ownership`), logic-safe skip fast-forward commit, hero revive policies, boss phase bars, conditional determinism hash, replay/save mid-sequence, co-op command sync. |
| `DynamicWorldTests` | `modify_terrain` (bridge collapse, tidal shallow↔deep, barrier open) deterministic pathing rebuild + stranded-unit handling; `quietZones[]` expansion/anchoring/effects (`slow_and_mute`, `unhappening_dot`, `vision_blind`, `anchor_drain`). |
| `ObjectiveTrackerTests` | All 13 kinds (incl. `reach_area`, `protect_tagged_units`, `produce_entity`, `custom_counter`), staged `requires`, contested capture decay, mastery evaluation (`parTicks`, zero hero loss), outcomes + `grantLedgerFlags`, map-level vs campaign adapter equivalence. |
| `RosterAndDoctrineTests` | Roster allowlist rejections (`Train`, `Build`, `Research`, `BuildAddon`, `Morph`, `WarpIn`), pre-placed heroes allowed, `unlock_roster`, `CampaignDoctrineModifierSet` determinism & strict rejection on competitive/skirmish maps, 4-tier difficulty scaling, `EconomyBot`/`CampaignBot` allowlist & squad-mode behavior. |
| `MapTriggerStoryTests` | All 8 new conditions and 20 new tasks execute deterministically; story sequences triggered from map triggers; `set_ai_paused` isolation; bot scripted-order locks unchanged. |
| `MapEditorStorySessionTests` | Story Studio session operations/undo/redo for story metadata, 13 objectives, roster/doctrines, spline shots, choreography, barks, props, Quiet zones, manifest/intermission flow; `.vccamp` pack export/import & security validation; focus points. |
| `MapEditorMcpStoryTests` | Tier 1 CRUD + Tier 2 Story Architect tools (`capture_shot_preview`, `simulate_branch_matrix`, `analyze_mission_pacing`, `audit_campaign_continuity`, `generate_storyboard_report`), live bridge preview/scrubbing, protocol schema counts updated. |
| `MapValidatorStoryTests` | Invalid references, missing targets, skip-safety warnings, objective/roster/doctrine warnings, competitive isolation errors, no-economy/zero-start rules, Ledger flag orphan checks, Hinge Event consistency, malformed `.vccamp` zip/path-traversal/oversized-PNG rejection. |
| `CampaignStoryTests` (update `CampaignTests`/`CampaignAdvancedTests`) | 36/44 mission counts/groups/orders/graph/outcomes, Act 0 pre-Summons canon audit, every mission beat/bark/camera/roster standard, Hinge Event consistency matrix, progress v1→v2 + Ledger + Mastery migration, hub graph layout no overlaps, roster reveal audit. |
| `CampaignPlaytestTests` (update) | 36/36 then 44/44 victories with restricted rosters across difficulties, 0 invalid commands/timeouts, branch-matrix coverage, squad-mode prologues, deterministic aggregate hash. |
| `CoopCampaignTests`/`CoopCampaignOnlineTests` (update) | 10 chapters intact, exact LevelKinds/outcomes/maps, story sequences/camera/choreography events deterministic, online reconnect/skip/choice sync, dialogue history equality. |
| Client selftests | `--verify-cinematic` (spline math, rig-derived PoV anchors, MultiMesh self-exclusion, terrain clamp, death fallback, restore, input lock), `--verify-story` (overlay/flipbook comms/barks/boss bar/log/Command Deck/Hinge Chronicle), `--verify-witness` (Witness Mode replay/spectator toggle), extended `--verify-editor`, updated `--verify-campaign`/`--verify-coop-campaign`/`--verify-ui`/`--verify-assets`. |
| `DataValidator`/golden | v3 story + manifest v2 validation, counts refreshed with documented diff; `golden_snapshot.json` regenerated only via `--write-golden`; test asserts exact snapshot; skirmish scenario hashes unchanged. |

### 9.4 Manual / visual / narrative QA checklists

**Camera & presentation**
- [ ] Every shot mode frames target cleanly; no clipping through terrain/cliffs/water; air and ground PoV handle model heights; unit turning/moving with `follow` is smooth; missing/dying target falls back safely.
- [ ] UI scales 75–150% and high-contrast: dialogue card, choices, objective toasts, letterbox, log don't overlap or clip; text wraps/scrolls; long lines/choices accessible.
- [ ] Skip/advance/choice keyboard + mouse; skip hint; skip restores camera/HUD/fog exactly; pause/menu during sequence; F5/F9 mid-sequence; replay seek forward/back and perspective fog; co-op both peers see identical dialogue/camera/choices.
- [ ] Motion comfort: camera shake/reduce-motion settings honored; orbit/dolly speed reasonable; no input lock feeling like a freeze (escape/skip always responsive); audio cues/music transitions clean.
- [ ] Solo F7 story log works; transcript matches outcomes; save/load between missions and mid-mission.

**Narrative**
- [ ] Each mission meets delivery standard (≥8 beats, camera sequence, set-piece, meaningful bonus, unique text/map/regions).
- [ ] Character voices match bible; hinge events consistent across races; branches/outcomes clearly signposted and reflected in next mission/endings; roster reveals feel diegetic and match audit.
- [ ] No placeholder/lorem text; all speakers map to portraits (or intentional fallback); no contradictions with co-op story.

**Editor UX**
- [ ] Author a complete mission from blank map in Story Studio without JSON editing; create dialogue sequence, camera PoV shot, objective, roster restriction; preview framing, save/reload, validate, play from selected sequence, export custom campaign, import/open in hub.
- [ ] All existing v2 maps open/round-trip; trigger field editors cover all fields; undo/redo covers story edits; validation focus points jump 3D camera; 1280×720 layout clean; MCP live bridge reflects story edits.

### 9.5 Adversarial edge-case matrix

| Edge case | Required behavior / test |
|---|---|
| Sequence/target unit dies or is despawned mid-PoV | Hold last pose briefly, cut to `fallbackShotId` or establishing pull-back; restore MultiMesh exclusion; no crash; test. |
| Unit's own helmet/head clips perspective camera in `unitPov` | MultiMesh PoV self-exclusion hides host instance + rig-derived `eyeHeightRatio` + `forwardOffset`; verified by `--verify-cinematic` & `capture_shot_preview`. |
| Skipping a cutscene with gameplay side-effects (ownership transfer, bridge collapse, roster unlock, AI pause) | Deterministic **skip fast-forward commit** executes all non-presentational steps in order and restores camera/HUD/input/AI cleanly; test. |
| `holdSimulation: true` cutscene alters `elapsed_ticks` timers or replay timestamps | Dual clock (`SimTick` paused, `StoryTick` advances); gameplay triggers read `SimTick`, sequences read `StoryTick`; replay verifies bit-for-bit; test. |
| `modify_terrain` collapses a bridge under a terrestrial unit or hero | Deterministic rescue-push to nearest safe land tile (or scripted kill flag if authored); pathing grid slice rebuilt deterministically; test. |
| Campaign Doctrine accidentally enabled on a 1v1 skirmish/competitive match | `MapValidator` + `MatchSimulation` constructor reject doctrines on competitive/skirmish launches; test. |
| Malformed `.vccamp` custom pack (zip-slip `../`, oversized PNG, cyclic manifest, missing map) | Importer enforces 25 MiB cap, path normalization, PNG magic/512×512 cap, and full `MapValidator` pass before installing; negative tests. |
| Asymmetric construction edge cases (Relay destroyed mid-Rorgh warp; Drafting Echo sniped mid-Unwritten draft; Choir Forager canceled mid-mutation; Earthans 8-worker rush) | Rorgh warp stalls & resumes when power returns; Unwritten Draft stalls until re-anchored via `ResumeBuildCommand` or snapped via `AdvanceCommand`; Choir cancel refunds 75% + restores Forager; Earthans multi-worker assist caps at `2.0×`; all covered by `AsymmetricConstructionTests`. |
| Save/load or replay seek mid-cutscene / mid-dialogue | Replay prefix rebuilds StoryDirector state; client reconstructs active shot/overlay at that tick; resume deterministic; test. |
| Skip in co-op / two peers with different UI speed | Skip/advance/choice is deterministic host-synced command; both peers change state same tick; test. |
| Multiple due dialogue lines / overlapping sequences | Queue FIFO deterministic; no visual overwrite; priority/ordering rules tested. |
| Roster restriction blocks bot's build order/objective unit | Bot filters via observation allowlist; validator warns unproducible objective; playtest 36/44 with 0 invalid. |
| Story map with no starts/nodes/economy | v3 rule allows when all slots no-HQ/preplaced; `ToScenario`/validator/MCP/playtest handle; old v2 maps still require starts/nodes. |
| Pre-placed guest hero type not in allowlist | Spawns/works; cannot retrain if lost; UI command absent; test. |
| Objective/tag duplicates or missing tagged buildings | Validator errors; loader fails clearly; negative tests. |
| Outcome ordering/fallback ambiguity | Validator requires fallback; first-match order tested; migration preserves old outcomes. |
| Old progress save with new prologues/finale.00/branch missions | v1 progress loads, unlocks preserved, new content accessible per migration; test. |
| Golden snapshot/hash drift | Skirmish hashes unchanged; campaign golden diff reviewed; old replays for untouched maps still verify; conditional hash test. |
| MCP wrong token/large/unknown story tool payload | Token rejection preserved; 2 MiB line cap; schema errors returned cleanly; tests. |
| Performance: 400+ unit battle + story events | StoryDirector allocation-light when idle; cinematic camera adds no sim cost; benchmarks gates pass; no FPS drop in normal battle. |
| Web/localization/string overflow | Text length warnings in editor; subtitle wrapping tested at scales; all story strings data-driven (localization keys future-ready). |

### 9.6 Performance & compatibility budgets

- Story runtime idle overhead: no steady-state per-tick allocations; story events zero when no story sequence active; conditional determinism hash only when story/trigger state exists.
- Rendering: cinematic camera only during active shots; overlays suppressed cleanly; existing 60 FPS target/benchmarks unaffected; verify client perf selftest unchanged.
- Backward compatibility: all v1/v2 custom and built-in maps load; skirmish/co-op replay verification for existing showcase replays unchanged unless content explicitly updated (document/regenerate replay hashes intentionally if campaign content changes); old `campaign_progress.json`/`coop_campaign_progress.json` migrate; save files continue to restore.
- Data validation: golden snapshot regeneration documented in commit/PR with count/hash diff summary.

---

## 10. Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Scope of 36/44 authored missions + editor + camera is large for solo dev | Slips, half-authored content | Phase gates; Release A vertical slice first; authoring via Story Studio + shared helpers; each mission independently reviewable; co-op already proves map v2 pattern. |
| Determinism/replay/save/co-op regressions | Broken saves/replays/desync | Presentation/state split, tick-driven events, conditional hashing, story commands in replay codec, mid-sequence save/replay/co-op tests early (Phase 1). |
| Camera/PoV discomfort, clipping, or breaking tactical UI/projection | Poor playability/accessibility | Dual rig; disable tactical overlay/picking during perspective; terrain clamp; reduce-motion/shake settings; explicit skip/restore; manual QA matrix; tactical camera unchanged outside shots. |
| Editor complexity / 1280×720 overcrowding | Authors can't use the tool | Dedicated Story Studio workspace + timeline, 3D picking retained, persistent UI state fields, validation focus points, playtest-from-here, UX review gate; don't cram into existing 268px dock. |
| Golden snapshot/test churn discourages changes | Accidental regressions or broken CI | Single documented regeneration command; snapshot diff review; compatibility tests; versioned schema/loaders; migration tests. |
| Bot/playtest failures on early no-economy/progressive missions | Campaign gate fails | CampaignBot squad-mode + allowlist-aware planning; per-mission tuning; run playtest continuously during authoring, not at the end. |
| Two trigger/objective systems diverge | Editor story behaves differently in campaign | Shared `ObjectiveTracker`/`StoryDirector`; campaign adapter thin; editor playtest uses same runtime; cross-path tests. |
| Narrative inconsistency across races/co-op | Story feels contradictory | Beat sheets in single source `docs/30-story.md`; hinge-event matrix review; canon/character bible review; no text crafted in code only. |
| Art/audio expectations exceed assets | Disappointing cinematics | Set expectations: 2D character portraits, existing GLB animations, existing SFX/music; focus on framing/editing/writing; optional small asset expansion separately budgeted. |
| Mod/custom campaign breakage or malformed packs | Crashes/security | Validator, safe relative paths, pack import size limits, no code execution from packs, tests for malformed manifests/maps. |
| MCP/live bridge stale refresh or schema drift | Editor/agent mismatch | Central `EditorChangeForMcpTool` mapping; MCP parity tests; update docs/tool definition tests intentionally. |
| Asymmetric construction shifts 1v1 skirmish balance or stalls AI bots | Choir/Rorgh/Unwritten win-rate swing or failed placements | Data-driven `ConstructionMode` locked via DeepSeek + maintainer ADR; `EconomyBot` Canopy/Procession/Frame placement helpers; mandatory 16-pairing matrix (`scripts/run_pairing_matrix.sh`) & FFA9 soak before Phase 1 sign-off. |

---

## 11. Proposed Defaults / Open Decisions

These are the recommended defaults; confirm or adjust before Phase 1 implementation:

1. **Map format version:** `formatVersion: 3` with optional story/choreography/dynamic-world layer + v1/v2 backward-compatible loading (recommended).
2. **Release scope:** Release A ("Voices") = 36 solo missions (4 canon-fixed prologues + 31 re-authored + `finale.00` Rorgh) + 10 co-op + 4 difficulty tiers; Release B ("Branches") = 44 solo missions (+8 branch missions) + co-op v3 + Hearthline Ledger; Release C ("The Living Hearthline") = Command Decks, campaign-only Register Doctrines, Hinge Chronicle, Curator's Trials, Witness Mode & `.vccamp` Margin Workshop.
3. **Narrative single source:** mission story/objectives/sequences/barks/camera/props/Quiet zones in map v3; campaign manifest v2 = graph/unlock/outcome edges/difficulties/doctrines/intermissions/hinge links.
4. **Cutscene & dual-clock model:** deterministic `StoryDirector` with `SimTick` + `StoryTick`, typed story commands (advance/skip/choice), logic-safe skip fast-forward commit, and actor choreography using existing 5-clip unit animations.
5. **Camera rig & Witness Mode:** keep orthographic tactical camera; add second perspective `Camera3D` for spline/establishing/over-shoulder/unit PoV with MultiMesh self-exclusion and rig-derived `Head` ratios; expose optional Witness Mode in Replays/Spectator/Battle.
6. **Field comms & portraits:** use the 13 character portraits with transmission framing for named cast AND the **80 existing 24fps headshot flipbook atlases** for unit/building field comms & reactive barks; zero new art dependencies required.
7. **Roster & Doctrine isolation:** per-player-slot allowlists (`units/buildings/upgrades/addons`) with `null` = unrestricted; campaign-only Register Doctrines strictly forbidden in competitive/skirmish matches.
8. **Localization & Workshop packs:** keep canonical English strings in data, keyed by stable IDs, with optional `strings/<locale>.json` overlays in `.vccamp` ZIP bundles (pure BCL `System.IO.Compression`, strict sandbox validation).
9. **Asymmetric Four-Race Construction (§4.7):** provisional default **`E1` (Earthans Cooperative On-Site Craft) + `C1` (Choir Forager Root-Mutation on Canopy) + `R1` (Rorgh Procession Warp-In in Relay Lattice) + `U1` (Unwritten Echo-Drafting, with `U2` Frame-Remote Drafting as lower-complexity fallback)** plus universal `CancelBuildCommand`; final choice to be frozen in `docs/design/ADR-asymmetric-construction.md` after Phase 0 DeepSeek consultation + maintainer review.

---

## 12. Final Balance Review & Tuning Protocol

Before closing Phase 7 (and at checkpoint gates after Phase 1 and Releases A/B/C), run a comprehensive **End-to-End Balance Review** across all four modes — **1v1 Skirmish / FFA**, **Solo Campaign**, **Co-op Campaign**, and **Campaign Meta-Systems (Doctrines & Trials)** — to verify that Asymmetric Four-Race Construction, progressive rosters, dynamic Quiet hazards, and campaign upgrades deliver fair, counterable, readable RTS gameplay (`docs/00-vision.md` Pillar 2).

### 12.1 Skirmish, 1v1 & FFA Balance Review (Asymmetric Construction Impact)

Because Asymmetric Four-Race Construction (§4.7) changes core macro tempo across all four races, competitive/skirmish balance must be explicitly audited and retuned:

| Dimension | Verification Method | Target Band / Pass Gate | Primary Tuning Knobs |
|---|---|---|---|
| **16-Pairing 1v1 Win-Rate Symmetry** | `./scripts/run_pairing_matrix.sh` (multi-seed ordered 4×4 matrix) | No race >60% or <40% overall win rate across non-mirror pairings; mirror matchups ~50%±5% across start positions; 0 stalemate timeouts or invalid bot commands. | Building Loam/Lumen costs, `BuildTicksRequired`, `InitChannelTicks`. |
| **Economic Tempo & Expansion Parity** | Telemetry comparison at ticks `1800` (1 min), `5400` (3 min), `9000` (5 min) across all 4 races | Worker count, natural expansion completion tick, and first T1 production completion stay within ±12% of target race tempo curves (accounting for Choir Forager consumption vs Rorgh freed Pilgrim mining time vs Unwritten Echo-Drafting). | Choir building Loam rebate (`-25` to `-50` for `WorkerMutate`), Bloom Canopy growth speed bonus (`+10%–20%`), Rorgh `InitChannelTicks`, Unwritten `FrameSpeedBonusPercent`. |
| **Harassment & Counterplay Fairness** | Targeted AI/playtest stress scenarios (snipe Artisan, snipe Relay mid-warp, snipe Drafting Echo, snipe Choir Hearttree) | Every race has a readable tell and recoverable counterplay: no uncounterable proxy cheese (Earthans `2.0×` assist cap prevents instant-bunkers; Rorgh/Choir power/Canopy placement rules prevent free map-wide proxies; Unwritten Echo HP `~25` lets early scouts punish greedy proxies). | Earthans assist diminishing curve (`1.0 / 1.5 / 1.85 / 2.0`), Relay HP & `processionRadius`, Drafting Echo HP, `AdvanceCommand` 25% Debt & 1,200-tick Correction window. |
| **FFA9 / 1v8 & Roster Matrix Guardrails** | `RosterMatrixTests` + full-completion FFA9/1v8 soak batches + 30 Hz benchmark | 100% guardrail compliance with `docs/roster-matrix.md` (supply, HP/DPS bands, water identity); 0 crashed/stalled bots; 30 Hz sim budget preserved. | Unit/building catalog guardrails (`data/match/poc_match.json`). |

### 12.2 Solo & Co-op Campaign Balance Review

| Dimension | Verification Method | Target Band / Pass Gate | Primary Tuning Knobs |
|---|---|---|---|
| **4-Tier Difficulty Calibration** | `CampaignPlaytestRunner` + `simulate_branch_matrix` across `Story`, `Standard`, `Veteran`, `Hearthline Master` | `Story` clearable comfortably with relaxed micro; `Standard` matches target RTS pacing; `Veteran` demands active macro/counters; `Hearthline Master` passes automated elite-bot/playtest solvency with 0 impossible spikes. | Per-tier `difficultyScaling` (wave cadence, enemy HP/damage scalar, AI aggression, bonus timers, hero HP scalar). |
| **Progressive Roster Fairness Audit** | Automated counter-coverage check across all 36 → 44 solo missions | No mission pits a restricted player roster against an uncounterable threat (no cloaked enemies without a detector/reveal mechanic, no air waves without anti-air, no `RequiresCanopy`/`RequiresProcessionPower` unlocks without Canopy/Relay sources). | Mission `players[].roster`, pre-placed guest units, enemy wave compositions. |
| **Pacing & Downtime Curve** | MCP `analyze_mission_pacing` across all solo + 10 co-op chapters | Steady engagement rhythm (no >90s unintended dead zones, no overlapping combat + mandatory locked dialogue pile-ups); `parTicks` Mastery target calibrated to ~75–85% of average Standard completion time. | Wave trigger timings, `parTicks`, bark cooldowns, Quiet zone expansion rates (`expandPerTick`). |
| **Hearthline Ledger & Branch Solvency** | `simulate_branch_matrix` testing worst-case (all-costly/failed-bonus) AND best-case Ledger flag states | 100% of missions remain winnable under *every* legal combination of prior Ledger flags; bonus/branch rewards feel meaningful without trivializing downstream bosses. | Starting reinforcement deltas, boss HP/phase thresholds, optional wave modifiers. |
| **Co-op Twin-Commander Balance** | `CoopCampaignTests` + `CoopCampaignOnlineTests` + human/AI-partner playtests across all 10 chapters | Balanced Loam/Lumen split between slots 0 & 1 across asymmetric construction modes (e.g., Choir + Rorgh or Earthans + Unwritten pairings); twin-capture & escort timers fair for both human-human and human-AI co-op. | Starting resources per slot, twin-objective radii/timers, AI partner budget. |

### 12.3 Campaign Meta-Systems Balance Review (Register Doctrines & Curator's Trials)

- **Doctrine Choice Parity (No Auto-Picks):** Audit all **24 Register Doctrine options** (4 races × 3 tiers × 2 paired choices) so each pair presents a genuine strategic trade-off (e.g., defensive sustain vs mobility/tempo) rather than a mathematically dominant option, and verify no Doctrine combination breaks boss phase triggers or trivializes `Hearthline Master`.
- **Curator's Trials Solvency:** Verify every Trial mutator combination (e.g., *Accelerating Quiet*, *One Draft*, *Inverted Register*) is deterministically solvable on designated trial maps without unfair spawn-kill loops.
- **Zero Skirmish Leakage Gate:** Re-confirm via `RosterAndDoctrineTests` and `MapValidatorStoryTests` that `CampaignDoctrineModifierSet`, hero stat multipliers, and Trial mutators are strictly rejected on all `competitive` and `pve_4p` skirmish/multiplayer matches.

### 12.4 Final Balance Sign-Off Process (Phase 7 Exit Artifact)

1. Run the complete automated balance battery (`./test.sh`, `./scripts/run_pairing_matrix.sh`, FFA9 soak, full solo `CampaignPlaytestRunner`, `simulate_branch_matrix`, `analyze_mission_pacing`, and `CoopCampaignOnlineTests`).
2. Compile telemetry into a versioned report (**`docs/design/BALANCE_REVIEW_REPORT.md`**) containing: 16-pairing win-rate table, per-race construction tempo benchmarks, mission pacing & `parTicks` table, Doctrine pick-value audit, and every tuning delta applied.
3. Conduct a **final qualitative + quantitative sign-off** (maintainer review + optional DeepSeek balance critique of the telemetry report) before regenerating `golden_snapshot.json` (`--write-golden`) and tagging the release.

---

## Appendix A — Example v3 Story Map (canon-accurate, abridged)

Demonstrates canon-fixed `earthans.00` (pre-Summons Quiet micro-breach on the Ark *River of Stars*, **not** Choir), zero-start/no-economy relaxation, narrative props, a dynamic Quiet zone, `custom_counter` + `reach_area` objectives, spline + rig-derived `unitPov` shots, actor choreography, conditional Ledger flag check, structured choice, and a reactive flipbook bark:

```jsonc
{
  "formatVersion": 3,
  "id": "campaign_earthans_00",
  "name": "The Long Watch",
  "biome": "origin_land",
  "width": 28,
  "height": 18,
  "terrain": ["..."],
  "elevation": ["..."],
  "metadata": { "layout": "campaign", "symmetry": "none", "author": "Vibecraft", "description": "Act 0 prologue — Ark River of Stars seed deck." },
  "players": [
    {
      "slot": 0, "defaultRace": "earthans", "team": 0, "controller": "human",
      "startingLoam": 0, "startingLumen": 0, "spawnDefaultHeadquarters": false,
      "roster": {
        "units": ["earthans.artisan", "earthans.banner_guard"],
        "buildings": [], "upgrades": [], "addons": []
      }
    },
    {
      "slot": 1, "defaultRace": "unwritten", "team": 1, "controller": "scripted",
      "spawnDefaultHeadquarters": false
    }
  ],
  "starts": [],
  "nodes": [],
  "props": [
    { "id": "ark_vault_ring", "propKind": "memory_monolith", "position": [14.0, 9.0], "yawDeg": 0, "scale": 1.4, "blocking": false, "tag": "seed_vault_prop", "label": "Ark Seed Archive" }
  ],
  "quietZones": [
    {
      "id": "quiet_breach_alpha", "name": "Deck Quiet Micro-Breach", "shape": "circle",
      "center": [20.0, 9.0], "radius": 3.0, "enabledInitially": true,
      "effect": "slow_and_mute", "severity": 0.45, "expandPerTick": 0.002, "maxRadius": 7.5, "anchorTag": "seal_anchor"
    }
  ],
  "preplacedUnits": [
    { "id": "ye", "ownerSlot": 0, "unitType": "earthans.augur", "position": [5.0, 9.0], "facingDeg": 0, "tag": "archivist_ye", "displayName": "Archivist Ye", "storyRole": "hero", "revivePolicy": "fail_mission", "initialOrder": "idle" },
    { "id": "guard_captain", "ownerSlot": 0, "unitType": "earthans.banner_guard", "position": [6.0, 8.6], "facingDeg": 0, "tag": "guard_squad", "displayName": "Watch Captain Lin", "storyRole": "guest", "initialOrder": "hold" },
    { "id": "artisan_1", "ownerSlot": 0, "unitType": "earthans.artisan", "position": [4.4, 9.4], "tag": "crews" },
    { "id": "quiet_echo_1", "ownerSlot": 1, "unitType": "unwritten.skirmisher", "position": [21.0, 9.0], "facingDeg": 180, "tag": "quiet_anomalies", "displayName": "Unremembered Echo", "storyRole": "quiet_anomaly", "initialOrder": "hold" }
  ],
  "preplacedBuildings": [],
  "areas": [
    { "id": "seed_vault", "name": "Seed Vault", "shape": "circle", "center": [14.0, 9.0], "radius": 2.5, "color": "#f5c45b" },
    { "id": "evac_beacon", "name": "Evacuation Beacon", "shape": "circle", "center": [22.0, 9.0], "radius": 2.5, "color": "#55d6ff" }
  ],
  "objectives": [
    { "id": "seal_cores", "description": "Anchor the 3 Seed-Archive Seals", "kind": "custom_counter", "variableName": "seals_anchored", "targetCount": 3, "counterLabel": "Seals Anchored", "primary": true, "showProgressBar": true },
    { "id": "save_ye", "description": "Bring Archivist Ye to the Evacuation Beacon", "kind": "reach_area", "targetTag": "archivist_ye", "areaId": "evac_beacon", "requires": ["seal_cores"], "primary": true },
    { "id": "zero_loss", "description": "Keep Watch Captain Lin and all Artisans alive", "kind": "protect_tagged_units", "targetTag": "crews", "targetCount": 1, "primary": false }
  ],
  "cameraShots": [
    {
      "id": "ark_flyover", "name": "Ark seed-deck flyover", "mode": "spline",
      "keyframes": [
        { "t": 0.0, "position": [2.0, 12.0, 16.0], "lookAt": [14.0, 0.5, 9.0], "fov": 46, "roll": 0 },
        { "t": 0.5, "position": [10.0, 8.5, 13.5], "lookAt": [15.5, 0.5, 9.0], "fov": 44, "roll": 0 },
        { "t": 1.0, "position": [16.5, 6.0, 11.5], "lookAt": [20.0, 0.5, 9.0], "fov": 42, "roll": 0 }
      ],
      "durationTicks": 160, "blendTicks": 18, "ease": "easeInOut", "letterbox": true, "suppressHud": true
    },
    {
      "id": "ye_pov", "name": "Ye witnesses the Quiet breach", "mode": "unitPov",
      "target": { "kind": "tag", "tag": "archivist_ye" }, "lookAt": { "kind": "area", "areaId": "seed_vault" },
      "eyeHeightRatio": 0.84, "forwardOffset": 0.35, "fov": 56, "durationTicks": 140, "blendTicks": 12,
      "letterbox": true, "suppressHud": true, "follow": true, "fallbackShotId": "ark_flyover"
    }
  ],
  "storySequences": [
    {
      "id": "intro", "name": "Opening Watch", "skippable": true, "lockInput": true, "holdSimulation": false, "pauseAi": true,
      "steps": [
        { "atTick": 0, "kind": "letterbox", "enabled": true },
        { "atTick": 0, "kind": "musicMood", "mood": "quiet" },
        { "atTick": 0, "kind": "atmosphere", "quietIntensity": 0.45, "durationTicks": 60 },
        { "atTick": 0, "kind": "cameraShot", "shotId": "ark_flyover" },
        { "atTick": 10, "kind": "unitFace", "targetTag": "archivist_ye", "lookAtAreaId": "seed_vault" },
        { "atTick": 20, "kind": "dialogue", "speaker": "Archivist Ye", "text": "The seed vault is forgetting itself. Hold the deck while we anchor the cores.", "durationTicks": 200 },
        { "atTick": 140, "kind": "cameraShot", "shotId": "ye_pov" },
        { "atTick": 150, "kind": "unitAnimate", "targetTag": "archivist_ye", "clip": "cast", "durationTicks": 60 },
        { "atTick": 230, "kind": "dialogue", "speaker": "Watch Captain Lin", "flipbookId": "units_earthans_banner_guard", "text": "Standards up! Nobody lets a blank page take our children's harvest!", "durationTicks": 160 },
        { "atTick": 310, "kind": "setAiPaused", "owner": "enemy", "paused": false },
        { "atTick": 310, "kind": "endCameraShot" },
        { "atTick": 310, "kind": "letterbox", "enabled": false }
      ]
    }
  ],
  "storyBarks": [
    {
      "id": "bark_low_hp_ye", "eventKind": "hero_low_hp", "targetTag": "archivist_ye",
      "speaker": "Watch Captain Lin", "flipbookId": "units_earthans_banner_guard",
      "text": "Form a ring around the Archivist — do not lose the archive keys!", "durationTicks": 140, "cooldownTicks": 400, "maxPlays": 2
    }
  ],
  "story": {
    "missionId": "earthans.00", "campaignGroup": "earthans", "act": "ACT 0 - BEFORE THE SUMMONS", "order": 0,
    "title": "The Long Watch", "briefing": "Before the Hearthline answers, the ark-fleet keeps its own watch.",
    "race": "earthans", "enemyRace": "unwritten", "enemyAiCount": 1, "aiDifficulty": "easy",
    "parTicks": 3600, "failOnHeadquartersLoss": false, "startingResources": { "loam": 0, "lumen": 0 },
    "outcomes": [
      { "id": "long_watch_perfect", "name": "Unbroken Memory", "description": "All cores and crews saved; the Summons arrives.", "requiresObjectives": ["seal_cores", "save_ye", "zero_loss"], "grantLedgerFlags": { "earthans.cores_saved": 2 } },
      { "id": "long_watch_held", "name": "The Long Watch", "description": "The cores are saved; the Summons arrives.", "requiresObjectives": ["seal_cores", "save_ye"], "grantLedgerFlags": { "earthans.cores_saved": 1 } }
    ],
    "cast": [
      { "id": "ye", "displayName": "Archivist Ye", "portraitId": "archivist_ye" },
      { "id": "wen_sora", "displayName": "Chancellor Wen Sora", "portraitId": "chancellor_wen_sora" },
      { "id": "lin", "displayName": "Watch Captain Lin", "flipbookId": "units_earthans_banner_guard" }
    ]
  },
  "triggers": [
    {
      "id": "on_start", "name": "Opening", "enabled": true, "repeatable": false,
      "conditions": [ { "kind": "elapsed_ticks", "operator": ">=", "ticks": 0 } ],
      "tasks": [ { "kind": "play_story_sequence", "targetId": "intro" } ]
    }
  ]
}
```

## Appendix B — Complete v3 Schema Summary (Conditions, Tasks, Steps, Objectives & Camera)

- **Objective kinds (13):** 9 existing (`destroy_enemy_headquarters`, `destroy_all_enemy_buildings`, `survive_ticks`, `kill_enemy_units`, `escort`, `capture`, `boss`, `destroy_tagged_buildings`, `defend_tagged_buildings`) + 4 new (`reach_area`, `protect_tagged_units`, `produce_entity`, `custom_counter`).
- **New trigger conditions (8):** `objective_state`, `story_sequence_finished`, `unit_health_percent_below`, `unit_dead`, `story_choice_selected`, `campaign_flag_compare`, `difficulty_compare`, `quiet_zone_state`.
- **New trigger tasks (20):** `play_story_sequence`, `show_dialogue`, `show_story_choice`, `play_bark`, `camera_shot`, `end_camera_shot`, `letterbox`, `fade_screen`, `set_hud_visible`, `play_audio`, `set_music_mood`, `set_atmosphere`, `spawn_vfx_cue`, `lock_input`, `unlock_input`, `add_objective`, `complete_objective`, `fail_objective`, `update_objective_counter`, `choreograph_units`, `set_ai_paused`, `unlock_roster`, `set_campaign_flag`, `modify_terrain`, `set_quiet_zone` (grouped logically in Phase 0 RFC; `spawn_units` extended with `displayName`, `storyRole`, `facingDeg`, `revivePolicy`).
- **Camera shot modes (8) & fields:** `tacticalFocus | establishing | orbit | dolly | spline | overShoulder | unitPov | fixed`; fields: `id`, `name`, `mode`, `target{kind:unit|tag|area|prop|point,...}`, `lookAt?`, `keyframes[]?`, `yaw?`, `pitch?`, `roll?`, `offset?`, `distance?`, `eyeHeightRatio?`, `eyeHeightOverride?`, `forwardOffset?`, `fov?`, `durationTicks`, `blendTicks?`, `ease?`, `follow?`, `shake?`, `ignoreFog?`, `letterbox?`, `suppressHud?`, `pipInset?`, `fallbackShotId?`.
- **Sequence step kinds (24):** `dialogue`, `choice` (structured options), `cameraShot`, `endCameraShot`, `letterbox`, `fade`, `hud`, `sfx`, `musicMood`, `atmosphere`, `vfxCue`, `unitFace`, `unitAnimate`, `unitMovePath`, `setUnitInvulnerable`, `transferOwnership`, `setAiPaused`, `objectiveAdd`, `objectiveComplete`, `objectiveFail`, `setVariable`, `setCampaignFlag`, `unlockRoster`, `modifyTerrain`, `setQuietZone`, `wait` — every step supporting optional `condition`.

## Appendix C — File impact map (anticipated)

| Area | Files |
|---|---|
| Sim story/objectives/living world/construction | `sim/Vibecraft.Sim/Match/StoryModels.cs` (new), `StoryDirector.cs` (new), `ObjectiveTracker.cs` (new), `DynamicWorldRuntime.cs` (new), `CampaignDoctrine.cs` (new), `MatchCatalog.cs`, `MatchDefinitions.cs` (`ConstructionMode`), `MatchEntities.cs` (`MatchBuilding` power/echo state), `MapTriggerModels.cs`, `MapTriggers.cs`, `MatchScenario.cs`, `MatchSimulation*.cs` (`ApplyBuild`, `ApplyResumeBuild`, `UpdateBuild`, `UpdateBuildings`), `MatchObservation.cs`, `CampaignMission.cs`, `CampaignProgress.cs`, `CoopCampaignCatalog.cs`, `Data/DataValidator.cs`, `Commands/*` (story commands + `CancelBuildCommand.cs`), `Replays/ReplayCommandCodec.cs`, `Replays/ReplayPlayer.cs`, `Saves/SaveGameService.cs` |
| AI | `ai/Vibecraft.Ai/Bot/EconomyBot*.cs`, `CampaignBot.cs`, `BotObservationAdapter.cs` (allowlists, 4 difficulty tiers, `set_ai_paused`, squad-mode, Canopy/Procession/Frame placement & Echo re-anchor) |
| Editor core/MCP | `sim/Vibecraft.Sim/Editor/MapDocument.cs`, `MapEditorSession.cs`, `MapValidator.cs`, `MapCatalogDiscovery.cs`, `CampaignPackArchive.cs` (new `.vccamp` zip/sandbox); `tools/Vibecraft.MapEditor.Mcp/*` (Tier 1 CRUD + Tier 2 Story Architect diagnostics) |
| Client | `client/Vibecraft.Client/WorldView3D.cs` (incl. per-race construction VFX & Canopy/Procession/Frame placement overlays), `ModelBatch.cs` (PoV self-exclusion), `WorldShaders.cs` (Quiet/atmosphere uniforms), `WorldDressing.cs` (narrative props), `Main.cs`, `Main.Cinematic.cs` (new), `Main.MapEditor.cs`, `CameraDirector.cs` (new, incl. spline + Witness Mode), `UI/MapEditorView.cs`, `UI/StoryOverlayView.cs` (new, incl. flipbook comms/barks/boss bar), `UI/CommandDeckView.cs` (new), `UI/CampaignHubView.cs`, `UI/CoopCampaignView.cs`, `UI/BattleHudView.cs`, `UI/CodexView.cs`, `AudioService.cs` (Soundscape Director), `EditorBridgeServer.cs` (incl. `capture_shot_preview`), `WorldOverlayCanvas.cs` |
| Data/content | `data/match/poc_match.json` (`ConstructionMode` per building), `data/match/scenarios/campaign_*` (v3), `data/campaign/poc_campaign.json` (manifest v2), `data/campaign/coop_campaign.json`, `data/campaign/coop_scenarios/*` (v3 story layer), `data/validation/golden_snapshot.json` |
| Tools | `tools/build_campaign_content.py` (new), `tools/generate_campaign_data.py` (retire/reduce), `tools/generate_coop_campaign.py`, `scripts/headless_smoke.sh`, `scripts/run_pairing_matrix.sh` |
| Tests | new/updated suites in §9.3 under `tests/Vibecraft.Sim.Tests`, `tests/Vibecraft.Ai.Tests`, `tests/Vibecraft.Net.Tests`, client selftests |
| Docs | `docs/30-story.md`, `docs/CAMPAIGN_STORY_AND_EDITOR_PLAN.md` (this), `docs/design/ADR-asymmetric-construction.md` (new), `docs/design/BALANCE_REVIEW_REPORT.md` (new), `docs/MAP_EDITOR.md`, `docs/MAP_EDITOR_PLAN.md`, `docs/MODDING.md`, `docs/MASTER_PLAN.md`, `docs/DEVELOPMENT.md`, `README.md`, `CHANGELOG.md` |

## Appendix D — Storyline v2 change summary (mirrored in `docs/30-story.md`)

- Added **Act 0 — Before the Summons** prologue missions (`earthans.00`, `choir.00`, `rorgh.00`, `unwritten.00`): simple 2-unit squad missions, no base economy, featuring canon-consistent pre-Summons threats (Quiet anomalies, blighted grove, quarantine drones, Redactor erasure drafts).
- Added **`finale.00` “The First Refusal”** — Rorgh perspective in the Finale; all four races now have a playable Finale mission.
- Updated campaign structure: Release A = **4 × 8-mission race arcs + 4-mission Finale = 36 solo missions**; Release B = **44 solo missions** with `05a2`/`05b2` branch-deepening missions + Hearthline Ledger; Release C = **Command Decks, Register Doctrines, Hinge Chronicle, Curator's Trials & The Margin Workshop**.
- Added **progressive roster principle**: missions `00` start with two units; each mission unlocks only the units/buildings/tech the story needs; branches grant specialty unlocks; `06`/Finale grant full roster.
- Added **solo Finale third ending “The Unfinished Accord”** mirroring co-op; ending matrix aligned across solo and co-op.
- Added **story delivery standard** (≥8 dialogue beats, reactive flipbook barks, local three-beat structure, actor-choreographed spline/PoV camera sequences, authored set-pieces, dynamic world/Quiet mechanics, meaningful bonus/outcomes).
- Linked this plan as the implementation source for the v3 story format, Story Studio, Director's Mode, Witness Mode, and AI-native MCP tooling.

## Appendix E — Plan Review & Ambitious Extension Audit Log

Summary of the detailed review pass performed on the initial plan draft and the concrete extensions integrated above:

1. **Canon & Technical Bug Fixes:**
   - Fixed `earthans.00` pre-Summons lore contradiction (replaced premature Choir enemy with scripted `quiet_anomaly` entities).
   - Resolved `holdSimulation` determinism hazard via an explicit dual-clock architecture (`SimTick` + `StoryTick`).
   - Resolved `unitPov` MultiMesh self-clipping and world-scale eye-height mismatch via host-instance self-exclusion and rig-derived `eyeHeightRatio` + `forwardOffset`.
   - Replaced stringly-typed JSON choices with structured `StoryChoiceOption` records and formalized logic-safe **skip fast-forward commits** so skipping never leaves broken mission state.
   - Clarified zero-`starts` / zero-`nodes` story map rules consistently across §6.4 and Appendix A.
2. **High-Leverage Asset Utilization (Zero New Art Required):**
   - Activated the **80 existing 24fps 192-frame animated headshot flipbook atlases** for SC2-grade live field-unit comms and reactive battlefield barks.
   - Activated all **5 existing animation clips** across all 80 GLBs via deterministic **Actor Choreography** (`unitFace`, `unitAnimate`, `unitMovePath`, `transferOwnership`).
   - Activated the **5 existing 1280×720 keyart textures** + `CodexModelPreview` for zero-new-3D-room **Between-Mission Command Decks**.
   - Activated `WorldShaders.cs` + `WorldDressing.cs` + 7 loopable music WAVs for **runtime Atmosphere/Quiet shader blending**, **placeable narrative landmarks**, and a **Dynamic Music & Soundscape Director**.
3. **Ambitious Systems & Tooling Upgrades:**
   - Added **The Hearthline Ledger** (persistent cross-mission consequences), **Cross-Perspective Hinge Chronicle** ("Four Sides of the Same Minute"), **Campaign-Only Register Doctrines** (strictly isolated from 1v1 skirmish), **4 Difficulty Tiers**, **Mastery Commendations**, and **Curator's Trials** mutators.
   - Expanded objectives from 9 to **13 kinds** (adding `reach_area`, `protect_tagged_units`, `produce_entity`, and `custom_counter`) and added **Dynamic World Mechanics** (`modify_terrain` + `quietZones[]`).
   - Added **Catmull-Rom Spline Camera Rails**, **PiP Inset**, and player-accessible **Witness Mode** (unit PoV / follow-cam in replays, spectator, and live battles).
   - Upgraded Story Studio to a **viewport-first collapsible workspace** with **Director's Mode** keyframe recording, **3D direct-manipulation gizmos**, a **Visual Narrative Node Graph**, and **The Margin Workshop** (`.vccamp` packs with localization & strict asset validation).
   - Upgraded MCP beyond CRUD with **AI-native Story Architect tools** (`capture_shot_preview` via live Godot bridge, `simulate_branch_matrix`, `analyze_mission_pacing`, `audit_campaign_continuity`, `generate_storyboard_report`).
4. **Asymmetric Four-Race Construction Mechanics (§4.7):**
   - Documented the exact shared construction baseline (`ApplyBuild`, `UpdateBuild`, `ResumeBuildCommand`, `MatchBuilding`, `BuildingDefinition`, `poc_match.json`) and existing racial hooks (`canDecamp`, `canopyRadius`/`HatchBrood`, `processionRadius`/`WarpInCommand`, `frameRadius`/`AdvanceCommand`).
   - Added a complete per-race option evaluation matrix (`E1–E3`, `C1–C3`, `R1–R3`, `U1–U3`), a structured **Phase 0 DeepSeek Consultation & ADR Selection Protocol** (`docs/design/ADR-asymmetric-construction.md`), data-driven `ConstructionMode` sim/AI/VFX/editor architecture, `CancelBuildCommand`, Mission `01` onboarding integration, and a 16-pairing AI balance verification gate.
5. **Final Balance Review & Tuning Protocol (§12 & Phase 7):**
   - Added a dedicated end-of-plan Balance Review covering 1v1/16-pairing/FFA9 asymmetric-construction parity, harassment/counterplay stress tests, 4-difficulty & progressive-roster fairness across all 36→44 solo + 10 co-op missions, Hearthline Ledger worst-case solvency, Register Doctrine & Curator's Trials parity + zero skirmish leakage, and a formal `docs/design/BALANCE_REVIEW_REPORT.md` sign-off gate before golden snapshot lock.
