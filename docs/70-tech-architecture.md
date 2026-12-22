# Tech Architecture

## Locked stack

- **Client:** Godot 4.x + C#.
- **Simulation/AI core:** pure .NET 8+ class libraries, engine-independent, headless, batchable.
- **Platforms:** Windows 10/11 x64, Linux x64, macOS x64 + Apple Silicon; Linux headless server/AI runner.
- **Networking:** engine-independent `Vibecraft.Net` library plus the `Vibecraft.Relay` rendezvous server. Up to 8 online players in PvP or mixed human/AI PvE, using Syncthing-style cryptographic Device IDs, mutual-TLS certificate pinning, LAN discovery, STUN/UPnP NAT helpers and an opaque end-to-end-encrypted relay fallback. The host is authoritative and broadcasts a sealed command stream.

## Repository shape

```text
/sim        pure .NET library — rules, fixed-tick simulation, map, pathfinding, fog, abilities, economy, commands
/ai         pure .NET library + console runner — bot, belief state, strategy, tactics, batch evaluation
/client     Godot 4 + C# project — rendering, input, UI, audio, camera, local & online skirmish
/net        pure .NET library — engine-independent online networking (identity, protocol, transport, discovery, relay, sessions)
/server     headless relay/rendezvous server (`Vibecraft.Relay`) wrapping /net
/data       JSON definitions — races, units, buildings, abilities, maps, input, terrain
/tests      unit tests + simulation regression tests + bot scenario tests
/tools      Python utilities — data validation, balance reports, AI batch analysis, optional ML bridge
/docs       design and engineering documentation
```

`/sim` and `/ai` run without Godot, GPU, or a window. `/client` is a skin over the simulation: it renders snapshots, plays VFX/audio, captures input, and sends commands. Gameplay never depends on Godot’s scene tree or physics.

## Simulation model

- **Fixed-tick gameplay:** target 30 Hz simulation; render at 60+ FPS with interpolation. The POC match data currently runs at 20 Hz (`tickRate` in `/data/match/poc_match.json`) while timings are greyboxed.
- **No Godot physics for gameplay.** Custom movement, collision, pathfinding, projectiles, and spatial queries inside `/sim`.
- **Command-driven:** humans and bots issue the same typed commands. The bot cannot mutate hidden state.
- **Deterministic within a build/platform:** same seed + same commands + same version reproduces replays and AI tests.
- **Networking:** do not rely on cross-platform floating-point lockstep. Online 1v1 is server-authoritative: clients send commands, the server simulates and sends snapshots/deltas. Fixed-point lockstep is a separate future decision.
- **Data-driven:** units, buildings, abilities, upgrades, terrain rules, and input actions live in `/data`, not compiled constants.

### Implemented in Phase 0

