#!/usr/bin/env bash
# Builds the Godot client, exports release binaries for Linux/Windows/macOS,
# stages data/licenses/launchers, and writes archives, checksums, and a manifest.
#
# Actual binary export requires matching Godot 4.7.2 mono export templates.
# For packaging/CI smoke tests without templates, pass:
#   --skip-export --export-dir <pre-exported artifacts dir> --skip-build
# (single platform uses files directly; --platform all expects linux/, windows/, macos/ subdirs).
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

PLATFORM="all"
VERSION="${VIBECRAFT_VERSION:-}"
OUTPUT_DIR="$ROOT/dist"
GODOT_BIN="${GODOT_BIN:-}"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
SKIP_BUILD=0
SKIP_EXPORT=0
EXPORT_DIR=""
GODOT_TEMPLATE_VERSION_DIR="${GODOT_TEMPLATE_VERSION_DIR:-4.7.2.stable.mono}"

usage() {
  cat <<'EOF'
Usage: scripts/export_release.sh [options]

Options:
  --platform <linux|windows|macos|all>  Target platform(s) (default: all)
  --version <version>                   Release version label (default: VIBECRAFT_VERSION or git describe/0.1.0-poc)
  --output <dir>                        Output directory for archives/manifest (default: dist)
  --godot <path>                        Godot 4.7.2 mono binary (default: GODOT_BIN or godot/godot4)
  --dotnet <path>                       dotnet binary (default: DOTNET_BIN or dotnet)
  --skip-build                          Skip `dotnet build` of the client (assumes compiled Release/Debug assemblies)
  --skip-export                         Do not invoke Godot; stage from --export-dir instead
  --export-dir <dir>                    Pre-exported artifacts dir (with --skip-export; subdirs per platform for all)
  --help                                Show this help

Environment:
  GODOT_BIN, DOTNET_BIN, VIBECRAFT_VERSION, GODOT_TEMPLATES_DIR, GODOT_TEMPLATE_VERSION_DIR
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --platform)
      [[ $# -ge 2 ]] || { echo "error: --platform expects a value" >&2; exit 2; }
      PLATFORM="$2"; shift 2 ;;
    --version)
      [[ $# -ge 2 ]] || { echo "error: --version expects a value" >&2; exit 2; }
      VERSION="$2"; shift 2 ;;
    --output)
      [[ $# -ge 2 ]] || { echo "error: --output expects a value" >&2; exit 2; }
      OUTPUT_DIR="$2"; shift 2 ;;
    --godot)
      [[ $# -ge 2 ]] || { echo "error: --godot expects a value" >&2; exit 2; }
      GODOT_BIN="$2"; shift 2 ;;
    --dotnet)
      [[ $# -ge 2 ]] || { echo "error: --dotnet expects a value" >&2; exit 2; }
      DOTNET_BIN="$2"; shift 2 ;;
    --export-dir)
      [[ $# -ge 2 ]] || { echo "error: --export-dir expects a value" >&2; exit 2; }
      EXPORT_DIR="$2"; shift 2 ;;
    --skip-build)
      SKIP_BUILD=1; shift ;;
    --skip-export)
      SKIP_EXPORT=1; shift ;;
    --help|-h)
      usage; exit 0 ;;
    *)
      echo "error: unknown argument '$1'" >&2; usage >&2; exit 2 ;;
  esac
done

case "$PLATFORM" in
  linux|windows|macos|all) ;;
  *) echo "error: --platform must be linux, windows, macos, or all (got '$PLATFORM')" >&2; exit 2 ;;
esac

if [[ "$SKIP_EXPORT" -eq 1 && -z "$EXPORT_DIR" ]]; then
  echo "error: --skip-export requires --export-dir <dir>" >&2
  exit 2
fi

if [[ -z "$VERSION" ]]; then
  if command -v git >/dev/null 2>&1 && git -C "$ROOT" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
    VERSION="$(git -C "$ROOT" describe --tags --always --dirty 2>/dev/null || echo '0.1.0-poc')"
    VERSION="${VERSION#v}"
  else
    VERSION="0.1.0-poc"
  fi
fi
if [[ ! "$VERSION" =~ ^[A-Za-z0-9._-]+$ ]]; then
  echo "error: version '$VERSION' contains unsupported characters (use letters, digits, ., _, -)" >&2
  exit 2
fi

resolve_tool() {
  local name="$1"
  if [[ "$name" == */* ]]; then
    [[ -x "$name" ]] || { echo "error: tool not executable: $name" >&2; exit 1; }
    echo "$name"
  else
    local found
    found="$(command -v "$name" 2>/dev/null || true)"
    [[ -n "$found" ]] || { echo "error: required tool not found in PATH: $name" >&2; exit 1; }
    echo "$found"
  fi
}

sha256_of() {
  local file="$1"
  if command -v sha256sum >/dev/null 2>&1; then
    sha256sum "$file" | awk '{print $1}'
  elif command -v shasum >/dev/null 2>&1; then
    shasum -a 256 "$file" | awk '{print $1}'
  else
    echo "error: sha256sum or shasum is required" >&2
    exit 1
  fi
}

preset_for() {
  case "$1" in
    linux) echo "Linux" ;;
    windows) echo "Windows Desktop" ;;
    macos) echo "macOS" ;;
  esac
}

package_name_for() {
  case "$1" in
    linux) echo "Vibecraft-${VERSION}-linux-x86_64" ;;
    windows) echo "Vibecraft-${VERSION}-windows-x86_64" ;;
    macos) echo "Vibecraft-${VERSION}-macos-universal" ;;
  esac
}

archive_name_for() {
  case "$1" in
    linux) echo "Vibecraft-${VERSION}-linux-x86_64.tar.gz" ;;
    windows) echo "Vibecraft-${VERSION}-windows-x86_64.zip" ;;
    macos) echo "Vibecraft-${VERSION}-macos-universal.zip" ;;
  esac
}

launcher_for() {
  case "$1" in
    linux) echo "Vibecraft.sh" ;;
    windows) echo "Vibecraft.bat" ;;
    macos) echo "Vibecraft.command" ;;
  esac
}

if [[ "$SKIP_BUILD" -eq 0 ]]; then
  DOTNET_BIN="$(resolve_tool "$DOTNET_BIN")"
  echo "==> Building Godot C# client (Release)"
  "$DOTNET_BIN" build "$ROOT/client/Vibecraft.Client/Vibecraft.Client.csproj" -c Release --nologo
fi

if [[ "$SKIP_EXPORT" -eq 0 ]]; then
  GODOT_BIN="$(resolve_tool "${GODOT_BIN:-godot}")"
  if [[ "$(uname -s)" == "Linux" ]]; then
    TEMPLATES_DIR="${GODOT_TEMPLATES_DIR:-${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates/${GODOT_TEMPLATE_VERSION_DIR}}"
    if [[ ! -d "$TEMPLATES_DIR" ]] || [[ -z "$(ls -A "$TEMPLATES_DIR" 2>/dev/null)" ]]; then
      echo "error: Godot export templates not found at '$TEMPLATES_DIR'." >&2
      echo "       Install Godot 4.7.2 mono export templates into export_templates/${GODOT_TEMPLATE_VERSION_DIR}," >&2
      echo "       or set GODOT_TEMPLATES_DIR, or pass --skip-export --export-dir <dir> to stage packages." >&2
      exit 1
    fi
  fi
fi

if [[ "$PLATFORM" == "all" ]]; then
  PLATFORMS=(linux windows macos)
else
  PLATFORMS=("$PLATFORM")
fi

if [[ "$SKIP_EXPORT" -eq 1 ]]; then
  EXPORT_DIR="$(cd "$EXPORT_DIR" && pwd)"
fi

mkdir -p "$OUTPUT_DIR"
OUTPUT_DIR="$(cd "$OUTPUT_DIR" && pwd)"
WORK_DIR="$(mktemp -d "${TMPDIR:-/tmp}/vibecraft-release.XXXXXX")"
trap 'rm -rf "$WORK_DIR"' EXIT

STAGING_ROOT="$WORK_DIR/stage"
ARTIFACTS_FILE="$WORK_DIR/artifacts.tsv"
mkdir -p "$STAGING_ROOT"
: > "$ARTIFACTS_FILE"

prepare_raw_export() {
  local platform="$1"
  local raw_dir="$2"
  mkdir -p "$raw_dir"
  if [[ "$SKIP_EXPORT" -eq 1 ]]; then
    local source_dir="$EXPORT_DIR"
    if [[ "$PLATFORM" == "all" ]]; then
      source_dir="$EXPORT_DIR/$platform"
    fi
    if [[ ! -d "$source_dir" ]] || [[ -z "$(ls -A "$source_dir" 2>/dev/null)" ]]; then
      echo "error: export source directory for $platform is missing or empty: $source_dir" >&2
      exit 1
    fi
    cp -R "$source_dir"/. "$raw_dir"/
    echo "==> Staged pre-exported artifacts for $platform from $source_dir"
  else
    local preset
    preset="$(preset_for "$platform")"
    echo "==> Exporting $platform (preset '$preset')"
    local export_log="$WORK_DIR/export-$platform.log"
    local export_status=0
    case "$platform" in
      linux)
        "$GODOT_BIN" --headless --path "$ROOT/client/Vibecraft.Client" --export-release "$preset" "$raw_dir/Vibecraft.x86_64" >"$export_log" 2>&1 || export_status=$?
        ;;
      windows)
        "$GODOT_BIN" --headless --path "$ROOT/client/Vibecraft.Client" --export-release "$preset" "$raw_dir/Vibecraft.exe" >"$export_log" 2>&1 || export_status=$?
        ;;
      macos)
        "$GODOT_BIN" --headless --path "$ROOT/client/Vibecraft.Client" --export-release "$preset" "$raw_dir/Vibecraft.zip" >"$export_log" 2>&1 || export_status=$?
        ;;
    esac
    if [[ "$export_status" -ne 0 ]] || grep -q '^ERROR:' "$export_log"; then
      echo "error: Godot export failed for $platform (exit $export_status)" >&2
      tail -n 120 "$export_log" >&2
      exit 1
    fi
  fi

  # Normalize a macOS zip export into an extracted .app directory when needed.
  if [[ "$platform" == "macos" && ! -d "$raw_dir/Vibecraft.app" && -f "$raw_dir/Vibecraft.zip" ]]; then
    command -v unzip >/dev/null 2>&1 || { echo "error: unzip is required to extract the macOS export zip" >&2; exit 1; }
    mkdir -p "$raw_dir/macos_extract"
    unzip -q "$raw_dir/Vibecraft.zip" -d "$raw_dir/macos_extract"
    local app_dir
    app_dir="$(find "$raw_dir/macos_extract" -maxdepth 3 -type d -name '*.app' | head -n 1)"
    [[ -n "$app_dir" ]] || { echo "error: macOS export did not contain a .app bundle" >&2; exit 1; }
    mv "$app_dir" "$raw_dir/Vibecraft.app"
    rm -rf "$raw_dir/macos_extract" "$raw_dir/Vibecraft.zip"
  fi

  case "$platform" in
    linux)
      [[ -f "$raw_dir/Vibecraft.x86_64" ]] || { echo "error: Linux export did not produce Vibecraft.x86_64" >&2; exit 1; }
      [[ -f "$raw_dir/Vibecraft.pck" ]] || { echo "error: Linux export did not produce Vibecraft.pck" >&2; exit 1; }
      chmod +x "$raw_dir/Vibecraft.x86_64"
      ;;
    windows)
      [[ -f "$raw_dir/Vibecraft.exe" ]] || { echo "error: Windows export did not produce Vibecraft.exe" >&2; exit 1; }
      [[ -f "$raw_dir/Vibecraft.pck" ]] || { echo "error: Windows export did not produce Vibecraft.pck" >&2; exit 1; }
      ;;
    macos)
      [[ -d "$raw_dir/Vibecraft.app" ]] || { echo "error: macOS export did not produce Vibecraft.app" >&2; exit 1; }
      [[ -f "$raw_dir/Vibecraft.app/Contents/Resources/Vibecraft.pck" ]] || { echo "error: macOS export did not produce Vibecraft.pck in the app bundle" >&2; exit 1; }
      ;;
  esac

  if [[ "$SKIP_EXPORT" -eq 0 ]] && ! find "$raw_dir" -type f -name 'Vibecraft.Client.dll' | grep -q .; then
    echo "error: Godot export for $platform did not publish Vibecraft.Client.dll" >&2
    exit 1
  fi
}

stage_and_archive() {
  local platform="$1"
  local raw_dir="$2"
  local package_name
  package_name="$(package_name_for "$platform")"
  local archive_name
  archive_name="$(archive_name_for "$platform")"
  local launcher
  launcher="$(launcher_for "$platform")"
  local pkg_dir="$STAGING_ROOT/$package_name"
  rm -rf "$pkg_dir"
  mkdir -p "$pkg_dir"
  cp -R "$raw_dir"/. "$pkg_dir"/

  rm -rf "$pkg_dir/data"
  cp -R "$ROOT/data" "$pkg_dir/data"
  cp "$ROOT/LICENSE" "$pkg_dir/LICENSE"
  cp "$ROOT/LICENSE-ASSETS.md" "$pkg_dir/LICENSE-ASSETS.md"
  cp "$ROOT/docs/asset-credits.md" "$pkg_dir/asset-credits.md"
  sed -e "s/@VERSION@/$VERSION/g" -e "s/@PLATFORM@/$platform/g" "$ROOT/packaging/README.txt" > "$pkg_dir/README.txt"

  case "$platform" in
    linux)
      cat > "$pkg_dir/Vibecraft.sh" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
exec ./Vibecraft.x86_64 "$@"
EOF
      chmod +x "$pkg_dir/Vibecraft.sh"
      chmod +x "$pkg_dir/Vibecraft.x86_64"
      ;;
    windows)
      printf '@echo off\r\nstart "" "%%~dp0Vibecraft.exe" %%*\r\n' > "$pkg_dir/Vibecraft.bat"
      ;;
    macos)
      cat > "$pkg_dir/Vibecraft.command" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
open "Vibecraft.app"
EOF
      chmod +x "$pkg_dir/Vibecraft.command"
      ;;
  esac

  local archive_path="$OUTPUT_DIR/$archive_name"
  rm -f "$archive_path"
  case "$platform" in
    linux)
      tar -czf "$archive_path" -C "$STAGING_ROOT" "$package_name"
      ;;
    windows|macos)
      command -v zip >/dev/null 2>&1 || { echo "error: zip is required to package $platform" >&2; exit 1; }
      (cd "$STAGING_ROOT" && zip -qr "$archive_path" "$package_name")
      ;;
  esac

  local hash bytes
  hash="$(sha256_of "$archive_path")"
  bytes="$(wc -c < "$archive_path" | tr -d ' ')"
  printf '%s\t%s\t%s\t%s\t%s\t%s\n' \
    "$platform" "$archive_name" "$hash" "$bytes" "$package_name" "$launcher" >> "$ARTIFACTS_FILE"
  echo "packaged: $archive_path ($bytes bytes, sha256 $hash)"
}

for platform in "${PLATFORMS[@]}"; do
  raw_dir="$WORK_DIR/raw/$platform"
  prepare_raw_export "$platform" "$raw_dir"
  stage_and_archive "$platform" "$raw_dir"
done

CHECKSUM_FILE="$OUTPUT_DIR/Vibecraft-${VERSION}-checksums.sha256"
: > "$CHECKSUM_FILE"
while IFS=$'\t' read -r platform archive_name hash bytes package_name launcher; do
  printf '%s  %s\n' "$hash" "$archive_name" >> "$CHECKSUM_FILE"
done < "$ARTIFACTS_FILE"

MANIFEST_FILE="$OUTPUT_DIR/release-manifest.json"
{
  printf '{\n'
  printf '  "version": "%s",\n' "$VERSION"
  printf '  "godotTemplateVersion": "%s",\n' "$GODOT_TEMPLATE_VERSION_DIR"
  printf '  "generatedAtUtc": "%s",\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
  printf '  "artifacts": [\n'
  first=1
  while IFS=$'\t' read -r platform archive_name hash bytes package_name launcher; do
    if [[ "$first" -eq 0 ]]; then
      printf ',\n'
    fi
    first=0
    printf '    {\n'
    printf '      "platform": "%s",\n' "$platform"
    printf '      "packageRoot": "%s",\n' "$package_name"
    printf '      "launcher": "%s",\n' "$launcher"
    printf '      "archive": "%s",\n' "$archive_name"
    printf '      "sha256": "%s",\n' "$hash"
    printf '      "bytes": %s\n' "$bytes"
    printf '    }'
  done < "$ARTIFACTS_FILE"
  printf '\n  ]\n}\n'
} > "$MANIFEST_FILE"

echo "checksums: $CHECKSUM_FILE"
echo "manifest:  $MANIFEST_FILE"
