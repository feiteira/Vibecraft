# Vibecraft `art_source/` — Visual Production Workspace

This directory is the source-of-truth authoring workspace described in
[`docs/design/00-DESIGN-OVERHAUL-PLAN.md`](../docs/design/00-DESIGN-OVERHAUL-PLAN.md)
and [`docs/design/01-asset-folder-and-openrouter-pipeline.md`](../docs/design/01-asset-folder-and-openrouter-pipeline.md).
It stays outside `data/assets/`: only **approved**, resized, hashed files are
published into runtime assets by `tools/bake_assets.py`.

## Contents

- `_anchors/<faction>/` — locked faction Style Anchors (`style_anchor.png`,
  `palette.json`, `prompt_prefix.txt`) for `earthans`, `choir`, `rorgh`,
  `unwritten`, and `curator`.
- `units/`, `buildings/`, `addons/`, `resources/`, `props/`, `characters/`,
  `biomes/`, `ui/` — one folder per entity with `spec.json`, `design.md`, and
  `approval.json` (plus `2d/` and `3d/` working folders).
- `pipeline_config.json` — model tiers, budget guards, and cost estimates.
- `_staging/` — gitignored scratch space for candidates, model cache,
  `review.html`, `cost_log.jsonl`, and `spend_summary.json`.

## Current status

- `tools/art_gen.py` selects archetype-specific turnaround prompts from each spec's `silhouetteClass` (`humanoid`, `quadruped_beast`, `serpent_aquatic`, `hover_vehicle`, `airship_flyer`, `heavy_walker`) and defaults turnarounds/key art to 2 candidates; `bake_assets.py` center-crops baked key art to 1280×720 cover.
- **249 approved artifacts baked** via `tools/bake_assets.py` into
  `data/assets/` (manifest schema v2: **106 portraits**, **134 icons**, **5
  key-art textures**).
- Logged OpenRouter spend: **$14.55** in `_staging/cost_log.jsonl` (249
  approved artifacts). The project OpenRouter key reached its **$20 cap**
  ($20.61 reported key usage) during the ability/upgrade icon batch, so
  further generations require raising/replacing the key.
- **All 46 unit models + pilot slice baked (Blender 4.0.2, no OpenRouter spend):**
  deterministic authored models live under `<entity>/3d/` (`build.py`,
  `make_textures.py`, `textures/atlas.png` + `atlas.json`, `export.glb`,
  `export.meta.json`, `preview_sheet.png`) and publish through
  `tools/blender_export.py` → `tools/approve_model.py` →
  `tools/bake_assets.py`. Unit modeling uses the shared kit
  (`tools/unit_kit.py` geometry + standard `idle`/`move`/`attack`/`cast`/`death`
  clips, `tools/unit_textures.py` per-race 32-cell 1024 atlases,
  `tools/unit_models.py` dispatcher, and `tools/unit_race_{earthans,choir,rorgh,unwritten}.py`
  builders); every unit `spec.json` uses the **5,000-triangle**
  `model3d.triangleBudget`.
- Approved `model_3d` artifacts: **all 46 roster units** (1,676–4,612 triangles
  each, 1024² per-race atlas, required `Root`/`LegL`+`LegR` or `WingL`+`WingR`/`Muzzle`/`Glow`
  hooks, `OwnerPrimary`/`OwnerSecondary`/`OwnerAccent` team materials, five
  clips, reviewed Cycles preview sheets), plus `earthans.chancery` (2,196 tris,
  2048² atlas, hooks Root/Spin/Glow/SpinInner) and `loam_bed` (1,140 tris, two
  1024² atlases, hooks Root/Glow/Spin). Baked `.glb` manifest entries embed
  the original procedural `.gltf` entry as `fallback`, include measured
  `bounds` for scale/selection-ring/health-bar metrics, and record provenance;
  **48 baked GLBs + 32 procedural `.gltf`** (31 buildings + `hearthwell`) make
  up the 80-model pack.
