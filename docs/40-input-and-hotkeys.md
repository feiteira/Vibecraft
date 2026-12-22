# Input, Hotkeys, and Group Selectors

## Goals

- Every gameplay action can be rebound from a settings screen; nothing gameplay-critical is hardcoded.
- Bindings are stored as **physical key codes + modifiers**, so the same profile works across QWERTY/QWERTZ/AZERTY keyboards. Display labels follow the user's layout.
- Each action supports up to **two bindings** (primary + secondary).
- Control groups, camera hotkeys, subgroup cycling, and selection shortcuts are first-class input actions.
- Profiles are versioned, exportable/importable, and can be duplicated; per-race overrides for command-card actions are planned for Phase 2.
- The bot uses the same command API as human input but never the hotkey layer.

## Binding model

A binding is a canonical string:

```text
[Ctrl+][Shift+][Alt+][Meta+]<KeyCode>
```

Examples: `A`, `Ctrl+1`, `Shift+F1`, `Ctrl+Shift+F1`, `Alt+2`, `Mouse4`, `WheelUp`.

- **Modifier order is canonical**: `Ctrl`, `Shift`, `Alt`, `Meta`.
- **Key codes are physical**: `A`–`Z` are physical letter positions, `0`–`9` are the top-row digits, `F1`–`F12`, plus named keys such as `Backquote`, `Tab`, `Space`, `Enter`, `Escape`, `Backspace`, `ArrowLeft`, `Mouse1`–`Mouse5`, `WheelUp`, `WheelDown`, `Numpad0`–`Numpad9`.
- **Not allowed as primary bindings**: left/right mouse click for movement/camera actions are allowed but warned; OS-reserved chords (`Alt+F4`, `Alt+Tab`, `Meta+Q` on macOS, etc.) are blocked with an explanation.
- **Escape is a safety fallback**: while typing in chat, all gameplay hotkeys are suspended and keystrokes go to the text field. Escape always closes the topmost menu/overlay; `ui.menu` (open menu) is still rebindable.

## Action scopes

| Scope | Conflict group | Examples |
|---|---|---|
| Global | `global` | camera, selection, control groups, basic orders, menu/chat |
| Command card | `card:<race>:<unit>` | abilities, morphs, upgrades shown on a unit's card |
| Per-race override (planned, Phase 2) | inherits `global` + that race's cards | alternate control-group layout for one race |

Command card: 5 columns × 3 rows = 15 slots. Card hotkeys are displayed on the button and triggered before the mouse click. The built-in **Classic** profile uses explicit action hotkeys (RTS-style letters) for basic orders; a generated **Grid** profile maps slots to `Q W E R T / A S D F G / Z X C V B` and is a UI/edit-time transform, not a separate hardcoded system.

Conflict detection runs per conflict group. Two actions in `global` cannot share the same binding. Abilities on different unit cards may share a key because they are never on screen together; two abilities on the same card may not. The validator reports: unknown action IDs, unparsable bindings, conflicts, reserved chords, and missing required actions.

## Built-in Classic profile defaults

### Camera

| Action | Default |
|---|---|
| Pan left / down / up / right | ArrowLeft / ArrowDown / ArrowUp / ArrowRight |
| Zoom in / out | WheelUp / WheelDown |
| Center on selection | Space |
| Cycle town halls | Backspace |
| Cycle town halls (reverse) | Shift+Backspace |
| Save camera location 1–8 | Ctrl+Shift+F1 … Ctrl+Shift+F8 |
| Jump to camera location 1–8 | Shift+F1 … Shift+F8 |

### Selection

| Action / gesture | Default |
|---|---|
| Select single | Left click |
| Add/toggle to selection | Shift + Left click |
| Select all of same type on screen | Ctrl + Left click |
| Select all of same type (double-click) | Double Left click |
| Drag-select | Left drag |
| Add drag-select | Shift + Left drag |
| Select idle worker (next / cycle) | F1 |
| Select all army | F2 |
| Next subgroup | Tab |
| Previous subgroup | Shift+Tab |
| Clear selection | Click empty ground / Escape when no menu is open |

