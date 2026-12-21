# Versioning and Balance Cadence

## Version scheme

- Release tags use `vMAJOR.MINOR.PATCH` (continuous tagged builds; no single big-launch dependency).
- Build metadata display version lives in `ReplayFormat.GameVersion` / packaging scripts; the replay **format** carries its own `formatVersion` so old replays remain readable when the gameplay version changes.
- Save games use their own `SaveFormat.Version` (`vibecraft-save` v1) in `.vcsave` files and embed a replay prefix; bump it for incompatible save-schema changes and document migration alongside replay-format notes.
- Pre-release builds use `0.x.y-dev-<run>` as produced by `.github/workflows/ci.yml` and `.github/workflows/nightly.yml`; tagged builds use the tag without the leading `v`. Nightly builds publish under the rolling `nightly` tag as a GitHub prerelease (and as 14-day workflow artifacts) with packages versioned from the source `ReplayFormat.GameVersion`.
- The client update checker compares `ReplayFormat.GameVersion` against stable GitHub releases whose tags are numeric `vMAJOR.MINOR.PATCH`; drafts, prereleases, and the rolling `nightly` release are ignored. Tag the next stable version to make it appear as an in-game update.

## Balance and content cadence

1. **Every balance/data change** must keep the regression gates green:
   - `dotnet test Vibecraft.sln -c Release` (simulation + AI + campaign playtest tests)
   - `dotnet run --project tools/Vibecraft.DataValidator -c Release -- --data data`
   - `scripts/run_pairing_matrix.sh --max-ticks 40000` (all 16 ordered 1v1 pairings, invalid=0)
   - `--soak ffa9 --games 2 --max-ticks 40000 --require-complete --verify` and `--soak 1v8 --games 4 --max-ticks 40000 --require-complete --verify`
   - `--campaign-playtest --max-ticks 16000 --require-complete --verify` (31/31 victories, invalid=0)
   - full-match + FFA9 30 Hz benchmarks under their threshold gates
   - `scripts/headless_smoke.sh` and `scripts/test_release_packaging.sh`
2. **Data edits** for catalog/scenarios/campaign/assets are generated deterministically where tools exist (`tools/generate_campaign_data.py`, `tools/generate_skirmish_maps.py`, `tools/generate_original_assets.py`) and the golden snapshot (`data/validation/golden_snapshot.json`) is regenerated with `--write-golden`.
3. **Changelog entries** go under `## Unreleased` in `CHANGELOG.md` (grouped: Campaign, Race mechanics, Maps/movement, Audio/client, Docs/fixes). When tagging a release, rename to the version and add the date.
4. **Balance patches** should be small, data-first changes with a note of affected missions/matchups and the new campaign playtest aggregate/ticks and pairing/soak outcomes. No hidden information or resource cheats are used for difficulty tiers.
5. **Replay compatibility:** never rewrite existing `.vcreplay` semantics; bump `ReplayFormat.Version` with a migration note if the command/observation schema changes.
6. **Save compatibility:** mid-match saves (`user://saves/*.vcsave`) embed `.vcreplay` prefixes; bump `SaveFormat.Version` for incompatible save-document changes.
