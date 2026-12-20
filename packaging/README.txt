Vibecraft @VERSION@ (@PLATFORM@)
=================================

Local PvE real-time strategy prototype built with Godot 4.7.2 (.NET/C#) and a pure .NET deterministic simulation.

Quick start
-----------
Linux:
  ./Vibecraft.sh

Windows:
  Double-click Vibecraft.bat or run Vibecraft.exe.

macOS:
  Double-click Vibecraft.command, or open Vibecraft.app (you may need to allow an unsigned app from Gatekeeper).

Keep the `data/` folder next to the executable (Linux/Windows) or next to Vibecraft.app (macOS). The client locates the data folder relative to the game files.

Auto-update
-----------
Packaged builds check GitHub Releases on launch; nightly/prerelease builds are ignored. When a newer stable version is available, the title screen shows UPDATE AVAILABLE with an UPDATE NOW button. The game downloads the package for this platform, verifies its SHA-256 from release-manifest.json, then restarts and replaces the package files. Keep the whole extracted package folder together and writable; if you run from a read-only location or a development/editor build, the update card opens the GitHub release page instead.

Included modes
--------------
- 1v1, 1v2, custom 1vN team presets (1-8 allied AIs), FFA up to 9 slots.
- 31-mission campaign (7 per race + 3-mission finale) with region triggers, capture/escort/boss objectives, and local progress saving.
- Mid-match save/restore (F5/F9, HUD Save/Load, main-menu LOAD GAME, auto-save; campaign missions included).
- Replays/spectator viewer, hotkey settings/rebinding, control groups, placement previews, command log.
- Experiment sandbox mode.

Controls
--------
LMB select / drag box; double-click selects all owned units of that type.
RMB smart order; HUD Attack/Stop/Hold/Patrol buttons; A attack-move; H hold; P patrol.
Ctrl+1-0 create group; Shift+1-0 add; Alt+1-0 steal; Ctrl+Shift+1-0 remove; 1-0 recall (double-tap centers).
Ctrl+Shift+F1-F8 save camera bookmark; Shift+F1-F8 jump to bookmark.
F8 toggles the Command Log; F5 quick-saves; F9 quick-loads; M returns to setup; Esc cancels.

License
-------
Code: MIT (see LICENSE).
Original art, data, documentation, and lore: CC BY-SA 4.0 (see LICENSE-ASSETS.md and asset-credits.md).
This package contains original procedural audio/art and data only; no third-party ripped game assets.

Links / source
--------------
See the project README and docs/ for design, contribution, and release information.
