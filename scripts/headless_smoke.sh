#!/usr/bin/env bash
# Reusable headless Godot/client + validator smoke suite for local use and CI.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-godot}"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
SKIP_BUILD=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --godot)
      [[ $# -ge 2 ]] || { echo "error: --godot expects a value" >&2; exit 2; }
      GODOT_BIN="$2"; shift 2 ;;
    --dotnet)
      [[ $# -ge 2 ]] || { echo "error: --dotnet expects a value" >&2; exit 2; }
      DOTNET_BIN="$2"; shift 2 ;;
    --skip-build)
      SKIP_BUILD=1; shift ;;
    --help|-h)
      echo "Usage: scripts/headless_smoke.sh [--godot <path>] [--dotnet <path>] [--skip-build]"
      exit 0 ;;
    *)
      echo "error: unknown argument '$1'" >&2; exit 2 ;;
  esac
done

if [[ "$SKIP_BUILD" -eq 0 ]]; then
  echo "==> Building client (Debug) for headless smoke tests"
  "$DOTNET_BIN" build "$ROOT/client/Vibecraft.Client/Vibecraft.Client.csproj" --nologo >/dev/null
fi

TMP_DIR="$(mktemp -d "${TMPDIR:-/tmp}/vibecraft-smoke.XXXXXX")"
trap 'rm -rf "$TMP_DIR"' EXIT

run_godot_case() {
  local name="$1"
  local expected="$2"
  shift 2
  local log="$TMP_DIR/$name.log"
  local code=0
  "$GODOT_BIN" --headless --path "$ROOT/client/Vibecraft.Client" --quit-after 30 -- "$@" >"$log" 2>&1 || code=$?
  if [[ "$code" -ne 0 ]] || ! grep -q "$expected" "$log"; then
    echo "FAIL $name (exit=$code, expected '$expected')" >&2
    tail -n 60 "$log" >&2
    exit 1
  fi
  echo "PASS $name: $(grep -m1 "$expected" "$log" | tr -d '\r')"
}

run_godot_case quickstart "Vibecraft demo:" --quickstart --advance=100
run_godot_case save_selftest "Vibecraft save selftest: ok" --quickstart --advance=20 --verify-saves
run_godot_case save_create "Vibecraft save: ok" --quickstart --advance=40 --save="$TMP_DIR/smoke.vcsave"
run_godot_case save_load "Vibecraft load: ok" "--load=$TMP_DIR/smoke.vcsave" --advance=20
run_godot_case saves_browser "Vibecraft saves:" --saves
run_godot_case tutorial "Vibecraft tutorial: ok" --tutorial
run_godot_case codex_selftest "Vibecraft codex selftest: ok" --verify-codex
run_godot_case codex_units "Vibecraft codex: ok tab=Units race=choir entry=choir.wolfpack" --codex=choir/units/choir.wolfpack
run_godot_case codex_guide "Vibecraft codex: ok tab=TechTrees race=earthans" --codex=earthans/guide
run_godot_case skirmish_map "Vibecraft demo:" --quickstart --map=glass_flats --autoplay --advance=50
run_godot_case pve_4p_map "Vibecraft demo:" --1v3 --map=fourfold_verge --autoplay --advance=100
run_godot_case assets_selftest "Vibecraft assets selftest: ok" --verify-assets --advance=20
run_godot_case input_selftest "Vibecraft input selftest: ok" --quickstart --verify-input --advance=20
run_godot_case ui_selftest "Vibecraft ui selftest: ok" --quickstart --verify-ui --advance=20
run_godot_case update_selftest "Vibecraft update selftest: ok" --verify-updates
run_godot_case editor_selftest "Vibecraft editor selftest: ok" --verify-editor
run_godot_case multiplayer_lobby "Vibecraft multiplayer: ok" --multiplayer
run_godot_case multiplayer_selftest "Vibecraft multiplayer selftest: ok" --verify-multiplayer
run_godot_case coop_campaign_hub "Vibecraft coop-campaign: ok missions=10 acts=3" --coop-campaign
run_godot_case coop_campaign_selftest "Vibecraft coop-campaign selftest: ok" --verify-coop-campaign
run_godot_case settings_selftest "Vibecraft settings selftest: ok" --verify-settings
run_godot_case settings_screen "Vibecraft settings: profile=" --settings
run_godot_case accessibility_screen "Vibecraft settings: profile=" --settings --ui-scale=125 --high-contrast --no-command-log
run_godot_case campaign "Vibecraft demo:" --campaign=earthans.01 --advance=100
run_godot_case campaign_selftest "Vibecraft campaign selftest: ok missions=44 groups=5 per-race=True finale=True branches=True outcomes=True layout=True difficulty_mastery_roster=True ui-groups=True" --quickstart --verify-campaign --advance=20
run_godot_case cinematic_selftest "Vibecraft cinematic selftest: ok" --quickstart --verify-cinematic --advance=20
run_godot_case story_selftest "Vibecraft story selftest: ok" --quickstart --verify-story --advance=20
run_godot_case witness_selftest "Vibecraft witness selftest: ok" --quickstart --verify-witness --advance=20
run_godot_case living_hearthline_selftest "Vibecraft living hearthline selftest: ok" --quickstart --verify-living-hearthline --advance=20
run_godot_case performance_selftest "Vibecraft performance selftest: ok" --quickstart --verify-performance --advance=5
run_godot_case team_1v3 "Vibecraft demo:" --1v3 --autoplay --advance=100
run_godot_case ai_vs_ai "Vibecraft demo:" --ai-vs-ai --advance=100
run_godot_case ai_vs_ai_multi "4 players" --ai-vs-ai=4 --advance=100
run_godot_case ffa_9slot "Vibecraft demo:" --ffa=8 --map=ninefold_basin --autoplay --advance=100

echo "==> Generating a replay for the spectator viewer smoke"
"$DOTNET_BIN" run --project "$ROOT/ai/Vibecraft.Ai.Runner/Vibecraft.Ai.Runner.csproj" -c Release --no-restore -- \
  --matchup earthans-vs-choir --max-ticks 400 --replay-out "$TMP_DIR/smoke.vcreplay" >"$TMP_DIR/replay_gen.log" 2>&1
run_godot_case replay_viewer "verified=True" "--replay=$TMP_DIR/smoke.vcreplay" --advance=50
run_godot_case replay_perspective "verified=True" "--replay=$TMP_DIR/smoke.vcreplay" --replay-perspective=0 --advance=20
run_godot_case replay_showcase "verified=True" "--replay=$ROOT/data/replays/choir-vs-rorgh.vcreplay" --advance=20

echo "==> Running data/map validator"
"$DOTNET_BIN" run --project "$ROOT/tools/Vibecraft.DataValidator/Vibecraft.DataValidator.csproj" -c Release --no-restore -- \
  --data "$ROOT/data" >"$TMP_DIR/validator.log" 2>&1
if ! grep -q "data-validator: ok" "$TMP_DIR/validator.log"; then
  echo "FAIL data_validator" >&2
  cat "$TMP_DIR/validator.log" >&2
  exit 1
fi
echo "PASS data_validator: $(grep -m1 'data-validator: ok' "$TMP_DIR/validator.log" | tr -d '\r')"

echo "headless smoke suite: ok"
