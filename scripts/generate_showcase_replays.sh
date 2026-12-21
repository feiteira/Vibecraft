#!/usr/bin/env bash
# Generate deterministic showcase replays into data/replays for the replay browser.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
OUT_DIR="$ROOT/data/replays"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --dotnet) DOTNET_BIN="$2"; shift 2 ;;
    --out) OUT_DIR="$2"; shift 2 ;;
    --help|-h)
      echo "Usage: scripts/generate_showcase_replays.sh [--dotnet <path>] [--out <dir>]"
      exit 0 ;;
    *)
      echo "error: unknown argument '$1'" >&2; exit 2 ;;
  esac
done

mkdir -p "$OUT_DIR"
"$DOTNET_BIN" build "$ROOT/ai/Vibecraft.Ai.Runner/Vibecraft.Ai.Runner.csproj" -c Release --nologo >/dev/null

for matchup in earthans-vs-choir choir-vs-rorgh rorgh-vs-unwritten unwritten-vs-earthans; do
  echo "==> $matchup"
  "$DOTNET_BIN" run --project "$ROOT/ai/Vibecraft.Ai.Runner/Vibecraft.Ai.Runner.csproj" -c Release --no-build -- \
    --matchup "$matchup" --max-ticks 40000 --verify \
    --data "$ROOT/data" \
    --replay-out "$OUT_DIR/$matchup.vcreplay" >/dev/null
done

ls -lh "$OUT_DIR"/*.vcreplay
echo "showcase replays: ok"
