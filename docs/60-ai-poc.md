# AI POC — Fair Utility Bot

## Definition

A **fair utility bot** that can play a complete 1v1 match with each of the four races against a human or another bot, using only information and commands a human player has.

**Not in scope:** machine learning, reinforcement learning, human-level micro, online matchmaking, campaign AI, all maps, tournament strength.

## Architecture

1. **Belief state — no fog cheating.** Tracks visible enemies, last-seen buildings/units with timestamps, scouted expansions, and inferred tech. Never reads hidden unit/building state, hidden resources, or unexplored map data.
2. **Economy manager.** Race-specific build-order templates plus dynamic adjustment: Loam and Lumen income, workers, supply, Hearthtap/Lumen timing, production queues, expansion timing, tech prerequisites, idle-queue fixes. Handles race macro layers: Earthan Edicts and High Court abilities; Choir Seedpods/Canopy/Biomass; Rorgh Relays/Procession; Unwritten Palimpsests and cautious Advance/Debt usage.
3. **Strategy layer.** Utility-scored goals re-evaluated at ~1–2 Hz: expand, defend, tech, mass army, harass, take map control, press an advantage, recover. Chooses among race-specific plans/openings based on own state, belief about the opponent, map control, and army strength. Built from utility AI + explicit plan templates for debuggability.
4. **Tactical layer.** Squad organization, engage/disengage thresholds, focus fire, kiting, anti-splash spreading, ability triggers, caster/healer rules, regrouping. Race-specific POC behaviors: Banner placement/Edict choice; biome selection and Canopy clearance; Lattice cohesion and basic Welcome use; Echo positioning, Transpose, Consolidate, Actualize, and water-route awareness.
5. **Execution.** Issues only legal player commands through the shared command API. APM-capped and rate-limited. Difficulty comes from decision speed, reaction delay, planning horizon, scouting frequency, and strategy pool — not extra resources. Any “Brutal” cheat tier is separate and never used for fair-play evaluation.

The bot never uses the hotkey layer or control groups; it uses the command API directly.

## AI status (POC baseline)

Implemented:

- Shared player command contracts (`Move`, `Stop`, `Gather`, `Build`, `TrainUnit`, `Attack`, `AttackMove`) and a FIFO command queue in `/sim/Vibecraft.Sim/Commands`; humans and bots use the same commands.
- Fixed-tick `MatchSimulation` in `/sim/Vibecraft.Sim/Match` with ownership/legality validation, Loam/Lumen nodes, Hearthtaps, worker gathering/drop-off, construction, production queues, combat, per-player visibility grids, elimination/win state, and a deterministic state hash.
- Direct control of ground pathing around buildings: match path requests treat building footprints as blocked cells for non-Air classes while the terrain movement table still governs water and cliffs.
- Fair observation API (`MatchSimulation.Observe(playerId)`): own entities, public resource nodes, and only currently visible enemies. `IsPositionVisibleTo` / `IsEntityVisibleTo` gate targeting and bot contacts.
- `BeliefState` updated from simulation observations each tick, retaining last-seen positions while exposing no hidden entities or resources.
- `EconomyBot` (`AI-1` macro baseline) in `/ai/Vibecraft.Ai/Bot`: trains workers, builds supply/production/Hearthtap, assigns Loam/Lumen gatherers, trains line/advanced units, responds to visible enemies, and attacks toward the opposing start only through legal `PlayerCommand`s.
- `BotMatchRunner` (`/ai/Vibecraft.Ai/Matches`) and runner mode `--matchup <a>-vs-<b> --games <n> --max-ticks <n> --out <jsonl>` with deterministic `--verify`.
- `SkirmishRunner` supports AI-only 1v1/1v2/FFA multi-player matches up to 9 slots/teams, allied AI focus on a human slot, and deterministic result summaries.
- POC validation matrix: all 16 ordered race pairings finish with a winner and zero invalid commands, ranging 1,782–17,830 ticks. 9-slot FFA smoke and 1v2 allied-AI completion tests pass with zero invalid commands. Mirror and cross-race matches replay to identical hashes.

