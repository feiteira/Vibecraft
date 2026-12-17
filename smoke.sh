#!/usr/bin/env bash
# Run the headless Godot client smoke suite + data/map validator.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/toolchain.sh
source "$ROOT/scripts/toolchain.sh"

if [[ "${1:-}" == "--help" || "${1:-}" == "-h" ]]; then
  cat <<'EOF'
Usage: ./smoke.sh [scripts/headless_smoke.sh options...]

Auto-detects dotnet and Godot, builds the client (unless --skip-build is passed),
and runs the full headless Godot smoke suite plus data/map validator.
EOF
  exit 0
fi

HAS_DOTNET_ARG=0
HAS_GODOT_ARG=0
for arg in "$@"; do
  case "$arg" in
    --dotnet) HAS_DOTNET_ARG=1 ;;
    --godot) HAS_GODOT_ARG=1 ;;
  esac
done

if [[ "$HAS_DOTNET_ARG" -eq 0 ]]; then
  if ! DOTNET_BIN_RESOLVED="$(vibecraft_find_dotnet)"; then
    echo "error: could not find dotnet. Install the .NET 8 SDK or set DOTNET_BIN/DOTNET_ROOT." >&2
    exit 1
  fi
  vibecraft_export_dotnet_env "$DOTNET_BIN_RESOLVED"
fi

if [[ "$HAS_GODOT_ARG" -eq 0 ]]; then
  if ! GODOT_BIN_RESOLVED="$(vibecraft_find_godot)"; then
    echo "error: could not find a Godot 4.7.2 .NET/mono binary." >&2
    echo "       Install Godot 4.7.2 mono or set GODOT_BIN=/path/to/Godot_v4.7.2-stable_mono_linux.x86_64." >&2
    exit 1
  fi
  export GODOT_BIN="$GODOT_BIN_RESOLVED"
fi

exec bash "$ROOT/scripts/headless_smoke.sh" "$@"
