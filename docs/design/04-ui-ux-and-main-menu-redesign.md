# Vol. 4 — UI / UX, Main Menu & Battle HUD Overhaul Plan

> **Lead Owner:** Lead UI / UX Designer
> **Problem Statement:** Today, Vibecraft opens directly onto a flat dark-grey immediate-mode debug form (`Main.cs.DrawMenu()`) drawn with `DrawRect()` and Godot's fallback font. In-game, a cramped `220px` left sidebar forces text-only selection (`"6x Artisan"`), no portraits, text-only buttons, and 10 lines of permanent raw keybind text.
> **Goal:** Deliver a modern, atmospheric, SC2-grade RTS interface — memorable from the very first frame of the Title/Main Menu, tactile in the Skirmish & Campaign hubs, and razor-fast in battle with **large Selection Portraits (units, buildings, add-ons, resources, enemies)**, a **3×4 Icon Command Card**, and **4 Faction HUD Skins**.

---

## 1. Visual Design System (Typography, Palette, Framing & Motion)

### 1.1 Custom Typography (Kill `ThemeDB.FallbackFont` Immediately!)
Bundle two clean open-license (`SIL OFL 1.1`, CC BY-SA compatible, tracked in `docs/asset-credits.md`) fonts in `data/assets/fonts/`:
* **Display / Headers / Faction Titles:** **Cinzel** (or **Cormorant Garamond SemiBold** / **Marcellus**) — evokes mythic astronomical elegance of the Hearthline, Long Garden, and dying star.
* **UI Body / Stats / Tooltips / Numbers:** **Plus Jakarta Sans** or **Inter** (with tabular lining numerals `tnum` enabled so ticking clocks, Loam/Lumen counters, and HP bars NEVER jitter horizontally!).
* **Hotkey Badges / Technical Telemetry:** **JetBrains Mono Medium** (crisp `10–11px` keycap badges in corners of command buttons).

### 1.2 Global Surface & Accent System
* **Universal Hearthline Shell (Menus / Neutral Overlays):**
  * Deep Obsidian-Starlight Canvas: `#0A0F16` (never pure `#000000`)
  * Smoked Translucent Glass Panels: `rgba(14, 21, 31, 0.86)` with subtle `1px` top-edge champagne-gold highlight (`rgba(229, 185, 92, 0.35)`) and chamfered `8px` corners (using clean Godot `StyleBoxTexture` 9-slice frames!).
  * Warm Precursor Gold Primary CTA: `#E6B85C` -> hover `#F7D68A` (glowing edge sweep on hover + subtle `ui_open`/`click` SFX).
  * Semantic Colors: Loam Jade `#9AD47A`, Lumen Starlight `#FFE28A`, Supply Ivory `#EAECEF`, Danger Coral `#FF7B6E`, Allied Teal `#5AD2E6`.
* **Accessibility Preserved:** All `75%–150%` UI scaling (`user://accessibility.json`) and **High Contrast Mode** remain first-class — High Contrast swaps translucent glass panels to solid `98%` opaque dark obsidian with `2px` high-luminance borders automatically via a swapped Godot `Theme` resource!

---

## 2. Main Menu Redesign ("From 1980s BIOS Form to Iconic RTS Title Screen")

### 2.1 Architecture Change: Split **Title / Main Menu** from **Skirmish Setup**!
Currently, booting Vibecraft dumps the player directly into a cramped Skirmish form (`Mode`, `FFA AIs`, `Your race`, `First AI race`, `Map`, `Match Setup` box). **A real RTS gives the player a breathtaking breathing Title Screen first**, where every mode is one effortless click away!

### 2.2 Main Menu Layout (`1280×720` Virtual Canvas — Scales Cleanly to 16:9 / Ultrawide)

