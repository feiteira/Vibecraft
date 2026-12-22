# Vibecraft — Master Plan

> Working plan for building Vibecraft from the current playable POC into a complete, open-source, SC2-inspired four-race RTS. This file is the implementation source of truth; update the checkboxes and status notes as work lands.

## 0. Campaign Storytelling, Story Studio & Release A+B+C implementation status (Phase 7 sign-off)

> Status: **complete and verified**. `docs/CAMPAIGN_STORY_AND_EDITOR_PLAN.md` Phases 0–7 are implemented — see `CHANGELOG.md` (Unreleased) and the Phase 7 Exit Artifact [`docs/design/BALANCE_REVIEW_REPORT.md`](design/BALANCE_REVIEW_REPORT.md).

- **Asymmetric Four-Race Construction (ADR accepted):** data-driven `WorkerChannel` (Earthans cooperative on-site assist with 2.0× cap), `WorkerMutate` (Choir Forager root-mutation on Living Canopy + Bloom bonus), `AutonomousWarp` (Rorgh Pilgrim initiation in Relay/Procession power, power-loss stall/resume), `EchoDraft` (Unwritten drafter sketch → killable 25-HP Drafting Echo → Frame speed bonus / Advance snap), and `CancelBuildCommand` 75% refund with Forager/Hearthwell restoration; AI Canopy/Procession/Frame placement, replenishment, stalled-draft re-anchor, replay/save codecs and `AsymmetricConstructionTests`. Phase 7 balance tuning brought every race to **50% (3/6)** on the canonical 16-pairing matrix and **44.4%–55.6%** on the 6-map 72-game multi-seed sweep (0 invalid, 0 timeouts).
- **Map Format v3 & Campaign Manifest v2:** v3 story/objective/roster/camera-shot/sequence/bark/prop/Quiet-zone/dynamic-terrain schema with lossless editor round-trip and v1/v2 compatibility; 13 objective kinds, 8 new trigger conditions, 20 story tasks; campaign manifest v2 graph/unlocks/difficulties/doctrines/intermissions/Hinge events/trials; progress v2 with Hearthline Ledger + mastery and v1 migration.
- **Dual-clock `StoryDirector` + ObjectiveTracker + DynamicWorldRuntime:** deterministic `SimTick`/`StoryTick`, conditional steps, structured choices, FIFO dialogue + bark lane, logic-safe skip fast-forward, actor choreography, hero revive policies/boss phases, Quiet zones and terrain modification with pathing rebuild, conditional determinism hashing, replay/save/co-op determinism.
- **Client presentation:** `CameraDirector` dual-rig camera with 8 shot modes incl. Catmull-Rom spline rails, over-shoulder/unit PoV with rig-derived head anchors and MultiMesh self-exclusion, **Witness Mode** (`Ctrl+V`), dynamic music/soundscape director, animated 24fps flipbook field comms, story overlay/letterbox/choices/boss/hero strip, F7 story log (solo + co-op), per-race construction VFX and placement grids.
- **Story Studio + Story Architect MCP (64 tools):** viewport-first 7-page workspace, Director's Mode keyframe recorder, 3D manipulation gizmos, visual narrative node graph, 13-kind objective builder, roster/doctrine editors, full typed trigger editors, live atmosphere/Quiet preview, story-aware playtest with F3 telemetry debugger and regression replay export; Tier 1 CRUD + Tier 2 `capture_shot_preview`, `simulate_branch_matrix`, `analyze_mission_pacing`, `audit_campaign_continuity`, `generate_storyboard_report`, live bridge preview/scrubbing.
- **Release A “Voices” + Release B “Branches”:** **44 solo missions** (4 Act 0 prologues, 4×10 race arcs incl. 8 Release B branch-deepening 05a2/05b2 missions, 4-mission Finale with three endings), 560 dialogue beats, 176 story sequences, 132 flipbook barks, 88 camera shots, 44 Hearthline Ledger flags (14 canonical), 4 difficulty tiers — `campaign-batch missions=44 victories=44 invalid=0`, all four tiers 44/44 automated solvency; **10 co-op v3 chapters** with preserved IDs/level kinds/outcomes and online host-authoritative sync.
- **Release C “The Living Hearthline”:** Command Decks with cast conversations, 12 Register Doctrines (24 options, parity-audited, isolated from skirmish), cross-perspective Hinge Chronicle, Curator's Trials (Accelerating Quiet, One Draft, Inverted Register, Speed of the Hearth), and The Margin Workshop `.vccamp` packs (25 MiB/path/PNG sandbox, `strings/<locale>.json` localization overlays, custom portraits/codex, sample pack, Custom Campaign Browser).
- **Docs/quality:** `docs/MAP_EDITOR.md`, `docs/MODDING.md`, `docs/DEVELOPMENT.md`, `README.md`, `CHANGELOG.md` updated; golden snapshot deliberately refreshed; all automated gates green (see Balance Review Report §6 for the full scorecard and §9.5/§12 acceptance evidence).

## 1. End goal

Build an open-source, cross-platform, four-race real-time strategy game that is a credible competitor to StarCraft II in mechanics, feel, AI, and long-term playability:

- **Earthans** — Terran-style mobile combined arms, production, defenses, and worker call-to-arms, with a distinct diaspora-culture identity.
- **Choir** — Zerg-style swarm economy, map spread, adaptation, and pack warfare, with a biosphere/Canopy identity.
- **Rorgh** — Protoss-style elite units, shields, warp-in, and late-game power, with a collective/Lattice identity.
- **Unwritten** — original vision/debt/duality race built around possibility and risk.

The game must be playable locally against AI, support large PvE configurations (up to 9 slots), include a real campaign, and remain fully open source. Networking is intentionally deferred and is not part of the active milestone.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Team | Solo developer, with open-source community contributions welcome |
| Code license | MIT (`LICENSE`) |
| Asset/data/docs/lore license | CC BY-SA 4.0 (`LICENSE-ASSETS.md`, `docs/asset-credits.md`) |
| Engine | Godot 4.7.2 + C# client for now |
| Simulation boundary | `/sim` is a pure .NET, engine-independent RTS simulation; gameplay never lives in Godot |
| Logical space | Authoritative gameplay on the 2D `Vec2` map plane; Godot renders a 3D world over it |
| Release style | Continuous tagged GitHub builds; no single “big launch” dependency |
| Races | Four races, single-word display names: **Earthans, Choir, Rorgh, Unwritten** |
| Lore | Keep the existing Hearthline setting, faction identities, characters, and four-register story |
| Mechanics | Close SC2 mechanical DNA, plus original race twists and a per-unit water layer |
| Unit scale | Use SC2-style unit sizes/supply roles as the baseline, then tune with water balance |
| Multiplayer | No networking or official server work now; local PvE only. Keep command/replay seams clean for a possible far-future self-hosted mode |
| PvE modes | 1v1, 1v2, custom 1vN team presets (1–8 allied AIs), free-for-all, up to **9 total slots** (human + up to 8 AIs), AI vs AI lobby spectator mode (`--ai-vs-ai`, full vision) and AI-only test mode |
| Campaign | 44 Release A+B v3 missions implemented: Act 0 prologue + 9-mission arc per race with branching/deepening paths, plus 4-mission Fifth Register finale (`finale.00`–`finale.03`); 10 co-op v3 chapters |
| Art scope now | 80 original generator-authored glTF 2.0 models (2 resources + 46 units + 32 buildings) each with `idle`/`move`/`attack`/`cast`/`death` animation clips; baked schema-v2 2D assets (106 portraits = 5 legacy + 88 entity + 13 bespoke characters, 134 icons = 46 unit + 32 building + 5 add-on + 23 ability + 28 upgrade, 5 key-art backdrops) plus 80 animated 8s headshot flipbooks for all selectable entities (OpenRouter Video API `heygen/heygen-video-1`, $0.16/clip); Phase 0–4 of the visual/UX overhaul landed (UI migration, world/atmosphere overhaul, VFX, HUD skins); remaining 2D batches blocked on OpenRouter key cap; Blender 4.0.2 pipeline + 48 authored GLBs baked (all 46 units with 5,000-triangle budget and reviewed visual scales + `earthans.chancery` + `loam_bed`), 32 procedural `.gltf` fallbacks remain |

### Legal guardrails

- No StarCraft II/Blizzard names, unit models, icons, textures, sounds, maps, dialogue, UI art, fonts, or copied code/data.
- “Near-clone” means matching macro/counter archetypes, pacing, and interface feel with original factions, names, art, audio, lore, and implementation.
- Track every third-party asset in `docs/asset-credits.md`; only CC BY-SA-compatible licenses are allowed.

## 3. Current verified baseline

Status as of the latest build:

- **Tests:** `326 passing` — 265 simulation tests + 61 AI tests (`dotnet test Vibecraft.sln -c Release`).
- **Client:** Godot C# client builds with 0 warnings and passes headless smoke tests.
- **Bot verification:** 1v1 matchup runner `--matchup ... --verify` passes deterministic replay checks; campaign playtest 31/31 verified with 0 invalid commands; `--replay-out` saves `.vcreplay` files and `--play-replay` verifies them (hash, checkpoints, observation samples, outcome, command counters).
- **Public repo scaffolding:** MIT + CC-BY-SA licenses, README screenshot, CI workflow, contributing guide, security/asset-credit notes, issue templates, `.gitignore`.
- **Git note:** the workspace currently has a local `.git` repository with no commits yet; initial commit, GitHub remote/push, tags, and downloadable signed builds remain release-owner steps.

### Implemented features

#### Simulation (`/sim`)

- Terrain: five terrain kinds (`land`, `bridge`, `shallow_water`, `deep_water`, `cliff`) and five movement classes (`terrestrial`, `wading`, `aquatic`, `hover`, `air`) from data.
- Weighted A* pathfinding, terrain-aware crowd movement, mass-weighted pushing, air/ground non-collision, group destination planning, building footprint blockers for non-Air pathing.
- Deterministic fixed-tick `MatchSimulation` at 20 Hz (configurable data) with:
  - up to 9 players, team IDs/alliances, allied shared vision, hostile validation, team victory/elimination;
  - Loam Beds, Hearthwells, Hearthtaps, worker harvesting/drop-off, finite nodes;
  - worker construction, production queues, supply, HQ training, production training;
  - combat with movement, attack-move, idle acquisition, range checks, cooldowns, and homing projectile entities with travel time/impact damage;
  - visibility/fog grids per player/team and fair observation API;
  - deterministic `DeterminismHash()`.
- Commands: `MoveUnits`, `StopUnits`, `HoldUnits`, `PatrolUnits`, `RallyPoint`, `Gather`, `Build`, `TrainUnit`, `Attack`, `AttackMove`, `ResearchUpgrade`, `CastAbility` (plus FIFO player command queue).
- Ranged projectiles: homing projectile entities with travel time and impact damage; client overlay rendering.
- Worker gather automation: group gather orders split across nearby same-kind nodes with per-node capacity and existing-worker balancing; depleted/unavailable nodes auto-retarget to the next nearby available same-kind node (Loam 2 workers/node, Lumen 3/node, split radius 6 tiles).
- Scenario library:
  - `Hearthline Crossing` — flagship 52×32, 2 starts, 40 nodes (32 Loam, 8 Lumen), S-curved river valley with Tier-2 main plateaus, Tier-1 natural expansions, 2 curved bridges, 2 fords, Tier-1 central bluff with watchtower, 2 mirrored destructible backdoor rocks (metadata pathing 43, 2 water routes, elevation layer).
  - `Ninefold Basin` — 64×64, 9 starts, 67 nodes (56 Loam, 11 Lumen), nine radial Tier-1 base terraces around the central Long Garden lagoon, Tier-2 monument island and four cardinal bridge routes; elevation layer attached.
  - Competitive 1v1 pool (generated by `tools/generate_skirmish_maps.py`): `Twin Rivers` (40×24, twin diverging curved channels, 2 bridges, central Tier-1 watchtower causeway, 2 watchtowers, pathing 54, 4 water routes), `Drowned Terrace` (40×24, curved deep bay + shallow shelf, Tier-2 inland mains + Tier-1 coastal terraces, crescent island expansion cluster, pathing 40, 1 water route), `Highland Canal` (40×24, curved canal/reservoirs, 2 wide bridges, Tier-0 canal / Tier-1 bridgeheads / Tier-2 fortresses, 2 watchtowers + 2 destructible rocks, pathing 42, 1 water route), `Glass Flats` (40×24, mirrored crescent mirror-pools, jagged Tier-1 obsidian shelves, diagonal precursor causeway/bridges, pathing 62, 2 water routes), `Ember Basin` (40×24, Tier-2 outer caldera rim bases, Tier-1 ring, Tier-0 crater pools/ridge spines, pathing 56, 1 water route); all 180° rotational symmetry, 40 nodes (32 Loam, 8 Lumen), 4 expansion clusters/player, matched 14400 Loam / 4800 Lumen budgets, elevation layers and high-ground sightlines.
  - Dedicated 4-player PvE map: `Fourfold Verge` (48×48, 4 starts, 60 nodes — 48 Loam/12 Lumen, 3 base clusters/player, 90° symmetry, curved central lake + four-way bridge hub + elevated Tier-1 Sanctuary Island, 4 corner Tier-1 citadels, 4 watchtowers + 4 destructible rocks; metadata `layout: pve_4p`, `symmetry: rotational_90`, pathing 45, 1 water route, elevation layer), validated by `DataValidator` with `MatchCatalogMapTests`/`DataValidatorTests` and client smoke case `--1v3 --map=fourfold_verge`.
  - Map layers: every skirmish/campaign map has an `elevationFile` with tiers `0..3` (`./0`, `^/1`, `2`, `3`, `r` ramps bridging adjacent tiers with inferred base level). High-ground sightline rule blocks low-ground vision onto higher shelves unless an allied unit holds the high ground/connecting ramp, the observer is Air, or a watchtower/scan overlooks it. Watchtowers/destructibles are validated for mirroring/overlap; building footprints require flat same-elevation non-ramp land; client renders a continuous heightfield with terraces/ramps, water, bridges and terrain-following objects; 31 campaign maps use five cyclic elevation templates (`highland_siege`, `river_valley_ambush`, `stepped_citadel`, `island_sanctuary`, `canyon_escort`).