- `/sim/Vibecraft.Sim/Terrain`: movement table loader, ASCII terrain grid, weighted 4-neighbour A* pathfinder.
- `/sim/Vibecraft.Sim/Movement`: `UnitBody` (radius, mass, max speed, movement class, collision layer), `CrowdMover` (waypoint steering, terrain-constrained integration, spatial hash, iterative mass-weighted push solver), `DestinationPlanner` (approach-aware group slots), `GroupMoveIssuer` (per-class A* path + slot), and `MovementSettings` loaded from `/data/movement/crowd_settings.json`.
- `/sim/Vibecraft.Sim/Commands`: shared player command contracts (`MoveUnitsCommand`, `StopUnitsCommand`, `GatherCommand`, `BuildCommand`, `TrainUnitCommand`, `AttackCommand`, `AttackMoveCommand`), `ICommandSink`, and FIFO `PlayerCommandQueue` for humans and bots.
- `/sim/Vibecraft.Sim/Match`: data-driven `MatchCatalog` (roster costs/movement + match unit stats/buildings) and `MatchScenario` loaders; fixed-tick `MatchSimulation` for command validation/application, Loam/Lumen harvesting, Hearthtap gating, worker construction, production queues, combat, visibility, elimination/win state, fair observations, and deterministic hashing. Path requests use building footprints as dynamic blocked cells for non-Air classes.
- `/sim/Vibecraft.Sim/Input`: physical-key binding parser/formatter, hotkey action catalog with numbered families, profile load/save/clone, conflict validator, compiled resolver, control-group controller and selection state.
- `/ai/Vibecraft.Ai`: AI-0 contracts (read-only `IBeliefState`/`BeliefState`, `OwnUnit`, `BotContext`, `IBot`, `DummyBot`), fair `EconomyBot` (FFA-aware hostile-base/expansion targeting, launch-tier third-production build and specialist training), 400-unit `CrowdBenchmark`, deterministic `MatchBenchmark`/`BenchmarkArmySpawner` for 30 Hz full-match and 9-player FFA 400+ unit benchmarks, and `SkirmishBatchRunner` for rotated full-completion FFA9/1v8 soak batches.
- `/ai/Vibecraft.Ai/Matches` + `/ai/Vibecraft.Ai.Runner`: deterministic headless bot-vs-bot match mode (`--matchup`, `--games`, `--max-ticks`, JSONL `--out`, `--verify`) plus the crowd benchmark.
- `/client/Vibecraft.Client`: Godot 4.7.2 + C# playable POC skirmish demo pinned to .NET 8, including `ClientPerformanceTracker` FPS/logic timing instrumentation, F3 performance overlay and `--verify-performance` headless threshold selftest. `WorldView3D` renders a top-down orthographic 3D world (SubViewport, terrain MultiMesh, 3D procedural resource nodes, detailed first-two-unit/building models per race, low-poly proxies for the rest, 3D fog) while `Main` handles setup/PvE HUD, selection/orders, placement, camera, and overlays. Modes: 1v1, 1v2, FFA up to 9 slots, AI vs AI. Gameplay lives entirely in `/sim`; there are no Godot gameplay nodes or physics. Networking is intentionally deferred.
- `/sim/Vibecraft.Sim/Saves` supports mid-match save games (`SaveGameService`, `SaveGameFile`, `SaveFormat` v1 `.vcsave`): each save stores player/controller metadata plus a deterministic replay prefix through the saved tick; `SaveGameService.Restore` replays and verifies that prefix, reconstructs campaign mission state, and resumes `ReplayRecorder` for seamless continuation. Tests cover round-trip/continuation determinism, pending save-tick commands, campaign restore, and tamper rejection.
- `/sim/Vibecraft.Sim/Match` supports team IDs, allied shared vision, hostile validation, team elimination/victory, multi-scenario `MatchLibrary`, 9-slot FFA tests, `CampaignCatalog`/`CampaignMissionState` (31 missions across five groups, objectives/dialogue, branching outcomes and progress persistence), armor/shields/tags/bonus damage, water traits (damage/vision/regen), 35 upgrades with research queues/effects/prerequisites, and 32 active abilities / 22 status effects (`CastAbilityCommand`, cooldowns, friendly/enemy/self targeting, area damage/restore-shield/heal/status/reveal/deploy procession field, plus `SwapReadingCommand` and `RevisionCommand`). `SkirmishRunner` covers multi-AI PvE/FFA headless runs; `EconomyBot` supports Easy/Normal/Hard fair difficulty tiers.
- `/tests/Vibecraft.Sim.Tests`: xUnit coverage for the movement matrix, water pathing, roster water access, terrain-aware pushing, group destination slots, mixed-class water crossings, command contracts, hotkeys/control groups, match catalog/map validation, economy/gathering/Hearthtap gating, construction/training, ownership validation, hidden-target combat/visibility, victory, and deterministic replay hashes.
- `/tests/Vibecraft.Ai.Tests`: belief visibility/last-seen behavior, dummy agent, deterministic crowd benchmark, and fair bot match completion/determinism for every race.

## Performance rules

- Data-oriented entity storage (struct arrays / component arrays), not Godot nodes per unit.
- Spatial hash grid for targeting, collision, auras, and splash.
- Object pools for projectiles, effects, and events; no per-tick allocations in steady state.
- Combat and AI queries event-driven or at lower frequency (strategy 1–2 Hz, squad tactics 5–10 Hz).
- Batched/instanced rendering where possible; Duality Echoes are lightweight sub-entities.
- Benchmark scenes run in CI/nightly.

## POC acceptance targets

