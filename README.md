# Vibecraft

**A four-race real-time strategy game in the StarCraft II tradition, built in the open with Godot and .NET.**

![Vibecraft 3D skirmish battlefield](docs/images/vibecraft-3d.png)

> **Status:** Early playable POC for local PvE — campaign, skirmish, AI matches and replays. No accounts, networking or hosted servers.

## Welcome to the Hearthline

Nine garden worlds circle a dying star, tended by the Long Garden and its caretaker, the Curator. Four civilizations — each with its own way of remembering, growing, connecting and imagining — fight for what comes next.

- **Earthans — Memory.** A Terran-descended diaspora of porcelain cities, lacquered war machines and disciplined combined arms. Relocate production, issue Great Edicts, plant Banner Standards and strike from the shadows with Censors.
- **Choir — Succession.** A Zerg-descended biosphere of pack hunters, living canopies and rapid adaptation. Grow Biomass, hatch broods and shape the battlefield through Bloom, Mire and Ember.
- **Rorgh — Communion.** A Protoss-descended collective bound by compassion and liturgy. Link units in a golden Lattice, Welcome foes, turn the willing and warp armies through Procession fields.
- **Unwritten — Possibility.** Escapees from a finished story fighting to keep the future open. Fight beside Echo duplicates, rewrite reality and borrow power from tomorrow as Debt.

## What you can play

- **Campaign — 31 missions.** Each race has its own seven-mission story with a branching mission pair and an ending; all four converge in the shared three-mission Finale. Objectives include base assault, defense, capture, escort and boss fights, with progress saved locally.
- **Skirmish — play your way.** Take on one AI, up to eight allied AIs (1vN), or a 9-player free-for-all. Pick Easy, Normal or Hard; watch AI vs AI; or unwind in the Experiment sandbox with free resources and no win condition.
- **Race-defining warfare.** 46 units, 32 buildings, 35 upgrades and 32 active abilities across four races, with two resources (Loam and Lumen), add-ons, tech trees, capital ships and distinct racial mechanics.
- **Eight battlefields.** Six competitive 1v1 maps plus the four-player Fourfold Verge and the nine-player Ninefold Basin, with multi-tier elevation, high-ground vision, water routes, bridges, watchtowers and destructible rocks.
- **Replays & spectator mode.** Every match is recorded deterministically so you can rewatch with timeline seeking, speed controls and fog-of-war perspectives.
- **Help & Codex.** Interactive tech trees, guided build paths, browsable units and buildings with live rotating 3D models, lore, and a full field manual.
- **Comfort and polish.** Remappable hotkeys with two slots per action, UI scaling from 75% to 150%, a high-contrast palette, rich tooltips and an in-game command log. All models, portraits, icons, music and sound are original project assets.

## Screenshots

| Title screen | Skirmish lobby |
|:---:|:---:|
| [![Title screen](docs/images/vibecraft-title.png)](docs/images/vibecraft-title.png) | [![Skirmish lobby](docs/images/vibecraft-lobby.png)](docs/images/vibecraft-lobby.png) |
| *Hearthline key art, campaign, skirmish, replays, codex and settings* | *Four faction cards, mode tabs, AI difficulty and tactical map preview* |

| Campaign hub | Campaign mission |
|:---:|:---:|
| [![Campaign hub](docs/images/vibecraft-campaign-hub.png)](docs/images/vibecraft-campaign-hub.png) | [![Campaign mission](docs/images/vibecraft-campaign-mission.png)](docs/images/vibecraft-campaign-mission.png) |
| *31 missions across four race campaigns and the shared Finale* | *Live objectives, capture zones, escort and boss overlays* |

| Help & Codex | Replay archive |
|:---:|:---:|
| [![Help & Codex](docs/images/vibecraft-codex.png)](docs/images/vibecraft-codex.png) | [![Replay archive](docs/images/vibecraft-replays.png)](docs/images/vibecraft-replays.png) |
| *Interactive tech trees, 3D unit previews, lore and field manual* | *Deterministic match archive with seekable spectator playback* |

## Get started

All you need is the **.NET 8 SDK** (or newer compatible SDK) and **Godot 4.7.2 .NET/mono**. From the project root:

```bash
./run.sh                          # build and open the main menu
./run.sh --quickstart             # jump straight into 1v1 Earthans vs Choir
./run.sh --ai-vs-ai --speed=2     # watch two AIs battle
./run.sh --campaign=earthans.01   # start the Earthans campaign
./run.sh --replays                # browse saved replays
./run.sh --codex                  # open Help & Codex
```

The launch scripts auto-detect `dotnet` and Godot; set `DOTNET_ROOT`/`DOTNET_BIN` or `GODOT_BIN` if your tools live elsewhere. After the first build, add `--no-build` to skip rebuilding. Full launch flags and manual commands are listed in the [development reference](docs/DEVELOPMENT.md).

## Controls

| Action | Input |
|---|---|
| Select | Left-click or drag a box; Shift adds; Ctrl+click or double-click selects all of a type |
| Move, attack, gather, set rally | Right-click |
| Attack-move | `A`, then left-click |
| Stop / Hold / Patrol | `S` / `H` / `P`, then left-click for patrol |
| Control groups | `Ctrl+1`–`0` assign, `1`–`0` recall, Shift add, Alt steal |
| Camera | Arrow keys pan, mouse wheel zooms, `Q`/`E` rotate, minimap click/drag |
| Match | Space pause, `[` / `]` change speed, `Tab` toggle AI control, `R` restart, `M` menu |
| Interface | `F8` command log, `F10` hotkey drawer, `F3` performance overlay, `Esc` cancel |

Every hotkey can be rebound in **Settings & Hotkeys**.

## Learn more

- **World & rules:** [Vision](docs/00-vision.md) · [Factions](docs/20-factions.md) · [Story](docs/30-story.md) · [Economy](docs/55-economy.md) · [Maps, terrain & water](docs/50-maps-and-water.md) · [Input & hotkeys](docs/40-input-and-hotkeys.md) · [Roster matrix](docs/roster-matrix.md)
- **Engineering:** [Tech architecture](docs/70-tech-architecture.md) · [AI](docs/60-ai-poc.md) · [Movement & crowds](docs/90-movement-and-crowds.md) · [Development & project status](docs/DEVELOPMENT.md) · [Roadmap](docs/80-roadmap.md) · [Master plan](docs/MASTER_PLAN.md)
- **Project:** [Contributing](CONTRIBUTING.md) · [Modding](docs/MODDING.md) · [Packaging](docs/PACKAGING.md) · [Versioning](docs/VERSIONING.md) · [Asset credits](docs/asset-credits.md) · [Changelog](CHANGELOG.md)

## Contributing

Vibecraft is a solo-led open-source project. Bug reports, playtests, balance ideas, maps, data and original art or audio are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md). Run `./test.sh` for the test suite and `./smoke.sh` for the headless smoke suite.

## License

Code is licensed under **MIT** ([LICENSE](LICENSE)). Original art, data, documentation and lore are licensed under **CC BY-SA 4.0** ([LICENSE-ASSETS.md](LICENSE-ASSETS.md), [asset credits](docs/asset-credits.md)).
