#!/usr/bin/env bash
# Self-test for scripts/export_release.sh using synthetic pre-exported artifacts.
# Verifies Linux/Windows/macOS staging, launchers, data/licenses, archives,
# checksums, manifest integrity, and failure paths without needing Godot templates.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
VERSION="9.9.9-test"
TMP_DIR="$(mktemp -d "${TMPDIR:-/tmp}/vibecraft-packaging-test.XXXXXX")"
trap 'rm -rf "$TMP_DIR"' EXIT

mkdir -p "$TMP_DIR/exports/linux" "$TMP_DIR/exports/windows" \
  "$TMP_DIR/exports/macos/Vibecraft.app/Contents/MacOS" "$TMP_DIR/exports/macos/Vibecraft.app/Contents/Resources"

printf '#!/usr/bin/env bash\necho fake-linux-binary "$@"\n' > "$TMP_DIR/exports/linux/Vibecraft.x86_64"
chmod +x "$TMP_DIR/exports/linux/Vibecraft.x86_64"
printf 'fake-linux-pck\n' > "$TMP_DIR/exports/linux/Vibecraft.pck"

printf 'MZfake-windows-binary\n' > "$TMP_DIR/exports/windows/Vibecraft.exe"
printf 'fake-windows-pck\n' > "$TMP_DIR/exports/windows/Vibecraft.pck"

printf '#!/usr/bin/env bash\necho fake-macos-binary\n' > "$TMP_DIR/exports/macos/Vibecraft.app/Contents/MacOS/Vibecraft"
chmod +x "$TMP_DIR/exports/macos/Vibecraft.app/Contents/MacOS/Vibecraft"
printf '<plist><dict><key>CFBundleName</key><string>Vibecraft</string></dict></plist>\n' > "$TMP_DIR/exports/macos/Vibecraft.app/Contents/Info.plist"
printf 'fake-macos-pck\n' > "$TMP_DIR/exports/macos/Vibecraft.app/Contents/Resources/Vibecraft.pck"

for preset in 'name="Linux"' 'name="Windows Desktop"' 'name="macOS"' 'platform="Linux"' 'platform="Windows Desktop"' 'platform="macOS"'; do
  grep -Fq "$preset" "$ROOT/client/Vibecraft.Client/export_presets.cfg" || {
    echo "FAIL: export_presets.cfg is missing $preset" >&2
    exit 1
  }
done
[[ -f "$ROOT/client/Vibecraft.Client/Vibecraft.Client.sln" ]] || {
  echo "FAIL: client solution file is required by Godot .NET export" >&2
  exit 1
}
grep -Fq 'ExportRelease|Any CPU' "$ROOT/client/Vibecraft.Client/Vibecraft.Client.sln" || {
  echo "FAIL: client solution is missing ExportRelease configuration" >&2
  exit 1
}
grep -Fq 'textures/vram_compression/import_etc2_astc=true' "$ROOT/client/Vibecraft.Client/project.godot" || {
  echo "FAIL: project.godot must enable ETC2/ASTC for macOS universal export" >&2
  exit 1
}

echo "==> Running export_release.sh in staging mode (all platforms)"
bash "$ROOT/scripts/export_release.sh" \
  --platform all \
  --version "$VERSION" \
  --output "$TMP_DIR/dist" \
  --export-dir "$TMP_DIR/exports" \
  --skip-export \
  --skip-build

LINUX_ARCHIVE="$TMP_DIR/dist/Vibecraft-${VERSION}-linux-x86_64.tar.gz"
WIN_ARCHIVE="$TMP_DIR/dist/Vibecraft-${VERSION}-windows-x86_64.zip"
MAC_ARCHIVE="$TMP_DIR/dist/Vibecraft-${VERSION}-macos-universal.zip"
CHECKSUM_FILE="$TMP_DIR/dist/Vibecraft-${VERSION}-checksums.sha256"
MANIFEST="$TMP_DIR/dist/release-manifest.json"

for file in "$LINUX_ARCHIVE" "$WIN_ARCHIVE" "$MAC_ARCHIVE" "$CHECKSUM_FILE" "$MANIFEST"; do
  [[ -f "$file" ]] || { echo "FAIL: missing expected artifact $file" >&2; exit 1; }
done