| Area | POC target | Stretch / Alpha |
|---|---|---|
| Client rendering | 60 FPS at 1080p with 400 active units + 500 projectiles on a mid-range 2020 laptop | 800 units + 1,000 projectiles |
| Simulation | 30 Hz tick, p99 tick under 4 ms single-thread at 400 units; near-zero steady-state allocations | p99 under 5 ms at 800 units |
| AI compute | Average decision cost under 0.5 ms/tick; strategy re-planning at 1–2 Hz | Hard bot stays within 1 ms/tick average |
| Headless AI-vs-AI | At least 20× real-time on one core for a typical match; at least 6× throughput scaling with 8 parallel matches on 8 cores | Profile and improve |
| Platforms | Windows 10/11 x64, Ubuntu 22.04/24.04 x64, macOS 13+ x64 + Apple Silicon; Linux headless runner | Signed/notarized macOS builds |
| Determinism | Same build/platform/seed/commands reproduces replays and bot tests | Server-authoritative online matches |

These are gates to validate in the Phase 0/2 spikes, not final promises.

**Phase 0 crowd-only baseline:** the AI runner measures 400 units on a 64×64 open map at 30 Hz: p99 ≈ 2.9 ms (2.9–3.7 ms across runs), mean ≈ 0.7 ms, 390/400 within the arrival tolerance, and a stable position hash on replay. This meets the 4 ms p99 gate for crowd movement alone; it does not yet include combat, projectiles, vision, or the rest of the tick. Hot-path allocations (~109 B/tick after warmup) still miss the near-zero target.

**Full-match/FFA CI benchmark baseline (Release, local, after hot-path/pathfinder optimizations):** 30 Hz full-match with 520 spawned / 532 start live units and 426 minimum live units measured mean ≈ 6.71 ms, p95 ≈ 12.02 ms, p99 ≈ 39.55 ms, ≈ 84.7 MB measured tick allocations (CI gate: mean ≤ 15 ms, p99 ≤ 100 ms, min live ≥ 400, alloc ≤ 500 MB); 30 Hz 9-player FFA with 513 spawned / 567 start live units and 449 minimum live units measured mean ≈ 7.13 ms, p95 ≈ 12.25 ms, p99 ≈ 42.41 ms, ≈ 104.4 MB measured tick allocations (CI gate: mean ≤ 20 ms, p99 ≤ 120 ms, min live ≥ 400, alloc ≤ 2 GB). Headless Debug client `--verify-performance` selftest spawns 420+ units (409 live after 90 client frames) and measured ≈ 58.3–58.8 FPS synthetic frame pacing with logic avg ≈ 12.8–13.1 ms / p99 ≈ 24.9–32.6 ms; client thresholds enforce a 40 FPS floor with 25 ms average budgets and 100 ms p99 tolerance (frame avg ≤25 ms, p99 ≤100 ms, logic avg ≤25 ms, p99 ≤100 ms) and fail on injected slow-frame samples. The 60 FPS / 400-unit rendering target on real GPU hardware remains an optimization goal. Optimization work shipped: flat reusable SpatialHash, pooled movement bodies, span-based visibility reveal, team-indexed target acquisition, fast cleanup/projectile/order loops, direct terrain/speed tables, pooled `GridPathfinder` A* scratch buffers with thread-local terrain/clearance passability cache, crowd avoidance/clearance fast paths, incremental client fog updates, reused sync sets and half-rate detail animation.

## Cross-platform plan

- **Godot exports:** Windows x64, Linux x64, macOS universal.
- **Mac:** unsigned dev builds first; signing/notarization requires macOS CI or a Mac and happens before Beta.
- **CI matrix:** Linux, Windows, macOS runners build and run a headless smoke test each milestone. Manual client smoke matrix covers all three OSes before each phase exit.
- **Headless Linux artifact:** used for AI batch runs and, later, the 1v1 server.

## Engine fallback gate

Phase 0/2 includes the Godot 4 + C# performance spike. If it misses POC performance targets by more than roughly 2×, or blocks on one of the three platforms, re-evaluate **Bevy + Rust** as the primary alternative. The `/sim` and `/ai` boundaries keep that fallback contained.

## Built for a future custom engine

Godot is accepted as the POC client, but we expect to write our own engine later. Treat Godot as a replaceable shell, not as the foundation:

