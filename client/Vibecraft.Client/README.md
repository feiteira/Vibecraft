# Vibecraft Client

Godot 4.7.2 + C# presentation shell. The project pins Godot.NET.Sdk 4.7.2 because Godot 4.8's .NET packages require .NET 10, while the simulation targets .NET 8.

## Quick start from project root

```bash
./run.sh            # build + launch Skirmish Setup
./run.sh --quickstart --speed=1
./test.sh           # run all tests
./smoke.sh          # headless client smoke suite + validator
```

## Build

```bash
dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj
```

Opening and running the scene requires the Godot 4.7.2 .NET editor (or a matching newer editor that supports the pinned SDK). The project can be built with the CLI without launching Godot.

## Headless smoke

```bash
dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj
<godot-4.7.2-mono> --headless --path client/Vibecraft.Client --quit-after 120 -- --autoplay --advance=600
<godot-4.7.2-mono> --headless --path client/Vibecraft.Client --quit-after 30 -- --ffa=8 --map=ninefold_basin --autoplay --advance=200
```

The scene prints a `Vibecraft demo:` line with unit/node/player/map counts during startup.

## Playable 3D POC skirmish demo

`Main.tscn`/`Main.cs` + `WorldView3D.cs` run the real `MatchSimulation` in a local PvE setup:

- **Skirmish Setup menu:** choose 1v1, 1v2 (human vs two allied AIs), **1vN** custom team presets (human on team 0 vs N = 1–8 allied AIs on team 1; select N with the `Allied AIs` −/+ buttons, map auto-switches to one with enough start slots, shared `SkirmishPresets.OneVsMany` wiring), FFA with human + 2–8 independent AIs (up to 9 slots total), **AI vs AI** spectator (2–9 bot commanders in a free-for-all with full-map vision, centered camera, per-AI Easy/Normal/Hard difficulty buttons in the roster, optional `Tab` manual takeover and `WATCH AI MATCH` start button; shared `SkirmishPresets.AiVsAi` wiring and `--ai-vs-ai[=N]` CLI flags), or **Experiment** (solo sandbox, no opponent, no win/lose, full-map vision); choose your race, first AI race, and compatible map (`Hearthline Crossing` 2 slots, `Ninefold Basin` 9 slots). Experiment mode adds `Sandbox: +1000 Loam` and `Sandbox: +500 Lumen` map buttons and can be launched with `--experiment` or `--sandbox`. The 1vN preset can also be launched with `--1vN` (e.g. `--1v3`, `--1v8`) or `--team=N` (1–8). Skirmish matches select and assign spawn slots randomly from the map; campaign missions keep their scripted placements.
- **3D presentation:** Godot isometric-style orthographic 3D world (45° yaw / ~35.3° tilt diamond view, Q/E rotates yaw) with lit terrain/water/cliffs, imported original glTF 2.0 models for all resources/units/buildings (owner-tinted per player, with leg/wing/spin animation nodes and procedural fallbacks retained), detailed procedural fallback resource nodes (Loam beds, glowing Hearthwells), detailed fallback models for every Earthans unit and building (legs/wheels/bob movement animation, pagoda roofs, lanterns, banners, sky junk, jade ox, augur and firecart), detailed models for every Choir unit and building (mushroom groves, Hearthroot, Hearttree, Sunwell Bloom, Seedpods, Cloud Roost, Elder Glade, Spitter, Blastcap Beetle, Rootweaver, Storm Owl, Skyherd, Hornet Cloud, Mammoth, Scythe Mantis, Quillback, Tide Serpent, Chorister), detailed models for every Rorgh unit and building (Reliquary, Chorus Hall, Relay, Chorus Lens, Sanctum, Procession Gate; Pilgrim, Willbearer, Chanter, Weaver, Visitor, Shepherd, Cantor, Censer, Herald, Seraph) with porcelain/gold/black-glass styling, Lattice gold-thread overlays between linked Rorgh units, and glowing Procession portal rings/fields. Detailed models for every Unwritten unit and building (Scriptorium, Drafting Hall, Folio Cache, Margin Siphon, Observatory, Cathedral; Draughtsman, Skirmisher, Eraser, Marginal, Revisionist, Skyfold, Surveyor, Redactor, Draft Golem, Palewing) with ink/parchment/blueprint styling, cyan Palimpsest Frame rings, and lightened Echo afterimages. Choir buildings project tinted canopy ground rings that change color with Bloom/Mire/Ember Succession; 3D planted Standard poles with pulsing aura rings, 3D projectile orbs, and ability/survey/placement pulse VFX render from simulation state.
- **Gameplay input:** LMB select, drag LMB for a selection box, Shift+LMB add/toggle unit, Shift+drag add to selection, Ctrl+LMB on a unit or **double-click an owned unit** selects all owned units of that type, while **Ctrl+LMB on an owned building** selects all owned buildings of that type currently on screen; **control groups 1–0** via the shared `ControlGroupController`: plain recall (double-tap centers the camera on the group), Ctrl+1–0 create from selection, Shift+1–0 add, Alt+1–0 steal, Ctrl+Shift+1–0 remove, dead units pruned automatically; **camera bookmarks** via `HotkeyResolver` actions `camera.save_1..8` (default Ctrl+Shift+F1–F8) and `camera.goto_1..8` (default Shift+F1–F8), storing camera center and zoom; **left-click any visible enemy unit or building to inspect it** (red selection ring, health/shield bar, race/role details in sidebar); RMB move/gather/attack; `A` then LMB attack-move; build buttons + placement click with a **green/red placement validity preview** (snapped Hearthwell target and blocker reasons: needs clear land, too close to a building/resource node, not enough resources, place on a free Hearthwell); select HQ/production to train/research upgrades; selecting a building shows its current training/research queue and **Cancel** buttons for the last queued item (with refunds); select an ability unit (Sky Lantern, Scythe Mantis, Chanter, Eraser) to cast its active ability button.
- **Map movement:** click/drag the minimap to move the camera, right-click the minimap to move selected units, arrow keys pan, mouse wheel zooms, Ctrl+LMB drag or middle-mouse drag pans the camera. Escape cancels pending actions or opens the in-game menu; Space pauses; `[`/`]` changes game speed; R restarts the current setup; Esc/M opens the menu (Resume, Save, Load, Surrender, Return to Lobby, Return to Main Menu). Opening the menu pauses the match.
- **Minimap markers and pings:** upgrade-capable own buildings show cyan diamond markers; active research pulses cyan, in-progress add-ons pulse gold, and completed upgrades trigger cyan `UPGRADE` pings on minimap/map. Own units/buildings losing HP or being destroyed trigger under-attack pings (coalesced by proximity, throttled alert SFX/status). Hold **Alt** and right-click the map or minimap to place a manual yellow **attack ping**.
- **3D camera:** isometric-style default view (45° yaw / ~35.3° tilt); arrow keys pan in screen directions; Q/E rotate yaw; mouse wheel zooms toward the cursor; Ctrl+LMB drag or middle-mouse drag pans in 3D; minimap click/drag recenters and draws the rotated camera viewport footprint.
- **Campaign:** Skirmish Setup -> Campaign opens the **31-mission Hearthline arc**: each race has seven missions (`01`–`04`, branching `05a`/`05b`, solo ending `06`) plus a shared three-mission **Finale: The Fifth Register** (`finale.01`–`finale.03`). The campaign menu has group tabs (Earthans/Choir/Rorgh/Unwritten/Finale), COMPLETED/AVAILABLE/LOCKED markers, force previews, objective briefings, branch-outcome and requirement details. Every mission has a unique 34x18 map with starting forces/resources, timed triggers and **region/area-entry triggers** (enter a marked area to trigger ambush waves or dialogue), reinforcement waves, and primary/bonus objectives including **capture** (hold a zone; hostile presence contests and decays progress), **escort** (bring the designated unit to a zone; failing to protect it can fail the mission) and **boss** (defeat a tracked boss, including trigger-spawned bosses), plus HQ-loss failure rules. Mission `04` outcomes select `05a` vs `05b` from completed bonus objectives; each race ending and the finale record ideal/costly outcomes, and `finale.01` unlocks after all four race endings. Progress (completions, outcomes, last selection) saves to `user://campaign_progress.json`. During battle the objective panel shows live progress/status, the map projects capture/escort zones and highlights escorted units/bosses. When the battle ends, a dedicated full-screen **Mission Report** (`UI/MissionSummaryView`) replaces the old overlay and freezes the battlefield behind it. Its **Summary** tab lists the outcome, mission briefing, objectives and highlights; its **Comparison** tab shows side-by-side statistics for every commander — APM, commands accepted/rejected, Loam/Lumen/total resources gathered, workers and units trained, units lost/alive, buildings completed/lost, supply used/cap and upgrades researched. Campaign victories offer **Next Mission** (when available), **Replay Mission** and **Campaign Menu**; defeats offer **Retry Mission** and **Campaign Menu**; skirmish reports offer **Play Again/Rematch** and **Skirmish Lobby**; online matches return to the lobby; co-op chapters offer **Next Chapter**, **Replay/Retry Chapter** and **Return to Co-op Hub**. Keyboard: `Tab`/`←`/`→` switch tabs, `Enter` activates the default action, `R` replays/rematches, and `M` returns to the menu/lobby. Objectives can require an earlier objective via `"requires"` (locked status shown until prerequisite completes). Launch directly with `--campaign=earthans.01` (or another mission id/index); `--verify-campaign` runs a headless graph/menu self-test and `--verify-input` exercises the dedicated report screen and tab switching (`mission-results=True`).
- **AI difficulty:** Easy/Normal/Hard selector in Skirmish Setup; campaign missions use per-mission difficulty.
- **Hotkey Settings:** setup menu -> **Hotkey Settings** (or launch `--settings` / `--hotkeys`) opens a paged 88-action editor wired to `/sim/Input`: select an action, click Slot 1 or Slot 2, then press a key or mouse button to bind; clear individual slots, Reset Classic, validation status for conflicts/reserved/parse issues, auto-save to `user://hotkey_profile.json` (loaded on next launch). Bindings apply immediately in battle for control groups, attack-move, hold, patrol, stop, select all army and select idle worker; rebinding removes the old key's action. `--verify-settings` runs a headless rebind/conflict/reserved/save-load/keymap self-test.
- **Accessibility / UI scale:** setup menu buttons cycle **UI scale** (`75%`, `85%`, `100%`, `110%`, `125%`, `150%`; resizes the window while preserving the 1280×720 virtual canvas) and **High Contrast** palette (black panels, white text/borders, yellow accent). Settings persist to `user://accessibility.json` (`uiScale`, `highContrast`, `showCommandLog`); CLI `--ui-scale=<percent>`, `--high-contrast`, `--no-command-log` override for a session. `--verify-settings` validates preference round-trip, palette, and scaled window size; `--verify-input` validates minimap ping coalescing, Ctrl+LMB building selection, the dedicated Mission Report screen/tab switching plus existing control-group/camera/double-click/log checks.
- **GitHub release check and one-click auto-update:** interactive title-screen launches query the public GitHub Releases API for `feiteira/Vibecraft` and ignore drafts, prereleases, pre-release suffixes, and the rolling `nightly` tag. If a newer stable `vMAJOR.MINOR.PATCH` release exists, the main-menu update card offers **UPDATE NOW**: it downloads the matching platform archive (`linux` `.tar.gz`, `windows` `.zip`, or `macos` `.zip`), verifies `release-manifest.json` size and SHA-256 (plus GitHub's asset digest when present), safely extracts it, and stages a helper script that waits for the game to exit, copies the new package into the install directory, and relaunches it. Packaged release layouts support in-place update; editor/source layouts fall back to **OPEN RELEASE PAGE**. `--verify-updates` runs the offline release/version/manifest/extraction/UI-card self-test.
- **Tooltips and progress bars:** hovering build, train, research, ability and add-on buttons shows detailed tooltips (costs, build/train/research times, stats, descriptions, cooldowns, prerequisites, effects); selected-building info shows training/research queue progress bars, research buttons show research progress, and ability buttons show cooldown progress fills.
- **Imported original assets:** `WorldView3D` loads all **76 original low-poly glTF 2.0 models** from `data/assets/models/` through Godot `GltfDocument` (with procedural fallback): 2 resource nodes (Loam Bed, Hearthwell), all 46 roster units (workers, humanoids, quadrupeds, beetles, serpents, flyers, hover units, constructs/artillery, plus launch-tier Censor/Hymn/Treatise; enriched geometry plus `LegL`/`LegR`/`Spin`/`SpinInner`/`Glow`/`Muzzle`/`WingL`/`WingR` animation hooks), and all 28 buildings (headquarters, production, supply, hearthtap, tech, forward structures including Censorate, Radiance Spire, and Palimpsest Hall; `Spin`/`Glow` nodes and canopy/procession/frame/Standard aura rings). Runtime animation adds counter-spinning secondary orbits, emissive glow pulsing, attack muzzle recoil/bob and unit/building spins. All unit/building `Owner*` materials are owner-tinted at runtime. `AudioService` prefers original WAV assets in `data/assets/audio/` (26 SFX including alert/under_attack/ping/camera/order_move/order_attack/gather/upgrade/dialog/ui_open/ui_close/morph/warp/revision/emp + 7 music/ambient loops: menu/battle/campaign/victory/ambient/hearthline/ember/margin) with runtime synthesis fallback. Campaign briefing panel and dialogue overlay display original 96×96 portraits from `data/assets/portraits/` mapped by `data/assets/manifest.json`. `--verify-assets` runs a headless load self-test (`models=76 sfx=26 music=7 portraits=5/5 speakers=True`). Regenerate originals with `python3 tools/generate_original_assets.py --data data`.
- **Performance instrumentation:** `ClientPerformanceTracker` records per-frame deltas and measured battle client logic time (simulation step, observation, 3D world update, HUD rebuild) and evaluates configurable thresholds (40 FPS floor / 25ms average and 100ms p99 budgets: frame avg ≤25ms, p99 ≤100ms, logic avg ≤25ms, p99 ≤100ms). Toggle the on-screen PERF panel with **F3** or launch with `--performance-overlay`. `--verify-performance` runs a headless threshold selftest by spawning 420+ units into the quickstart match, warming up, measuring 90 client frames, injecting a deliberately slow synthetic tracker to verify threshold enforcement, and printing `Vibecraft performance selftest: ok ...` (local Debug headless result: logic avg ~7.5ms/p99 ~11ms with 408 live units). `--render-benchmark[=<units>]` runs a real-time steady-state Full HD benchmark (pair with `--ui-scale=150` for 1920×1080 physical rendering, `--ai-vs-ai[=N]`, and `--map=<id>`): it spawns 420+ units with attack-move orders, skips a 180-frame warmup, measures 360 frames, and prints avg FPS/frame time/p99/logic averages, exiting non-zero below 60 FPS. Local Debug RTX 2060 results at 1920×1080: quickstart ~155–167 FPS; 420-unit 1v1 AI-vs-AI ~79.5 FPS; 4-player Fourfold Verge ~64.4 FPS; 9-player Ninefold Basin ~61.0 FPS. Client rendering keeps full detail/MSAA/shadows while cutting draw calls by ~18× by compressing rigid glTF mesh groups, batching units/resources/projectiles/buildings/standards/watchtowers/destructibles/effects into MultiMesh instances with precomputed pose tables and owner/emissive shaders, caching observation/HUD/overlay/minimap work, and using an affine world-to-screen projection.
- **Persistent command log:** a map top-right Command Log panel (toggle with the HUD button or F8) keeps the latest 50 error entries with mission timestamps, recording rejected commands, disabled action clicks, invalid placements, and resource/supply/requirement failures. `--verify-input` headless self-test validates control groups, double-tap centering, camera bookmarks, double-click type selection, Ctrl+LMB building multi-select, the Mission Report screen/tab switching, and command-log capture.
- **Orders/gathering:** H holds selected units, P then LMB patrols, right-click ground with a selected building sets its rally point; L loads selected passengers into a selected transport, U unloads selected transports; add-on build buttons appear on production buildings; morph buttons appear for units with available morphs; selecting an Earthans Chancery shows Edict buttons (Mountain/River/Hearth), Call the Banners, Census, and Survey (then left-click a map point); selecting an Earthans Drill Hall or Sky Dock shows Decamp/Relocate then Encamp Here, and selecting a Banner Guard shows Plant Standard; selecting a Choir Hearthroot shows Seed Hatch buttons for Wolfpacks/Spitters/Blastcap Beetles, and selecting a Choir Hearttree shows Bloom/Mire/Ember Succession buttons (spending Biomass); selecting a Rorgh Procession Gate shows Warp In buttons (then left-click inside a Procession field), and selecting a Cantor or Shepherd shows Integrate (then left-click a weakened Welcomed non-Massive enemy unit); the Rorgh HUD shows Testimony and unlocked Perspectives; the Unwritten HUD shows Insight and Advance Debt/due timer/lock, selected Unwritten buildings show an Advance button (finish construction/queue/research for 25% Debt), and selected Unwritten combat units show Transpose Echo and Consolidate Echo buttons; worker groups sent to one resource split across nearby same-kind nodes (capacity-aware) and retarget automatically when a node depletes. Ranged attacks are homing projectile entities with overlay rendering. Click a Loam Bed or Hearthwell to see remaining/initial resources in the HUD.
- **Battle controls:** Esc/M opens the in-game menu — **Resume**, **Save Game** (quicksave; F5), **Load Game** (local archive, returns to the paused menu if cancelled), **Surrender** (confirmed defeat with after-action report), **Return to Lobby/Campaign Hub**, and **Return to Main Menu**. Opening the menu pauses offline matches (online matches request host pause). Space still toggles pause, `[`/`]` speed 1x/2x/4x, Tab toggles AI control of your slot (or manual takeover in AI vs AI), R retries current match/mission, F9 quick loads, and Esc cancels pending targeting modes before opening the menu. On the **Mission Report**: Tab/Left/Right switch tabs, Enter activates the primary action, R replays/rematches and M/Esc returns to the menu or lobby.
- **Audio:** Original WAV assets in `data/assets/audio/` (26 SFX + 7 looping music/ambient tracks including campaign/victory/Ember/Margin themes) loaded by `AudioService` with runtime procedural-synthesis fallback when files are absent: no third-party assets.
- **Replays/spectator:** Every battle is recorded as a deterministic `.vcreplay` command/observation log (commands per tick, hash checkpoints every 100 ticks, per-player observation samples every 20 ticks) and auto-saved to `user://replays` when the match ends or when leaving the battle via M/Skirmish Setup. Skirmish Setup has a **Replays** button (or launch `--replays`) opening a browser that lists files newest-first, shows metadata/players/command/checkpoint/observation counts, reports invalid files, and pages through more than 8 saves. **Watch Replay** loads, verifies, and opens a read-only full-vision 3D spectator viewer with player list, verification status, latest derived event, click/drag timeline seek with event markers, Pause/Resume, speed 1x/2x/4x, ±2s/±10s, Restart, and SFX cues. Viewer keys: Space/K pause, `[`/`]` speed, J/L seek ±1s, R/Home restart, Esc/M replay browser. Launch directly with `--replay=<path|latest>` (optionally `--advance=<ticks>` for smoke tests).
- **Fair state:** fog and overlays are rendered client-side from `MatchObservation`; enemies hidden by fog are not drawn. Gameplay remains entirely in `/sim`; there is no Godot physics/navigation or per-unit simulation.

Command-line options after `--`:

```bash
# Human Earthans vs AI Choir, direct 1v1
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --quickstart --speed=1

# Spectator AI vs AI (2 bots by default; use --ai-vs-ai=N for 2-9 bots, full vision)
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --ai-vs-ai --speed=2
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --ai-vs-ai=4 --difficulty=hard --speed=2
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --autoplay --speed=2

# 1v2 human vs two allied AIs (auto-played for smoke/spectator)
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --1v2 --race=earthans --ai-race=choir --autoplay

# Custom 1vN team presets (human vs N allied AIs, N = 1..8)
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --1v3 --race=earthans --ai-race=choir --autoplay --speed=4
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --team=8 --race=unwritten --ai-race=rorgh --autoplay

# 9-slot FFA: Earthans + 8 AIs on Ninefold Basin
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --ffa=8 --map=ninefold_basin --race=earthans --autoplay --speed=4

# Campaign mission + difficulty/AI smoke
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --campaign=earthans.01 --autoplay --advance=200
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --difficulty=hard --quickstart

# Replay browser / spectator viewer
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --replays
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --replay=/path/to/match.vcreplay
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --replay=latest --advance=100

# Headless control-group wiring self-test (also runs with --quickstart)
<godot-4.7.2-mono> --headless --path client/Vibecraft.Client --quit-after 30 -- --verify-input

# Hotkey settings screen smoke / headless rebinding self-test
<godot-4.7.2-mono> --headless --path client/Vibecraft.Client --quit-after 30 -- --settings
<godot-4.7.2-mono> --headless --path client/Vibecraft.Client --quit-after 30 -- --verify-settings

# Client performance instrumentation overlay / headless threshold selftest
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --quickstart --performance-overlay
<godot-4.7.2-mono> --headless --path client/Vibecraft.Client --quit-after 30 -- --quickstart --verify-performance --advance=5

# Full HD (1920x1080 physical) steady-state render benchmark with 420 spawned units
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --quickstart --ai-vs-ai --ui-scale=150 --render-benchmark
<godot-4.7.2-mono> --path client/Vibecraft.Client -- --quickstart --ai-vs-ai=9 --map=ninefold_basin --ui-scale=150 --render-benchmark
```

No networking, accounts, matchmaking, or hosted server are implemented or planned for this milestone.

## Packaging and release

`export_presets.cfg` defines Linux, Windows Desktop, and macOS presets. From the repository root:

```bash
# Real export (requires Godot 4.7.2 mono binary + mono export templates):
bash scripts/export_release.sh --platform all --version 0.2.0 --output dist --godot <godot-mono>

# Staging/packaging self-test without templates:
bash scripts/test_release_packaging.sh

# Full headless client smoke suite (quickstart, selftests, campaign, 1v3, 9-slot FFA, replay, validator):
bash scripts/headless_smoke.sh --godot <godot-mono>
```

Packages include the exported game files, `data/`, licenses, generated README, and a platform launcher (`Vibecraft.sh`, `Vibecraft.bat`, `Vibecraft.command`). See [docs/PACKAGING.md](../../docs/PACKAGING.md) for details and CI release workflow.
