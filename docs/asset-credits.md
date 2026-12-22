# Asset Credits and Provenance

All current Vibecraft visual/audio assets are original procedural models,
effects, and runtime-synthesized audio created in code by Vibecraft
contributors (`WorldView3D.cs` and `AudioService.cs`), or original 2D/DOM-free
UI drawing. They are licensed under CC BY-SA 4.0 (see `LICENSE-ASSETS.md`).

## Imported original asset pack (CC BY-SA 4.0)

`tools/generate_original_assets.py` deterministically authors an original,
dependency-free asset pack under `data/assets/`:

- `models/loam_bed.gltf` (140 triangles) and `models/hearthwell.gltf`
  (120 triangles): low-poly glTF 2.0 resource models with embedded buffers,
  original materials, and named animation-attachment nodes (`SpinShards`,
  `GlowCore`). Loaded at runtime by `WorldView3D` through Godot `GltfDocument`
  with the existing procedural models retained as fallback.
- `models/units/*.gltf` (46 models) and `models/buildings/*.gltf` (32 models):
  original low-poly glTF 2.0 models covering the entire roster and building
  catalog — all four race workers (`earthans_artisan`, `choir_forager`,
  `rorgh_pilgrim`, `unwritten_draughtsman`), every combat/support/flyer/hover
  unit, all four headquarters (`earthans_chancery`, `choir_hearthroot`,
  `rorgh_reliquary`, `unwritten_scriptorium`), and every production, supply,
  hearthtap, tech, forward, and unique building. Models use embedded
  buffers/materials, named `LegL`/`LegR`/`Spin` animation nodes where
  applicable (leg pivots, wing pivots, rotating hover/building elements,
  secondary counter-spin orbits, emissive `Glow` cores, attack `Muzzle`
  anchors, secondary wing pairs), and `OwnerPrimary`/`OwnerSecondary`/
  `OwnerAccent` materials tinted per player at runtime. Every model now carries
  five embedded glTF 2.0 animation clips — `idle`, `move`, `attack`, `cast`,
  `death` — generated deterministically by `tools/gltf_animations.py` (integrated
  directly into `tools/generate_original_assets.py`) and
  played by `WorldView3D` through Godot's `AnimationPlayer` or the named-node
  fallback. A deterministic detail
  pass enriched silhouettes and materials across all 80 models (252–1471
  triangles per model, all within the 2000-triangle low-poly budget);
  launch-tier Censor/Censorate, Hymn/Radiance Spire, and Treatise/Palimpsest
  Hall models add their own rifle, organ-cannon, book-ship, and landmark
  silhouettes, and support buildings Signal Bastion, Spore Spire, Nexus
  Beacon, and Margin Spire add distinct aura-beacon silhouettes.
  Procedural models remain fallbacks if a file is absent.
- `portraits/{earthans,choir,rorgh,unwritten,curator}.png`: original 96x96
  legacy campaign speaker/race medallions (fallback). Speaker-to-portrait mapping lives in the manifest.
- **Baked 2D overhaul art (OpenRouter-assisted, CC BY-SA 4.0):** **249
  approved artifacts** in `art_source/` are published by `tools/bake_assets.py`
  (one curated candidate each; human review/approval recorded per entity):
  - **106 portraits** (256×256): 5 legacy faction medallions, 13 bespoke
    campaign character portraits (`portraits/characters/<slug>.png`:
    Chancellor Wen Sora, General Han Rui, Archivist Ye, Sable-of-Nine-Flights,
    Mother Thistle, the Understory, the First Voice, Cantor Ilun, the
    Overchorus, Quill, the Draughtsman, the Redactor, the Curator), and 88
    entity portraits (46 units, 32 buildings, 5 add-ons, 2 resources, 3 props)
    including the 4 Phase 0 Rosetta Stone units.
  - **134 icons** (64×64): 46 unit icons, 32 building icons, 5 add-on icons,
    23 active-ability icons and 28 upgrade icons (`icons/{units,buildings,addons,abilities,upgrades}/*.png`).
  - **5 main-menu key art backdrops** (`textures/ui/main_menu/bg_*.png`,
    center-cropped and resized to 1280×720 cover for the 16:9 title screen):
    Hearthline default, Earthans, Choir, Rorgh, Unwritten.
  - **5 faction Style Anchor boards** stored under `art_source/_anchors/*/`
    (source workspace, not shipped, plus 4 approved Rosetta turnaround sheets).
  Each baked manifest entry carries provenance (`source`, `model`, `seed`,
  `approvedAt`, `costUsd`, `license: CC-BY-SA-4.0`); approval logs live in
  per-entity `art_source/**/approval.json`. No third-party ripped art is used.
  Models used are `google/gemini-3-pro-image` (anchors/turnaround sheets) and
  `google/gemini-3.1-flash-image` (portraits/icons/key art). `tools/art_gen.py`
  now selects archetype-specific turnaround prompts from each spec's
  `silhouetteClass` (`humanoid`, `quadruped_beast`, `serpent_aquatic`,
  `hover_vehicle`, `airship_flyer`, `heavy_walker`) and defaults turnarounds/key
  art to 2 candidates; no additional generations were spent after the key cap.
  Logged spend in
  `art_source/_staging/cost_log.jsonl` is **$14.55** across 249 approved
  artifacts; the OpenRouter key hit its **$20 usage limit** during the
  ability/upgrade icon batch at $20.61 reported key usage. Pending generations
  (16 ability/upgrade icons, 5 resource/prop icons, 2 depleted-resource
  portraits, entity turnaround sheets, character bust studies, 6 biome mood
  sheets, 4 HUD chrome kits) require raising/replacing the key; ungenerated
  surfaces use procedural fallbacks.