```text
+-----------------------------------------------------------------------------------+
| [LAYERED ANIMATED HEARTHLINE BACKDROP — FULL BLEED 1280x720]                      |
|   * Warm dying star "Hearth" glowing right-of-center with slow parallax corona    |
|   * Rotating delicate golden-bronze orbital ring of the Nine Worlds               |
|   * Subtle drifting starlight motes & faint faction silhouette vista at horizon   |
|                                                                                   |
|   +------------------------------------+                                          |
|   |  V I B E C R A F T                 |            [Animated Focal Vista:        |
|   |  T H E   H E A R T H L I N E       |             Dynamic Hero Key Art         |
|   |  ────────────────────────────      |             reflecting hovered/last      |
|   |                                    |             played race — or the         |
|   |  [ ▶  CAMPAIGN              ]      |             Long Garden Ring around      |
|   |      Continue: Act I — 02/31       |             the dying star Hearth!]      |
|   |                                    |                                          |
|   |  [ ⚔  SKIRMISH              ]      |                                          |
|   |      1v1 · 1vN · FFA · Sandbox     |                                          |
|   |                                    |                                          |
|   |  [ 🎞  REPLAYS               ]      |                                          |
|   |                                    |                                          |
|   |  [ 📖  CODEX & TUTORIAL      ]      |        [Quick Faction Preview Strip]    |
|   |                                    |        [Earthans][Choir][Rorgh][Unwr.]   |
|   |  [ ⚙  SETTINGS & HOTKEYS    ]      |        Clicking swaps background key     |
|   |                                    |        art & plays subtle race chord!    |
|   |  [ ✕  QUIT                  ]      |                                          |
|   +------------------------------------+                                          |
|                                                                                   |
|  v0.x Local PvE Build  ·  4 Races · 31 Missions                    [🎧 Audio On]  |
+-----------------------------------------------------------------------------------+
```

### 2.3 Main Menu Visual Assets (Generated via OpenRouter + Layered in Godot!)
Generate **5 cohesive `16:9` panoramic key-art backdrops** (`1920×1080`) in `art_source/ui/main_menu/`:
1. `bg_hearthline_default.png` — The glowing dying golden star **Hearth** framed by the ancient bronze precursor orbital ring of the Long Garden over a misty jade-and-water valley; left third intentionally dark/quiet negative space so the title & navigation rail remain ultra-legible!
2. `bg_earthans.png` — Sweeping porcelain-and-vermilion Dragon Junk fleet & terraced pagoda sky-docks floating above golden lantern clouds.
3. `bg_choir.png` — Towering bioluminescent Hearthroot cathedral-forest with a Skyherd gliding over turquoise shallows and a Mammoth herd below.
4. `bg_rorgh.png` — Floating bone-white porcelain Reliquary spires and golden Procession rings suspended above mirrored obsidian water under warm cathedral starlight.
5. `bg_unwritten.png` — Half-drawn soaring ivory Cathedral emerging out of glowing cyan architectural blueprint lines and floating vermilion proof-marks at the edge of the starry Margin.

**Godot Motion Polish (Zero Heavy GPU Cost):**
- Subtle slow mouse-parallax drift (`±12px`) between background art, a lightweight Godot `GPUParticles2D` layer of drifting golden starlight/pollen motes, and a crisp rotating SVG/PNG bronze astrolabe ring slowly turning behind the Hearth star!
- Clicking or hovering the 4 small **Faction Medallion Tabs** at bottom-right smoothly crossfades the backdrop (`0.5s` ease) and previews that race's ambient theme (`ambient_hearthline`, `ambient_ember`, `ambient_margin`)!
- Clean custom **VIBECRAFT** wordmark logo (embossed champagne gold with subtle carved astrolabe divider line) replacing plain white Arial text.

---

## 3. Skirmish Setup Lobby Redesign (`SkirmishLobby.tscn`)

Clicking **SKIRMISH** opens a sleek, modern 3-column tactical lobby — retaining **every single feature** already supported by `Main.cs` (`1v1`, `1v2`, `1vN` 1–8 allied AIs, `FFA` up to 9 slots, `AI vs AI` spectator, `Experiment` sandbox, race selection, map selection, AI difficulty):