- **Simulation owns gameplay.** Movement, crowd pushing, pathfinding, terrain rules, input mapping, commands, and (later) combat/economy live in `/sim`. Nothing in `/sim` references Godot, nodes, Godot physics, Godot navigation, or rendering.
- **Godot only presents and forwards input.** The client renders snapshots/interpolated positions, plays animation/VFX/audio, captures normalized input (physical key codes + modifiers), and sends commands. It must never simulate gameplay movement with `CharacterBody`/`RigidBody` or Godot navigation.
- **Portable algorithms and data.** Crowd movement uses a fixed tick, uniform spatial hash, weighted A*, and mass-weighted overlap projection; everything is documented in [90-movement-and-crowds.md](90-movement-and-crowds.md) and parameterized in `/data`. These port directly to a custom engine in C++, Rust, or a native library.
- **Stable contracts.** Commands, snapshots/events, hotkey profiles, and data schemas are plain JSON/.NET types. Replacing the renderer or server should not change gameplay rules or tests.
- **Migration path.** (1) Swap the Godot client for the custom engine's renderer/input while keeping `/sim` (possibly hosted as a native library or via NativeAOT); (2) optionally port `/sim` to the custom engine language while keeping the same data pack and behavioural tests; (3) keep the headless server/AI runner on the simulation core.
- **Avoid engine gravity.** No reliance on Godot scene trees, resources, physics layers, animation events, or platform APIs for rules; animation events are cosmetic and must never gate gameplay state.

## Local toolchain notes

- `.NET 8 SDK` is required to build/test `/sim`, `/ai`, and `/tests`.
- The current workspace image does not pre-install `dotnet` or `godot`; the .NET SDK used for verification was installed under `/tmp/opencode/dotnet` for this session. Future CI should install the SDK explicitly.
- Run tests with `dotnet test Vibecraft.sln`.
- Run the crowd benchmark with `dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --units 400 --ticks 1200 --warmup 60 --verify`.
- Run a fair bot match with `dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --matchup earthans-vs-rorgh --max-ticks 24000 --verify`.
- Run the 30 Hz full-match/FFA performance gates with `dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --benchmark full-match --units 520 --ticks 240 --warmup 30 --tick-rate 30 --min-live-units 400 --max-mean-ms 15 --max-p99-ms 100 --max-alloc-bytes 500000000 --verify` and `dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --benchmark ffa9 --units 420 --ticks 240 --warmup 30 --tick-rate 30 --min-live-units 400 --max-mean-ms 20 --max-p99-ms 120 --max-alloc-bytes 2000000000 --verify`.
- Run full-completion soak batches with `dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --soak ffa9 --games 2 --max-ticks 40000 --require-complete --verify` and `--soak 1v8 --games 4 --max-ticks 40000 --require-complete --verify`; run the all-16-pairing matrix with `bash scripts/run_pairing_matrix.sh --max-ticks 40000`.
- Build the client with `dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj`. It pins `Godot.NET.Sdk/4.7.2`; Godot 4.8's packages target .NET 10, while the simulation and client target .NET 8. Running the scene needs the matching Godot .NET editor.
- `/server` is a thin headless relay/rendezvous daemon (`Vibecraft.Relay`, launched with `./scripts/run_relay.sh`); the authoritative match host runs inside the `Vibecraft.Net` `MultiplayerHostSession`.

## Online multiplayer (Vibecraft.Net + Vibecraft.Relay)

`/net/Vibecraft.Net` is a pure .NET 8 class library with **zero Godot references** and **zero third-party packages** (only the BCL). It is split into:

