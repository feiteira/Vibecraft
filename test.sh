#!/usr/bin/env bash
# Run the full Vibecraft .NET test suite (Release) with one command.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/toolchain.sh
source "$ROOT/scripts/toolchain.sh"

if [[ "${1:-}" == "--help" || "${1:-}" == "-h" ]]; then
  cat <<'EOF'
Usage: ./test.sh [dotnet-test-options...]

Runs: dotnet test Vibecraft.sln -c Release --nologo
Extra arguments are forwarded to dotnet test (for example --filter or --no-build).
Use ./smoke.sh for the headless Godot client + validator smoke suite.
EOF
  exit 0
fi

if ! DOTNET_BIN_RESOLVED="$(vibecraft_find_dotnet)"; then
  echo "error: could not find dotnet. Install the .NET 8 SDK or set DOTNET_BIN/DOTNET_ROOT." >&2
  exit 1
fi
vibecraft_export_dotnet_env "$DOTNET_BIN_RESOLVED"

exec "$DOTNET_BIN_RESOLVED" test "$ROOT/Vibecraft.sln" -c Release --nologo "$@"
