#!/usr/bin/env bash
# Launch the Vibecraft stdio MCP map editor server.
# Uses the pre-built Release binary when available for instant startup, and
# builds it on first use otherwise. All build/diagnostic output goes to stderr
# so stdout stays a clean newline-delimited JSON-RPC 2.0 stream.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=scripts/toolchain.sh
source "$ROOT/scripts/toolchain.sh"

if [[ "${1:-}" == "--help" || "${1:-}" == "-h" ]] && [[ $# -eq 1 ]]; then
  cat <<'EOF'
Usage: scripts/run_map_editor_mcp.sh [mcp-server-options...]

Launches the Vibecraft headless map editor MCP server over stdio.
The Release binary is used directly when present; otherwise it is built once.

Server options:
  --data <path>              Data root directory (default: discovered repo data/)
  --custom-maps-dir <path>   Custom map directory (default: <data>/maps/custom)
  --bridge <host:port>       Optional live in-game Godot editor bridge endpoint
  --bridge-token <token>     Optional live editor bridge session token
  --help                     Show the server's full help text
EOF
  exit 0
fi

if ! DOTNET_BIN_RESOLVED="$(vibecraft_find_dotnet)"; then
  echo "error: could not find dotnet. Install the .NET 8 SDK or set DOTNET_BIN/DOTNET_ROOT." >&2
  exit 1
fi
vibecraft_export_dotnet_env "$DOTNET_BIN_RESOLVED"

PROJECT="$ROOT/tools/Vibecraft.MapEditor.Mcp/Vibecraft.MapEditor.Mcp.csproj"
SERVER_DLL="$ROOT/tools/Vibecraft.MapEditor.Mcp/bin/Release/net8.0/Vibecraft.MapEditor.Mcp.dll"

if [[ ! -f "$SERVER_DLL" ]]; then
  echo "vibecraft-map-editor-mcp: building $PROJECT" >&2
  "$DOTNET_BIN_RESOLVED" build "$PROJECT" -c Release --nologo -v quiet >&2
fi

exec "$DOTNET_BIN_RESOLVED" "$SERVER_DLL" "$@"