- Combat attributes: armor, Rorgh shields with delayed regeneration, damage tags (Light/Armored/Biological/Mechanical/Massive), bonus-vs-tag damage, per-unit water traits (damage bonus, vision bonus, HP regen and summary).
- Upgrades: 35 upgrades (9 Earthans / 8 Choir / 9 Rorgh / 9 Unwritten) with prerequisites, add-on gates, research queues, spending, and stat/signature effects; 32 active abilities and 22 status effects.
- Active ability framework: 32 abilities across the four races with self/friendly/enemy/area targeting, cooldowns, range checks, heal/shield/damage/status/reveal/procession-field effects.
- Campaign framework:
  - data-driven `CampaignCatalog`, duplicate-id validation for objectives/triggers, region bounds validation, and advanced-objective schema (`unitType`, `region`, `failOnLoss`);
  - **31 missions** across 31 unique 34×18 mission scenarios/maps: each race has a 7-mission arc (`01`–`04`, branching `05a`/`05b`, solo ending `06`) and all four unlock a 3-mission `finale` group (`finale.01`–`finale.03`); all are instantiable with their starting setups;
  - objectives: `destroy_enemy_headquarters`, `destroy_all_enemy_buildings`, `survive_ticks`, `kill_enemy_units`, **`capture`** (hold circular zone for `targetTicks` with required unit count; hostile presence contests and decays progress), **`escort`** (designate player units of `unitType`, complete when required count reaches target zone, optional `failOnLoss` mission defeat), **`boss`** (track hostile `unitType` units including trigger-spawned bosses and complete after `targetCount` kills); progress records expose `Progress`, `Goal`, `Status`;
  - triggers: timed `spawn_wave`/`dialogue` and **`region_enter`** (watcher `player`/`enemy`, circular region, optional `atTick` gate, one-shot action `spawn_wave` or `dialogue`); dialogue/spawn actions support base/center/custom-point spawns; every campaign mission includes at least one region trigger;
  - `CampaignMissionState` registers a deterministic post-tick hook so triggers run before replay snapshots are captured; exposes tracked escort unit ids for client markers;
  - client campaign UI displays live objective progress/status, projected capture/escort zones, escort rings and boss rings; campaign menu has Earthans/Choir/Rorgh/Unwritten/Finale group tabs with briefing/forces/objectives/triggers/branch-outcome details; campaign replay verification remains deterministic.
  - campaign playtest/balance infrastructure: fair objective-aware `CampaignBot` wraps `EconomyBot` with public-objective tactics (escort, capture, boss spawn/kill tracking, survive, destroy-all staging, home guard split, local defense, optional bonus capture) using only player observations and public mission/map data; `CampaignPlaytestRunner` runs one/all 31 missions deterministically and reports victory/defeat/match-ended/timeout, resolved branch outcomes, objective progress, ticks, invalid/rejected command counters, hashes and an FNV-1a aggregate; CLI flags `--campaign-playtest`, `--campaign-mission <id>`, `--pursue-bonus`, `--campaign-trace`, `--out <jsonl>`, `--verify`, `--require-complete`. Balance pass tuned campaign starting armies/resources and generated mission overrides so all 31 missions complete as victories with 0 invalid commands (min 464 / avg 3236 / max 6025 ticks, aggregate `75c1523c354c7d93`, `--verify --require-complete` exit 0); matched by `CampaignPlaytestTests` (single-mission determinism/objective assertions, trace coverage, all-31 completion, invalid-argument checks) and a CI campaign gate.
  - Rorgh/Unwritten stretch layers: Shepherd `Forward Procession` deploys a temporary 6-tile/20s Procession field entity (hashed/observed, rendered as a gold ground ring, enables forward `WarpInCommand` away from base fields, expires or collapses if the Shepherd dies) and Earthans Censor `EMP Pulse` applies the 6s `emp_jammed` status in a 4.5-tile hostile area that blocks ability casting and breaks Rorgh Lattice links (the jammed unit and all links to it become Severed, stripping cohesion armor and shield regen until expiry). Unwritten units have A/B **Readings** (`SwapReadingCommand`: out-of-combat 4s gate, 1s swap cooldown, Reading A Draft baseline / Reading B Margin +2 attack, +1 vision, -1 armor; Echoes mirror the Actual's reading) and Palimpsest Hall **Revision** (`RevisionCommand`: 5 Insight, 30s cooldown, deterministically rewinds own Unwritten units near the Hall by 2s — position/HP/shield restored from a rolling 40-tick snapshot history, hashed for replay determinism). Both commands are replay-codec round-tripped, exposed in the client HUD (Revision button/cooldown/Insight, Reading swap button, forward-field 3D rings) with tests.
- Original asset pipeline (`tools/generate_original_assets.py` + `data/assets/`):
  - Deterministic generator authors the **80-model original asset pack** with embedded buffers/materials and procedural `.gltf` fallbacks: 2 resource nodes (`loam_bed` + `hearthwell` with `SpinShards`/`GlowCore`; `loam_bed` is baked as GLB), **all 46 roster units** (`models/units/*.gltf` procedural base + **all 46 baked as Blender-authored `.glb`**, 1,676–4,612 triangles each in the 5,000-triangle unit budget, per-race 1024² atlases, `Root`/`LegL`+`LegR` or `WingL`+`WingR`/`Muzzle`/`Glow` hooks and `Owner*` tint materials), and **all 32 buildings** (`models/buildings/*.gltf`: 4 headquarters, Censorate, Radiance Spire, Palimpsest Hall, every production/supply/hearthtap/tech/forward structure with `Spin` nodes and `Owner*` materials, 252–1471 triangles per model; `earthans.chancery` baked as GLB); 5 96×96 PNG campaign portraits with manifest speaker/race mapping; 26 synthesized 16-bit PCM SFX (`click/select/confirm/error/build/research/trained/standard/ability/victory/defeat/alert/ping/camera/order_move/order_attack/gather/under_attack/upgrade/dialog/ui_open/ui_close/morph/warp/revision/emp`) and 7 loopable WAV music/ambient tracks (`menu_theme`, `battle_theme`, `ambient_hearthline`, `campaign_theme`, `victory_theme`, `ambient_ember`, `ambient_margin`); plus `manifest.json` with CC-BY-SA-4.0 license, kinds/gameIds, counts, audio metadata, model bounds, provenance and SHA-256 per file. Baked GLB count: **48** (46 units + `earthans.chancery` + `loam_bed`); remaining procedural `.gltf`: **32** (31 non-chancery buildings + `hearthwell`).
  - `DataValidator` validates asset manifest schema v1/v2, license, required legacy portraits, entity/character portraits, icons, textures, safe relative paths, hashes, **required model coverage for every catalog unit (46) and building (32)**, glTF 2.0 structure/triangles/accessors/buffers/animation clips, WAV PCM headers/sample rates/durations, and PNG signatures/dimensions; required music-track coverage and asset counts (80 models / 33 audio / 106 portraits / 134 icons / 5 textures) plus manifest hash are included in the golden snapshot; tests cover full coverage, tampered hashes, malformed glTF/WAV/PNG/icon/manifest, rigged animation clip presence and fuzz mutations.
  - Client runtime: `WorldView3D` loads all glTF/GLB models via `GltfDocument` with per-owner material tinting for all units/buildings, plays each model's `idle`/`move`/`attack`/`cast`/`death` clips through Godot `AnimationPlayer` based on unit state (with named leg/wing/`Spin`/`SpinInner`/`Glow`/`Muzzle`/`WingL`/`WingR` procedural hooks retained as fallback), flight/hover/aquatic placement, building aura overlays, and procedural fallback. Unit GLBs are scaled by the reviewed `ReviewedUnitVisualScales` table (workers 0.36× ≈ 2/3 standard, standards 0.46–0.48×, heavy/vehicles 0.52–0.62×, massive/capitals 0.62–0.70×); manifest `bounds` drive 32-sample world-projected ground selection rings, contact shadows and head-top health/shield bars, with the same ground-ring/top-bar treatment extended to buildings (measured model heights), destructibles, standards, resource nodes and right-click target hints. The Phase 2 world renderer uses biome-tinted sky/lighting with ACES/glow, sculpted terrain mesh with cliff skirts, bridge props, animated water/foam shader, GPU-filtered soft fog and faction ground-overlay patterns, plus Phase 4 projectile trails/flashes/death bursts/portal VFX. `AudioService` loads all 26 SFX + 7 music/ambient WAVs via `AudioStreamWav.LoadFromFile` with synthesis fallback, switches music by screen, race ambience, and plays command/alert/upgrade/dialogue/ability cues; campaign briefing + dialogue overlays show manifest-mapped portraits; `--verify-assets` preloads manifest models and verifies models/animations/audio/portraits/icons/key-art textures/speaker mapping (`models=80 animations=80/80 sfx=26 music=7 portraits=5/5 entity_portraits=88 characters=13 icons=134 textures=5`). Visual-overhaul pipeline (`art_source/`, `tools/art_gen.py`, `tools/bake_assets.py`, `tools/gltf_animations.py`) and baked assets are documented in `art_source/README.md`, `README.md`, and `docs/asset-credits.md`.
- Data/map validation (`/sim/Data` + `/tools/Vibecraft.DataValidator`):
  - `DataValidator.ValidateDataRoot(dataRoot, goldenPath?)` wraps all loaders and reports structured issues (`Severity`, `Code`, `Path`, `Message`) without throwing on malformed inputs: movement table/crowd settings, match catalog/roster, scenario JSON/map parsing/terrestrial connectivity/all-slot starting-base placement, campaign catalog and per-mission instantiation, hotkey action catalog/profile validation, economy resource definitions, imported asset manifest/glTF/WAV/PNG validation, and optional golden snapshot comparison.
  - `BuildSnapshot` produces deterministic JSON counts/races/scenario terrain+grid hashes/campaign objectives+triggers/hotkey profile summaries/movement classes/economy resources/normalized canonical file hashes; checked against `data/validation/golden_snapshot.json`.
  - CLI `tools/Vibecraft.DataValidator`: `--data`, `--golden`, `--no-golden`, `--write-golden`, `--snapshot-out`, `--json`, `--quiet`; exit codes 0/1/2.
  - Tests: golden snapshot + hash consistency, missing/mismatched golden files, malformed data files (catalog/scenario/campaign/movement/hotkey/economy), missing/empty roots, malformed-map fuzz variants (empty/comment/ragged/unknown glyph/truncated/disconnected-all-water), and deterministic malformed-JSON fuzz mutations.
- Deterministic replays (`/sim/Replays`):
  - JSON `.vcreplay` format v1 (`ReplayDocument`, metadata, player setups, command entries with tick/sequence, hash checkpoints, per-player observation snapshots);
  - lossless codec for all 33 `PlayerCommand` types with constructor validation on decode;
  - `ReplayRecorder` attaches to `MatchSimulation` (`AttachReplayRecorder`), records submitted commands, captures checkpoints every 100 ticks and observation samples every 20 ticks by default (plus tick 0 and final tick); atomic save/load via `ReplayFile`;
  - `ReplayPlayer` rebuilds simulations from recorded setups/commands with deterministic forward/backward `Seek` and `AdvanceOneTick`, campaign mission state hooks, hash/observation checking; `ReplayVerifier` verifies final hash, outcome, winner, accepted/rejected counters, all checkpoints, and all observation samples;
  - `ReplayAnalyzer` derives an event timeline (match start/end, building losses, eliminations) for spectator markers and SFX cues;
  - `MatchSimulation.ObserveSpectator()` provides a full-information observation for the spectator client without leaking into fair player observations.

#### AI (`/ai`)

- Fair `EconomyBot` using only `MatchObservation`/`BotContext` and public map data.
- Macro: workers, supply, production, Hearthtap, Loam/Lumen gathering, line/advanced unit mix, defense, attack waves.
- Difficulty tiers: Easy, Normal, Hard (decision cadence, worker target, wave size, queue/build targets; no cheats).
- `BotMatchRunner` for deterministic 1v1 matchups; all 16 ordered race pairings completed in POC testing with zero invalid commands.
- `CampaignBot` + `CampaignPlaytestRunner` for deterministic headless campaign playtests/balance batches (31/31 missions victory with zero invalid commands; see Campaign section).
- HUD clarity polish: worker auto-mining after Hearthtap completion, in-progress task progress row + queue list in the selection inspector, world-space construction/training/research labels over buildings, progress fills/queue badges on command-card buttons, right-click target confirmation rings/labels (`ATTACK`, `GATHER`, `MOVE`, `RALLY`, `NEEDS HEARTHTAP`, `DEPLETED`), and building-placement evacuation of fully enclosed units (prevents FFA stalemate traps).
- `SkirmishRunner` for AI-only multi-player teams/FFA; tested 9-slot FFA smoke, 1v2 allied-AI completion and custom 1vN presets. `SkirmishPresets.OneVsMany` builds team 0 (human/leader) vs team 1 (1–8 allied AIs) from ordered scenario start slots, validates count 1–8 and scenario capacity, and is shared by client setup and tests; `SkirmishPresets.AiVsAi` builds the AI-only spectator preset used by the lobby/CLI `AI vs AI` mode: 2–9 independent AIs in a free-for-all with per-AI race and difficulty selectors (defaulting to the original two-AI 1v1 pairing), and `SkirmishParticipant.Difficulty` lets `SkirmishRunner` construct each bot with its own Easy/Normal/Hard tier. AI tests validate all 1v1–1v8 and AI-vs-AI presets (including multi-AI mixed-difficulty wiring) and run 1v3/1v8 runner soaks with zero invalid commands.
- AI micro: per-race opening build-order templates (`OpeningBuildOrder`), deeper scouting routes (enemy base waypoint followed by orbit waypoints; multi-hint/team goals), observed own/ally HP/shield/silence/observed/ability-cooldown observation metadata, per-unit ability scheduling (heals, shields, buffs, debuffs, reveals, Forward Procession, and guaranteed non-lethal single-target damage; area/stealth/EMP skipped to keep batch command acceptance deterministic), damaged-unit retreat/regroup to base (20% threshold, recover 45%), and attack-group focus fire on weak visible enemies (`EconomyBotMicroTests`, 9 tests); campaign bots opt out of skirmish micro/opening overrides to keep the tuned 31/31 campaign balance.
- Headless crowd benchmark.

#### Client (`/client/Vibecraft.Client`)

- Godot 4.7.2 + C# 3D presentation (`WorldView3D`):
  - orthographic top-down 3D camera with Q/E yaw rotation, wheel zoom, arrow pan, Ctrl+drag/middle-drag pan, projection-aware raycast input;
  - full-screen orthographic 3D battlefield with biome-palette `ArrayMesh` terrain (painterly shader, cliff/terrace skirts, 3D bridge parapets/lanterns), animated water shader (depth gradient/caustics/foam), GPU-filtered soft fog texture with temporal easing, ProceduralSky/ACES/glow/3-point lighting, contact shadows and tactical selection brackets; imported original glTF 2.0 models for all 80 resources/roster units/buildings loaded through Godot `GltfDocument` (owner tinting, `idle`/`move`/`attack`/`cast`/`death` glTF animation clips driven by `AnimationPlayer`, named-node animation fallback, flight/hover/aquatic placement, aura overlays/patterns, procedural fallback retained); faction-distinct projectile trails/cores, muzzle/impact flashes, death bursts, warp-in portal and Transpose pulses, banner cloth wind and animated canopy rings;
  - 2D HUD/overlays aligned through `Camera3D.UnprojectPosition`.
- Skirmish Setup menu: 1v1, 1v2, **custom 1vN** (dynamic `1vN` button + `Allied AIs` −/+ selector from 1 to 8, all AIs on team 1), FFA with human + 2–8 AIs (up to 9 slots), **AI vs AI** spectator (2–9 AI commanders in a free-for-all, per-AI Easy/Normal/Hard difficulty buttons, full-map vision, centered camera, `Tab` manual takeover), race selection, first AI race, map selection, AI difficulty, Campaign button, Replays button; CLI `--1vN` / `--team=N` / `--ai-vs-ai[=N]`; replay mode ids record `1vN` / `ai-vs-ai`.
- Mid-match saves: `/sim/Saves` (`vibecraft-save` v1 `.vcsave`) captures save metadata, participant/controller setup, and a deterministic replay prefix (commands/checkpoints/observations) through the saved tick; `SaveGameService.Restore` replays/verifies the prefix and resumes `ReplayRecorder`, restoring campaign mission state/triggers and requeuing pending save-tick commands once. Client: main menu **LOAD GAME** browser (`SaveBrowserView` details/paging/refresh/keyboard load), battle HUD **Save**/**Load** buttons, **F5** quick save (`user://saves/quicksave.vcsave`), **F9** quick load, auto-save on leaving an active battle (`user://saves/autosave.vcsave`), and CLI `--save=<path>`, `--load=<path|latest>`, `--saves`, `--verify-saves` (headless smoke covers save/load + selftest).
- Replays/spectator: automatic `.vcreplay` recording of skirmish/campaign/FFA/experiment matches (saved on match end or when leaving a battle to `user://replays`); Replay browser lists saved files newest-first with metadata/detail panel, page navigation, invalid-file reporting and refresh; replay viewer runs read-only playback on a spectator all-vision 3D world with player list, verification status, command/checkpoint/observation counts, tick/time/status overlay, latest derived event, clickable/draggable timeline with event markers, Pause/Resume, 1x/2x/4x speed, ±2s/±10s seek, Restart, keyboard controls (Space/K pause, `[`/`]` speed, J/L ±1s, R/Home restart, Esc/M browser), and SFX cues for building losses/eliminations/match end. CLI flags `--replays`, `--replay=<path|latest>`, and `--replay=... --advance=<ticks>` support headless smoke checks.
- Campaign menu with 31 missions grouped into Earthans/Choir/Rorgh/Unwritten/Finale tabs, briefing/objective/branch-outcome detail panel and group tab switching; battle objective panel shows live progress/status and map overlays mark capture/escort zones, escorted units and bosses; dedicated full-screen Mission Report (`UI/MissionSummaryView`) shows resolved outcome, objectives and side-by-side comparison statistics.
- **Tutorial/Help screen** (`Tutorial / Help` in setup or `--tutorial`): four paged guides covering controls/camera/hotkeys, economy/building, combat/abilities/four race signatures, and maps/campaign/replays/accessibility; arrow/PageUp/PageDown/Enter navigation, headless smoke self-test.
- **World & map rendering (Vol. 5):** continuous shared-vertex heightfield terrain (`WorldTerrain.cs`) with 20-tile horizon skirt/mountain rims, 4× smoothed mask/height textures, domain-warped 5-layer splat/rock/shore/road shader, Dijkstra auto footpaths, depth-driven continuous water, arched bridge decks with stone piers/foam, deterministic MultiMesh environmental props (`WorldDressing.cs`: crags/pines/precursor pillars/reeds/grass/ramp cairns), 4× supersampled hillshaded topographic minimap and lobby preview (`TopographicMapRenderer`); 3D terraces/ramps and elevation-aware unit/resource heights; watchtower models with control-colored orb/ring; destructible rock clusters with right-click `AttackCommand` targeting; 2D/3D overlays honor replay perspective fog.
- Battle controls:
  - LMB select / drag-box selection / Shift add / Ctrl+LMB select all of same type;
  - RMB move/gather/attack, A+LMB attack-move;
  - build placement buttons, training and research buttons, active ability buttons with target overlay;
  - minimap click/drag camera pan, minimap RMB move order, cyan upgrade-capable building markers, pulsing active-research/add-on rings, cyan upgrade-completion pings, automatic under-attack pings on own HP loss/destruction and `Alt+RMB` manual attack pings on map/minimap;
  - accessibility/UI scaling: menu UI scale cycling (75–150% window resize keeping 1280×720 virtual canvas), High Contrast palette, persisted `user://accessibility.json`, CLI `--ui-scale`, `--high-contrast`, `--no-command-log`;
  - imported original asset pack: runtime glTF/GLB for all 2 resources + 46 units + 32 buildings (48 baked GLBs: all 46 unit models + `earthans.chancery` + `loam_bed`; 32 procedural `.gltf`) with `idle`/`move`/`attack`/`cast`/`death` `AnimationPlayer` clips plus named-node fallback (owner tinting, reviewed unit visual scales, manifest-bounds ground rings/head-top bars for units and buildings, geometry/detail pass, building/Standard aura overlays retained), imported WAV SFX/music/ambient with synthesis fallback, baked entity/character portraits + icons + key-art backdrops, manifest-mapped campaign briefing/dialogue portraits, `--verify-assets` headless 80-model/80-animation/33-audio/106-portrait/134-icon load self-test;
  - campaign objectives support optional staged `"requires"` prerequisites with `Locked - complete ... first` UI states, and mission `outcomes` (`requiresObjectives`/`nextMission`) drive branching mission paths (`05a`/`05b`), ending outcomes, and finale unlocks;
  - Space pause, `[`/`]` speed, Tab AI toggle, R restart/retry, M setup, Esc cancel;
  - campaign objectives panel and dialogue subtitles;
  - shield/health bars, selection rings, placement ghost, game-over overlays;
  - Phase 1 visual-overhaul UI (`docs/design/00-DESIGN-OVERHAUL-PLAN.md`): modular Godot Control screens under `client/Vibecraft.Client/UI/` — `MainMenuView` (full-screen title over baked key art + faction preview strip + OFL fonts), `SkirmishLobbyView` (3-column lobby + tactical map preview), `CampaignHubView` (interactive constellation mission graph + character dossier portrait), and `BattleHudView` (full-screen battlefield + top bar/economy pill + bottom console with tactical map, framed selection portrait inspector and 3×4 icon command card + collapsible `F10` hotkey drawer + four faction HUD skins); flags `--lobby`, `--campaign-menu`, headless `--verify-ui` smoke case;
  - control groups 1–0 wired to `/sim/Input` `ControlGroupController` (recall, Ctrl create, Shift add, Alt steal, Ctrl+Shift remove, prune dead units, double-tap recall centers camera; `--verify-input` headless self-test);
  - placement validity preview via `MatchSimulation.CheckBuildingPlacement` (green/red footprint, snapped Hearthtap target, blocker reason message) and selected-building queue display + Cancel Training/Research buttons backed by `ObservedBuilding` queue id and remaining-tick lists;
  - Hotkey Settings screen wired to `/sim/Input`: paged action list, slot 1/2 key or mouse capture, clear/reset actions, validation issue display, save to `user://hotkey_profile.json`, runtime resolver used for control groups/order/selection hotkeys, and `--verify-settings` headless self-test;
  - hover tooltips for build/train/research/ability/add-on buttons plus progress bars for active training/research queues and ability/research cooldowns;
  - camera bookmarks `camera.save_1..8`/`camera.goto_1..8` resolved through `HotkeyResolver` (saved center + zoom, clamped on jump), double-click same-type unit selection, and a persistent Command Log (F8 / HUD toggle, latest 50 rejected-command/UI/placement/resource/supply errors with timestamps).
- Campaign direct launch flags and skirmish direct flags for smoke tests.
- Packaging/release: `export_presets.cfg` for Linux/Windows Desktop/macOS; `scripts/export_release.sh` builds/exports or stages pre-exported artifacts into portable packages with `data/`, licenses, README, launchers, archives, SHA-256 checksums, and `release-manifest.json`; `scripts/test_release_packaging.sh` verifies presets/archives/manifest/checksums/launchers/failure paths using synthetic exports; `scripts/headless_smoke.sh` runs the full headless client smoke suite + replay smoke + validator; `docs/PACKAGING.md` documents prerequisites, presets, outputs, and CI release flow.

### Remaining gaps (summary)

The local PvE game is playable, content-complete for the planned launch roster/building/signature scope, and tested; remaining work is optional polish and release-owner steps:

1. Core mechanics/status/projectile/ability/upgrade loops are implemented with 35 upgrades, 32 abilities, 22 status effects, transport/morph/add-ons/Orders, and 326 passing tests.
2. Launch rosters/signature layers: 46 units / 32 buildings across four races (11–13 units / 8 buildings each) with Earthans/Choir/Rorgh/Unwritten signature layers, counterplay, AI usage, roster supply/water matrix, and 80 original glTF models documented/tested; optional 9th-building expansion remains optional future content.
3. Campaign: 31-mission story arc, 31 unique maps, triggers/dialogue/waves, branching outcomes, progression save, portraits/UI, procedural briefing/menu backdrop and per-race accents, and 31/31 deterministic campaign playtest/balance pass; optional deeper mission scripting variants remain future polish.
4. Maps/movement: six competitive 1v1 maps (Hearthline Crossing 52×32 + five generated 40×24 maps) + dedicated 4-player PvE map Fourfold Verge + Ninefold Basin 9p + 31 campaign maps with five elevation templates, multi-tier elevation/ramps/watchtowers/destructibles/high-ground sightlines, local avoidance + clearance-aware pathing, generated/validated fairness metadata; optional shared flow-field pathing for very large groups remains.
5. AI: fair race opening templates/build orders, scouting (base waypoints + orbiting scout routes), expansions, defense/team coordination/build-site reservation, signature-tool usage, add-on construction + prerequisite/upgrade research, per-unit ability scheduling (heals/shields/buffs/debuffs/reveals/channel/non-lethal direct damage), timed damaged-unit retreat/regroup, attack-group focus fire, all-16 pairing matrix and full FFA9/1v8 soaks pass; campaign bots opt out of skirmish research/micro to preserve tuned objective balance; optional kiting/spreading and area/stealth/EMP scheduling remain optional future polish.
6. Client/art/audio/UX: imported original glTF coverage (80 models), 26 SFX + 7 music/ambient loops, 5 portraits, 3D terraces/watchtowers/destructibles, Tutorial/Help screen, Hotkey Settings, accessibility, HUD Attack/Stop/Hold/Patrol command buttons, full-height 3D hit-testing for own/enemy selection, rally-point line/flag overlays, Earthans Edict/action tooltips, replays with perspective fog/richer cues/showcase library, campaign backdrop/accent art, channel VFX overlays, support-building aura rings, projectile impact audio cues; optional future animation/VFX tiers and onboarding presets remain optional polish.
7. Release tooling: cross-platform presets, export/staging scripts, CI matrix/smoke/bot gates/tag workflow, and actual template-backed Linux/Windows/macOS exports are ready (verified locally with checksums/manifest and Linux packaged headless smoke); native Windows/macOS run checks, signing/notarization, first commit/GitHub push, and tagged GitHub releases remain release-owner/environment steps (local repo has no commits yet; templates now installed locally).
8. Networking/multiplayer is deliberately deferred and not in current scope.

## 4. Product blueprint

### 4.1 Races and near-clone identity

| Race | SC2 analogue | Current macro identity | Signature layer to complete |
|---|---|---|---|
| Earthans | Terran | Combined arms, mobile production, defenses, worker militia | Standards/Banners, Great Edicts, Decamp/Encamp, Call the Banners, add-on equivalents (Drill Yard/Conscription Post), Census/Survey |
| Choir | Zerg | Swarm economy, map control, adaptation | Living Canopy, Succession biomes (Bloom/Mire/Ember), Biomass, Pack Tactics, Seedpods/Choristers |
| Rorgh | Protoss | Elite shields, warp-in, expensive tech | Lattice cohesion/regeneration, Welcome/Testimony/Perspectives, Procession/Relays, Integration (limited) |
| Unwritten | Original | Vision and tempo through risk/paired units | Duality (Actual/Echo + Transpose/Consolidate), Advance debt/Correction, Observation/Insight/Actualize, Palimpsest Frames |

Roster target bands:

- **Current POC (historical):** 6 units + 4 buildings per race.
- **First complete pass (historical):** ~8 units + 6 buildings per race.
- **Current launch content:** all four races at 10–13 units and 8 buildings (Earthans 11/8, Choir 13/8, Rorgh 11/8, Unwritten 11/8; totals 46 units / 32 buildings), 8–9 upgrades/race (35 total), 32 abilities, 22 status effects, all signature layers implemented and counterable; full roster/supply/water matrix in `docs/roster-matrix.md` and `RosterMatrixTests`. Optional 9th-building expansion remains optional future content.

### 4.2 SC2 size/supply baseline

- Workers: 1 supply, small footprint, 1 per base production line.
- Line infantry/light ranged: 1–2 supply, light/medium footprint.
- Specialists/casters/scouts: 2 supply, light/medium.
- Heavy/siege/support: 2–4 supply, large footprint.
- Massive/capital: 4–6 supply, large/massive footprint.
- Collision radius/mass and 3D visual scale should match these role bands; final numbers are tuned with the water layer rather than copied verbatim.
- Unit size/supply/water matrix completed for all 46 units in `docs/roster-matrix.md` and enforced by `RosterMatrixTests` (workers 1 supply/terrestrial, massive 4–6 supply, capitals 6 supply, size/mass bounds, per-race shallow/deep water access).

### 4.3 Water rules and per-unit water traits

Movement classes (hard rules):

- Terrestrial: land/bridges only.
- Wading: land/bridges + shallow water at 0.85× speed.
- Aquatic: shallow/deep water only.
- Hover: land + all water except cliffs.
- Air: all terrain/bounds.

Every unit must have an explicit water identity in data: movement class plus water traits/abilities and a balance rationale. Current traits in data include damage bonus, vision bonus, and HP regeneration while standing in water (e.g., Choir Tide Serpent water regen, Scythe Mantis shallow ambush, Earthans Firecart water damage, hover/air vision bonuses). Future work may add water-specific active abilities, stealth/ambush, and shoreline interactions.

Balance requirements:

- No base, economy node, or mandatory objective requires water-only access; every start and resource node remains Terrestrial-worker reachable.
- Water routes provide flanks, vision, and tactical shortcuts; water units are viable but not auto-win.
- Map validator checks Terrestrial connectivity, resource placement, start count, and base layout.
- Headless AI batch results are used to track water-unit pick/win rates and adjust traits/data.
- UI tooltips should surface each unit's water trait and summary.

### 4.4 Modes

- **PvE Skirmish:** 1v1, 1v2, custom 1v3…1v8 team presets (1vN menu mode with 1–8 allied AIs on team 1, CLI `--1vN`/`--team=N`, shared `SkirmishPresets.OneVsMany`), FFA human + up to 8 AIs (9 total slots), AI vs AI spectator lobby mode (`WATCH AI MATCH`, full map vision, CLI `--ai-vs-ai`, shared `SkirmishPresets.AiVsAi`), AI-only test mode.
- **AI difficulty:** Easy, Normal, Hard using fair observation/commands only.
- **Campaign:** 31-mission story arc implemented and playtest-balanced (7 missions per race with a branching pair + 3-mission co-op/fifth-register finale; headless `CampaignBot`/`CampaignPlaytestRunner` completes all 31 missions with zero invalid commands and deterministic verification); procedural briefing/menu backdrop and per-race accents are in place; optional deeper scripting variants remain future polish.
- **2-player co-op campaign — The Two-Voice Register (revisited on the v2 map editor):** 10-chapter, 3-Act, 2-fork, 3-ending online co-op campaign (`data/campaign/coop_campaign.json` + `data/campaign/coop_scenarios/*.json`) rebuilt via `tools/generate_coop_campaign.py` as self-contained v2 maps with inline terrain/elevation, named areas, preplaced units/buildings and conditions/tasks triggers. Ten distinct level kinds (Escort Convoy, Control Network, Branching Holdout, Fortress Defense, Siege Escort, Escort Assault, Split Heist, Citadel Siege, Tidal Crossing, Boss Finale), unique terrain/water/elevation layouts, new `destroy_tagged_buildings`/`defend_tagged_buildings` objectives, live ambush/wave/reveal/ordered-attack scripts, and tests for map features/trigger execution/tagged objectives/online sync.
- **Future (deferred):** human multiplayer/networking, ranked, official server; not in current milestones.

### 4.5 Campaign

Delivered story arc:

- Mission framework with objectives, briefing, timed/region triggers, dialogue, victory/defeat conditions and replay-safe post-tick mission hooks.
- **31 unique mission-specific maps (34×18)** generated deterministically by `tools/generate_campaign_data.py`: seven missions per race across Act I–III (`01`–`04`, branching `05a`/`05b`, solo ending `06`) plus the 3-mission Fifth Register finale (`finale.01`–`finale.03`), with starting forces/resources, scripted waves/reinforcements/dialogue, and region-entry ambushes.
- Objective kinds: destroy HQ, destroy all buildings, survive, kill units, capture-zone hold with contest decay, escort-to-zone with fail-on-loss, and boss defeat (including trigger-spawned bosses).
- Branching outcomes: mission `"outcomes"` (`requiresObjectives`, `nextMission`) resolve from completed bonus objectives into `05a`/`05b`, record ideal/costly ending outcomes, and drive progression/unlocks (including the finale chain requiring all four race endings); optional staged objective prerequisites via `"requires"` remain supported.
- Mission select progression/completion tracking (including recorded outcomes), JSON save/restore at `user://campaign_progress.json`, group-tab campaign menu, Next Mission/Replay-Retry/Campaign Menu flow on the dedicated Mission Report, live objective progress/status UI, projected zones and escort/boss markers, Summary/Comparison statistics tabs (APM, commands, resources, units/buildings, supply, upgrades).

Campaign playtest/balance pass (complete):

- `CampaignBot` overlays objective tactics on the fair `EconomyBot` (escort/capture/boss/survive/destroy-all priority, threat defense, home guards, optional bonus capture) using only own observation/public data.
- `CampaignPlaytestRunner` exercises all 31 missions headlessly (`--campaign-playtest [--campaign-mission <id>] [--pursue-bonus] [--campaign-trace] [--out <jsonl>] [--verify] [--require-complete]`).
- Balance tuning: player-side campaign nodes 3000 Loam / 2500 Lumen, enemy-side nodes 900/1200, one enemy AI on easy/normal across missions, boosted campaign starting forces/resources (including 05b branches, finale.02, expanded Earthans 05b expedition, plus a mammoth swap in Choir 02 and extra banner guard/herald in Earthans 06/Rorgh 05b after Vol. 5 elevation templates). Result: 31/31 victories, 0 invalid commands, ticks 367–10010 (avg 3301), aggregate `56e96274b6f98b8a`, verified deterministically.

Campaign polish status:

- Procedural briefing/menu backdrop, constellation/arc motifs and per-race briefing accent colors are implemented; optional future polish is deeper per-mission scripting variants and additional mission variants within branches.

### 4.6 Maps

- Implemented competitive 1v1 pool: 6 maps — Hearthline Crossing plus generated Twin Rivers, Drowned Terrace, Highland Canal, Glass Flats, and Ember Basin — all 2-player 180° rotational symmetry with cliffs, water/ford/bridge identity, matched start/resource budgets, and Terrestrial connectivity. Ninefold Basin provides the 9-slot PvE/FFA layout with 9 equal starts, and Fourfold Verge provides a dedicated 4-player 48×48 PvE layout (4 starts, 60 nodes, 3 bases/player, central lake/bridge cross, watchtowers, destructibles, 90° rotational symmetry).
- Map metadata validation implemented for competitive 2-player and dedicated 4-player PvE scenarios: `data/match/scenarios/*.json` optional `metadata` (`layout: competitive` + `symmetry: rotational_180` or `layout: pve_4p` + `symmetry: rotational_90`; `basesPerPlayer`, `loamPerPlayer`, `lumenPerPlayer`, `pathingTiles`, `waterRoutes`) is validated for terrain/elevation/start/node/watchtower/destructible rotational symmetry, equal resource budgets, expansion-base resource clustering and main-base proximity, elevation-aware shortest Terrestrial pathing cost (adjacent-start pathing for 4-player maps), ramp adjacency, layer placement/overlap and distinct water/bridge route components; generator `tools/generate_skirmish_maps.py` emits metadata deterministically.
- Map layers implemented (upgraded in Vol. 5 to multi-tier `0..3` elevation with inferred-base `r` ramps and high-ground sightline rule): optional `elevationFile` raster layer on TerrainGrid with elevation-aware traversal/pathfinding/crowd movement, flat same-elevation building footprints, continuous 3D terrain rendering and snapshot elevation hash; optional scenario `watchtowers` (neutral capture-radius vision towers with team controller/contest state) and `destructibles` (attackable blocking rocks with crowd bodies/footprints cleared on destruction) with client rendering and right-click attack support. `Highland Canal` carries all three layers symmetrically; validator/tests reject malformed/unsymmetrical layers and exercise ramp traversal, watchtower vision/contest and destructible clearing.
- Dedicated 4-player PvE layout `Fourfold Verge` implemented with generator/validator/tests/smoke/docs/golden snapshot; optional remaining map work: shared flow-field pathing for very large groups and additional community maps.

## 5. Technical architecture

### 5.1 Repository layout

```text
/sim/Vibecraft.Sim
  /Terrain     terrain grid, movement table, weighted A*
  /Movement    UnitBody, CrowdMover, DestinationPlanner, GroupMoveIssuer, SpatialHash
  /Commands    typed PlayerCommands + FIFO queue + validation
  /Match       catalog/scenario/library, MatchSimulation, observations, campaign, hash
  /Input       hotkey catalog/profiles/resolver, control groups
/ai/Vibecraft.Ai
  /Belief      fair belief state / last-seen contacts
  /Bot         IBot, BotContext, DummyBot, EconomyBot, difficulty, observation adapter
  /Matches     BotMatchRunner, SkirmishRunner
  /Benchmarks  CrowdBenchmark
/ai/Vibecraft.Ai.Runner   benchmark + 1v1 match CLI with JSONL/verify
/tools/Vibecraft.DataValidator  data/map validator CLI + golden snapshot checks
/client/Vibecraft.Client  Godot 4.7.2 + C# 3D demo (Main, WorldView3D)
/tests/Vibecraft.Sim.Tests  xUnit simulation tests
/tests/Vibecraft.Ai.Tests   xUnit AI/bot-match/skirmish tests
/data/economy               resources.json
/data/terrain               movement_classes.json
/data/movement              crowd_settings.json
/data/input                 hotkey actions/profiles
/data/races                 poc_rosters.json (loam/lumen costs, movement classes)
/data/match                 poc_match.json (rules, unitStats, buildings, upgrades, abilities)
/data/match/scenarios       hearthline_crossing.json, ninefold_basin.json, campaign_*.json
/tools/generate_original_assets.py  deterministic original glTF/portrait/WAV generator
/tools/generate_campaign_data.py    deterministic 31-mission campaign/scenario/map generator
/data/assets               original glTF models, portrait PNGs, WAV SFX/music, manifest.json
/data/validation            golden_snapshot.json (deterministic data/map/asset snapshot)
/data/campaign              poc_campaign.json (31 missions)
/data/maps                  hearthline_crossing.txt, ninefold_basin.txt, test_water_crossing.txt
/docs                       design docs, MASTER_PLAN.md, asset credits, screenshots
```

### 5.2 Simulation model

- Fixed tick: POC data at 20 Hz; `MatchCatalog.WithTickRate` allows 30 Hz benchmarks without altering rules, and the 30 Hz full-match/FFA performance benchmarks are profiled in CI.
- Deterministic within build/platform: ordered entities, integer/stable ordering, no hidden randomness, `DeterminismHash`.
- Command-driven: humans and bots submit identical typed commands; all validation server/sim-side.
- Observation boundary: `MatchSimulation.Observe(playerId)` exposes own state, public nodes, and currently visible hostile enemies; bots never receive hidden state.
- Team model: `PlayerSetup.TeamId` (default own player ID), shared vision, allied hostility logic, team elimination/victory.
- Data-driven: units, buildings, upgrades, abilities, scenarios, campaign, terrain, input, movement settings live in `/data`.
- Planned simulation extensions:
  - projectile entities/travel time/impact events;
  - buff/debuff/status-effect system (timed modifiers, auras, channels);
  - morph/transform, transport load/unload, add-ons, rally/cancel/hold/patrol commands;
  - unit/building requirements (tech prerequisites) and building add-on/attachment rules;
  - map layers: elevation/ramps, destructibles, watchtowers;
  - stronger flow-field/shared pathing for very large groups.

### 5.3 AI

- Contract: `IBot.Decide(BotContext)` receives own units/buildings/economy/nodes and `IBeliefState` updated only from observations.
- Fair difficulty tiers alter thinking budgets only; no resource/vision cheats.
- Implemented in `EconomyBot`/`CampaignBot`:
  - per-race opening templates, race tech/second/third production, signature macro tools, difficulty cadence tiers;
  - base-waypoint + orbit scouting, expansion sites, defense calls, shared team attack/defense coordination and build-site reservation;
  - team-aware/FFA target selection across hostile starts;
  - per-unit ability scheduling (heals/shields/buffs/debuffs/reveals/non-lethal direct damage/Forward Procession), damaged-unit retreat/regroup thresholds, and focus-fire attack-group micro using only fair observation metadata;
  - campaign objective tactics + scripted mission triggers (campaign bots opt out of skirmish micro for tuned balance);
  - deterministic batch evaluation, pairing matrix, FFA9/1v8 soak reports and CI gates.
- Optional future AI polish: kiting/anti-splash spreading, area/stealth/EMP ability scheduling under simultaneous-turn constraints, broader seed sweeps and deeper campaign scripting variants.

### 5.4 Client (`WorldView3D` + `Main`)

- Godot 4.7.2 + C#, net8.0, `Godot.NET.Sdk/4.7.2`.
- Full-screen 3D world in a `SubViewportContainer` (1280×720 virtual canvas); isometric-style orthographic camera (45° yaw, ~35.3° tilt, Q/E yaw rotation), GPU-filtered soft fog texture, imported original glTF 2.0 models with `AnimationPlayer` clips for all resources/units/buildings (procedural fallback models retained), 2D projected overlays/HUD, rotated minimap viewport footprint in the bottom console.
- Input raycast/projection maps screen coordinates to `Vec2` ground plane; camera yaw rotation supported.
- Gameplay state only from `MatchSimulation`; no Godot physics/navigation/gameplay.
- Implemented: imported original glTF asset pack (80 models generated from source with five animation clips each, owner tinting), Phase 2 shaders/biomes/lighting/fog/water, Phase 4 VFX, expanded WAV SFX/music/ambient (26 SFX + 7 tracks wired to screens/race ambience/commands/alerts/upgrades/dialogue/abilities), baked 2D portraits/icons/key art; drag-box/Shift/Ctrl selection, control groups, double-click, patrol/hold/rally; placement validity preview, queue/cancel UI, research/ability cooldown display, tooltips; hotkey rebinding/settings screen, replay/spectator viewer, campaign dialogue/progress UI; responsive layout/scaling and export presets for Windows/Linux/macOS.
- Implemented additionally: Tutorial/Help screen (`--tutorial`), map-layer terraces/watchtower/destructible rendering + obstacle attack clicks, replay per-player perspective fog (`P`/`--replay-perspective`), showcase replay browser integration, expanded audio cue/music/ambient wiring.
- Planned/optional/blocked: `model_3d` rollout for the remaining 32 non-unit entities (all 46 unit GLBs + `earthans.chancery` + `loam_bed` = 48 GLBs baked via scripted Blender 4.0.2 pipeline; external Image-to-3D conversion tooling such as `trimesh`/`pygltflib` is absent); remaining ungenerated 2D sheets/icons require raising the OpenRouter key cap; movement/load tooltips; additional accessibility/input presets.

### 5.5 Assets and art pipeline

- Art is a hybrid of detailed procedural 3D models built in `WorldView3D` and an imported original asset pack under `data/assets/` authored deterministically by `tools/generate_original_assets.py` (source-controlled, dependency-free, CC BY-SA 4.0).
- **Animated selection headshots:** all 80 selectable entity portraits (46 units, 32 buildings, 2 resources) have approved 8-second OpenRouter Video API clips (`tools/headshot_videos.py`, `heygen/heygen-video-1`, 480p 1:1, $0.16/clip) with source MP4s + 24-frame flipbook atlases in `art_source/**/2d/headshot_video*`, published to `data/assets/portraits/videos/` and linked from manifest portrait `video` blocks; `BattleHudView` loops the active selected entity's headshot animation in battle.
- Target style: stylized low-poly with faction palettes from `docs/20-factions.md`.
- Imported pack now: **80 low-poly models** (48 Blender-authored `.glb` + 32 procedural `.gltf`; 2 resource nodes, all 46 roster units, all 32 buildings) with embedded buffers/material data, named animation nodes and five glTF 2.0 animation clips (`idle`/`move`/`attack`/`cast`/`death`) each, 5 original 96×96 legacy portraits, 26 original 16-bit PCM SFX, 7 loopable WAV music/ambient tracks, plus baked schema-v2 2D assets (106 portraits, 134 icons, 5 key-art textures) and a SHA-256 manifest. Client loads models via `GltfDocument`/`GltfState` with per-owner tinting and `AnimationPlayer`, WAV via `AudioStreamWav.LoadFromFile`, and PNGs via `Image.LoadFromFile`, with procedural synthesis/fallback models kept when assets are absent. Unit GLBs use reviewed visual scales (`WorldView3D.ReviewedUnitVisualScales`: workers 0.36× ≈ 2/3 standard, standards 0.46–0.48×, heavy 0.52–0.62×, massive/capitals 0.62–0.70×) and manifest `bounds` to drive 32-sample ground-projected selection rings and head-top health/shield bars; buildings use measured model bounds for ground rings and top-of-structure bars, with destructibles, standards, resource nodes and right-click target hints also anchored in world space.
- Pipeline: generator source (`tools/generate_original_assets.py` + `tools/gltf_animations.py`) → glTF 2.0 / PNG / WAV → data/assets → Godot runtime loading; approved 2D art and Blender-authored 3D models from `art_source/` publish via `tools/bake_assets.py`; asset metadata/license/hashes/bounds tracked in `data/assets/manifest.json` and `docs/asset-credits.md`. Blender 4.0.2 scripted builders (`tools/model_validation.py`, `atlas_paint.py`, `blender_common.py`, `blender_runner.py`, `blender_export.py`, `approve_model.py`, shared unit kit `unit_kit.py`/`unit_textures.py`/`unit_models.py` + `unit_race_*.py`) author all 46 roster unit GLBs (1,676–4,612 tris, 1024² race atlases, 5k budget) plus `earthans.chancery` and `loam_bed` with `art_source/.../3d/export.glb` committed, procedural `.gltf` embedded as fallback, and Cycles preview sheets reviewed per unit.
- Asset validator implemented in `DataValidator`: manifest schema/license/required entries, path safety, SHA-256 hashes, glTF 2.0 structure/triangle budgets/buffers, WAV PCM headers/durations, PNG signatures/dimensions; golden snapshot tracks asset counts/manifest hash.
- Audio: expanded original imported WAV pack (26 SFX + 7 music/ambient loops) plus runtime synthesis fallback, wired to screen music moods, race ambient beds and command/alert/upgrade/dialogue/ability cues; no third-party ripped assets. Remaining: richer animation/VFX tiers.

### 5.6 Replays, events, and future networking seam

- Replay format v1 (`vibecraft-replay`) is JSON `.vcreplay`: match metadata/version, player setups, ordered command log (`tick`, `sequence`, full command DTO), hash checkpoints, sampled per-player observation log, and verifier results. Replays are deterministic for the same build/data; no wall-clock or hidden state is used in playback.
- `ReplayPlayer` seeks by rebuilding from tick 0 (backwards) or stepping forward (forwards); campaign missions replay through registered post-tick hooks. `ReplayAnalyzer` derives an event timeline from observations for markers and audio cues.
- Spectator client uses `ObserveSpectator()` + spectator mode in `WorldView3D` (full vision); this is separate from fair gameplay observations and bot belief.
- ReplayAnalyzer emits match start/end, building constructed/lost, player eliminated, and command-derived events for ability casts (with ability/sfx detail), research, warp-in, Revision, Readings, Advance, Standards, Edicts, morphs, and Succession; client maps them to synthesized/imported SFX cues and timeline markers.
- Spectator per-player perspective toggle (`P` key, HUD Perspective button, `--replay-perspective=<all|playerId>`) switches WorldView3D fog/unit/building/projectile/standard visibility and minimap fog between all-vision and any player's fair visibility grid; showcase replay library lives under `data/replays/` (4 deterministic matchup replays generated by `scripts/generate_showcase_replays.sh`) and is merged into the Replay browser.
- Rally-point commands are included in replay analysis (`rally_point` events with confirm SFX); optional replay polish remains bookmarks/clips and team-perspective aggregate view (optional polish only).
- Networking remains deferred: do not add server/account/matchmaking code in current milestones. Keep commands, observations, and determinism clean in case a later self-hosted/direct-connect mode is chosen.

## 6. Remaining work breakdown

### A. Core simulation and mechanics

- [x] Projectile entities with travel time, impacts, client overlay, and throttled impact audio cue reusing imported attack SFX.
- [x] Status effects (timed attack/armor/vision/speed modifiers, disables, damage/heal over time, ally/hostile areas, stealth via Mire Cloak/Censor Veil/Visitor detector/Surveyor detector/Mire canopy, building Standards Aura, planted Standard aura, Choir Acid Burn/Rooted/Storm-Shocked/Brood Ward/Venomed, Rorgh Welcome/Seared/Slowed/Willing/decoy, Unwritten Observed/Actualized/Consolidated/Stunned implemented; generic channelled-ability framework added with `earthans.brace` (Dragon Cannon 2s channel -> Braced +2 armor 12s, interrupted by damage/new orders), and support-building auras via Signal Bastion (vision aura), Spore Spire (canopy), Nexus Beacon (Procession field) and Margin Spire (Palimpsest Frame); 22 status effects total).
- [x] Transport load/unload, unit morph, cancel training/research, hold/patrol/rally, and add-on build/attach commands.
- [x] Tech prerequisites: upgrade prerequisite validation/UI, advanced-unit upgrade gates, add-on host wiring, add-on-gated tier-2 attack/armor upgrades for all four races (Earthans Drill Yard, Choir Molt Chamber, Rorgh Chorus Amplifier, Unwritten Revision Desk), and own-race completed-building prerequisites for Sky Dock/Standards Hall, Hearttree/Cloud Roost/Elder Glade, Sanctum/Procession Gate, Observatory/Cathedral, Signal Bastion/Spore Spire/Nexus Beacon/Margin Spire with placement rejection, UI disabled hints/tooltips, AI prerequisite checks, and catalog cycle validation.
- [x] Complete race signature layers (see section 7): Earthans, Choir, Rorgh, and Unwritten signature mechanics with counterplay, AI/client/tests all implemented (deeper optional tech-depth polish tracked in B).
- [x] Hostile/ally targeting edge cases, shared vision policy, 9-player team rules, all AI-vs-AI match completion validation: team-shared visibility/targeting tests, 9-slot FFA/1v8 full-completion soaks, 1vN preset wiring, all-16 ordered 1v1 pairing matrix, and team build-site/expansion reservation in `TeamCoordinator` (zero invalid commands across gates).
- [x] Map layers: multi-tier elevation/ramps, high-ground sightlines, destructibles, watchtowers, richer validator (elevation 0..3 + flat footprints + elevation-aware pathing/crowd/continuous heightfield client; neutral watchtower capture/vision; attackable destructible obstacles; validator symmetry/mirroring/placement/snapshot hash; tests on Highland Canal and synthetic maps).
- [x] Movement: deterministic local avoidance steering (right-hand lateral sidestep for mutually moving bodies, fixing head-on group deadlocks) and body-radius clearance-aware A*/destination-slot routing/movement for large bodies implemented with tests and new `crowd_settings.json` avoidance settings; pooled/reusable movement buffers, flat SpatialHash, fast visibility reveal, team-indexed target acquisition, cleanup/projectile fast paths, 30 Hz full-match/400+ unit performance profile/benchmark and threshold gate are implemented. Buildings and immovable bodies participate in the crowd solver.

### B. Race passes and content

For each race, complete in order **Earthans → Choir → Rorgh → Unwritten**:

- [x] Finish roster to first-pass ~8 units / 6 buildings; then launch 10–13 units / 7–9 buildings (all four races now at 11–13 units / 8 buildings: Earthans 11/8 with Censor/Censorate + Signal Bastion, Choir 13/8 + Spore Spire, Rorgh 11/8 with Hymn/Radiance Spire + Nexus Beacon, Unwritten 11/8 with Treatise/Palimpsest Hall + Margin Spire; totals 46 units / 32 buildings).
- [x] Add missing upgrades/tech tree and ability set; wire data, tests, HUD buttons, tooltips (Earthans 9 upgrades/8 abilities, Choir 8 upgrades/11 abilities, Rorgh 9 upgrades/7 abilities, Unwritten 9 upgrades/6 abilities all wired and tested; catalog totals 35 upgrades/32 abilities/22 status effects; add-on-gated tier-2 upgrades and building prerequisite chains across all four races).
- [x] Implement signature mechanics fully with counterplay:
  - [x] Earthans: Banners/Standards, Great Edicts, Decamp/Encamp, Call the Banners, add-ons, Census/Survey (core signature mechanics, tech depth, counterplay commands, AI usage, client controls, tests and first-pass art/VFX/audio implemented; launch-tier polish tracked in M2).
  - [x] Choir: Canopy/Succession biomes, Biomass, Pack Tactics, Seedpods/Choristers, morphs (full first pass implemented: Canopy geometry + Bloom/Mire/Ember Succession, Biomass from mature canopy/Remains, Pack Tactics, Seed charge/HatchBrood loop + Chorister cap, 8 upgrades/11 abilities, hostile canopy-clearing/suppression counterplay that stalls transitions, 13 units/8 buildings incl. Elder Glade/Hornet Cloud/Mammoth/Spore Spire, AI/client/art/VFX/tests; optional future Skywhale/Instincts ideas remain optional expansions).
  - [x] Rorgh: Lattice, Welcome/Testimony/Perspectives, Procession/Relays, Integration scope decision (implemented with Lattice regen/cohesion/severed, Welcome/Testimony/3 Perspectives, Procession fields + WarpInCommand, Integration limited to workers/basic infantry with interruptible one-per-type conversion, Shepherd Forward Procession temporary field for forward warp-ins, and Earthans EMP Pulse jamming abilities/breaking Lattice links).
  - [x] Unwritten: Duality (Actual/Echo, Transpose/Consolidate), Advance debt/Correction, Observation/Insight/Actualize, Frames, plus stretch systems Readings (out-of-combat A/B loadout swap with tradeoff stats and Echo mirroring) and Revision (5 Insight/30s cooldown local 2s position/HP/shield rewind at a Palimpsest Hall from rolling history, hashed/replay-safe).
- [x] Complete SC2-size/supply matrix and water trait/ability table for all units; balance via headless batches: `docs/roster-matrix.md` + `RosterMatrixTests` enforce bands/water identities; 16-pairing matrix, FFA9/1v8 soaks, benchmarks and 31/31 campaign playtest pass.
- [x] Detailed art pass per race: all four races' full rosters/buildings have procedural detail plus imported original glTF models (80 total) with five animation clips each, canopy/Lattice/portal/Frame/forward-field VFX, 26 WAV SFX + 7 music/ambient loops, **106 portraits** (5 legacy + 88 entity + 13 character), **134 icons**, 5 key-art textures, Phase 2 world/lighting/water/fog overhaul, Phase 4 VFX/HUD skins, and fresh promo screenshots. Visual-overhaul follow-through (`docs/design/00-DESIGN-OVERHAUL-PLAN.md`): Phase 0–4 engineering landed; remaining ungenerated 2D production (16 ability/upgrade icons, 5 resource/prop icons, depleted portraits, turnaround/biome/HUD chrome/bust sheets) is blocked on the OpenRouter key's $20 cap, and external Image-to-3D GLB conversion is blocked on missing local mesh-conversion tooling (the Blender 4.0.2 scripted pipeline baked all 46 unit GLBs plus `earthans.chancery` and `loam_bed` = 48 GLBs with 32 procedural non-unit fallbacks retained); release-owner signing/publishing steps remain.

### C. AI and PvE

- [x] Race-specific build orders and scouting logic: all four races build race tech/second-production structures and use signature tools; idle combat units scout the public enemy start when no enemy building is known and then orbit enemy base waypoints to locate structures (fixing the arrival re-issue stall); shared team visible-building intel; per-race opening templates (`OpeningBuildOrder`, Earthans earlier second production/hearthtap) drive skirmish macro openings while campaign bots use the tuned baseline.
- [x] Expansion handling, defense, attack-group coordination, retreat decisions: bots expand with extra HQs at distant resource clusters (2–3 HQs by difficulty), add Hearthtaps at expanded bases, pull all combat units to defend buildings/workers under threat, coordinate shared team attack goals/defense requests, retreat badly damaged combat units (≤20% HP) to the primary base until recovered (≥45% HP) with order throttling, and focus fire nearby attackers on weak visible enemies (≤35% HP) using observed HP/shield values; campaign bots keep the previous scratch-free objective behavior for balance stability.
- [x] Ability/upgrade usage by AI, fair difficulty verification (Easy/Normal/Hard): difficulty tiers alter decision cadence/budgets only; bots use Edicts/Survey/Census/Standards, Succession/Hatch, and macro tools; skirmish bots build race production add-ons and research prerequisites/affordable upgrades from fair own-upgrade/building-queue observation data while keeping a resource reserve; they schedule legal per-unit heal/shield/buff/debuff/reveal/channel/Forward-Procession/non-lethal-damage abilities from fair cooldown/status metadata (EMP/stealth/area-damage casts intentionally skipped to avoid same-tick ordering rejections in batch runs); campaign bots opt out of skirmish research/micro for balance stability. Optional kiting/spreading and area/stealth/EMP scheduling remain optional polish.
- [x] Team-aware target/base selection for 1v2…1v8 and FFA; custom team preset UI: `TeamCoordinator` provides shared attack goal based on public hostile starts + freshest visible enemy buildings, teammate defense requests, and build-site/expansion-base reservation in team modes (1v2/1vN/1v8); FFA uses individual coordinators; setup menu `1vN` mode + Allied AIs selector (1–8), CLI `--1vN`/`--team=N`, shared `SkirmishPresets.OneVsMany` helper, replay `1vN` mode id, and tests for all counts + 1v3/1v8 runner presets.
- [x] Campaign-specific scripted AI behaviors: every mission layers timed/region-entry enemy waves, ambushes, reinforcements, and dialogue triggers (with boss/spawn scripting), while `CampaignBot` applies mission-objective-specific player tactics (escort/capture/boss/survive/destroy-all/bonus) and enemy AI cadence/resources are tuned per mission (`BALANCE_OVERRIDES`, 31/31 playtest pass).
- [x] Long-run soak tests for 9-slot FFA and 1v8; balance reports; CI batch matrix: 9-slot FFA 4000-tick and 1v8 3000-tick AI-only soak tests plus `SkirmishBatchRunner` full-completion batches (9-slot FFA 2 rotated games finishing in ~13.5–13.8k ticks; 1v8 4 rotated games) pass with zero invalid commands, race-level aggregate stats and CI gates; all 16 ordered 1v1 pairings run in CI via `scripts/run_pairing_matrix.sh` with decisive winners and zero invalid commands.

### D. Campaign

- [x] Mission-specific maps/layouts and starting forces: 31 unique 34x18 campaign scenarios/maps (7 per race + 3 finale), per-mission starting units (both sides) and player starting Loam/Lumen.
- [x] Scripted triggers/regions/timers/wave spawning/reinforcements: data-driven tick triggers and region/area-entry triggers (watcher player/enemy, circular region, atTick gate, one-shot spawn-wave or dialogue action) with base/center/point spawns, enemy waves, player reinforcements, timed/region dialogue; all 31 missions use region triggers and tests cover gating/one-shot/non-entry.
- [x] Campaign-specific objectives: destroy HQ/buildings, survive, kill units, bonus objectives, HQ-loss failure, escort, capture (with contested decay) and boss objectives implemented with loader/data validation, synthetic behavior tests, real-mission region/escort integration tests and all-mission instantiation; multiple concurrent primary conditions, **staged prerequisite chains** (`"requires"` earlier objective id, locked UI status) and **branching mission outcomes** (`outcomes` requiring completed objectives and selecting `nextMission`, propagated through `CampaignProgress` and the finale chain) are implemented and tested.
- [x] Briefing/portrait/dialogue UI, mission select progression/completion tracking, save/load between missions: campaign briefing panel with group tabs (Earthans/Choir/Rorgh/Unwritten/Finale), objectives, forced dialogue subtitles, COMPLETED/AVAILABLE/LOCKED progression UI, branch-outcome display, JSON progress/outcome save/load at `user://campaign_progress.json`, Next Mission/Replay-Retry/Campaign Menu buttons on the dedicated full-screen Mission Report (`UI/MissionSummaryView`) with Summary/Comparison tabs, live objective progress/status panel, projected capture/escort zones, escort rings and boss rings, original manifest-mapped speaker/race portraits in briefing panel + dialogue overlay, procedural campaign backdrop/constellation/arc art + per-race briefing accent colors, and `--verify-campaign` headless graph/menu self-test.
- [x] Expand from 8-mission MVP toward 7 missions per race + 3-mission Fifth Register finale and true ending material from `docs/30-story.md` (31 missions total, branching mission pairs and ending outcomes).
- [x] Campaign playtest/balance pass: fair objective-aware `CampaignBot`, deterministic 31-mission `CampaignPlaytestRunner` with CLI JSONL/verify/require-complete/trace flags, campaign balance tuning and CI gate; 31/31 victories with invalid=0 (`CampaignPlaytestTests` covers determinism, trace, completion and invalid arguments).

### E. Client, 3D art, audio, UX

- [x] Control groups 1–0 wired to `/sim/Input` `ControlGroupController` (recall, Ctrl create, Shift add, Alt steal, Ctrl+Shift remove, dead-unit pruning, double-tap recall centers camera, HUD help text, `--verify-input` headless self-test; shared API unit tests).
- [x] Camera bookmarks and double-click same-type selection: `camera.save_1..8` / `camera.goto_1..8` wired through `HotkeyResolver` (default Ctrl+Shift+F1–F8 save, Shift+F1–F8 jump; saves center and zoom, clamps after jump, resets per match); double-click own unit selects all owned units of that type (Shift adds); HotkeyTests cover all bookmark bindings and `--verify-input` headless self-test checks bookmarks + double-click.
- [x] Rally points, hold/patrol/cast/morph/load/cancel controls; queue display/cancel UI; build/research/ability tooltips and progress bars: rally/hold/patrol/cast/morph/load/unload/cancel controls, HUD Attack/Stop/Hold/Patrol buttons when units are selected, enemy unit/building left-click selection with full projected-height hit sampling and red selection ring, rally-point line/flag marker with bounds validation/observation/hash/replay event, selected-building queue display + Cancel Training/Research buttons, hover tooltips for build/train/research/ability/add-on/Earthans Edict/Banners/Census/Survey buttons, training/research queue progress bars and research/ability cooldown progress fills are implemented; advanced movement/load tooltips remain optional polish.
- [x] Placement validity preview (green/red footprint), smart command feedback/error log: `CheckBuildingPlacement` powers green/red ghost previews with Hearthtap snapping and blocker reasons plus safe placement submission; persistent Command Log panel (F8/HUD toggle, latest 50 timestamps) records rejected commands, disabled actions, invalid placements, and resource/supply/requirement errors; `--verify-input` self-test checks log capture.
- [x] Hotkey rebinding/settings screen wired to `/sim/Input` profiles: settings menu screen with paged 88-action list, two slots per action, key/mouse capture, clear/reset classic, conflict/reserved/parse validation via `HotkeyProfileEditor`/`HotkeyProfileValidator`, persistent `user://hotkey_profile.json` save/load, immediate resolver wiring for control groups/attack-move/hold/patrol/stop/select army/idle worker, `--settings` screen smoke and `--verify-settings` headless self-test; profile editing has unit tests.
- [x] Minimap upgrades/attack pings; accessibility/UI scaling: minimap diamond markers for upgrade-capable buildings, research/add-on pulse rings, completed-upgrade cyan pings, automatic under-attack pings coalesced by proximity with throttled alerts, manual Alt+RMB attack pings on map/minimap; menu UI scale cycling 75–150% + High Contrast palette persisted in `user://accessibility.json`, CLI overrides, `AccessibilitySettings` tests + headless selftest checks.
- [x] Replace procedural proxies with imported original glTF models; better animations/VFX; audio pass (SFX/music/ambient): original generator-authored glTF 2.0 models cover **all 80 entries** (2 resources + 46 units + 32 buildings) with manifest hashes, `idle`/`move`/`attack`/`cast`/`death` clips played via Godot `AnimationPlayer`, owner-tinted runtime loading, flight/hover/aquatic placement, aura overlays and procedural fallbacks; 106 portraits (legacy + entity + characters), 134 icons, 5 key-art textures, 26 WAV SFX, 7 WAV music/ambient loops with client mood/ambient/cue wiring and required-music-track validation; Phase 2 terrain/water/fog/lighting and Phase 4 projectile/muzzle/death/portal VFX added; `art_source/` + OpenRouter `tools/art_gen.py` + deterministic `tools/bake_assets.py` + `tools/gltf_animations.py` pipeline and schema-v2 manifest validation landed; validator full-coverage/hash/fuzz/animation tests and `--verify-assets` selftest (`models=80 animations=80/80 sfx=26 music=7 ...`) implemented. Blender 4.0.2 scripted 3D pipeline added (`tools/model_validation.py`, `atlas_paint.py`, `blender_common.py`, `blender_runner.py`, `blender_export.py`, `approve_model.py`, shared unit kit `unit_kit.py`/`unit_textures.py`/`unit_models.py` + `unit_race_*.py`; GLB validation/fallback-aware bake/client resolver/scale table) and baked all 46 unit GLBs plus `earthans.chancery` and `loam_bed` as textured animated GLBs (48 GLBs + 32 procedural `.gltf`).
- [x] Replay recorder, replay browser/viewer, spectator UI, event/audio cues (format v1 + all-command codec + recorder/verifier/seekable player, browser, spectator viewer with timeline/pause/speed/seek, derived event markers and SFX cues, command-derived ability/research/warp/Revision/Readings/morph/Succession/Standard/Edict events, per-player perspective fog toggle, showcase replay library in `data/replays/`, CLI save/play/perspective options).
- [~] Packaging/export presets for Windows/Linux/macOS, launch scripts, release artifacts, CI matrix expansion: Linux/Windows/macOS presets, client-local `Vibecraft.Client.sln` (`ExportDebug`/`ExportRelease`), ETC2/ASTC macOS setting, `scripts/export_release.sh` (fails on Godot `ERROR:`/missing `.pck`/missing client DLL), portable staging with data/licenses/README/launchers, archives + checksums + manifest, `scripts/test_release_packaging.sh` staging/contract self-test, `scripts/headless_smoke.sh`, multi-OS build/test/validator/client-build CI matrix, headless smoke job, bot/benchmark job, and tag/workflow_dispatch export-and-upload job are implemented. Actual template-backed exports were verified locally after installing Godot 4.7.2 mono export templates: Linux (64 MB), Windows (74 MB), and macOS (125 MB) archives build with valid SHA-256 checksums/manifest, and the extracted Linux package passes headless quickstart, `--verify-assets`, `--verify-input`, and showcase replay smoke. Remaining release-owner items: native-host Windows/macOS run checks, signing/notarization credentials, and tagged GitHub release publishing.
- [x] Campaign menu/briefing procedural backdrop art, per-race accent styling, channel VFX rings, and 3D map layer/aura-ring polish added.

### F. Quality, CI, release, community

- [x] Expand CI: multi-OS client build, headless Godot smoke, all-pairing bot matrix, 9-slot FFA/1v2 regressions, benchmark threshold checks, data validator (multi-OS Ubuntu/Windows/macOS build+test+validator+Debug/Release client matrix, headless Godot smoke suite incl. `--verify-performance`, staging packaging self-test, bot-verify job with all-16 ordered-pairing matrix, crowd/full-match/FFA threshold gates, full-completion FFA9/1v8 soak gates with `--require-complete --verify`, uploaded JSON results, and tag/manual export job implemented in `.github/workflows/ci.yml`; scheduled nightly workflow `.github/workflows/nightly.yml` runs tests/validator, exports `<GameVersion>-dev-<run>` packages for all platforms, smoke-tests the packaged Linux build, uploads 14-day artifacts, and refreshes the rolling `nightly` GitHub prerelease).
- [x] Add data/map validator CLI and golden snapshots; fuzz malformed data/maps (`tools/Vibecraft.DataValidator`, `DataValidator`, `data/validation/golden_snapshot.json`, structured issues, malformed-data/map fuzz tests, plus original-asset manifest/glTF/WAV/PNG hash validation and asset fuzz cases).
- [x] Replay determinism and save/load tests (codec round-trip for all 35 commands; truncated/tampered command/observation/hash rejection; save/load/verifier/seek/sequential playback; campaign trigger replay; AI-recorded replay save/load/verify; client headless replay smoke).
- [x] Mid-match game save/restore: `.vcsave` save format v1, deterministic replay-prefix capture/restore with resumed recording, campaign trigger/objective/dialogue restore, pending save-tick command handling, tamper/malformed validation, client Load Game browser + HUD F5/F9/auto-save, CLI `--save`/`--load`/`--saves`/`--verify-saves`, tests (`SaveGameTests`) and headless smoke coverage.
- [x] Performance benchmarks and optimization: `MatchBenchmark`/`BenchmarkArmySpawner` cover 30 Hz full-match (500+ spawned / 400+ minimum live units) and 9-player FFA (400+ minimum live units) with deterministic replay hashes, mean/p99/allocation/min-live-units threshold evaluation and CLI JSON output; simulation hot-path optimizations (flat pooled SpatialHash, reused movement bodies, span-based visibility reveal, team-indexed target acquisition, skip-unused-race systems, allocation-free cleanup/projectile/order loops, direct terrain/table arrays, pooled `GridPathfinder` A* scratch buffers + thread-local terrain/clearance passability cache, local-avoidance/clearance fast paths) and client optimizations (incremental fog updates, reused sync sets, half-rate detail animation, fewer per-frame material updates) keep local full-match at mean ≈6.7ms/p99 ≈39.6ms (85MB measured allocations, 426 minimum live units) and FFA9 within its CI thresholds (latest mean ≈7.1ms/p99 ≈42.4ms, 104MB, 449 minimum live units). Client `ClientPerformanceTracker` instruments real frame/logic times with F3 overlay, `--verify-performance` headless selftest (409 live units, ~58.3–58.8 FPS Debug, frame avg ≈17.0ms, logic avg ≈12.8–13.1ms/p99 ≈24.9–32.6ms, thresholds 40 FPS floor / 25ms avg / 100ms p99), smoke-suite wiring and CI gates; 60 FPS GPU rendering target remains an optimization goal on real hardware.
- [ ] Git initial commit, GitHub remote, tagged releases, downloadable signed builds, issue triage, contribution guide maintenance (release-owner steps; local repo exists with no commits; Godot 4.7.2 mono export templates are installed and unsigned template-backed Linux/Windows/macOS packages are built in `dist/` with verified checksums; signing/notarization credentials, remote/push, tagging, and native Windows/macOS run checks remain).
- [x] Balance patch cadence and changelog/versioning: `CHANGELOG.md` (Unreleased/release sections), `docs/VERSIONING.md` (semver/replay-format independence, balance gate checklist, data-first patch cadence), release notes flow documented.
- [x] Mod/custom-map documentation after core content: `docs/MODDING.md` covers data schemas, units/buildings/abilities/statuses/upgrades, scenario maps/elevation/watchtowers/destructibles/metadata, campaign missions/triggers/outcomes, asset generation, validation/golden snapshot, tests, custom scenario/replay usage and licensing rules.

### G. Deferred explicitly (do not start until content/plan complete)

- [ ] Networking protocol, self-hosted/LAN/direct-connect or official online server, accounts, matchmaking, ranked ladder, cloud replay service. (Architecture stays network-ready via commands/observations/determinism, but no implementation in current milestones.)
- [ ] Matchmaking/live-ops moderation tools.
- [ ] Optional future custom engine port / native performance rewrite.

## 7. Milestone roadmap and acceptance gates

### M0 — Public GitHub baseline — **complete**
- Licenses, README/screenshots, CI workflow, issue templates, contributing/security/asset docs, single-word race display names.
- Gate: clone/build/test/run instructions work; current demo release ready.

### M1 — Core RTS foundation + 3D world + PvE setup — **complete**
Done:
- fixed-tick match core, commands/validation, economy, construction, production, combat, fog, victory, hash;
- teams/shared vision/9 slots, Ninefold Basin, scenario library;
- 3D greybox/detail-first client, fog, minimap, selection/camera;
- armor/shields/tags/water traits, first upgrades/abilities, campaign framework (now 31 missions across Acts I-III + finale);
- fair AI difficulty tiers, headless runners.
Still to finish before M1/M2 considered complete:
- [x] Projectiles and fuller ability/effect/status system (35 upgrades, 32 abilities, 22 status effects, homing projectiles, transport/morph/add-ons/Orders, AI macro usage, tests).
- [x] Full tech prerequisites and more upgrades (upgrade prerequisite/add-on gates, advanced-unit gates, 35 upgrades across all races, exclusive Earthans add-ons; further optional depth tracked in B).
- [x] More robust 9-slot FFA/1v8 AI target/expansion logic and soak results (team build-site/expansion reservation, local avoidance/clearance, all-16 pairing matrix, full-completion FFA9/1v8 soaks zero invalid).

### M2 — Earthans full pass — **complete for launch scope; optional future polish ideas noted**
- [x] Earthans roster expanded to 10 units (Jade Ox, Sky Kite, Augur, Dragon Junk added) and 6 buildings (Sky Dock second production, Standards Hall Tech aura building); Sky Dock production and upgrade/addon wiring. Launch tier adds Censor and Censorate (11 units / 8 buildings).
- [x] First signature-slice mechanics: Great Edicts (Mountain/River/Hearth + cooldown/switching), Call the Banners (temporary Militia on up to 8 Artisans), Standards Aura, Conscription Post add-on, client HQ buttons, AI Hearth-edict + Call-the-Banners usage.
- [x] Earthans AI uses race macro tools and avoids gated units without upgrades; 1v2/9-slot and mirror runs remain invalid=0.
- [x] Banner/Standard entity mechanics: Banner Guard can plant a destructible Standard (400-tick cooldown); nearby Earthans infantry gain +1 armor and the Standard absorbs 25% of damage dealt to them; enemy units can target and destroy it; client overlay + Plant Standard button; AI plants when threatened.
- [x] Decamp/Encamp mobile production: Drill Hall and Sky Dock can relocate along paths with placement/path validation, production/research/addon progress suspended while moving, Encamp cancels relocation; client Decamp/Encamp buttons and relocating status.
- [x] Census/Survey abilities: Census spawns a temporary 25s Artisan for 50 Loam (40s cooldown, supply-gated), Survey reveals a 6-tile radius for 5s (20s cooldown); commands, HUD buttons, AI usage and deterministic hashing.
- [x] Earthans tech/add-on/ability depth: 9 upgrades (Drill-Yard-gated attack_2/armor_2, Banner Doctrine, Court Mandate, Grand Quartermaster, Censorate Doctrine), mutually exclusive Conscription Post / Drill Yard add-ons, and 6 abilities (Lantern Mend, Rallying Cry, Augur Farsight reveal, Augur Oathmark debuff, Firecart Fireburst, Censor Veil), with HUD gating/tooltips and tests.
- [x] Earthans art/VFX/audio first complete pass: distinct detailed procedural models for all 10 units and 6 buildings with movement animation, 3D Standard poles + pulsing aura rings, 3D projectile orbs, ability/survey/placement pulse VFX, and runtime-synthesized original SFX/music/ambient bed; launch tier adds unique Censor rifle and Censorate watchtower glTF models (all 11 units / 8 buildings covered).
- [x] Launch-tier expansion and deeper counterplay: Censor sniper/stealth specialist (Censor Veil stealth/+attack, detectors counter), Censorate third production (relocatable, trains Censor, researches Censorate Doctrine), Signal Bastion vision-aura support building, unique glTF models, and AI builds Censorate/trains Censor; 8 buildings achieved with prerequisites/add-on gates and validated balance.
- Gate: Earthans 1v1 vs AI and 1v2 showcase complete with zero invalid commands and stable replay hash (verified Earthans mirror 10,514 ticks and Earthans vs Choir 17,251 ticks + 1v2 AI test).

### M3 — Choir, Rorgh, Unwritten passes — **first passes complete for all four races**
- [x] Choir first pass + counterplay/launch tier: 13 units / 8 buildings (Spitter, Blastcap Beetle, Rootweaver, Storm Owl, Chorister, Hornet Cloud, Mammoth; Hearttree Tech, Cloud Roost and Elder Glade production), Living Canopy + Succession Bloom/Mire/Ember transitions with Biomass cost/telegraph/Hearttree disruption, Biomass trickle + battle Remains reclamation by Foragers, Pack Tactics damage bonus with cap, Seed charge regeneration + HatchBrood loop + Chorister cap boost, 8 upgrades, 11 Choir abilities, hostile Canopy-clearing/suppression (generic attacks + Firecart/Fireburst larger clears) that disables local biome effects and stalls transitions while Hearttrees are suppressed, client HUD/hatch/succession controls + canopy/suppression VFX, detailed procedural unit/building models for all Choir units/buildings, AI Hearttree/Succession/Hatch usage, and tests.
- [x] Choir polish for launch scope: Spore Spire support building/canopy extension, imported art/audio, balance/water validation; optional future Skywhale/Instincts ideas remain optional expansions.
- [x] Rorgh first pass: 10 units / 6 buildings (Cantor, Censer, Herald, Seraph; Sanctum Tech, Procession Gate production/warp-in field; launch tier expands to 11 units / 8 buildings with Hymn and Radiance Spire), Lattice links with cohesion armor + faster shield regen + Severed isolation, Welcome/Testimony with three one-time Perspectives (Earthans structure aura, Choir shield regen, Unwritten decoy), Integration scope decision + implementation (workers/basic infantry only, 60-tick interruptible channel, one per type per player, converts to Willing +1 armor/+10% speed), Procession/Relay fields + WarpInCommand with cooldown, 8 upgrades, 5 Rorgh abilities (launch tier: 9 upgrades / 6 abilities), AI Sanctum/Procession Gate building and new-unit training, client HUD/warp/integrate controls + gold Lattice threads + portal rings + detailed procedural models, and tests.
- [x] Rorgh launch tier: Hymn hover organ-cannon artillery (Warpable, Hymn Barrage 30-damage strike), Radiance Spire third production (9-tile Procession field, Radiance Doctrine +2 attack/+1 vision), Nexus Beacon Procession-field support building, Shepherd Forward Procession temporary field + Earthans Censor EMP Pulse jamming abilities/breaking Lattice links; unique glTF models, AI builds Radiance Spire/trains Hymn; 11 units / 8 buildings, 9 upgrades, 7 abilities, imported art/audio and balance/water validation complete.
- [x] Unwritten first pass + launch tier: 11 units / 8 buildings (Surveyor, Redactor, Draft Golem, Palewing, Treatise air capital ship; Observatory Tech, Cathedral and Palimpsest Hall production), Duality Actual/Echo (50% HP, 35% damage, mirrored orders, uncommandable, single supply/observation slot, Transpose 6s cooldown, Consolidate heal + attack buff, reform after 12s out of combat / 2x faster in Frame, Actual death promotes Echo at 25% HP + 2s stun, AoE hits both), Advance/Correction (instant finish building/research/non-worker unit for 25% surcharge as public Debt due in 60s, debt cap scaling with completed production/tech, automatic payment or Correction removing latest asset + 30s Advance lock), Observation/Insight/Actualize (exploration + first-sighting Insight, Observed status +4 Unwritten damage and cloak/mobility block, Actualize costs 5 Insight to pin/reveal 1.75s, Surveyor Insight trickle), Palimpsest Frames (building FrameRadius + upgrade, faster Echo reform), 8 upgrades, 5 Unwritten abilities (launch tier: 9 upgrades / 6 abilities), AI Observatory/Cathedral building + new-unit training, client HUD/Advance/Transpose/Consolidate controls + detailed models/Frame rings/Echo afterimages, and tests. Launch tier adds Treatise (air capital ship with Duality Echo, Redline Barrage -2 armor/-25% speed debuff) and Palimpsest Hall third production (7-tile Frame field, Editorial Cycle Echo reform -3s and +1 Frame tile), unique glTF models, 9 upgrades, 6 abilities, and AI builds Palimpsest Hall/trains Treatise.
- [x] Unwritten stretch systems: Readings A/B loadouts (`SwapReadingCommand` out-of-combat swap; Draft baseline vs Margin +2 attack/+1 vision/-1 armor; Echo mirrors reading) and Revision (`RevisionCommand` at Palimpsest Hall: 5 Insight, 30s cooldown, deterministic local 2s rewind of position/HP/shield for nearby Unwritten units from rolling history); Margin Spire Frame support building; replay codec/observation/hash/client controls/tests; imported art/audio and balance/water validation complete.
- [x] Each race full first-pass roster/buildings/upgrades/signature layers/water identity/art pass completed (46 units / 32 buildings / 35 upgrades / 32 abilities / 22 statuses / 80 models: 48 baked GLBs including all 46 units + 32 procedural glTF; optional deeper art/roster polish tracked above and in M6).
- [x] 16-pairing AI matrix and cross-race balance report (all-16 ordered pairings verified with decisive winners and zero invalid commands via `scripts/run_pairing_matrix.sh`; FFA9/1v8 soak race stats reported by `SkirmishBatchRunner`).
- Gate: all four races distinct, playable, and no hard stalls.

### M4 — PvE modes and polish — **complete for launch scope; optional polish ideas noted**
- Done: 1v1/1v2/custom 1vN team presets/FFA up to 9 slots, AI difficulty, campaign menu, minimap/selection/camera, core HUD; **Experiment/sandbox mode** (solo no-opponent sandbox, full-map vision, resource grant buttons/command, no win/lose), **visible enemy unit/building selection with health/shield inspection**, control groups 1–0 (create/add/steal/remove/recall/double-tap center), placement validity preview with blocker reasons, selected-building queue display + cancel-training/research buttons, **Hotkey Settings screen** wired to `/sim/Input` profiles with persistent custom bindings and runtime resolver wiring, hover build/train/research/ability/add-on tooltips, queue/research/ability progress bars, camera bookmarks save/jump, double-click same-type selection, persistent Command Log (F8/toggle), minimap upgrade markers + automatic/manual attack pings, accessibility/UI scaling (75–150% UI scale, High Contrast palette, persisted preferences, CLI overrides), imported original glTF for all 80 resource/unit/building models / WAV SFX+music/ambient / manifest-mapped campaign portraits, and staged `requires` objective chains.
- Optional future polish (non-blocking): deeper per-race difficulty/micro tuning, broader seed sweeps beyond the verified FFA9/1v8 full-completion soaks and all-16 pairing matrix, movement/load tooltips, and additional accessibility/input remap presets.

### M5 — Campaign expansion — **full story arc implemented, playtest-balanced, procedural briefing art and scripting complete**
- Done: 31 unique mission maps/scenarios covering Acts I–III plus the 3-mission Fifth Register finale; starting forces/resources, timed + region-entry triggers with wave/dialogue actions, objectives (destroy HQ/buildings, survive, kill units, bonus, HQ-loss failure, capture with contest decay, escort with fail-on-loss, boss tracking incl. trigger-spawned bosses), live progress/status and region/escort/boss map overlays, branch outcomes (`requiresObjectives`/`nextMission`) driving `05a`/`05b` and finale unlocks, ideal/costly ending outcomes, campaign menu group tabs + branch-outcome/requirement display + force previews, saved JSON progression with outcomes, dedicated Mission Report with Summary/Comparison tabs and Next Mission/Replay-Retry/Campaign Menu controls, headless `--verify-campaign` selftest, campaign balance/playtest pass with fair objective-aware `CampaignBot` + deterministic 31-mission `CampaignPlaytestRunner` (31/31 victories, invalid=0, CI gate), and tests (all 31 missions instantiate, branch graph/outcome resolution/unlock/persistence, region gating/one-shot, capture clear/contested, escort success/failure, boss spawn/kill, real mission data checks, campaign playtest determinism/completion).
- Procedural briefing/menu backdrop and per-race briefing accents added; optional deeper scripting variants remain optional polish.
- New launch-tier content is data-driven and covered by catalog/validator/asset tests plus mechanics and AI tests (`earthans.censor`, `earthans.censorate`, `rorgh.hymn`, `rorgh.radiance_spire`, `unwritten.treatise`, `unwritten.palimpsest_hall`).

### M6 — Content-complete open-source game — **local PvE content complete; release-owner template/Git steps pending**
- [x] Launch rosters/buildings/upgrades (all four races at 11–13 units and 8 buildings; 46 units / 32 buildings / 35 upgrades / 32 abilities / 22 status effects overall), 6-map competitive 1v1 skirmish pool + dedicated 4-player PvE map Fourfold Verge + Ninefold Basin 9p + 31 campaign maps with multi-tier elevation templates complete; optional 9th-building expansion remains optional future content.
- [x] Full 3D art/VFX/audio pass, menus/settings/tutorials: imported original glTF coverage complete (all 80 roster/resource/support-building entries), WAV SFX/music/ambient (26+7) and portraits in place, Tutorial/Help screen + Hotkey Settings + accessibility + replay perspective/showcase + channel VFX/campaign backdrop/support-building aura rings implemented.
- [x] Replay viewer/browser/spectator first pass.
- [~] Cross-platform packaged builds and release automation: presets, client solution/export settings, export/package scripts, staging self-test, CI matrix, tag/manual artifact workflow, and actual template-backed Linux/Windows/macOS exports are in place and verified locally (Linux package passes headless smoke; checksums/manifest valid); signing/notarization credentials, native Windows/macOS run checks, and first tagged GitHub release remain release-owner steps.
- [x] Documented community/contribution/release workflow: `CONTRIBUTING.md`, `docs/PACKAGING.md`, `docs/VERSIONING.md`, `docs/MODDING.md`, `CHANGELOG.md`, README build/release instructions and CI workflow cover contribution/validation/packaging/release steps (Git/tag publishing itself remains a release-owner step).
- Gate: playable complete local PvE + campaign experience, CI green, tests/benchmarks pass, releases downloadable (CI/tests/benchmarks pass; downloadable signed release binaries await release-owner templates/Git): local gate complete, release-owner gate pending.

## 8. Verification checklist for every change

- `./test.sh` (or `dotnet test Vibecraft.sln -c Release`) — all tests pass.
- `./run.sh` — builds the client and boots the game; `./smoke.sh` — headless smoke suite + validator.
- `dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj` — 0 warnings/errors.
- Headless smoke:
  - `godot --headless --path client/Vibecraft.Client --quit-after 30 -- --quickstart --advance=100`
  - `--ffa=8 --map=ninefold_basin --autoplay --advance=200`
  - `--ai-vs-ai --advance=200`
  - `--campaign=earthans.01 --autoplay --advance=200`
- `dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --matchup earthans-vs-rorgh --max-ticks 24000 --verify`
- Bot matches: `invalid=0`, no timeouts in tested matrix, deterministic replay hash.
- New simulation data: catalog/map/campaign validation tests plus unit tests for damage/economy/command edge cases.
- No hidden-state access in bots; no Godot types/gameplay rules in `/sim`.

## 9. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Scope too large for solo | Milestone gates, first-pass vertical slices, data-driven reuse, continuous small releases |
| IP/legal risk from SC2 inspiration | Original names/art/lore/audio/code; public “SC2-inspired” framing; clean-room rules in `CONTRIBUTING.md` |
| Art/audio cost | Procedural/low-poly placeholders, detail-tier asset order, contract/community assets with license tracking |
| AI quality/time | Fair shared observation API, batch runner/SkirmishRunner, difficulty tiers, data/balance telemetry |
| 9-slot/FFA performance/behavior | Dedicated soak tests, target selection fixes, profiling, optional reduced AI cadence — never cheats |
| Campaign content burden | Scripted-data missions generated deterministically (`tools/generate_campaign_data.py`); 31-mission arc implemented and playtest-balanced, optional deeper scripting variants remain |
| Regressions from balance/tweaks | Deterministic tests, pairing matrix, replay hashes, CI |
| Contributor sustainability | Small focused issues, docs, public roadmap, transparent priorities |

## 10. Remaining queue (release-owner and optional polish)

Required implementation milestones M0–M6 for the local PvE game and campaign are complete; the remaining items are:

1. **Release-owner/environment blockers:** configure Windows/macOS signing/notarization credentials and verify those packages on native hosts; create the initial commit, GitHub remote/push, tags, and downloadable signed releases; perform real-GPU 60 FPS verification (headless performance selftest passes). Godot 4.7.2 mono export templates are now installed locally and actual Linux/Windows/macOS packages were built/verified (`dist/`, checksums/manifest pass; Linux package headless smoke passes).
2. **Optional future polish (not release blockers):** richer animation/VFX tiers, movement/load tooltips, additional onboarding/accessibility presets, replay bookmarks/clips/team-perspective aggregate view, kiting/spreading and area/stealth/EMP AI scheduling, broader seed sweeps, optional 9th-building or Skywhale/Instincts expansions, shared flow-field pathing for very large groups, deeper campaign scripting variants.
3. **Deferred explicitly (do not start):** networking/multiplayer protocol/accounts/matchmaking/ranked, live-ops moderation tools, custom engine/native rewrite.

## 11. Commands

```bash
# tests
dotnet test Vibecraft.sln -c Release

# validate all data and maps against the golden snapshot
dotnet run --project tools/Vibecraft.DataValidator -c Release -- --data data

# 1v1 bot verification
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --matchup earthans-vs-rorgh --games 1 --max-ticks 24000 --verify

# 31-mission campaign playtest/balance verification (JSONL output optional)
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --campaign-playtest --max-ticks 16000 --require-complete --verify --data data

# 400-unit crowd benchmark
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --units 400 --ticks 1200 --warmup 60 --verify

# 30 Hz 400+ unit full-match benchmark with CI threshold gate
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --benchmark full-match --units 520 --ticks 240 --warmup 30 --tick-rate 30 --min-live-units 400 --max-mean-ms 15 --max-p99-ms 100 --max-alloc-bytes 500000000 --verify

# 30 Hz 9-player FFA 400+ unit benchmark with threshold gate
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --benchmark ffa9 --units 420 --ticks 240 --warmup 30 --tick-rate 30 --min-live-units 400 --max-mean-ms 20 --max-p99-ms 120 --max-alloc-bytes 2000000000 --verify

# packaging (needs Godot 4.7.2 mono + export templates; staging self-test needs no templates)
bash scripts/export_release.sh --platform all --version 0.2.0 --output dist --godot <godot-mono>
bash scripts/test_release_packaging.sh
bash scripts/headless_smoke.sh --godot <godot-mono>

# build + run demo (Godot 4.7.2 mono binary path may vary)
dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj
<godot-4.7.2-mono> --path client/Vibecraft.Client

# direct launches
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --quickstart --speed=1
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --1v2 --race=earthans --ai-race=choir --autoplay
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --ffa=8 --map=ninefold_basin --race=earthans --autoplay --speed=4
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --campaign=earthans.01 --speed=1
```
