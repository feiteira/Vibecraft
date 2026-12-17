# Contributing to Vibecraft

Vibecraft is a solo-led open-source RTS project. Contributions, bug reports,
playtests, data/map contributions, and original art/audio are welcome.

## Ground rules

- Original content only: no StarCraft II names, assets, code, maps, audio, or
  Blizzard Entertainment material. Keep the SC2-inspired mechanical DNA while
  using Vibecraft's own factions, lore, names, and art.
- Code is licensed under MIT. Original data, docs, art, and audio are licensed
  under CC BY-SA 4.0. By contributing, you agree your contribution is provided
  under the matching project license.
- Keep gameplay inside `/sim`; the Godot client is a presentation and input
  shell. Do not add Godot physics or rules to `/client`.
- Bots only use `MatchObservation`/`BotContext` information and legal player
  commands. Never read hidden match state.

## Build and test

From the project root:

```bash
./run.sh          # build client + boot game
./run.sh --quickstart
./test.sh         # full Release test suite
./smoke.sh        # headless Godot smoke suite + validator
```

The scripts auto-detect local `dotnet`/Godot 4.7.2 mono; override with `DOTNET_BIN`, `DOTNET_ROOT`, or `GODOT_BIN`. Manual equivalents:

```bash
dotnet test Vibecraft.sln -c Release
dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --matchup earthans-vs-rorgh --max-ticks 24000 --verify
```

## Pull requests

- Keep changes small and focused.
- Add or update tests for simulation/data changes.
- Update docs/data validation for content changes.
- Confirm `ReportedCommands`/`InvalidCommands` stays zero in bot match smoke runs.