```text
+-----------------------------------------------------------------------------------+
|  ← MAIN MENU    SKIRMISH LOBBY     [1v1] [1v2] [1vN] [FFA] [EXPERIMENT SANDBOX]   |
+-----------------------------------+-------------------------+---------------------+
|  1. CHOOSE YOUR FACTION           |  2. ROSTER & SLOTS      |  3. BATTLEFIELD     |
|  +-------------+ +-------------+  |  [● You]  Earthans  T0  |  +---------------+  |
|  | [Key Art]   | | [Key Art]   |  |  [● AI 1] Choir     T1  |  |  RENDERED     |  |
|  | EARTHANS    | | CHOIR       |  |    Difficulty: [Normal] |  |  MINIMAP      |  |
|  | Memory      | | Succession  |  |  [+ Add Allied/FFA AI]  |  |  PREVIEW      |  |
|  +-------------+ +-------------+  |  (Scrollable up to 9    |  |  (start pins, |  |
|  +-------------+ +-------------+  |   clean player cards    |  |  water/bridges|  |
|  | [Key Art]   | | [Key Art]   |  |   with race emblem,     |  |  & nodes!)    |  |
|  | RORGH       | | UNWRITTEN   |  |   color swatch & team)  |  +---------------+  |
|  | Communion   | | Possibility |  |                         |  Hearthline Crossing|
|  +-------------+ +-------------+  |  AI Difficulty Preset:  |  40x24 · 2 Slots    |
|                                   |  [Easy] [Normal] [Hard] |  6 Maps Selector v  |
|  [Selected Faction Lore &         |                         |  Water: Shallow+Deep|
|   Signature Mechanics Summary]    |                         |                     |
|                                   |                         | [ ⚔ LAUNCH MATCH ]  |
+-----------------------------------+-------------------------+---------------------+
```

**Why this destroys the old menu:**
- **Visual Faction Cards** with crisp OpenRouter faction emblem & art thumbnail + 2-line signature summary (*Standards & Edicts*, *Living Canopy & Succession*, *Lattice & Procession*, *Duality & Debt*).
- **Live Minimap Preview** of the selected scenario (`Hearthline Crossing`, `Twin Rivers`, `Drowned Terrace`, `Highland Canal`, `Glass Flats`, `Ember Basin`, `Fourfold Verge`, `Ninefold Basin`) showing start slots, rivers, bridges, plateaus, and Loam/Hearthwell clusters before launch!
- **Per-Slot AI Race & Team Cards** cleanly supporting up to 9 slots with player color swatches and zero overlapping text.

---

## 4. Campaign Hub Redesign (`CampaignHub.tscn` — The Hearthline Star-Map)

Vibecraft already has an astonishing **31-mission branching campaign** across 4 perspectives + the 3-mission Fifth Register finale (`data/campaign/poc_campaign.json`). Today it's hidden in a flat list box!

### New Experience: **Interactive Four-Register Mission Arc**
* **Top Navigation Strip:** 5 styled Faction Crest Tabs (**Earthans — Memory**, **Choir — Succession**, **Rorgh — Communion**, **Unwritten — Possibility**, **The Fifth Register — Finale**) with per-race progress bar (`e.g. 4/7`).
* **Left/Center Pane — Visual Branching Mission Node Graph:** Instead of a raw button stack, missions `01 -> 02 -> 03 -> 04 -> (05a / 05b branch!) -> 06` display as glowing connected **constellation nodes** overlaid on a stylized Hearthline star-chart backdrop! Completed nodes shine gold, available nodes pulse, locked nodes appear dimmed with dotted paths, and completed branch outcomes display a crisp emblem badge.
* **Right Pane — Character Briefing Dossier:**
  * Displays the **specific named character's `256×256` portrait** (`Wen Sora`, `Han Rui`, `Sable-of-Nine-Flights`, `Mother Thistle`, `the First Voice`, `Quill`, `the Curator`, etc.) framed in faction ornate chrome!
  * Clean Mission Title, Biome Map Preview badge, Primary & Bonus Objective cards (with visual `[★]` icons), Starting Force mini-icons, and a prominent **[ DEPLOY TO MISSION ]** CTA button.
* **In-Battle Campaign Dialogue Overlay:** Replaces plain text subtitles with a sleek bottom-top/upper-left **Transmission Card** featuring the speaker's `128×128` framed portrait, subtle glowing radio/choral/drafting scanlines matching their faction, crisp readable typography, and speaker title!

---

