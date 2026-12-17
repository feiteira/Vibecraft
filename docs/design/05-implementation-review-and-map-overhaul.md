# Vol. 5 — Implementation Review, Cleanup Report & Map Design / 3D Visualization Overhaul

> **Document Type:** Post-Implementation Audit, Cleanup Summary & Next-Phase Technical/Design Recommendations
> **Reviewed Commit/Workspace State:** Post-Phase 0–4 Visual Overhaul (`data/assets/manifest.json` schema v2, 317 passing tests, `Main.cs` + `UI/` + `WorldView3D.cs` + `WorldShaders.cs`)
> **Primary Deep-Dive Focus:** Permanently eliminating the 1990s flat square-tile look via continuous heightfield terrain, organic shorelines, multi-tier elevation, environmental dressing, and upgraded RTS map design.

---

## 1. Honest Implementation Scorecard ("What Landed vs. What Was 'Kind Of' Done")

The jump from the original programmer prototype is real — especially the **Title Screen key art**, **selection portraits**, **bottom-bar Battle HUD**, and **OpenRouter generation pipeline**. However, auditing the live screenshots (`docs/images/vibecraft-*.png`), `art_source/`, `UI/*.cs`, `WorldView3D.cs`, and `WorldShaders.cs` reveals several critical gaps, bugs, and shortcuts.

| Area | Claimed Status | Real Verdict | Evidence & Key Findings |
|---|---|---|---|
| **OpenRouter Pipeline & `art_source/`** | Complete | **Strong (85%)** | `tools/art_gen.py` + `tools/bake_assets.py` + `DataValidator` v2 work cleanly and baked **249 approved assets for $14.55** logged spend (hit $20 key cap). **Gap:** `--candidates 1` auto-style approval let quality flaws slip through, and only **4 of 88** entities got turnaround sheets. |
| **Title / Lobby / Campaign Hub / Battle HUD** | Complete | **Good foundation, rough finish (70%)** | Huge leap over the 1980s BIOS menu, **but 6 concrete UI bugs/polish flaws** ship right now (overlapping campaign graph nodes, broken `PREV MAP`, broken hover-revert, cramped body font kerning, text-only faction cards, blocky Atari lobby minimap, empty multi-select space, Command Log open by default). |
| **World, Map & Terrain (Phase 2)** | Complete | **Surface-level (40%)** | Biome palettes, soft fog, and water shader are nice steps, **but `WorldView3D.BuildTerrain()` still emits disconnected `1×1` flat square quads** with flat `Vector3.Up` normals on vertical cliffs, hard `if/else` tile jumps, flat straight canal rivers, floating cardboard map borders, and **7/8 skirmish + 31/31 campaign maps have zero elevation (`elev=False`)**! |
| **3D Models & Animation (Phase 3)** | All 46 units authored | **Roster complete (48/80 GLB)** | Blender 4.0.2 shared kit + per-race 1024² textured atlases authored, previewed, validated and baked **all 46 roster units as `.glb`** (1,676–4,612 tris, 5k unit budget, required hooks/materials/five clips/embedded fallback), including reworked `earthans.banner_guard` (4,612) and new `earthans.artisan` (4,288); pilot non-units `earthans.chancery` (2,196) and `loam_bed` (1,140) also baked. 48 GLBs total; remaining 32 non-unit models use procedural `.gltf`. Reviewed unit scales + manifest bounds drive ground-projected selection rings and head-top life bars for units, buildings, destructibles, standards, nodes and target hints. |
| **Repo & Code Hygiene** | — | **Bloated before cleanup** | **~487 MB** of stale `0.1.0-poc` archives (`dist/`) + duplicate staging PNGs (`art_source/_staging/`), **1,023 lines** of dead legacy immediate-mode UI/2D code left orphaned inside `Main.cs`, 195 empty unused `refs/`/`textures/` folders, obsolete screenshots, and a redundant migration script. *(Cleaned up — see Section 2!)* |

---

## 2. Cleanup Performed (Verified Green)

The following dead files, build leftovers, duplicate assets, and orphaned code were removed immediately (zero gameplay/data regressions):

