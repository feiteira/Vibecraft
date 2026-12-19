#!/usr/bin/env bash
# Build and launch the Vibecraft relay / rendezvous server.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
# shellcheck source=scripts/toolchain.sh
source "$ROOT/scripts/toolchain.sh"

if [[ "${1:-}" == "--help" || "${1:-}" == "-h" ]]; then
  cat <<'EOF'
Usage: ./scripts/run_relay.sh [--port <port>] [--no-build]

Runs the Vibecraft.Relay TCP relay/rendezvous server (default port 27442).
Extra arguments are forwarded to the server.

Options:
  --port <port>   Listen port (default 27442, use 0 for an ephemeral port).
  --no-build      Skip the dotnet build step and run the existing build.
  --help, -h      Show this help.
EOF
  exit 0
fi

NO_BUILD=0
RELAY_ARGS=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --no-build)
      NO_BUILD=1
      shift
      ;;
    *)
      RELAY_ARGS+=("$1")
      shift
      ;;
  esac
done

if ! DOTNET_BIN_RESOLVED="$(vibecraft_find_dotnet)"; then
  echo "error: could not find dotnet. Install the .NET 8 SDK or set DOTNET_BIN/DOTNET_ROOT." >&2
  exit 1
fi
vibecraft_export_dotnet_env "$DOTNET_BIN_RESOLVED"

PROJECT="$ROOT/server/Vibecraft.Relay/Vibecraft.Relay.csproj"
if [[ "$NO_BUILD" -eq 0 ]]; then
  echo "==> Building Vibecraft.Relay (Release)"
  "$DOTNET_BIN_RESOLVED" build "$PROJECT" -c Release --nologo >/dev/null
fi

exec "$DOTNET_BIN_RESOLVED" run --project "$PROJECT" -c Release --no-build -- "${RELAY_ARGS[@]}"
