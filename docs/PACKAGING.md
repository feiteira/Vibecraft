# Packaging and Release

Vibecraft ships as portable local PvE packages for Linux, Windows, and macOS. Code is MIT; original data/art/docs are CC BY-SA 4.0.

## Export presets

`client/Vibecraft.Client/export_presets.cfg` defines three Godot 4.7.2 presets:

| Preset | Platform | Output target | Package |
|---|---|---|---|
| `Linux` | Linux x86_64 | `dist/linux/Vibecraft.x86_64` + `.pck` | `Vibecraft-<version>-linux-x86_64.tar.gz` |
| `Windows Desktop` | Windows x86_64 | `dist/windows/Vibecraft.exe` + `.pck` | `Vibecraft-<version>-windows-x86_64.zip` |
| `macOS` | macOS universal `.app` | `dist/macos/Vibecraft.zip` | `Vibecraft-<version>-macos-universal.zip` |

The client has a local `client/Vibecraft.Client/Vibecraft.Client.sln` with `ExportDebug`/`ExportRelease` configurations required by Godot .NET export, and `project.godot` enables `textures/vram_compression/import_etc2_astc=true` because Godot requires ETC2/ASTC for universal/arm64 macOS exports. `Main.FindDataRoot()` searches next to the exported executable/app bundle (and upward ancestors, then the assembly/current directory, then the project tree) so the packaged `data/` folder is found on Linux, Windows, and macOS.

Each staged package contains the exported game files, `data/`, `LICENSE`, `LICENSE-ASSETS.md`, `asset-credits.md`, generated `README.txt`, and a platform launcher (`Vibecraft.sh`, `Vibecraft.bat`, or `Vibecraft.command`). The client finds `data/` next to the executable/app bundle.

## Release script

Prerequisites for real binary export:

- .NET 8 SDK
- Godot 4.7.2 mono editor binary
- Godot 4.7.2 mono export templates installed under the Godot user data directory (on Linux typically `~/.local/share/godot/export_templates/4.7.2.stable.mono/`) or set `GODOT_TEMPLATES_DIR`
- `zip`, `tar`, and `sha256sum`/`shasum` for archives and checksums

Run:

```bash
bash scripts/export_release.sh \
  --platform all \
  --version 0.1.1 \
  --output dist \
  --godot /path/to/Godot_v4.7.2-stable_mono_linux.x86_64
```

Useful options: `--platform linux|windows|macos|all`, `--skip-build`, `--skip-export --export-dir <dir>`, `--dotnet <path>`.

Outputs in `--output`:

- per-platform archives
- `Vibecraft-<version>-checksums.sha256`
- `release-manifest.json` (version, template version, UTC timestamp, platform/package/launcher/archive/SHA-256/byte size entries)

If export templates are missing on Linux the script exits early with an actionable message. The script also fails if Godot logs an `ERROR:` line, omits a preset `.pck`, or fails to publish `Vibecraft.Client.dll`, so partial/warning-only exports can no longer be packaged silently. Staging/packaging logic can be tested without templates using synthetic pre-exported files:

```bash
bash scripts/test_release_packaging.sh
```

### Local template-backed export verification

Godot 4.7.2 mono export templates (`Godot_v4.7.2-stable_mono_export_templates.tpz`) are installed at `~/.local/share/godot/export_templates/4.7.2.stable.mono/`. For the 0.1.0 release verification, running `scripts/export_release.sh --platform all --version 0.1.0 --output dist --godot <godot-mono> --dotnet <dotnet>` produced all three archives (Linux ~288 MB, Windows ~299 MB, macOS ~352 MB), `Vibecraft-0.1.0-checksums.sha256`, and `release-manifest.json`; `sha256sum -c` passes for all three. The extracted Linux package (`Vibecraft.sh --headless ...`) passes quickstart, `--verify-assets`, `--verify-input`, and showcase replay verification using the packaged `data/` directory. Windows/macOS packages contain the exported executables, `.pck`, and published `Vibecraft.Client.dll` + dependencies; running/signing/notarizing those on native hosts remains a release-owner step (macOS package is unsigned).

## Headless smoke suite

`scripts/headless_smoke.sh` builds the Debug client and runs the Godot headless smoke suite: quickstart, input/settings self-tests, settings screen, campaign mission, 1v3 team preset, 9-slot FFA, generated replay verification, and the data/map validator.

```bash
bash scripts/headless_smoke.sh --godot /path/to/godot-mono
```

## CI matrix

`.github/workflows/ci.yml` provides:

- `build-test`: matrix across `ubuntu-latest`, `windows-latest`, `macos-latest` running restore, full `dotnet test`, data/map golden validation, and Debug + Release Godot C# client builds.
- `bot-verify`: fair 1v1 bot match verify and 400-unit crowd benchmark verify.
- `headless-smoke`: installs Godot 4.7.2 mono, runs `scripts/headless_smoke.sh`, and runs `scripts/test_release_packaging.sh`.
- `export-artifacts`: on `v*` tags or `workflow_dispatch`, waits for `build-test`, `bot-verify`, and `headless-smoke`, installs Godot 4.7.2 mono export templates, runs `scripts/export_release.sh --platform all`, uploads archives/checksums/`release-manifest.json` as workflow artifacts, and on `v*` tags publishes them to a GitHub Release. Manual `workflow_dispatch` exports derive their version from the source `ReplayFormat.GameVersion` as `<version>-dev-<run>`.

`.github/workflows/nightly.yml` provides scheduled nightly builds (03:00 UTC daily, plus manual `workflow_dispatch`):

- runs `dotnet test Vibecraft.sln -c Release`, the data/map golden validator, and `scripts/test_release_packaging.sh`;
- installs Godot 4.7.2 mono and export templates, derives the base version from `ReplayFormat.GameVersion`, and exports packages versioned `<version>-dev-<run>`;
- smoke-tests the packaged Linux build (`--quickstart --advance=20 --verify-saves`);
- uploads Linux/Windows/macOS archives, checksums, and `release-manifest.json` as 14-day workflow artifacts;
- refreshes the rolling `nightly` GitHub prerelease (tag force-moved to the built `main` commit, previous nightly assets replaced).

Signing/notarization for Windows/macOS remains a release-owner step; the exported packages are unsigned.
