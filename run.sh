#!/usr/bin/env bash
# Build the Vibecraft Godot client and boot the playable game.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/toolchain.sh
source "$ROOT/scripts/toolchain.sh"

NO_BUILD=0
GODOT_OVERRIDE=""
GAME_ARGS=()

usage() {
  cat <<'EOF'
Usage: ./run.sh [options] [-- game-options...]

Builds the Godot C# client (Debug) and launches the game from the project root.

Options:
  --no-build          Skip the dotnet build step and launch the existing build.
  --godot <path>      Use a specific Godot 4.7.2 mono binary.
  --help, -h          Show this help.

Environment:
  GODOT_BIN, DOTNET_BIN, DOTNET_ROOT can override auto-detection.

Examples:
  ./run.sh
  ./run.sh --quickstart --speed=1
  ./run.sh --campaign=earthans.01
  ./run.sh --ffa=8 --map=ninefold_basin --autoplay --speed=4
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --no-build)
      NO_BUILD=1
      shift
      ;;
    --godot)
      [[ $# -ge 2 ]] || { echo "error: --godot expects a path" >&2; exit 2; }
      GODOT_OVERRIDE="$2"
      shift 2
      ;;
    --help|-h)
      usage
      exit 0
      ;;
    --)
      shift
      GAME_ARGS+=("$@")
      break
      ;;
    *)
      GAME_ARGS+=("$1")
      shift
      ;;
  esac
done

if ! DOTNET_BIN_RESOLVED="$(vibecraft_find_dotnet)"; then
  echo "error: could not find dotnet. Install the .NET 8 SDK or set DOTNET_BIN/DOTNET_ROOT." >&2
  exit 1
fi
vibecraft_export_dotnet_env "$DOTNET_BIN_RESOLVED"

if [[ -n "$GODOT_OVERRIDE" ]]; then
  if [[ ! -x "$GODOT_OVERRIDE" || -d "$GODOT_OVERRIDE" ]]; then
    echo "error: Godot binary is not executable: $GODOT_OVERRIDE" >&2
    exit 1
  fi
  GODOT_BIN_RESOLVED="$GODOT_OVERRIDE"
elif ! GODOT_BIN_RESOLVED="$(vibecraft_find_godot)"; then
  echo "error: could not find a Godot 4.7.2 .NET/mono binary." >&2
  echo "       Install Godot 4.7.2 mono or set GODOT_BIN=/path/to/Godot_v4.7.2-stable_mono_linux.x86_64." >&2
  exit 1
fi

if [[ "$NO_BUILD" -eq 0 ]]; then
  echo "==> Building Vibecraft client (Debug)"
  "$DOTNET_BIN_RESOLVED" build "$ROOT/client/Vibecraft.Client/Vibecraft.Client.csproj" --nologo
fi

echo "==> Launching Vibecraft (Godot: $GODOT_BIN_RESOLVED)"
if [[ ${#GAME_ARGS[@]} -gt 0 ]]; then
  exec "$GODOT_BIN_RESOLVED" --path "$ROOT/client/Vibecraft.Client" -- "${GAME_ARGS[@]}"
else
  exec "$GODOT_BIN_RESOLVED" --path "$ROOT/client/Vibecraft.Client"
fi
