#!/usr/bin/env bash
# Run all 16 ordered race pairings through the deterministic headless bot runner.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
OUT_DIR=""
MAX_TICKS=24000
BUILD=1

while [[ $# -gt 0 ]]; do
  case "$1" in
    --dotnet)
      [[ $# -ge 2 ]] || { echo "error: --dotnet expects a value" >&2; exit 2; }
      DOTNET_BIN="$2"; shift 2 ;;
    --out-dir)
      [[ $# -ge 2 ]] || { echo "error: --out-dir expects a value" >&2; exit 2; }
      OUT_DIR="$2"; shift 2 ;;
    --max-ticks)
      [[ $# -ge 2 ]] || { echo "error: --max-ticks expects a value" >&2; exit 2; }
      MAX_TICKS="$2"; shift 2 ;;
    --no-build)
      BUILD=0; shift ;;
    --help|-h)
      echo "Usage: scripts/run_pairing_matrix.sh [--dotnet <path>] [--out-dir <dir>] [--max-ticks <n>] [--no-build]"
      exit 0 ;;
    *)
      echo "error: unknown argument '$1'" >&2; exit 2 ;;
  esac
done

if ! [[ "$MAX_TICKS" =~ ^[0-9]+$ ]] || [[ "$MAX_TICKS" -le 0 ]]; then
  echo "error: --max-ticks must be a positive integer" >&2
  exit 2
fi

if [[ -n "$OUT_DIR" ]]; then
  mkdir -p "$OUT_DIR"
else
  OUT_DIR="$(mktemp -d "${TMPDIR:-/tmp}/vibecraft-pairings.XXXXXX")"
fi
SUMMARY="$OUT_DIR/pairing-summary.txt"
: > "$SUMMARY"

if [[ "$BUILD" -eq 1 ]]; then
  echo "==> Building AI runner (Release)"
  "$DOTNET_BIN" build "$ROOT/ai/Vibecraft.Ai.Runner/Vibecraft.Ai.Runner.csproj" -c Release --nologo --no-restore >/dev/null
fi

races=(earthans choir rorgh unwritten)
pairings=0
for a in "${races[@]}"; do
  for b in "${races[@]}"; do
    pair="$a-vs-$b"
    jsonl="$OUT_DIR/$pair.jsonl"
    log="$OUT_DIR/$pair.log"
    set +e
    "$DOTNET_BIN" run --project "$ROOT/ai/Vibecraft.Ai.Runner/Vibecraft.Ai.Runner.csproj" \
      -c Release --no-build --no-restore -- \
      --matchup "$pair" --games 1 --max-ticks "$MAX_TICKS" --verify --out "$jsonl" >"$log" 2>&1
    code=$?
    set -e
    if [[ "$code" -ne 0 ]] || ! grep -q "^verify: ok$" "$log"; then
      echo "FAIL pairing $pair (exit=$code)" >&2
      tail -n 80 "$log" >&2
      exit 1
    fi
    match_line="$(grep -m1 '^match=' "$log" || true)"
    if [[ -z "$match_line" ]] || ! grep -q "outcome=winner .*invalid=0 " <<<"$match_line"; then
      echo "FAIL pairing $pair (expected decisive winner with zero invalid commands)" >&2
      echo "$match_line" >&2
      exit 1
    fi
    echo "$pair $match_line" | tee -a "$SUMMARY"
    echo "PASS pairing $pair"
    pairings=$((pairings + 1))
  done
done

echo "pairing matrix: ok pairings=$pairings out=$OUT_DIR"
