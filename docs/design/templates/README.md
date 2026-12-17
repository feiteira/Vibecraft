# Entity Folder Templates & OpenRouter Prompt Blueprints

This directory contains worked reference templates demonstrating the exact per-entity folder convention defined in [Vol. 1 — Per-Entity Folder Architecture & OpenRouter Pipeline](../01-asset-folder-and-openrouter-pipeline.md).

## Live Reference Examples in `art_source/`
The original example stubs were removed once `art_source/` was populated. Refer directly to live production folders:
* **Unit Example:** [`art_source/units/earthans/banner_guard/`](../../../art_source/units/earthans/banner_guard/)
* **Building Example:** [`art_source/buildings/earthans/chancery/`](../../../art_source/buildings/earthans/chancery/)
* **Resource Example:** [`art_source/resources/hearthwell/`](../../../art_source/resources/hearthwell/)

---

## Reusable OpenRouter Prompt Templates (`POST /api/v1/images`)

All placeholders (`{...}`) are populated automatically by `tools/art_gen.py` from `art_source/_anchors/<race>/prompt_prefix.txt` and each entity's `spec.json`.

### 1. Stage 0 — Faction Style Anchor (`16:9`, text-to-image)
```text
Master visual development style board and material callout sheet for an original mythic sci-fi RTS faction named "{RACE_DISPLAY_NAME}" ({RACE_ETHOS}).
Art direction: Hand-painted stylized PBR concept art with crisp silhouettes, rich tactile brushwork, clean material separation, and warm atmospheric lighting — suitable for a 35-degree isometric RTS camera.
Locked color & material palette: {PALETTE_LIST}.
Sheet layout: Left half shows an iconic sunlit environmental vignette establishing architecture and atmosphere; right half shows 5 neat material sphere swatches (primary armor/wall, secondary trim, accent metal/organic, emissive glow, team-color textile) and 3 small shape-language motif studies.
Strict exclusions: NO text labels, NO watermarks, NO Blizzard/StarCraft logos or armor shapes, NO blurry photo-collage artifacts.
```

### 2. Stage 1 — Unit Orthographic Model Sheet / Turnaround Sheet (`16:9`, `input_references: [style_anchor.png]`)
```text
{FACTION_PROMPT_PREFIX}
Professional 3D game-production Orthographic Model Sheet (character/unit turnaround sheet) matching the exact hand-painted stylized PBR art style and materials of Reference Image 1.
Subject: {DISPLAY_NAME} ({ROLE}) — {CORE_CONCEPT}
Silhouette hooks: {SILHOUETTE_HOOKS_BULLETS}
Materials & colors: {MATERIALS_BULLETS}
Team-color zones (rendered in vibrant neutral heraldic teal-blue so painters can mask them): {TEAM_COLOR_ZONES}
Layout on a clean flat neutral mid-grey (#7B8088) drafting background with aligned horizontal ground/shoulder/head guidelines:
- Left-to-center: three full-body neutral A-pose orthographic views side by side — [1] FRONT view, [2] BACK view, [3] LEFT SIDE profile view — limbs clearly separated from torso for 3D rigging, flat even studio lighting with NO harsh cast shadows.
- Top-right inset: close-up head/helm/face bust detail study.
- Middle-right inset: 35-degree top-down isometric game-camera readability preview.
- Bottom-right inset: clean isolated close-up of primary weapon/tool and emblem/ability callout.
Strict exclusions: NO dramatic dark shadow obscuring details on orthographic views, NO overlapping limbs, NO garbled text or watermarks, NO cinematic background scenery.
```

### 3. Stage 2 — Isolated Clean Orthographic View (`1:1`, `input_references: [turnaround_sheet.png]`)
```text
Extract a single clean, full-body orthographic {VIEW_DIRECTION} view (Front / Back / Left Side / Top-Down) of the exact unit shown in Reference Image 1.
Match every armor plate, silhouette proportion, weapon detail, color, and material from Reference Image 1 with 100% fidelity.
Center the entire subject cleanly with 10% breathing margin on a completely uniform flat neutral grey (#7B8088) background.
Flat, soft, shadowless studio albedo lighting optimized for 3D modeling reference and multi-view 3D mesh reconstruction.
Strict exclusions: NO other views, NO inset panels, NO grid lines, NO text, NO borders, NO cast floor shadows.
```

### 4. Stage 3 — Selection Portrait (`1:1`, `input_references: [turnaround_sheet.png, style_anchor.png]`)
```text
{FACTION_PROMPT_PREFIX}
High-craft RTS unit selection portrait (tight chest-up / head-and-shoulders bust composition), 1:1 square format.
Subject: {DISPLAY_NAME} — strictly preserve the exact helm/face, armor plates, crest, color palette, and materials shown in Reference Image 1 (the approved production model sheet).
Composition & lighting: {PORTRAIT_FRAMING}
Style: Hand-painted stylized PBR game portrait matching Reference Image 2 (faction style anchor), rich painterly brushwork, strong focal readability even when scaled down to 132x132 pixels, crisp rim light separating silhouette from soft atmospheric depth-of-field background.
Strict exclusions: NO text, NO letters, NO UI frame or border (the game engine renders faction UI frames separately), NO split panels, NO watermarks.
```

### 5. Stage 4 — Command Card Icon (`1:1`, `input_references: [portrait_master.png, icon_style_anchor.png]`)
```text
Crisp, high-contrast stylized RTS command-card icon (1:1 square) representing "{DISPLAY_NAME}", directly inspired by the exact silhouette and colors in Reference Image 1.
Centered bold graphic focal subject filling 78% of the frame, clean dark atmospheric radial vignette backdrop, high readability at 48x48 pixels, luminous rim highlight in faction accent color.
Strict exclusions: NO text, NO numbers, NO UI frames or borders, NO cluttered tiny background details.
```

### 6. Building / Resource Turnaround Sheet (`16:9`, `input_references: [style_anchor.png]`)
```text
{FACTION_PROMPT_PREFIX}
Professional 3D game-production Architectural Model Sheet matching the hand-painted stylized PBR art style and materials of Reference Image 1.
Subject: {DISPLAY_NAME} ({ROLE}) — {CORE_CONCEPT}
Silhouette & roof hooks: {SILHOUETTE_HOOKS_BULLETS}
Materials: {MATERIALS_BULLETS}
Layout on a clean flat neutral mid-grey (#7B8088) studio drafting background:
- Left half (largest panel): 35-degree isometric game-camera beauty view showing grounded base skirt, roof silhouette, and glowing emissive accents.
- Top-right: clean Front Elevation orthographic view + Side Elevation orthographic view.
- Bottom-right: Top-Down Roof Plan orthographic view (critical for RTS footprint readability) + small add-on/socket or state detail callout.
Even clear studio lighting revealing all architectural details; NO garbled text, NO watermarks, NO cluttered ground scenery outside the building plinth.
```