Implemented since the baseline (see `docs/MASTER_PLAN.md` and `EconomyBotMicroTests`):

- Race-specific opening build-order templates, tech/second/third production structures, difficulty tiers (Easy/Normal/Hard decision cadence/budgets only), Lumen expansion HQs/taps, and team `TeamCoordinator` attack/defense/build-site reservation.
- Scouting to the public enemy start plus orbiting base waypoints when no building intel exists, shared team visible-building intel, and multi-hint/FFA target selection.
- Fair per-unit ability scheduling (heals/shields/buffs/debuffs/reveals/Forward Procession/non-lethal direct damage from observed cooldown/status metadata), damaged-unit retreat/regroup thresholds, and attack-group focus fire on weak visible enemies.
- Objective-aware `CampaignBot`, deterministic 31-mission `CampaignPlaytestRunner` + budget-only campaign AI tiers (campaign bots opt out of skirmish micro to preserve tuned outcomes).
- Deterministic replays/verifier/seekable spectator playback, JSONL match/benchmark/soak/campaign outputs, all-16 ordered-pairing matrix, FFA9/1v8 full-completion soaks, and CI gates.

- Production add-ons and upgrade research: skirmish bots build race add-ons (Earthans Drill Yard, Choir Molt Chamber, Rorgh Chorus Amplifier, Unwritten Revision Desk) and research legal prerequisite/add-on-gated upgrades from fair own-upgrade/building-queue observations with resource reserves; campaign bots opt out for balance stability.
- Channelled ability scheduling (Dragon Cannon Brace) and timed retreat re-engagement with attack-wave-before-scout ordering for FFA completion.
- Building prerequisite enforcement/UI and support-building tech trees (Signal Bastion, Spore Spire, Nexus Beacon, Margin Spire).

Still intentionally lightweight/optional:

- Kiting/spreading micro, area/stealth/EMP ability scheduling under simultaneous-turn batch constraints, broader seed sweeps, and richer per-mission campaign scripting variants.
- Networking/multiplayer and machine-learning bots remain out of scope.

## Batch evaluation

Target shape once match simulation exists:

```text
ai-runner --matchup earthans-vs-rorgh --games 100 --seed 1234 --parallel 8 --out results.jsonl
```

Per-match log: winner, duration, map, side, race matchup, APM, supply efficiency, idle production time, unspent resources, army composition, build order, crashes/stalls, invalid commands. This doubles as the balance and regression harness.

## Milestones

| Milestone | Deliverable |
|---|---|
| **AI-0** | Command API, fog/visibility queries, belief-state interface, dummy agent, headless runner skeleton |
| **AI-1** | Fair macro bot plays a complete match: economy, supply, production, basic army, attack/defend. Headless POC baseline completes all race pairings; scouting/expansions/team coordination and fair micro (ability scheduling/retreat/focus fire) are now implemented; optional kiting/spreading and area/stealth/EMP scheduling remain polish |
| **AI-2** | All four races supported, basic asymmetric mechanics, scouting/belief state, Easy and Normal difficulty, `Skirmish vs AI` in the client, batch runner in CI |
| **AI-3** (Alpha) | Hard difficulty, stronger squad micro, full map pool, optional observation/action API for a later ML track |

## Success criteria

- All four races complete a full 15–30 minute match without hard stalls or unhandled exceptions.
- Easy is beatable by a first-time RTS player; Normal is a meaningful challenge for a new player and beatable by an experienced RTS player.
- 1,000 headless matches across race pairings run with zero crashes and zero hard stalls.
- No fair-play bot reads hidden information or receives resources/units it did not earn.
- The same seed produces the same result on the same build/platform.

## Dependencies

- `/sim` fixed-tick simulation, command API, fog of war, and deterministic local runs.
- `/ai` pure .NET project and console runner.
- POC map + pathfinding with movement classes, including water.
- Group moves should go through `GroupMoveIssuer`/`DestinationPlanner` so bots use the same slots, per-class routes, water rules, pushing, and crowd physics as human players. The bot must budget for bodies colliding in chokes and keep large units from being needlessly body-blocked.