- **Animated headshot videos (OpenRouter Video API, CC BY-SA 4.0):** all **80
  selectable entity headshots** (46 units + 32 buildings + 2 resources) have
  approved `headshot_video` artifacts: an 8-second 480p 1:1 image-to-video clip
  generated from the approved 1024² portrait master via
  `tools/headshot_videos.py` using `heygen/heygen-video-1` ($0.16/clip,
  deterministic seeds, no auto-approval — clips first land in
  `art_source/_staging/headshot_video/`). Approval stores
  `2d/headshot_video.mp4` + a 24-frame 6×4 160px 3 fps flipbook atlas
  (`2d/headshot_video_atlas.jpg`) per entity and records model, seed, prompt,
  job id, cost, SHA-256 and license in `approval.json`. `tools/bake_assets.py`
  publishes the atlases to `data/assets/portraits/videos/<folder>/<slug>.jpg`
  and links them from each portrait's manifest `video` block for the animated
  Battle HUD selection headshot.
- Pending: 16 ability/upgrade icons (9 ability + 7 upgrade), 5 resource/prop
  icons, 2 depleted-resource portraits, entity/building/add-on/resource/prop
  turnaround sheets, 13 character bust studies, 6 biome mood sheets, 4 HUD
  chrome kits, and `model_3d` rollout for the remaining 32 non-unit models
  (external Image-to-3D mesh conversion tooling is not installed; scripted
  Blender builders are the source of truth).

## Workflow

The key is read from `OPENROUTER_API_KEY` or the gitignored
`.opencode/openrouter.key` (never committed).

```bash
# Scaffold/refresh spec.json, design.md, approval.json (preserves existing files unless --force)
python3 tools/art_source_init.py

# Discover/cached OpenRouter image models and parameter caps
python3 tools/art_gen.py models --refresh

# Generate candidates into art_source/_staging/ (dry-run first to see cost estimate)
python3 tools/art_gen.py generate anchor --target earthans --dry-run
python3 tools/art_gen.py generate anchor --target earthans --candidates 1
python3 tools/art_gen.py generate turnaround --target earthans.banner_guard --candidates 1
python3 tools/art_gen.py generate portrait --target earthans.banner_guard --candidates 1
python3 tools/art_gen.py generate icon --target earthans.banner_guard --candidates 1

# Curate locally
python3 tools/art_gen.py review
python3 tools/art_gen.py approve turnaround --target earthans.banner_guard --pick 1

# Blender 4.0.2 3D authoring pipeline (all units + pilot slice)
# Unit builders route through tools/unit_models.py -> unit_kit.py + unit_race_<race>.py.
python3 art_source/units/earthans/banner_guard/3d/make_textures.py
python3 tools/blender_export.py --entity art_source/units/earthans/banner_guard --preview
python3 tools/approve_model.py --entity art_source/units/earthans/banner_guard --notes "reviewed preview"
python3 tools/model_validation.py art_source/units/earthans/banner_guard/3d/export.glb --spec art_source/units/earthans/banner_guard/spec.json

# Animated headshot videos (OpenRouter Video API: 8s image-to-video, staged then approved)
python3 tools/headshot_videos.py status --budget
python3 tools/headshot_videos.py plan
python3 tools/headshot_videos.py generate --target earthans.artisan --jobs 4 --approve
python3 tools/headshot_videos.py approve --target earthans.artisan --note "reviewed contact sheet"

# Publish only approved 2D/3D assets to data/assets/ and upgrade manifest schema v2
python3 tools/bake_assets.py --data data --write-golden

# Check completion and OpenRouter spend
python3 tools/art_gen.py status
```

Never auto-approve raw AI output. Every baked asset entry in
`data/assets/manifest.json` records its source path, OpenRouter model, seed,
approval timestamp, cost, and `CC-BY-SA-4.0` license. No third-party ripped
art is used.