## 5. In-Game Battle HUD Redesign (`BattleHud.tscn`) — Classic Bottom-Bar RTS Ergonomics + Live Selection Portraits!

### 5.1 Why We Must Kill the 220px Left Sidebar
Right now (`WorldView3D.WorldMapOrigin = new(220f, 70f)`), the 3D battlefield is squeezed into a box offset from the left and top, while a cramped left panel jams resources, pause buttons, build buttons, text-only selection, AND 10 lines of keybinds on top of each other.

**New Layout: Full-Screen Edge-to-Edge 3D Battlefield (`1280×720` viewport!) with Floating Anchored Top Pill & Classic StarCraft II-Style Bottom Command Console!**

```text
+-----------------------------------------------------------------------------------+
| [☰ Menu] [⏸][1x][2x] [04:12]    [Campaign Obj / Collapsible]    [🌿 420] [✦ 115] [👥 28/46] |
|                                                                 [Race Signature Pill*]      |
|                                                                                             |
|                                                                                             |
|                             FULL-BLEED 3D BATTLEFIELD                                       |
|                             (100% viewport width & height —                                 |
|                              maximum tactical visibility!)                                  |
|                                                                                             |
|                                                         [F8 Log (collapsible toast)]        |
+------------------+-----------------------------------------------------+--------------------+
|                  |  +----------+  +---------------------------------+  | [Q]  [W]  [E]  [R] |
|    TACTICAL      |  |          |  |  BANNER GUARD      (Earthans)   |  | [A]  [S]  [D]  [F] |
|    MINIMAP       |  |  256x256 |  |  HP 180/180  [████████████]     |  | [Z]  [X]  [C]  [V] |
|   (210 x 165)    |  | SELECTION|  |  Arm: 1 | Dmg: 14 | Terrestrial |  |                    |
|                  |  | PORTRAIT |  |  Tags: Armored, Biological      |  |   3x4 ICON         |
|  [Ping][Alert]   |  |  FRAME   |  |  [Rallying Cry] [Water Trait]   |  |   COMMAND CARD     |
|  [F1:2][F2:14]   |  +----------+  +---------------------------------+  |  (64px icons +     |
|                  |  [Multi-select wireframe/portrait grid OR Queue]    |   hotkey badges +  |
+------------------+-----------------------------------------------------+--------------------+
  BOTTOM-LEFT (228px)                BOTTOM-CENTER (590px)                  BOTTOM-RIGHT (296px)
```
*(Note: The `10 lines of raw keybinds` disappear from permanent screen clutter and move into a clean `[?]` quick-reference hotkey drawer toggleable with `F10`/`H` or via the Tutorial screen!)*

### 5.2 Top-Right Resource & Race-Signature Bar (Always Clear, Never Crowded)
* **Row 1 (Shared Economy — Always Present):**
  * **Loam** (`loam_icon.png` jade leaf/soil emblem + bold tabular number `#9AD47A`)
  * **Lumen** (`lumen_icon.png` golden starlight emblem + bold tabular number `#FFE28A`)
  * **Supply** (`supply_icon.png` + `Used/Cap` — pulses warm coral when supply-blocked!)
* **Row 2 (Race-Signature Micro-Telemetry Pill — Context-Aware per Race):**
  * **Earthans:** Active **Great Edict Badge** (`Mountain` / `River` / `Hearth` icon + switch cooldown ring) + `Call the Banners` ready indicator.
  * **Choir:** **Biomass** count + **Seed Charges** (`3/4` pips) + Active/Transitioning **Succession Biome Pill** (`Bloom` / `Mire` / `Ember` with progress fill!).
  * **Rorgh:** **Testimony Counters** (`E / C / U` mini race badges) + Glowing Unlocked **Perspective Medallions**!
  * **Unwritten:** **Insight** count (cyan eye icon) + **Advance Debt Bar** (shows `Loam/Lumen` owed + live countdown timer bar pulsing vermilion if Correction approaches!).

### 5.3 Bottom-Center: The Selection Inspector & Portrait Stage (Hero Feature!)

Every single selectable thing in Vibecraft displays a rich, framed **Selection Portrait (`132×132` displayed from `256×256` crisp PNG)** inside a faction-styled diegetic portrait bezel:

| What the Player Selects | Portrait Displayed | Inspector Panel Contents |
|---|---|---|
| **1 Own Unit** | `portraits/units/<race>_<slug>.png` (e.g., `earthans_banner_guard.png`) + subtle faction ambient border glow + active status badges | Unit Name, HP/Shield segmented bar, Armor/Attack/Range icons, Movement & Water Trait pill, Active Status Effect icons (`Rallying Cry`, `Oathmarked`, `Welcomed`, `Observed`, `Reading B: Margin`, `EMP Jammed`), Transport Cargo slots (if `Sky Lantern`/`Skyherd`/`Shepherd`/`Skyfold`!). |
| **Multiple Own Units** | Portrait of the **focused/primary subgroup unit** (`Tab` cycles subgroup!) | Clean **2×8 / 3×8 Multi-Unit Selection Grid** showing each selected unit's `44×44` icon + mini HP/Shield bar beneath it! Clicking an icon focuses that unit; Shift-click removes; Ctrl-click selects all of type. |
| **1 Own Building** | `portraits/buildings/<race>_<slug>.png` (e.g., `earthans_chancery.png`) | Building Name, HP/Shield bar, Construction/Relocation progress bar, Attached Add-on portrait badge (`Drill Yard`, `Molt Chamber`, etc.), **Visual Training & Research Queue Strip** (up to 5 clickable `42×42` icons with live progress bar — click any queued icon to cancel!). |
| **Resource Node** | `portraits/resources/loam_bed.png` or `hearthwell.png` (swaps to `_depleted.png` at `0`!) | Node Name (`Loam Bed` / `Hearthwell` + subtle faction flavor subtitle like *"Hearthclay"* / *"Sun-sap"*), Remaining/Initial bar, Hearthtap status (`Opened by Lantern Kiln` or `Needs Hearthtap`). |
| **Neutral Map Object** | `portraits/resources/watchtower.png` or `destructible_rocks.png` | Controller Team / Contest progress bar (Watchtower) or Structural HP bar + `"Right-click to clear"` hint (Destructible Rocks). |
| **Visible Enemy Unit or Building** | That enemy's exact unit/building portrait framed in a **crimson-coral hostile scanner bezel**! | Enemy Name, Owner Race & Player Color badge, HP/Shield bar, Armor/Tags, Status Effects (e.g., `Welcomed`, `Observed`, `Oathmarked`), Role summary. |
| **Unwritten Echo (Own)** | Unit's portrait with a subtle **cyan wireframe scanline tint** + `[ECHO]` pill badge | Clearly tells the owner whether they selected the Actual or Echo, with Transpose/Consolidate cooldown state. |

### 5.4 Bottom-Right: 3×4 Icon Command Card (SC2 Ergonomics)
Replaces the scrolling stack of plain blue text bars with a clean, muscle-memory **`4 columns × 3 rows` (`58×58` buttons)** Command Card:
* **Row 1 (Basic Orders — when units selected):** `[Move]` `[Stop]` `[Hold]` `[Patrol]` / `[Attack-Move]`
* **Row 2 (Race & Build Actions):** Worker `[Build Core]` / `[Build Tech]` sub-cards, or Building `[Train Unit]` / `[Attach Add-on]` icons with Loam/Lumen mini-cost pills!
* **Row 3 (Active Abilities, Upgrades & Signature Powers):** `[Rallying Cry]`, `[Brace]`, `[Lantern Mend]`, `[Mire Cloak]`, `[Forward Procession]`, `[Transpose]`, `[Consolidate]`, `[Swap Reading]`, `[Advance]`, `[Revision]`, `[Call the Banners]`!
* **Button Anatomy:**
  * Crisp `48×48` painted icon (`data/assets/icons/...`)
  * Top-left **Hotkey Keycap Badge** (dynamically pulled from `HotkeyResolver` so custom keybinds show automatically!)
  * Bottom **Radial or Vertical Cooldown Sweep** + numeric seconds remaining when on cooldown
  * Desaturated tint + lock badge when prerequisite building/add-on or Loam/Lumen/Insight is missing
  * **Rich Anchored Hover Tooltip** floating cleanly *above* the Command Card (never clipped off-screen!) showing Icon, Name, Loam/Lumen/Supply/Time cost pills, Damage/Armor/Water Trait stats, and concise ability description.