echo "==> Verifying manifest, checksums, and archive contents"
python3 - "$TMP_DIR/dist" "$VERSION" <<'PY'
import hashlib, json, os, sys, tarfile, zipfile
root, version = sys.argv[1], sys.argv[2]
manifest = json.load(open(os.path.join(root, "release-manifest.json"), encoding="utf-8"))
assert manifest["version"] == version, manifest
assert len(manifest["artifacts"]) == 3, manifest["artifacts"]
platforms = {a["platform"] for a in manifest["artifacts"]}
assert platforms == {"linux", "windows", "macos"}, platforms
for artifact in manifest["artifacts"]:
    path = os.path.join(root, artifact["archive"])
    data = open(path, "rb").read()
    assert len(data) == artifact["bytes"], (artifact, len(data))
    assert hashlib.sha256(data).hexdigest() == artifact["sha256"], artifact
checksum_lines = [line.strip() for line in open(os.path.join(root, f"Vibecraft-{version}-checksums.sha256"), encoding="utf-8") if line.strip()]
assert len(checksum_lines) == 3, checksum_lines
for line in checksum_lines:
    digest, name = line.split()
    actual = hashlib.sha256(open(os.path.join(root, name), "rb").read()).hexdigest()
    assert digest == actual, (name, digest, actual)

linux = tarfile.open(os.path.join(root, f"Vibecraft-{version}-linux-x86_64.tar.gz"), "r:gz")
linux_names = set(linux.getnames())
prefix = f"Vibecraft-{version}-linux-x86_64"
for required in ["Vibecraft.x86_64", "Vibecraft.pck", "Vibecraft.sh", "README.txt", "LICENSE", "LICENSE-ASSETS.md", "asset-credits.md", "data/match/poc_match.json", "data/validation/golden_snapshot.json"]:
    assert f"{prefix}/{required}" in linux_names, required
readme = linux.extractfile(f"{prefix}/README.txt").read().decode("utf-8")
assert version in readme and "linux" in readme, readme[:200]
sh_mode = linux.getmember(f"{prefix}/Vibecraft.sh").mode
assert sh_mode & 0o111, oct(sh_mode)
binary_mode = linux.getmember(f"{prefix}/Vibecraft.x86_64").mode
assert binary_mode & 0o111, oct(binary_mode)

windows = zipfile.ZipFile(os.path.join(root, f"Vibecraft-{version}-windows-x86_64.zip"))
win_names = set(windows.namelist())
wprefix = f"Vibecraft-{version}-windows-x86_64"
for required in ["Vibecraft.exe", "Vibecraft.pck", "Vibecraft.bat", "README.txt", "LICENSE", "LICENSE-ASSETS.md", "data/match/poc_match.json"]:
    assert f"{wprefix}/{required}" in win_names, required
assert b"Vibecraft.exe" in windows.read(f"{wprefix}/Vibecraft.bat")

macos = zipfile.ZipFile(os.path.join(root, f"Vibecraft-{version}-macos-universal.zip"))
mac_names = set(macos.namelist())
mprefix = f"Vibecraft-{version}-macos-universal"
for required in ["Vibecraft.app/Contents/MacOS/Vibecraft", "Vibecraft.app/Contents/Info.plist", "Vibecraft.command", "README.txt", "LICENSE", "LICENSE-ASSETS.md", "data/match/poc_match.json"]:
    assert f"{mprefix}/{required}" in mac_names, required
print("manifest/checksums/archives: ok")
PY

echo "==> Verifying Linux launcher after extraction"
mkdir -p "$TMP_DIR/extract"
tar -xzf "$LINUX_ARCHIVE" -C "$TMP_DIR/extract"
PKG_DIR="$TMP_DIR/extract/Vibecraft-${VERSION}-linux-x86_64"
[[ -x "$PKG_DIR/Vibecraft.sh" ]] || { echo "FAIL: Vibecraft.sh is not executable after extraction" >&2; exit 1; }
LAUNCH_OUTPUT="$("$PKG_DIR/Vibecraft.sh" --smoke-arg)"
[[ "$LAUNCH_OUTPUT" == *"fake-linux-binary --smoke-arg"* ]] || { echo "FAIL: Linux launcher output: $LAUNCH_OUTPUT" >&2; exit 1; }

echo "==> Verifying failure paths"
if bash "$ROOT/scripts/export_release.sh" --platform all --version "$VERSION" --output "$TMP_DIR/fail_dist" --export-dir "$TMP_DIR/missing" --skip-export --skip-build >/dev/null 2>&1; then
  echo "FAIL: missing export dir unexpectedly succeeded" >&2
  exit 1
fi
if bash "$ROOT/scripts/export_release.sh" --platform linux --version "bad/version" --output "$TMP_DIR/fail_dist" --export-dir "$TMP_DIR/exports/linux" --skip-export --skip-build >/dev/null 2>&1; then
  echo "FAIL: invalid version unexpectedly succeeded" >&2
  exit 1
fi

echo "PASS release packaging self-test: $VERSION (linux tar.gz, windows zip, macos zip, checksums, manifest, failure paths)"
