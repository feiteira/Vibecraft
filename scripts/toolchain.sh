# Shared tool discovery helpers for the developer wrapper scripts.
# Usage: source "$ROOT/scripts/toolchain.sh"

vibecraft_find_dotnet() {
  local candidate
  if [[ -n "${DOTNET_BIN:-}" ]]; then
    if [[ -x "$DOTNET_BIN" && ! -d "$DOTNET_BIN" ]]; then
      printf '%s\n' "$DOTNET_BIN"
      return 0
    fi
    if command -v "$DOTNET_BIN" >/dev/null 2>&1; then
      command -v "$DOTNET_BIN"
      return 0
    fi
  fi

  for candidate in \
    "${DOTNET_ROOT:+${DOTNET_ROOT}/dotnet}" \
    "/tmp/opencode/dotnet/dotnet" \
    "$PWD/.dotnet/dotnet" \
    "$HOME/.dotnet/dotnet" \
    "/usr/local/share/dotnet/dotnet" \
    "/usr/share/dotnet/dotnet" \
    "/usr/local/bin/dotnet" \
    "/usr/bin/dotnet"; do
    if [[ -n "$candidate" && -x "$candidate" && ! -d "$candidate" ]]; then
      printf '%s\n' "$candidate"
      return 0
    fi
  done

  if command -v dotnet >/dev/null 2>&1; then
    command -v dotnet
    return 0
  fi

  return 1
}

vibecraft_find_godot() {
  local candidate dir pattern
  if [[ -n "${GODOT_BIN:-}" ]]; then
    if [[ -x "$GODOT_BIN" && ! -d "$GODOT_BIN" ]]; then
      printf '%s\n' "$GODOT_BIN"
      return 0
    fi
    if command -v "$GODOT_BIN" >/dev/null 2>&1; then
      command -v "$GODOT_BIN"
      return 0
    fi
  fi

  for candidate in godot4-mono godot-mono godot4 godot; do
    if command -v "$candidate" >/dev/null 2>&1; then
      command -v "$candidate"
      return 0
    fi
  done

  local search_dirs=()
  [[ -d "/tmp/opencode/godot" ]] && search_dirs+=("/tmp/opencode/godot")
  [[ -d "$HOME/.local/bin" ]] && search_dirs+=("$HOME/.local/bin")
  [[ -d "$HOME/bin" ]] && search_dirs+=("$HOME/bin")
  [[ -d "$HOME/Downloads" ]] && search_dirs+=("$HOME/Downloads")
  [[ -d "$HOME/Applications" ]] && search_dirs+=("$HOME/Applications")
  [[ -d "$ROOT/tools" ]] && search_dirs+=("$ROOT/tools")
  [[ -d "/opt" ]] && search_dirs+=("/opt")

  if [[ ${#search_dirs[@]} -eq 0 ]]; then
    return 1
  fi

  for dir in "${search_dirs[@]}"; do
    for pattern in 'Godot*mono*' 'godot*mono*' 'Godot_v4.7.2*'; do
      while IFS= read -r candidate; do
        if [[ -n "$candidate" && -x "$candidate" && ! -d "$candidate" ]]; then
          printf '%s\n' "$candidate"
          return 0
        fi
      done < <(find "$dir" -maxdepth 4 -type f -iname "$pattern" 2>/dev/null | sort)
    done
  done

  return 1
}

vibecraft_export_dotnet_env() {
  local dotnet_bin="$1"
  local dotnet_root
  local resolved
  resolved="$(readlink -f "$dotnet_bin" 2>/dev/null || printf '%s' "$dotnet_bin")"
  dotnet_root="$(cd "$(dirname "$resolved")" && pwd)"
  export DOTNET_ROOT="$dotnet_root"
  case ":$PATH:" in
    *":$dotnet_root:"*) ;;
    *) export PATH="$dotnet_root:$PATH" ;;
  esac
  export DOTNET_BIN="$dotnet_bin"
}