- `audio/sfx/*.wav` (26 sounds including `alert`, `under_attack`, `ping`,
  `camera`, `order_move`, `order_attack`, `gather`, `upgrade`, `dialog`,
  `ui_open`, `ui_close`, `morph`, `warp`, `revision`, `emp`) and
  `audio/music/{menu_theme,battle_theme,ambient_hearthline,campaign_theme,victory_theme,ambient_ember,ambient_margin}.wav`:
  original 16-bit mono 22.05 kHz WAV assets generated offline; `AudioService`
  prefers imported WAV files and falls back to runtime synthesis if missing.
- `data/assets/manifest.json` records schema, `CC-BY-SA-4.0` license, author,
  generator path, speaker mapping, model triangle/node counts, audio metadata,
  and SHA-256 for every generated file.

- **Animated headshot videos (CC BY-SA 4.0, OpenRouter Video API):** all **80
  selectable entity headshots** (46 units, 32 buildings, 2 resources) have an
  original 8-second 480p 1:1 image-to-video clip generated from the approved
  portrait master through `tools/headshot_videos.py` using
  `heygen/heygen-video-1` at $0.16 per clip (deterministic per-portrait seeds;
  $12.80 total for the 80-clip rollout, plus sample verification included in
  the same count). Approved source clips live at
  `art_source/<kind>/<race>/<slug>/2d/headshot_video.mp4` with
  `headshot_video_atlas.jpg` (24 frames, 6×4 grid of 160px frames at 3 fps =
  8s loop); each `approval.json` `headshot_video` artifact records model, seed,
  prompt, job id, input portrait, cost, approval timestamp, SHA-256 and
  license. `tools/bake_assets.py` publishes runtime atlases under
  `data/assets/portraits/videos/{units,buildings,resources}/<slug>.jpg` and
  links them via each manifest portrait's `video` field (file, dimensions,
  frame grid/fps, duration, SHA-256 and provenance). The Battle HUD selection
  stage plays the looping animation whenever a matching entity is selected and
  falls back to the static portrait otherwise.
- **Blender-authored 3D models (CC BY-SA 4.0, no OpenRouter spend):**
  original deterministic Blender 4.0.2 scene-builder scripts and procedural
  atlases under `art_source/**/3d/` publish approved `model_3d` artifacts
  through `tools/blender_export.py` → `tools/approve_model.py` →
  `tools/bake_assets.py`. **All 46 roster units** are now baked as textured,
  animated GLBs under `models/units/` (one per unit id, e.g.
  `earthans_artisan.glb` 4,288 tris, `earthans_banner_guard.glb` 4,612 tris,
  `earthans_dragon_junk.glb` 2,908 tris, `choir_mammoth.glb` 3,724 tris,
  `rorgh_weaver.glb` 2,400 tris, `unwritten_treatise.glb` 3,180 tris):
  authored via the shared Blender kit (`tools/unit_kit.py`), per-race 32-cell
  1024² painted atlases (`tools/unit_textures.py`), dispatcher
  (`tools/unit_models.py`) and race builders
  (`tools/unit_race_{earthans,choir,rorgh,unwritten}.py`). Unit triangle counts
  span 1,676–4,612 within the 5,000-triangle unit spec budget (110,296 tris
  total across 46 unit models). Each unit GLB embeds its 1024² atlas, has all
  five clips (`idle`, `move`, `attack`, `cast`, `death`),
  `OwnerPrimary`/`OwnerSecondary`/`OwnerAccent` team-tint materials and
  required hook nodes (`Root`, `LegL`+`LegR` or `WingL`+`WingR`, `Muzzle`,
  `Glow`, plus optional `Spin`/`SpinInner`/emissives). Baked non-unit models
  include all four headquarters (`models/buildings/earthans_chancery.glb`
  2,196 tris, `choir_hearthroot.glb` 2,928 tris, `rorgh_reliquary.glb` 2,956
  tris, `unwritten_scriptorium.glb` 2,688 tris), the Blender-authored Choir
  production building `models/buildings/choir_brood_grove.glb` (2,932 tris,
  2048² atlas, hooks Root/Spin/Glow; low cradle amphitheater around a
  luminous nursery pool), and `models/loam_bed.glb` (1,140 tris, two 1024²
  atlases, hooks Root/Glow/Spin). Every baked GLB is recorded in the manifest
  with measured `bounds` (used by client unit scaling, ground-projected
  selection rings and head-top health bars), `bakedBy`, source path, approval
  time, reviewer notes, SHA-256 and an embedded procedural `.gltf` `fallback`.
  The remaining **28** non-unit models (27 buildings + `hearthwell`) remain
  deterministic procedural `.gltf` entries.