- **Identity** — `DeviceId` (SHA-256 of a self-signed ECDSA P-256 certificate, Base32 + Luhn-mod-32 checks, 8×7 hyphenated groups), `DeviceIdentity` (PEM cert/key persistence, SslStream-safe PFX round-trip), `PeerEndpoint`, `PeerAddressBook` (persistent trusted roster), and `InviteTicket`/`JoinTargetParser` (`vcraft1:<base64url>`).
- **Protocol** — `NetConstants`, `FrameCodec` (length-prefixed + optional GZip JSON frames) and the typed `NetEnvelope`/message DTOs for lobby, peer-sharing, chat and match sync.
- **Transport** — `TlsTcpPeerTransport` (mutual TLS 1.2/1.3 with Device ID certificate pinning), `FramedPeerConnection`, `InMemoryPeerTransport` (deterministic test hub with simulated drops) and `MultiPathDialer` (happy-eyeballs direct racing + relay fallback).
- **Discovery** — `LanDiscoveryService` (UDP multicast/broadcast), `StunClient` (RFC 5389) and `UpnpPortMapper` (SSDP + IGD SOAP), all best-effort and non-fatal.
- **Relay** — `RelayServerCore`/`RelayClient`: a Syncthing `strelaysrv`/`stdiscosrv` equivalent that registers hosts, resolves lookups and blindly byte-splices tunnels so mutual TLS runs end-to-end and the relay never sees plaintext.
- **Session** — `LobbyModels` (8-slot PvP/PvE presets + validation), `MultiplayerHostSession` (authoritative 20 Hz simulation, host-run AI, anti-spoof command validation, introducer peer sharing, disconnect grace + AI takeover, reconnect catch-up) and `MultiplayerClientSession` (join, lobby actions, command submission, ordered tick buffer, hash-check desync detection).

The client (`Main.Multiplayer.cs`) wires identity/landiscovery/relay, hosts the `MultiplayerLobbyView` browser and 8-slot staging room, drives `StepOnlineBattle`, and adds in-battle chat, status banners and automatic online replay saving (`--multiplayer`, `--verify-multiplayer`). Both host and clients attach `ReplayRecorder`, so every online match saves a verified `.vcreplay`.

### 2-Player Online Co-op Campaign — *The Two-Voice Register*

The co-op campaign reuses the deterministic simulation and networking stack with a bespoke story layer:

- **Data** — `data/campaign/coop_campaign.json` (10 chapters, 3 Acts, 2 forks, 3 endings, each with a distinct `levelKind`: Escort Convoy, Control Network, Branching Holdout, Fortress Defense, Siege Escort, Escort Assault, Split Heist, Citadel Siege, Tidal Crossing, Boss Finale) plus ten handcrafted self-contained unified v2 battlefields in `data/campaign/coop_scenarios/*.json` generated by `tools/generate_coop_campaign.py` with inline terrain/elevation, named areas, pre-placed units/buildings and conditions/tasks map triggers (ambushes, ordered attack-moves, timed raids, waves, rewards, reveals, destructible/watchtower events). `CampaignMissionDefinition` gained backwards-compatible co-op fields (partner race, second enemy race, ally resources/forces, act/recap/commander roles, level kind, `allowRaceChoice`) and `CampaignMissionState` gained dual-commander logic: shared team defeat, `requireBothPlayers` capture, `assignedPlayerSlot` escort tracking, co-op trigger owners (`player`/`player1`/`ally`/`enemy2`), co-op spawn points, `destroy_tagged_buildings`/`defend_tagged_buildings` objectives (`targetTag`) and a full `DialogueHistory`.
- **Loader** — `CoopCampaignCatalog` validates every v2 map (terrestrial connectivity, HQ placement for all races, regions, pre-placed entities, map trigger references and tagged objective targets) and exposes a shared `CampaignCatalog` so existing `CampaignProgress` branching/unlock logic is reused unchanged. The solo 31-mission catalog and golden data snapshot are untouched.
- **Protocol** — `CoopProgressSyncMessage` (chapter tree + completion/outcomes, host → peers), `CoopMissionResultMessage` (authoritative victory + branch outcome + next chapter), and `TacticalPingMessage` (allied battlefield pings). `MatchStartMessage.CoopMissionId` and participant starting-force fields let the client rebuild the exact co-op `PlayerSetup`s, and replayed sealed history reproduces every wave, region trigger, objective counter and dialogue beat bit-for-bit on reconnect.
- **Session** — `MultiplayerHostSession`/`MultiplayerClientSession` gained `LobbyPresetKind.CoopCampaign` (4 fixed slots: 2 allied commanders vs 2 enemy AI, optional AI partner), `SelectCoopMission`, `SetCoopOptions`, `SendTacticalPing`, `ReturnToLobbyForNextMission` (next chapter while peers stay connected) and exposed `CampaignState`.
- **Client** — the `CoopCampaignView` hub (`--coop-campaign`) stages the chapter, twin-commander cards and connection sharing; the battle HUD shows the shared objectives, a 3-line dialogue banner, an `F7` story log and `Alt+right-click` tactical pings. Chapter completion automatically opens the shared full-screen Mission Report with Summary/Comparison tabs and **Next Chapter / Replay or Retry Chapter / Return to Co-op Hub** actions. An end-to-end `--verify-coop-campaign` self-test drives a two-peer online co-op match and checks convergence, pings and branching.