### 5.5 Four Diegetic Faction HUD Skins (`art_source/ui/hud_skins/`)
When you play as a race (or switch perspective in Replay Spectator!), the bottom console's 9-slice border frame, portrait bezel, and accent trim seamlessly transform into that faction's signature craft:
1. **Earthans HUD Skin:** Dark lacquered timber & slate background (`#141A22`), chamfered porcelain-ivory inner trim, vermilion corner seals, brushed gold filigree dividers, warm amber corner lantern pins.
2. **Choir HUD Skin:** Deep mossy heartwood frame (`#121C16`), organic curved bark-and-vine borders, small glowing bioluminescent emerald mycelium corner buds (subtly tinting gold/violet/orange during Bloom/Mire/Ember Succession!).
3. **Rorgh HUD Skin:** Smoked obsidian-glass translucent console (`#10121B`) cradled in clean white bone-porcelain bevels, delicate burnished gold liturgical arch framing around the Portrait window, faint choral filigree corners.
4. **Unwritten HUD Skin:** Deep slate drafting-board backdrop (`#0E1520`) framed by razor-crisp **glowing cyan blueprint hairlines**, ivory corner index tabs, ruler hash-ticks along the minimap edge, and **vermilion `[ ]` proofreader brackets** around the Selection Portrait!

---

## 6. Clean Engineering Migration Plan (`Main.cs` -> Modular Godot `Control` UI)

Currently `Main.cs` is `10,059` lines because simulation orchestration, camera/input, and immediate-mode `_Draw()` UI all live in one file. Our UI/UX Designer and Technical Art Director recommend a **surgical, zero-regression 4-step migration** (never touching `/sim`!):

1. **Preserve `Main.cs` as the Controller / State Orchestrator** (keeping every CLI flag `--replays`, `--tutorial`, `--verify-assets`, `--verify-input`, `--verify-settings`, `--1vN`, `--campaign-mission`, `--ui-scale`, `--high-contrast` working seamlessly!).
2. **Build Clean Godot `.tscn` + C# UI Views** under `client/Vibecraft.Client/UI/`:
   - `Themes/HearthlineTheme.tres` (+ `HighContrastTheme.tres` + 4 Faction HUD `StyleBoxTexture` packs)
   - `MainMenuView.tscn` + `MainMenuView.cs`
   - `SkirmishLobbyView.tscn` + `SkirmishLobbyView.cs`
   - `CampaignHubView.tscn` + `CampaignHubView.cs`
   - `BattleHudView.tscn` + `BattleHudView.cs` (containing `TopResourceBar`, `MinimapPanel`, `SelectionPortraitPanel`, `CommandCardGrid`, `CampaignDialogueBanner`, `CommandLogDrawer`, `GameOverModal`)
   - `ReplayHudView.tscn`, `SettingsView.tscn`, `TutorialView.tscn`
3. **Expand `WorldView3D` Viewport to Full-Screen (`1280×720`):**
   - Change `WorldView3D.WorldMapOrigin` from `(220, 70)` to `(0, 0)` and `WorldMapSize` from `(1040, 624)` to `(1280, 720)` (dynamically synced to viewport size!).
   - Set `MouseFilter = Control.MouseFilterEnum.Stop` on bottom HUD panels and `Ignore` on transparent map space so unit box-selection, camera edge-panning, and minimap clicks never conflict!
4. **Wire Live Portrait & Icon Loading in `AssetCatalogClient.cs`:**
   - Extend `LoadPortraitManifest()` to index `portraits/units/*`, `portraits/buildings/*`, `portraits/addons/*`, `portraits/resources/*`, `portraits/characters/*`, and `icons/*` with automatic caching (`Dictionary<string, Texture2D>`) and graceful fallback to race medallion or vector placeholder if an asset hasn't been baked yet.
   - Update `--verify-assets` self-test to assert every baked portrait and icon loads cleanly with zero errors!