- `audio/sfx/*.wav`

```bash
python3 tools/generate_original_assets.py --data data
python3 tools/bake_assets.py --data data --write-golden
dotnet run --project tools/Vibecraft.DataValidator -c Release -- --data data

# Rebuild/re-validate a Blender-authored entity (pilot slice)
python3 tools/blender_export.py --entity art_source/units/earthans/banner_guard --preview
python3 tools/approve_model.py --entity art_source/units/earthans/banner_guard --notes "reviewed"
python3 tools/approve_model.py --entity art_source/units/earthans/banner_guard --reset  # fallback drill
```

The validator checks manifest integrity, relative asset paths, SHA-256 hashes,
required model coverage for every catalog unit and building (46 + 32), glTF
2.0 structure/triangle budgets/buffers/accessors/animation clips, WAV PCM
headers/durations, and PNG dimensions/required portraits (including all seven
music tracks). Current pack: 80 models (52 Blender-authored `.glb` + 28 procedural `.gltf`;
46 unit GLBs + all four headquarters + `choir_brood_grove` + `loam_bed` baked; 2 resources + 46 units +
32 buildings, each with five animation clips), 33 WAV files (26 SFX + 7
music/ambient loops), **106 PNG portraits**
(5 legacy faction + 88 entity + 13 characters), **134 PNG icons**, and 5
key-art textures. The manifest (schema
v2), model kinds/gameIds, counts, animation metadata, and hashes are included
in the golden data snapshot (`data/validation/golden_snapshot.json`).
OpenRouter-assisted 2D assets are original generated works logged with
model/seed/approval/cost provenance in `art_source/` and
`data/assets/manifest.json`; they are licensed CC BY-SA 4.0 like the rest of
the pack.

## Bundled fonts (SIL Open Font License 1.1)

The Phase 1 UI uses three open-license fonts stored under `data/assets/fonts/`, each with its OFL license text alongside the TTF:

- **Cinzel** (display/headers) — © The Cinzel Project Authors, SIL OFL 1.1, `data/assets/fonts/Cinzel.ttf`, license `data/assets/fonts/OFL-Cinzel.txt`.
- **Plus Jakarta Sans** (UI body) — © The Plus Jakarta Sans Project Authors, SIL OFL 1.1, `data/assets/fonts/PlusJakartaSans.ttf`, license `data/assets/fonts/OFL-PlusJakartaSans.txt`.
- **JetBrains Mono** (technical labels/hotkey badges) — © The JetBrains Mono Project Authors, SIL OFL 1.1, `data/assets/fonts/JetBrainsMono.ttf`, license `data/assets/fonts/OFL-JetBrainsMono.txt`.

Downloaded from the Google Fonts repository (`github.com/google/fonts`, `ofl/cinzel`, `ofl/plusjakartasans`, `ofl/jetbrainsmono`) as unmodified upstream variable TTF files + license texts.

## Rules for future assets

- Every external asset must be listed here with: title, author, source URL,
  license, and modifications made.
- Only licenses compatible with CC BY-SA 4.0 are accepted. Do not add
  NC/ND material, ripped game assets, or trademarked characters/logos.
- Keep editable source files (for example `.blend`) alongside exported glTF
  files for CC BY-SA compliance.
- Do not use StarCraft II or other Blizzard Entertainment names, models,
  textures, icons, sounds, maps, dialogue, UI art, or code.
