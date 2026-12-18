# Modding and Custom-Content Guide

Vibecraft is data-driven: gameplay lives in `/sim` (pure .NET) and content lives under `/data`. Original assets and data are CC BY-SA 4.0; code is MIT. Keep all mods original/compatible-licensed and avoid StarCraft II/Blizzard names, art, sounds, or copied data.

## Data layout

```text
data/
  races/poc_rosters.json           four races, unit roster (costs, supply, movement, radius/mass)
  match/poc_match.json             unit stats, buildings (incl. requires), upgrades (incl. requiredAddon), abilities (incl. channelTicks), status effects, morphs, addons
  match/scenarios/*.json           starts, nodes, optional metadata (competitive/pve_4p) / elevationFile / watchtowers / destructibles
  maps/*.txt                       30x18..64x64 ASCII terrain maps
  maps/*.elev.txt                  optional elevation layer for a map
  campaign/poc_campaign.json       missions, objectives, triggers, dialogue, outcomes
  economy/resources.json           resource display metadata
  terrain/movement_classes.json    movement class × terrain passability/speed table
  movement/crowd_settings.json     crowd solver, slot planner, and local-avoidance tuning
  input/hotkey_actions.json        rebindable action catalog and default profiles
  assets/                          generated original glTF models (80), portrait PNGs, WAV SFX/music, manifest.json
  validation/golden_snapshot.json  deterministic validation snapshot
  replays/*.vcreplay               showcase deterministic replays (optional)
```

## Adding or changing content

- **Units/buildings/upgrades/abilities/statuses:** edit `poc_rosters.json` and `poc_match.json` following existing schema. New stats need matching roster entries; ability `unit` ids must exist and be listed in that unit's `abilities`; upgrade prerequisites must reference the same race; buildings may declare `"requires": "<same-race-building-id>"` for completed-building prerequisites; upgrades may declare `"requiredAddon": "<addon-id>"` wired to the research building; abilities may declare `"channelTicks"` (positive integer channel duration; optional `"interruptOnDamage": false`) for channelled effects. Asset coverage is validated: every catalog unit/building needs a glTF model in `data/assets/manifest.json` (regenerate with `python3 tools/generate_original_assets.py --data data
python3 tools/bake_assets.py --data data --write-golden` after adding models to that generator; current pack has 80 models/32 buildings).
- **Scenarios and maps:** define `mapFile`, `starts` (main-building positions; for main bases the HQ sits inside the 5.4-tile main pad, offset toward its resources, with every main-base resource node 3.5–5.4 tiles from the main building), `nodes`; add optional `metadata` for validated layouts (`layout: competitive` + `symmetry: rotational_180` for 2-player maps, or `layout: pve_4p` + `symmetry: rotational_90` for square 4-player maps; fields `basesPerPlayer`, `loamPerPlayer`, `lumenPerPlayer`, `pathingTiles`, `waterRoutes`), `baseSites` (`[{ "center": [x,y] }]` pad/resource-arc center for every base, not necessarily the main building center; required and checked against resource clusters and build pads), `elevationFile` (glyphs `.` low, `^` high, `r` ramp), `watchtowers` (`id`, `position`, `vision`, `captureRadius`), and `destructibles` (`id`, `position`, `radius`, `hp`). Metadata is validated against actual terrain/nodes/layers and rotational counterparts. Use `tools/generate_skirmish_maps.py` as a template for deterministic 180°/90° symmetric generation.
- **Campaign missions:** add mission entries with `objectives` (destroy HQ/all, survive_ticks, kill_enemy_units, capture with contest decay, escort, boss; optional `requires`/`failOnLoss`), `triggers` (timed waves/dialogue and `region_enter` one-shots), `outcomes` (`requiresObjectives`/`nextMission`), starting forces/resources, and scenario/map files. The generated 23 missions live in `tools/generate_campaign_data.py`; the base 8 are preserved in `data/campaign/poc_campaign.json`.
- **Movement/terrain tuning:** edit `terrain/movement_classes.json` or `movement/crowd_settings.json`; tests enforce key defaults and movement invariants.

## Validation and testing workflow

```bash
# Regenerate original assets / campaign / skirmish maps after generator edits
python3 tools/generate_original_assets.py --data data
python3 tools/generate_campaign_data.py --data data
python3 tools/generate_skirmish_maps.py --data data

# Validate everything; update golden snapshot only when data changes are intentional
dotnet run --project tools/Vibecraft.DataValidator -c Release -- --data data
dotnet run --project tools/Vibecraft.DataValidator -c Release -- --data data --write-golden data/validation/golden_snapshot.json

# Core checks
dotnet test Vibecraft.sln -c Release
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --campaign-playtest --max-ticks 16000 --require-complete --verify --data data
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --matchup earthans-vs-rorgh --max-ticks 24000 --verify --data data --replay-out /tmp/test.vcreplay
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --play-replay /tmp/test.vcreplay --data data
```

## Custom scenarios in the client

Scenarios placed under `data/match/scenarios/` (with maps under `data/maps/`) appear in the setup map selector when their start count fits the selected mode. They are validated on load by `MatchLibrary` (Terrestrial connectivity, elevation traversal, land/layer placement) and by `DataValidator` when running the validator CLI. Replays are plain JSON `.vcreplay` files; copy them into the user replay directory (`user://replays`) or pass `--replay=<path>` on the client command line.

Mid-match saves are plain JSON `.vcsave` files (`vibecraft-save` v1) stored in `user://saves/` or passed with `--save=<path>` / `--load=<path>`; each embeds save/participant metadata plus the deterministic `.vcreplay`-style command/checkpoint/observation prefix through the saved tick. Copy saves between machines with the same game version/data, or inspect/validate them with `SaveGameFile`/`SaveGameService`.

## Compatibility notes

- Keep deterministic systems free of wall-clock/random state; simulation uses fixed ticks and deterministic ordering.
- Bump `ReplayFormat.Version` only for incompatible replay-schema changes and document the migration in `CHANGELOG.md`; bump `SaveFormat.Version` for incompatible save-document changes (saves embed replay prefixes, so replay changes also require migration notes).
- Do not add third-party assets without an entry in `docs/asset-credits.md` and a CC BY-SA-compatible license.


## Art production pipeline (`art_source/` -> `data/assets/`)

`art_source/` holds per-entity `spec.json`, `design.md`, and `approval.json` files plus Faction Style Anchors, generated/scaffolded by `tools/art_source_init.py`. Generate candidates with `tools/art_gen.py generate <kind> --target <id>` (add `--dry-run` to inspect estimated cost), review candidates in `art_source/_staging/review.html` (`tools/art_gen.py review`), promote winners with `tools/art_gen.py approve <kind> --target <id> --pick N`, and publish approved 2D assets with `tools/bake_assets.py --data data --write-golden`. `tools/art_gen.py status` reports completion and OpenRouter spend; the API key is read from `OPENROUTER_API_KEY` or gitignored `.opencode/openrouter.key`. `manifest.json` schema v2 supports legacy/entity/character portraits, icons, and textures with hashes/dimensions validated by `DataValidator`.