Subgroups are ordered by unit-type priority then unit ID; Tab cycles the active subgroup so orders can be issued to one type inside a mixed control group. Ctrl + Left click on an owned building selects every owned building of that type currently on screen; the clicked building remains the primary HUD/command-card target.

### Control groups (10 groups, 1–0)

| Action | Default |
|---|---|
| Recall group N | `N` (tap selects; double-tap within 300 ms also centers camera) |
| Create/replace group N from selection | Ctrl + `N` |
| Add selection to group N | Shift + `N` |
| Steal selection into group N (remove from all other groups) | Alt + `N` |
| Remove selection from group N | Ctrl+Shift + `N` |

Rules:

- Groups persist by unit ID. Dead/removed units are pruned lazily on recall and eagerly on the simulation's death event.
- Creating/replacing a group with an empty selection is a no-op; use Remove (Ctrl+Shift+N) to take units out of a group.
- Adding an already-present unit is a no-op; stealing removes it from every other group before adding.
- Recalling an empty group does nothing and plays a short "empty group" click; it never clears the current selection.
- Clicking a group in the HUD selects it; Ctrl-click replaces, Shift-click adds, Alt-click steals, matching the hotkey semantics.
- Morph/transform keeps the unit ID and therefore stays in its groups. Splitting a unit (for example Unwritten Duality losing its Echo) never changes the parent unit's ID.
- Double-tap timing is a client preference (default 300 ms).

### Orders

| Action | Default |
|---|---|
| Smart command (move/attack/harvest/repair as applicable) | Right click |
| Move | M |
| Attack-Move | A |
| Stop | S |
| Hold Position | H |
| Patrol | P |
| Queue modifier (append waypoint/order) | Shift (held) |
| Force attack (attack own/neutral target) | Ctrl + Right click |

### UI

| Action | Default |
|---|---|
| Open menu | Escape |
| Open chat | Enter |
| Quick save / quick load (battle) | F5 / F9 (fixed shortcuts; F5 also writes `user://saves/quicksave.vcsave`) |
| Score screen (hold) | Ctrl+Shift+Tab (reserved for later; not bound in POC) |

## Profile storage and editing

- Built-in profile: `/data/input/hotkey_profiles/classic.json` (read-only).
- User profiles live in the OS user-data directory via Godot's `user://` path (`hotkeys.json`), and can be exported/imported as JSON.
- Profile JSON shape:

```json
{
  "schemaVersion": 1,
  "id": "classic",
  "name": "Classic",
  "bindings": {
    "order.attack_move": ["A"],
    "group.create_1": ["Ctrl+1"],
    "camera.save_1": ["Ctrl+Shift+F1"]
  }
}
```

- Actions and their conflict groups are defined in `/data/input/hotkey_actions.json`.
- Editing UI (Godot client, Phase 2): searchable action list grouped by category, click-to-rebind, second-binding slot, conflict list with jump-to-action, "Reset to Classic", "Duplicate profile", "Import/Export", and per-race override tab.
- Rebinding captures the next raw input; pressing Escape cancels capture. Binding a reserved chord is refused with an inline explanation.
- Profiles are validated on load and save. Invalid bindings are dropped with a warning; conflicts are shown but the profile still loads with the conflicting actions flagged so the user can fix them.

## POC implementation status

In `/sim/Vibecraft.Sim/Input`:

- hotkey action catalog loader and profile loader/saver
- binding parser/formatter, conflict validator, action resolver
- control group state manager (create/add/remove/steal/recall/prune) over a selection snapshot

The Godot settings screen, mouse gesture handling, double-tap camera logic, command-card binding generation, and per-race overrides arrive with the Phase 2 client. The global default profile, conflict rules, and control-group semantics above are already covered by tests.