1. **Reclaimed ~487 MB of dead/duplicate artifacts:**
   - Emptied stale pre-overhaul release archives from `dist/` (**267 MB** — old `0.1.0-poc` `.tar.gz`/`.zip` builds from before the overhaul).
   - Removed duplicate 1-candidate staging PNG folders (`art_source/_staging/{ability_icon,anchor,character,icon,keyart,portrait,turnaround,upgrade_icon}`), stale `review.html`, and `models_cache.json` (**218 MB** reclaimed; preserved `cost_log.jsonl`, `spend_summary.json`, and `.gitignore` = `200 KB`).
   - Deleted obsolete/duplicate screenshots: `docs/images/vibecraft-demo-2d.png` (unreferenced Dec 16 2D screenshot) and `docs/images/vibecraft-menu.png` (`981 KB` duplicate of `vibecraft-title.png`).
   - Deleted superseded example stub folders `docs/design/templates/example_*` (real live folders now exist in `art_source/`), `art_source/scaffold_summary.json`, `tools/__pycache__/`, and **195 empty unused** `refs/` & `textures/` directories across `art_source/` (and updated `tools/art_source_init.py` so they aren't recreated).
   - Deleted redundant one-off script `tools/upgrade_gltf_animations.py` (already integrated directly into `tools/generate_original_assets.py` via `tools/gltf_animations.py`) and updated all doc references (`README.md`, `docs/asset-credits.md`, `docs/MASTER_PLAN.md`, `docs/design/00-DESIGN-OVERHAUL-PLAN.md`, `docs/design/templates/README.md`).
   - Refreshed the 4 showcase replays in `data/replays/*.vcreplay` (verified `verified=True` in `Release` via `Vibecraft.Ai.Runner --play-replay --verify`; note: `scripts/headless_smoke.sh` builds `Vibecraft.Client` in `Debug` while showcase replays are recorded in `Release`, causing a pre-existing Debug-vs-Release floating-point drift at tick 700 on `choir-vs-rorgh.vcreplay` when played back in Debug).
2. **Pruned 1,023 lines of dead legacy code from `client/Vibecraft.Client/Main.cs` (`11,647 -> 10,624` lines):**
   - Removed completely unreachable immediate-mode menu/campaign/HUD methods (`BuildMenuButtons`, `DrawMenu`, `BuildCampaignButtons`, `CampaignRaceAccent`, `DrawCampaignBackdrop`, `DrawCampaignMenu`, `DrawSelectionInfo`, `DrawSelectionPortrait`) and the dead 2D prototype world renderer (`DrawTerrain`, `DrawResourceNodes`, `DrawBuildings`, `DrawBuildingShape`, `DrawUnits`, `DrawFog`).
3. **Verification after cleanup:**
   - `Vibecraft.Client.csproj` Release build: **0 warnings, 0 errors**.
   - `Vibecraft.DataValidator` vs. `golden_snapshot.json`: **0 errors, 0 warnings**.
   - `dotnet test` (Sim + AI): **317/317 passing** (256 Sim + 61 AI).
   - `python3 tools/art_gen.py status`: intact (`188 entities, 249 approved, $14.5521 logged`).
   - `./smoke.sh --skip-build`: headless Godot client smoke suite passes cleanly.

---

## 3. Concrete Bugs & Art/UI Polish Fixes (Sprint A — High Impact, 1–2 Days)

Before diving into the Map Overhaul (Section 4), fixing these concrete defects found in the audit will immediately elevate polish across every screen:

### 3.1 Six Live UI / Rendering Bugs to Fix
1. **Campaign Hub Overlapping Nodes (`UI/CampaignHubView.cs` L164–167, L223):**
   - *Cause:* Nodes sit at `col * 88f` (`78px` target width), but `HearthlineUi.Button` doesn't set `ClipText = true` or `AutowrapMode`, so Godot stretches buttons horizontally to ~115px, causing `01`, `02`, `03`, and `04` to collide visually.
   - *Fix:* Increase `graphHost` node layout spacing (or stagger rows vertically slightly in a gentle constellation arc across the 530px canvas), enable `ClipText = true` + `TextOverrunBehavior = TrimEllipsis`, and put the clean `01`–`06` badge inside a circular/hexagonal star-node with the mission name neatly centered *below* the node!
2. **Skirmish Lobby `◀ PREV MAP` Goes Forward (`UI/SkirmishLobbyView.cs` L342 & L345):**
   - *Cause:* Both `prevMap` and `nextMap` invoke the exact same `_onCycleMap?.Invoke()` delegate.
   - *Fix:* Change delegate to `Action<int> onCycleMap` passing `-1` for Prev and `+1` for Next.
3. **Main Menu Hover Permanently Overwrites Selected Faction (`UI/MainMenuView.cs` L87, L198–210):**
   - *Cause:* `MouseEntered` calls `ShowFaction(fid)` which mutates `_selectedFaction = fid`, so `MouseExited` can never revert to the previously selected vista.
   - *Fix:* Split `_selectedFaction` (committed on click) from `PreviewFaction(string id)` (temporary hover swap only).
4. **Cramped Word Spacing in `PlusJakartaSans.ttf` (`UI/HearthlineUi.cs` L75–92):**
   - *Cause:* `"Amythic"`, `"oneAI"`, `"distresscall"` appear squished because `PlusJakartaSans.ttf` is a variable TTF loaded raw via `FontFile.LoadDynamicFont()` without disabling fractional/hinting mismatch or using static Regular/SemiBold weights.
   - *Fix:* Swap to static `PlusJakartaSans-Regular.ttf` / `PlusJakartaSans-Medium.ttf` (or set `font.SubpixelPositioning = TextServer.SubpixelPositioning.Auto` + `font.Oversampling = 2.0f` and verify space advance width in Godot).
5. **Battle HUD Polish (`UI/BattleHudView.cs` + `Main.cs`):**
   - Capitalize faction display name in selection subtitle (`"Earthans · Worker · Terrestrial"`, not `"earthans Worker"`).
   - Default `_showCommandLog = false` (only toast/auto-peek briefly on an actual error or when pressing `F8` — never block the top-right battlefield with an empty `"No command errors logged"` box!).
   - Fill the empty space below the HP bar during multi-unit selection with a **2×8 clickable mini-icon unit grid** (40×40 unit icon + micro HP bar underneath each selected unit, `Tab` cycles subgroup!).
   - Add crisp `16×16` Loam, Lumen, and Supply icons next to the top-right numbers, and show faction artwork thumbnails inside the 4 Skirmish Lobby faction cards.
6. **Lighting/Material Bugs in `WorldView3D.cs` (Black Chancery Roof, Blown-Out Loam Beds, Floating/Sunk Resources):**
   - `earthans_chancery.gltf` uses dark `RoofLacquer` `[0.18, 0.14, 0.12]` which ACES tonemapping crushes to pitch-black `#020202` — update Earthans roof lacquer material in `generate_original_assets.py` to genuine imperial lacquer vermilion `[0.64, 0.18, 0.14]` (sRGB-to-linear calibrated!) and raise `AmbientLightEnergy` / shadow fill so roofs read cleanly.
   - `CreateLoamNode()` (L1422) and `CreateHearthwellNode()` (L1462) hardcode `y = 0f` instead of `TerrainHeightAt(node.Position)` — fix both to sit on `TerrainHeightAt(node.Position)`! Also raise `GlowHdrThreshold` from `1.0f` to `1.18f` (or tone down `loam_bed` extra spheres/emissive) so Loam Beds read as rich dark soil + jade shoots rather than blown-out white spikes.
   - Check `MainMenuView` key art aspect (`1376×768` vs `1280×720`) so there is zero black edge pillarbox on the title screen.

### 3.2 Three 2D Art Quality Catches (When Raising the OpenRouter Budget)
Inspecting the generated `art_source/` assets caught three concrete prompt/curation issues to fix before spending another dollar:
1. **Archetype-Specific Turnaround Prompts in `tools/art_gen.py`:** `art_source/units/choir/wolfpack/2d/turnaround_sheet.png` rendered a **bipedal anthropomorphic werewolf** on Front/Back/Side (while the 35° Iso preview showed a quadruped wolf!) because `art_gen.py` sent a generic humanoid `"neutral A-pose"` prompt to every unit. Add explicit archetype templates (`humanoid`, `quadruped_beast`, `serpent_aquatic`, `hover_vehicle`, `airship_flyer`, `heavy_walker`) keyed off `spec.json`'s `silhouetteClass`!
2. **Re-roll `unwritten.skirmisher` Turnaround & `loam_bed` Portrait:**
   - `unwritten.skirmisher` has a stray duplicate arm behind the rifle (regenerate with `candidates=2` and weapon moved cleanly to the callout box).
   - `loam_bed.png` portrait conditioned on `curator/style_anchor.png`, causing it to draw a massive precursor astrolabe citadel instead of a small gatherable living-soil patch with jade shoots! Prompt `loam_bed` explicitly as an organic low-lying terraced soil mound with glowing jade shoots (no buildings, no giant rings).
3. **Never Auto-Approve `--candidates 1` Blindly for Turnaround Sheets:** Spend `--candidates 2` on turnarounds & hero key art (where anatomical/silhouette accuracy drives 3D modeling), keeping `--candidates 1` only for small `64×64` icons.

---

## 4. DEEP DIVE — Map Design & 3D World Visualization Overhaul

> **Why Vibecraft's battlefield still looks super 1990s (like Warcraft II / early C&C):**
> Right now, `WorldView3D.BuildTerrain()` literally loops over every `(x, y)` grid cell and emits an **isolated, axis-aligned `1×1` square quad** with a flat single `Vector3.Up` normal, a hard discrete tile-kind color, and hard vertical walls (which *also* have `Vector3.Up` normals!). On top of that, **7 of 8 skirmish maps and all 31 campaign maps are 100% flat (`elev=False`)**, rivers are straight vertical trenches (`hearthline_crossing.txt` columns 18–21), and the map abruptly slices off into empty void at `x=0`/`Width`.

**The Golden Principle of Modern RTS Terrain (*StarCraft II*, *Age of Empires IV*, *Company of Heroes 3*):**
> **Keep `/sim` 100% deterministic on the integer `TerrainGrid` — while letting `WorldView3D` render a continuous, subdivided, organically contoured, multi-height 3D landscape over it.**
> Zero simulation breakage. Zero determinism loss. 10× visual leap.

---

### Part A — Visual & 3D Rendering Architecture (7 Concrete Techniques to Kill Square Tiles Forever)

#### 1. Replace Disconnected `1×1` Quads with a Shared-Vertex `2×` (or `4×`) Subdivided Continuous Heightfield Mesh
Instead of 4 unshared vertices per tile, build a **single continuous vertex grid** of `(Width * S + 1) × (Height * S + 1)` vertices (recommended **`S = 2`** -> `81×49` = `3,969` vertices for a `40×24` map, or **`S = 4`** -> `161×97` = `15,617` vertices — trivial for Godot, <0.2 ms GPU time!).

Every vertex `(vx, vz)` receives a continuous, smoothly blended height `H(vx, vz)`:
* **Base Terrain Height Table (Multi-Tier Verticality!):**
  * `DeepWater` basin floor: **`-0.85`**
  * `ShallowWater` ford bed: **`-0.24`** *(water plane sits at **`-0.08`**, so shallow beds sit `0.16` beneath translucent water while deep beds plunge `0.77` down!)*
  * `Land` Elevation `0` (valley/basin): **`0.00`**
  * `Land` Elevation `1` (natural/mid plateau): **`+0.72`**
  * `Land` Elevation `2` (main citadel high ground): **`+1.44`**
  * `Land` Elevation `3` (scenic overlook): **`+2.10`**
  * `Cliff` (`#`) ridge peak: **`max_neighbor_elev + 1.15 .. +1.85`** *(perturbed organically per ridge cell so cliff tops are rugged crags, NEVER flat grey Lego tops!)*
* **Smooth Bank & Slope Interpolation:**
  * Sample the `2×2` / `3×3` neighborhood around each sub-vertex with a Gaussian/smoothstep kernel:
    - **Land -> Water edges** slope smoothly downward from `+0.00` through `-0.08` (actual shoreline!) down into `-0.24` / `-0.85`. **Result:** the flat animated water plane slices across a gently sloping sandy bank, creating natural bevelled riverbanks and beaches instead of 90° Lego trenches!
    - **Ramp (`r`) cells** linearly interpolate height between their adjacent high-elevation and low-elevation neighbors along the ramp gradient direction — turning ramps into real walkable sloped inclines instead of flat brown squares!
    - **Elevation cliff edges (`|elevA - elevB| >= 1` without a ramp)** keep a tight steep slope (`~0.28` tile transition band) so terraces look crisp and impassable while still having sculpted, faceted rock cliff faces!
* **Gentle Visual Micro-Undulation on Flat Walkable Land:**
  * Add deterministic low-frequency rolling hill undulation (`±0.09` tiles from seeded 2D FBM noise) across open land, **smoothly damped to `0.0`** within `1.8` tiles of buildings, resource nodes, bridges, and ramps! That single addition breaks the "tabletop flatness" of open grass fields while keeping every building foundation 100% seated without floating!
* **True Area-Weighted Smooth Vertex Normals (Fixing the Flat-Lit Cliffs!):**
  * Compute exact cross-product face normals for every triangle and accumulate them into shared vertex normals (`normals[i].Normalized()`). Instantly, the directional Hearth sun casts rich golden highlights on sun-facing slopes/cliffs and cool teal sky-fill shadows on opposite faces!
* **Update `TerrainHeightAt(Vec2 pos)`** in `WorldView3D.cs` to bilinearly sample this exact visual heightfield so every unit, building, resource node, shadow decal, and selection ring conforms seamlessly to hills, slopes, ramps, and riverbeds!

#### 2. Organic Coastlines & Terrain Transitions via Smoothed SDF + Domain Warping
Even with a `2×` or `4×` heightfield, raw grid edges still run horizontally and vertically (`x = 18.0`). Here is how *Age of Empires IV* and *SC2* turn rectangular grid data into curved organic coastlines:

1. **Precompute a `4×` Resolution Terrain Data Texture (`ImageTexture`, `Rgba8`, linear-filtered) at `Build()` time:**
   * **R channel:** Signed distance / smooth land-vs-water mask (`0.0` deep water -> `0.5` shoreline -> `1.0` inland).
   * **G channel:** Smooth cliff / rock-strata mask (`1.0` on cliff ridges & steep slopes).
   * **B channel:** Auto-generated **Dirt Road / Precursor Causeway mask** (see Technique 4 below!).
   * **A channel:** Water depth (`0.0` dry land -> `0.3` shallow ford -> `1.0` deep channel).
2. **Apply Subtle Domain Warping in `WorldShaders.Terrain` & `WorldShaders.Water`:**
   ```glsl
   // Warp the terrain mask UV organically by ±0.32 tiles (zero effect on /sim pathing!)
   vec2 warp = (vec2(fbm(p * 0.55), fbm(p * 0.55 + vec2(31.4, 17.2))) - 0.5) * 0.65;
   vec4 mask = texture(terrain_mask_tex, (p + warp) / world_size);
   ```
   **Visual magic:** Every straight 1-tile riverbank, pond edge, ford boundary, and grassy clearing curves organically with natural coves, sandbars, and mossy tongues — **completely erasing the grid to the human eye** while remaining 100% faithful to the playable water/land boundary!

#### 3. True Multi-Layer Splatmap + Slope-Driven Triplanar Rock + Painted Biome PBR Textures
Replace the hard `if (kind < 0.14) ... else if ...` branch in `WorldShaders.Terrain` with smooth continuous blending across **5 surface layers**:
1. **Base Ground (Biome Grass / Meadow / Ash / Salt-Slate):** Layered with dual-scale UV-rotated sampling (eliminates texture tiling repetition!).
2. **Rich Secondary Ground (Mossy Hollows / Dry Highland Earth):** Blended smoothly by macro noise + elevation height (high plateaus read subtly warmer/drier/brighter than low valleys — players read elevation at a glance without UI labels!).
3. **Slope-Driven Cliff Rock Strata:** Driven automatically by **`1.0 - world_normal.y`** (`smoothstep(0.12, 0.36, slope)`): **every steep cliff wall, terrace drop, and cut riverbank automatically turns into layered rocky strata with dark ambient occlusion at its foot!**
4. **Wet Shore Sand / River Pebbles:** Blended smoothly wherever terrain height is near water level (`y ∈ [-0.30, +0.06]`) — darkens roughness to glossy wet mud/pebbles right along the water's edge!
5. **Worn Roads / Precursor Paving:** Blended from the **B channel** of the terrain mask texture (see Technique 4).

> **Texture Pipeline Note:** Instead of relying *only* on flat procedural value-noise color tints, generate **6 sets of seamless `512×512` painterly tile textures** (Land, Secondary Dirt/Path, Cliff Rock, Riverbed Pebbles) via OpenRouter (using our biome specs in `art_source/biomes/`) and derive normal/roughness maps deterministically in Python (`Sobel` height-to-normal + cavity AO) during `bake_assets.py`! That gives real tactile hand-painted brushwork across the entire battlefield for ~$3 in OpenRouter credits!

#### 4. Auto-Generated "Lived-In" Footpaths & Precursor Causeways (Zero Extra Map Authoring!)
At map load (`WorldView3D.Build`), run a tiny deterministic A* (or Dijkstra) across walkable land tiles connecting:
* Each player start -> their natural expansion -> the nearest bridgeheads -> central watchtowers -> destructible rock choke!
Paint a soft, noise-broken `0.85`-tile-wide path stroke along those routes into the **B channel** of the terrain splatmap!
* **Visual payoff:** Bases immediately feel connected to bridges and expansion choke points by worn cobbled/loam causeways (or ancient moss-cracked precursor flagstone in `Ninefold Sanctum`), guiding the player's eye naturally along attack paths just like handcrafted SC2 ladder maps!

#### 5. Seamless Out-of-Bounds Horizon Vista Skirt (Kill the Floating Cardboard Slab!)
In `vibecraft-3d.png`, the playable `40×24` map ends at a razor-sharp rectangular edge floating in grey-brown emptiness.
* **Fix:** Extend the terrain & water heightfield **`20` tiles outside all 4 map borders** (`[-20..Width+20, -20..Height+20]`):
  - Clamp/continue water channels outward so rivers flow off into the distance instead of truncating cleanly at `y=0` and `y=24`!
  - Gently raise framing rocky mountain rims / precursor canyon walls around non-water map edges (`+1.5` to `+3.2` height).
  - Apply a smooth **playable-boundary atmospheric vignette** (subtle misty dusk darken + faint precursor survey boundary markers right along the playable edge) so players clearly know where the playable arena stops while staring out at a sweeping world!

#### 6. True Depth-Driven Animated Water + Bridge Piers + Shoreline Foam
Upgrade `WorldShaders.Water` + `BuildWater`:
* Render one continuous water plane across water + border overlap (not clipped to exact 1×1 tile quads!).
* Compute **`water_depth = water_level - terrain_height`** directly from the heightfield/depth texture:
  - **`water_depth < 0.0`:** clipped cleanly beneath sloping dry land -> **100% curved organic shoreline!**
  - **`0.0 .. 0.14`:** animated undulating foam rim + crisp translucent shallows showing painted riverbed pebbles and Voronoi caustics!
  - **`0.14 .. 0.35`:** vibrant turquoise/aquamarine wading depth (instantly readable as **Wading-passable shallow water**!).
  - **`> 0.40`:** rich dark indigo/teal deep water with dual-scrolling normal ripples and specular sun glints (instantly readable as **Deep water**!).
* Give **Bridges** real arched timber/stone decks with **stone piers extending down into the riverbed** and subtle water foam wrapping around the piers!

#### 7. Deterministic Environmental Dressing (`MultiMeshInstance3D` Props — Zero Gameplay Impact!)
Using a deterministic seed (`scenarioId`), scatter non-colliding stylized decorative props in **4–6 `MultiMeshInstance3D` batches** (tiny GPU cost — 1 draw call per prop type!), strictly masked away from building clearance zones, resource clusters, ramps, and roads:
* **Cliff Edges & Impassable Ridges:** Clustered angled rock crags, stylized bonsai-pines / mossy cedar trees, broken precursor astrolabe pillars & bronze monoliths — **completely breaking up the blocky silhouette of `#` cliff cells!**
* **Shorelines & Shallow Fords:** Swaying reed tufts, smooth river stepping stones, glowing lotus/moss pads (fades smoothly under Fog of War!).
* **Open Land:** Sparse low-contrast grass tufts and weathered flat stones (kept small and muted so armies always dominate visual contrast!).
* **Ramp Heads:** Pair of low carved precursor stone cairns/lantern bollards flanking every ramp entrance so ramps pop visually at maximum zoom!

---

### Part B — Map Design & Multi-Tier Elevation Architecture (Upgrading Gameplay Maps Too!)

Better shaders alone can't fix a flat straight-line map layout! Look at what our audit found in `/sim` and `/data/maps/`:
* **`TerrainGrid.cs` L49** caps elevation at binary `0` or `1` (`if (elevation[i] > 1) throw`).
* **7 out of 8 skirmish maps** (`hearthline_crossing`, `twin_rivers`, `drowned_terrace`, `glass_flats`, `ember_basin`, `fourfold_verge`, `ninefold_basin`) AND **31 out of 31 campaign maps** have **NO elevation layer at all (`elev=False`)!**
* `hearthline_crossing.txt` has a **dead-straight 4-tile vertical river (`x = 18..21`)** and tiny 3-tile square corner cliffs!

#### 1. Upgrade `TerrainGrid` to Multi-Tier Elevation (`0..3`) + High-Ground Vision Rule
1. **Allow `0..3` Elevation Levels in `TerrainGrid.cs` (~15 lines of code):**
   - Accept glyphs `.`/`0` (level 0), `^`/`1` (level 1), `2` (level 2), `3` (level 3), and `r` (ramp bridging any two adjacent levels with `|elevA - elevB| == 1`).
   - Existing `0`/`1` maps (`highland_canal.elev.txt`) and `DataValidator` tests remain **100% backward-compatible**!
2. **Add Optional Ramp Direction & Multi-Tile Wide Ramps:**
   - Standardize **2–3 tile wide main ramps** (instead of cramped 1-tile single-file bottlenecks where armies jam!) with clear high-ground chokepoints.
3. **High-Ground Tactical Sightline Rule (Classic SC2 Pillar — Optional Sim Upgrade):**
   - Ground units at elevation `E` cannot see into cells at elevation `> E` unless an allied unit occupies that higher elevation, stands on a connecting ramp, flies (`Air`), or holds a overlooking **Watchtower**.
   - Instantly makes **elevation heights tactically exciting**, gives **Air scouts (`Sky Lantern`, `Skyherd`, `Visitor`, `Surveyor`)** and **Augur/Survey scans** massive value, and turns every ramp into a dramatic defenders-advantage chokepoint!

#### 2. Redesign Every Skirmish Map for Natural Flow, Verticality & Memorable Landmarks
Upgrade `tools/generate_skirmish_maps.py` (and `hearthline_crossing.txt`) using **curved spline rivers, organic cliff ridgelines, and multi-tier elevation** while keeping `DataValidator`'s exact `180°` / `90°` rotational symmetry & fairness guarantees:

| Map | Current Layout Issue | Proposed Upgraded Map Design (Symmetric, Multi-Height, Organic) |
|---|---|---|
| **`Hearthline Crossing`** *(Flagship 1v1 — upgrade from `40×24` -> `52×32`)* | Completely flat (`elev=False`), razor-straight vertical river at `x=18..21`, two tiny corner cliff blobs | **S-Curved Meandering River Valley:** Both main bases sit on **Tier-2 high-ground plateaus** overlooking a **Tier-1 natural expansion** via a 2-tile wide stone ramp; a sweeping S-curve river cuts diagonally across Tier-0 lowlands with **two curved arched bridges**, **two organic curved shallow fords**, a **central Tier-1 island bluff with a Watchtower**, and **backdoor Destructible Rock shortcuts** to the third base! |
| **`Twin Rivers`** | Flat (`elev=False`), straight parallel ditches | **Terraced River Delta:** Tier-1 main plateaus framing twin diverging curved channels, sunken Tier-0 marsh center with elevated Tier-1 watchtower causeways between the two rivers. |
| **`Drowned Terrace`** | Flat (`elev=False`), square-corner bay | **Stepped Coastal Amphitheater:** Tier-2 inland highland mains stepping down to Tier-1 coastal cliff terraces overlooking a sweeping curved deep bay (`Tier-0`), wide turquoise wading reef shelf, and a rich crescent island expansion. |
| **`Highland Canal`** | Only two tiny `4×4` square boxes of elevation | **Grand Precursor Aqueduct Plateau:** Full multi-tier alpine terraces (`Tier-0` sunken canal + reservoirs, `Tier-1` contested bridgeheads & natural plateaus, `Tier-2` main fortresses) with curved aqueduct embankments, 2 mirrored watchtowers, and destructible cliff-pass rocks. |
| **`Glass Flats`** | Flat (`elev=False`), geometric rectangle lake | **Shattered Salt-Mirror Basin:** Low Tier-0 vitrified glass salt flats ringed by jagged Tier-1 obsidian shelf plateaus and mirrored crescent mirror-pools with diagonal precursor causeways. |
| **`Ember Basin`** | Flat (`elev=False`), two simple round ponds | **Volcanic Caldera Rim:** Tier-2 outer caldera rim bases descending via sweeping stepped ramps into a warm Tier-0 central renewal crater split by curved ridge spines and thermal mineral pools. |
| **`Fourfold Verge`** *(4p PvE)* | Flat (`elev=False`) | **Four-Tiered Precursor Crossroads:** Four elevated Tier-1 corner citadels radiating down toward a curved circular central lake with an elevated Tier-1 Sanctuary Island at the four-way bridge hub, 4 watchtowers, and 4 destructible flank gates. |
| **`Ninefold Basin`** *(9p FFA)* | Flat (`elev=False`) | **Nine Radial Terraces of the Hearthline:** Nine distinct stepped radial plateau peninsulas sloping down into the great central Long Garden lagoon with curved ring-fords and a central Tier-2 precursor monument island! |

#### 3. Upgrade the 31 Campaign Maps with Elevation Archetypes
In `tools/generate_campaign_data.py`, assign each mission one of **5 deterministic elevation templates** (`highland_siege`, `river_valley_ambush`, `stepped_citadel`, `island_sanctuary`, `canyon_escort`) so campaign missions immediately feel like distinct handcrafted battlefields rather than flat boxes!

#### 4. Shaded Topographic Minimap & Skirmish Lobby Map Preview
Replace the raw 1-pixel-per-tile blocky square bitmap in `Main.UpdateMinimapTexture()` and `SkirmishLobbyView` with a **`4×` supersampled topographic minimap**:
* Sample the exact same smooth SDF coastline + elevation hillshade (`dot(terrain_normal, sun_dir)`) + biome colors -> instant *StarCraft II* / *Age of Empires IV* quality map previews in the Skirmish Lobby AND tactical battle minimap!

---

## 5. Recommended Next 3 Sprints (Clear Action Order)

If you want the fastest, most dramatic visual transformation from where the repo sits today:

### Sprint 1 — Map & 3D World Transformation *(Biggest Visual Impact — Zero API Spend!)*
1. Rewrite `WorldView3D.BuildTerrain()` + `BuildWater()` + `WorldShaders.cs`:
   - `2×`/`4×` shared-vertex continuous heightfield + true smooth normals + micro-undulation.
   - `4×` smoothed terrain mask texture + domain-warped organic coastlines & auto-generated footpaths.
   - Slope-based triplanar rock strata + depth-driven animated water + arched bridges with stone piers.
   - `20`-tile seamless out-of-bounds horizon skirt + deterministic `MultiMeshInstance3D` cliffs/trees/reeds/cairns.
   - Fix `CreateLoamNode`/`CreateHearthwellNode` elevation height + Chancery roof lacquer color + glow threshold.
2. Extend `TerrainGrid.cs` to support elevation levels `0..3` and upgrade **`Hearthline Crossing`** + the 6 skirmish maps with organic curves, multi-tier terraces, watchtowers, and destructibles.
3. Upgrade the Lobby Preview & Tactical Minimap to `4×` hillshaded topographic rendering.

### Sprint 2 — UI Polish & Bug Fixes *(Zero API Spend!)*
1. Fix all 6 UI bugs (`CampaignHubView` node overlap, `SkirmishLobbyView` Prev Map, `MainMenuView` hover-revert, `PlusJakartaSans` spacing, lowercase `"earthans"`, default-hidden Command Log).
2. Add multi-unit icon grid to `BattleHudView`, Loam/Lumen/Supply icons to top-right pill, and faction art thumbnails to Skirmish Lobby faction cards.
3. Migrate remaining legacy overlays (`ReplayBrowser`, `Settings`, `Tutorial`) to clean `HearthlineUi` Control views so zero `ThemeDB.FallbackFont` debug screens remain.

### Sprint 3 — Complete 2D Art & True Textured 3D Units/Buildings *(Requires OpenRouter Key Top-Up + Blender/Image-to-3D)*
1. Fix `tools/art_gen.py` archetype-specific turnaround templates (`quadruped_beast`, `hover_vehicle`, `airship_flyer`, etc.), re-roll `choir.wolfpack` turnaround, `unwritten.skirmisher` turnaround, and `loam_bed` portrait.
2. Finish the remaining 23 pending icons/depleted portraits + 6 seamless biome PBR terrain texture sets (~$10–$15 OpenRouter spend).
3. Generate remaining turnaround sheets + isolated orthos for the POC core 24 units & 16 buildings, and convert them to textured, retopologized `.glb` models via Blender / Hunyuan3D / Tripo — retiring the procedural block meshes race by race!


---

## 6. Implementation Status (Vol. 5 landed)

All feasible zero-spend items from this review have been implemented and verified:

- **Section 3.1 UI/rendering bug fixes:** Campaign Hub constellation nodes are now a non-overlapping arc of circular `01`–`06` badge nodes with names below; Skirmish Lobby Prev/Next map uses `Action<int>`; Main Menu splits committed faction from hover preview and reverts on mouse exit; Plus Jakarta Sans uses static-weight `FontVariation` + subpixel positioning/oversampling + word spacing; Battle HUD capitalizes faction subtitles, hides the Command Log by default (F8 toggles, errors auto-peek briefly), adds 16px Loam/Lumen/Supply glyph icons, adds a clickable 2×8 mini-unit chip grid with micro HP bars and `Tab` subgroup cycling; Replay Browser/Settings/Tutorial are migrated to Hearthline `Control` views; lighting/material fixes (vermilion `[0.64,0.18,0.14]` Earthans lacquer roofs, raised ambient/fill, `GlowHdrThreshold=1.18`, terrain-seated Loam Beds/Hearthwells with tuned jade materials, 1280×720 cover-cropped key art).
- **Section 3.2 art pipeline fixes:** `tools/art_gen.py` now has archetype-specific turnaround prompts keyed from `silhouetteClass` (`humanoid`, `quadruped_beast`, `serpent_aquatic`, `hover_vehicle`, `airship_flyer`, `heavy_walker`), defaults turnarounds/key art to 2 candidates (config/init updated), and adds curation prompts for `unwritten.skirmisher` and a building-free `loam_bed` portrait. Actual re-rolls/pending 2D generations remain blocked by the OpenRouter `$20` key cap.
- **Section 4 Part A rendering:** new `client/Vibecraft.Client/WorldTerrain.cs` builds a shared-vertex subdivided continuous heightfield (`S=2`) with deep/shallow beds, multi-tier land heights, sloped ramps, crag cliffs, damped micro-undulation, smooth normals, a 20-tile out-of-bounds horizon skirt with continued water channels/framing mountains/boundary markers, 4× smoothed terrain mask + float height textures, a domain-warped 5-layer splat/rock/shore/road `WorldShaders.Terrain`, Dijkstra auto-generated footpaths/causeways, depth-driven continuous `WorldShaders.Water` clipped from the heightfield, arched bridge decks with stone piers/foam collars/lantern bollards, and deterministic `WorldDressing.cs` MultiMesh batches (cliffs crags, pines, precursor pillars/survey stakes, reeds/lotus, grass tufts, ramp-head cairns) masked off anchors/roads/ramps with fog-aware prop shading. `TerrainHeightAt` samples the exact heightfield (bridges use arched deck heights).
- **Section 4 Part B maps & terrain:** `TerrainGrid` supports tiers `0..3` with glyphs `. /0, ^/1, 2, 3, r` (ramp base inferred from adjacent non-ramp land; diff must be exactly 1); high-ground sightline rule implemented in `MatchSimulation` (ramp occupants gain the upper tier; Air/watchtowers/scans bypass). `tools/generate_skirmish_maps.py` rebuilds Hearthline Crossing (52×32 S-curve river, two Tier-2 mains, two Tier-1 expansions, two curved bridges, two fords, central bluff watchtowers, backdoor destructible rocks) plus Twin Rivers, Drowned Terrace, Highland Canal, Glass Flats, Ember Basin, Fourfold Verge (curved lake, Sanctuary Island, 4 watchtowers/rocks) and Ninefold Basin (radial Tier-1 terraces + Tier-2 central island). `tools/generate_campaign_data.py` attaches one of five deterministic elevation templates to all 31 campaign maps and preserves deterministic 31/31 playtest completion (aggregate `56e96274b6f98b8a`). Minimap and Skirmish Lobby previews use the 4× supersampled hillshaded topographic renderer.
- **Section 5 verification:** `./test.sh` 326 passing (265 Sim + 61 AI, including multi-tier elevation, high-ground sightline, expansion-headquarters, and Codex tech-tree tests); `./smoke.sh` all PASS (including `assets_selftest models=80 animations=80/80 portrait_videos=80/80`, `input_selftest` with `building-select=True building-overlay-metrics=True node-select=True all-loam-select=True hud-headshot-video=True`, Codex selftests, and `performance_selftest` fps≈52 / logic p99≈34 ms); `DataValidator` golden snapshot `ac23133f1e8c893ac894c62fe07bd8f838409329620b83b8c85c5ef95b44a526`; 48 baked GLBs (all 46 unit GLBs + `earthans.chancery` + `loam_bed`) + 32 procedural `.gltf`; 80 animated headshot atlases verified (MP4 durations 8.08s, 6×4 160px 3 fps, $12.80 total); showcase replays regenerated and replay-verified; live quickstart screenshots confirm reviewed unit scales, ground-projected selection rings, head-top health bars, and the animated selected headshot swapping frames.
- **Blocked external/release-owner items:** OpenRouter key cap (remaining 2D icons/portraits/turnarounds/biomes/HUD kits and re-rolls), remaining-entity 3D rollout for the 32 non-unit models beyond the 48 Blender-authored GLBs (external Image-to-3D mesh tools absent; scripted Blender builders are the source for the 46 unit GLBs + `earthans.chancery`/`loam_bed`), Windows/macOS signing/notarization and native run checks, git commit/remote/push/tags/downloadable releases, real-GPU 60 FPS verification.

- **Follow-up polish:** fixed selection/health-bar/world-overlay projection to include terrain elevation (`WorldView3D.WorldToScreen` now adds sampled ground height to relative visual height), and added an `AI vs AI` spectator mode in the Skirmish Lobby and CLI (`--ai-vs-ai`, `WATCH AI MATCH`, full-map vision, centered camera, `Tab` manual takeover, `SkirmishPresets.AiVsAi`, `--verify-ui`/`ai_vs_ai` smoke coverage).
- **Full unit rollout, scale review and world-space overlays:** authored/approved/baked all 46 unit GLBs (1,676–4,612 tris, 1024² race atlases, 5k budget) plus `earthans.chancery`/`loam_bed` (48 GLBs + 32 procedural `.gltf`); reviewed visual scales make workers `0.36×` (≈2/3 standard), standards `0.46–0.48×`, heavy `0.52–0.62×`, massive/capitals `0.62–0.70×`; manifest `bounds` drive 32-sample ground-projected selection rings, contact shadows, top-click hit testing and head-top health/shield bars for units, with measured building bounds and the same ground-ring/top-bar treatment extended to buildings, destructibles, standards, resource nodes and target hints. Expansion HQs are buildable from the worker Command Card; model templates preload at match start so GLB first-sighting does not spike frame logic. World dressing now uses higher-resolution two-species tree meshes (layered bough conifers + broadleaf crowns, roots/limbs/foliage clusters), and left-click selection uses a scored picker across units, buildings and resource nodes with multi-height node hit sampling so Loam beds are reliably selectable near buildings/workers (`node-select=True` in `--verify-input`). All 80 selectable entity headshots also have approved 8-second OpenRouter image-to-video clips (`tools/headshot_videos.py`, `heygen/heygen-video-1`, $0.16/clip) baked to 24-frame 6×4 3 fps atlases under `data/assets/portraits/videos/`; the Battle HUD selection stage loops the active entity's animated headshot (`hud-headshot-video=True` in `--verify-input`).