### Map layers, replay polish, and tutorial notes

- Map layers extend `TerrainGrid` with optional elevation/ramp bytes (`ApplyElevationAscii`), `MatchScenario` with watchtowers/destructibles parsed from scenario JSON, and `DataValidator` with layer symmetry/mirroring/placement/elevation-aware pathing/snapshot-hash checks.
- `ReplayAnalyzer` decodes command logs for ability/research/warp/Revision/Readings/Advance/Standard/Edict/morph/Succession events; the client replay viewer supports per-player perspective fog via `WorldView3D.SetSpectatorPerspective`, and showcase replays under `data/replays/` are merged into the browser.
- The client includes a tabbed Help & Codex (`CodexView`, `TechTreeCatalog`, `CodexUnitPreview`) with per-race tech trees, guided paths, browsable units/buildings/upgrades/add-ons/abilities, lore and live 3D unit renders (`--codex`, `--verify-codex`); `--tutorial` opens the Field Manual, and modding/versioning workflow docs live under `docs/MODDING.md` and `docs/VERSIONING.md`.


### AI micro, observation, and pathfinding notes

- `ObservedUnit` exposes owner-visible HP/shield, silence/observed status flags and ability cooldowns; `VisibleEntity` exposes HP/shield for fair focus-fire/retreat micro. Bots still receive only `Observe(playerId)` data and public map data.
- `EconomyBot` supports per-race opening build-order templates, base-waypoint/orbit scouting, ability scheduling, damaged-unit retreat and focus fire with constructor opt-outs; `CampaignBot` and campaign enemy bots disable skirmish micro/opening overrides so campaign playtest balance stays stable (31/31 victories, aggregate `dbfd8e9f2ee6b5cc`).
- `GridPathfinder` pools A* scratch buffers through `ArrayPool` and caches relaxed terrain/clearance passability per thread, removing per-search allocation and repeated clearance sampling hotspots without changing deterministic paths.


### Building prerequisites, add-on research, and channels

- `BuildingDefinition.RequiresBuildingId` is parsed from scenario/match JSON `requires` and validated by `MatchCatalog` (same race, no self/cycle). `ApplyBuild` rejects missing completed prerequisites (`missing prerequisite`), `CheckBuildingPlacement` reports `Requires completed <name>`, and the client disables/hints build buttons with prerequisite tooltips. AI planners check completed prerequisites and construct race production add-ons before researching add-on-gated tier-2 upgrades.
- Add-on-gated tier-2 attack/armor upgrades exist for all four races (Earthans Drill Yard, Choir Molt Chamber, Rorgh Chorus Amplifier, Unwritten Revision Desk), with `requiredAddon` validation and UI/tooltips.
- Generic channel support (`channelTicks`/`interruptOnDamage` on abilities) stores channel ability/target/remaining ticks/start/damage baseline in hashed unit state, stops movement, interrupts on damage or new orders, and resolves the effect on completion; Earthans Dragon Cannon `Brace` channels 2 seconds for `earthans.braced` (+2 armor, 12s). Client renders a channel progress ring overlay.
- Support buildings add aura layers through existing data fields: Signal Bastion (`auraVisionBonus 1.5`), Spore Spire (`canopyRadius 5`), Nexus Beacon (`processionRadius 8`), Margin Spire (`frameRadius 6`); 80 original glTF models now cover all 46 units, 32 buildings, and 2 resources.
- Observation for own units/buildings includes owned upgrades, add-on state, and pending research ids for fair AI macro planning; campaign bots disable skirmish research/micro/opening overrides for stable balance.
- Rally points are bounds-validated in `ApplyRally`, exposed through `ObservedBuilding.RallyPoint`, hashed in `DeterminismHash`, applied to newly trained/advanced units, and emitted as `rally_point` replay events; River Edict also speeds Decamp relocation by 15%. Client selected-unit command card exposes Attack/Stop/Hold/Patrol buttons, and screen hit-testing samples projected model height for reliable own/enemy selection.
