#!/usr/bin/env python3
"""Deterministically scaffold art_source/ from game data and the design bibles.

Creates per-entity folders (spec.json, design.md, approval.json), faction style
anchor metadata/prompts, pipeline_config.json, and UI/biome/icon scaffolds.
Safe to re-run: existing spec.json/design.md are preserved unless --force.
"""
from __future__ import annotations

import argparse
import json
import re
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "art_source"
DESIGN = ROOT / "docs" / "design"

FACTIONS = {
    "earthans": {
        "displayName": "Earthans",
        "ethos": "Silk-and-Ceramic Futurism (Register: Memory)",
        "promptPrefix": "Hand-painted stylized PBR mythic sci-fi RTS art, Earthans Silk-and-Ceramic Futurism: precision porcelain-white composite, glossy imperial lacquer vermilion, dark slate iron-ink, carved celadon jade, brushed gold circuitry, warm amber hearthfire lantern glow; swept pagoda cantilevers, octagonal pavilions, lamellar plates, tall Standards. NO generic western space marines, NO blue crystal shards or sci-fi cliches, NO StarCraft/Blizzard shapes, NO text or watermarks.",
        "palette": [
            {"name": "Ceramic Porcelain White-Ivory", "hex": "#EAE4D7", "roughness": 0.32, "metallic": 0.0},
            {"name": "Imperial Lacquer Vermilion", "hex": "#B83227", "roughness": 0.24, "metallic": 0.0},
            {"name": "Deep Slate Iron-Ink", "hex": "#242B35", "roughness": 0.55, "metallic": 0.2},
            {"name": "Carved Celadon Jade", "hex": "#4E8C75", "roughness": 0.28, "metallic": 0.0},
            {"name": "Circuitry & Filigree Gold", "hex": "#D9A74A", "roughness": 0.28, "metallic": 0.85},
            {"name": "Emissive Lantern Glow", "hex": "#FFB84D", "roughness": 0.3, "metallic": 0.0, "emissive": True},
        ],
        "lighting": "Warm amber lantern key light from front-left, cool slate-blue twilight rim light from behind; blurred lacquered bulkhead or field-camp backdrop.",
    },
    "choir": {
        "displayName": "Choir",
        "ethos": "Bioluminescent Multispecies Biosphere (Register: Succession)",
        "promptPrefix": "Hand-painted stylized PBR mythic sci-fi RTS art, Choir Bioluminescent Multispecies Biosphere: dignified intelligent animals as persons (never mindless monsters or slimy Zerg bugs) wearing symbiotic braided root-harnesses, lichen armor plates, coral resonance beads and glowing fungal crests; deep heartwood bark, living mossy canopy leaf, polished bone/chitin ivory, warm terracotta coral, Understory mint-emerald mycelium glow. Organic asymmetrical curves, petal/shell ribs, branching canopy arches. NO text or watermarks, NO StarCraft/Blizzard shapes.",
        "palette": [
            {"name": "Deep Heartwood Bark", "hex": "#3B2E26", "roughness": 0.84, "metallic": 0.0},
            {"name": "Living Moss & Canopy Leaf", "hex": "#3F7347", "roughness": 0.68, "metallic": 0.0},
            {"name": "Pale Bone / Chitin Ivory", "hex": "#D8CEB8", "roughness": 0.42, "metallic": 0.0},
            {"name": "Warm Terracotta Coral", "hex": "#C96A4B", "roughness": 0.52, "metallic": 0.0},
            {"name": "Understory Mycelium Glow", "hex": "#5BE8A8", "roughness": 0.3, "metallic": 0.0, "emissive": True},
        ],
        "lighting": "Dappled golden-green forest canopy light from above plus crisp mint-cyan mycelial under-glow; blurred living server-tree roots, pollen motes and mist.",
    },
    "rorgh": {
        "displayName": "Rorgh",
        "ethos": "Sacred Machine & Porcelain Reliquary (Register: Communion)",
        "promptPrefix": "Hand-painted stylized PBR mythic sci-fi RTS art, Rorgh Sacred Machine & Porcelain Reliquary: compassionate post-biological chorus, eerie yet tender and liturgical; bone-white glazed porcelain, smoked obsidian glass, burnished liturgical gold filigree, velvet plum-indigo cloth, warm starlight gold Chorus light and faint stained-glass violet optics. Concentric floating halo rings, pointed lancet arches, nested spheres and crescents, censers. NO cold Borg green-black cubes, NO text or watermarks, NO StarCraft/Blizzard shapes.",
        "palette": [
            {"name": "Reliquary Bone-White Ceramic", "hex": "#F2EFE9", "roughness": 0.22, "metallic": 0.0},
            {"name": "Smoked Obsidian Glass", "hex": "#151821", "roughness": 0.10, "metallic": 0.1},
            {"name": "Liturgical Burnished Gold", "hex": "#E5B95C", "roughness": 0.24, "metallic": 0.90},
            {"name": "Velvet Plum-Indigo Trim", "hex": "#3B284D", "roughness": 0.75, "metallic": 0.0},
            {"name": "Chorus Light Emissive", "hex": "#FFE29A", "roughness": 0.2, "metallic": 0.0, "emissive": True},
            {"name": "Stained-Glass Violet Sheen", "hex": "#A88CFF", "roughness": 0.2, "metallic": 0.0, "emissive": True},
        ],
        "lighting": "Soft cathedral-rose halo backlight creating a luminous rim around ceramic cowls, gentle warm golden censer haze from below, obsidian visor reflections.",
    },
    "unwritten": {
        "displayName": "Unwritten",
        "ethos": "Living Blueprint & Escaped Draft (Register: Possibility)",
        "promptPrefix": "Hand-painted stylized PBR mythic sci-fi RTS art, Unwritten Living Blueprint & Escaped Draft: half-solid unfinished sculpted ivory-vellum and plaster, half architectural wireframe with graphite construction lines, glowing cyan blueprint projection planes, sharp vermilion editorial proofreader marks, deep margin void ink. Split/echoed doubled geometry, origami-folded parchment planes, floating compass arcs, unfinished exposed cross-sections, hovering ink-nib silhouettes. NO text words or watermarks, NO StarCraft/Blizzard shapes.",
        "palette": [
            {"name": "Sculpted Unfinished Ivory / Vellum", "hex": "#EFE7D6", "roughness": 0.72, "metallic": 0.0},
            {"name": "Drafting Graphite Charcoal", "hex": "#2B303A", "roughness": 0.65, "metallic": 0.1},
            {"name": "Blueprint Projection Cyan", "hex": "#4FE3FF", "roughness": 0.3, "metallic": 0.0, "emissive": True},
            {"name": "Editor's Redline Vermilion", "hex": "#F04E37", "roughness": 0.45, "metallic": 0.0, "emissive": True},
            {"name": "Margin Void Ink", "hex": "#101722", "roughness": 0.8, "metallic": 0.0},
        ],
        "lighting": "High-contrast studio architectural light over a subtle parchment-grid drafting table backdrop, faint cyan construction geometry orbiting, tiny red editorial margin tag.",
    },
    "curator": {
        "displayName": "The Long Garden & The Curator",
        "ethos": "Precursor / Neutral Language — ancient, quiet, astronomical, melancholic",
        "promptPrefix": "Hand-painted stylized PBR mythic sci-fi RTS art, Long Garden precursor neutral language: weathered dark basalt inlaid with pale patinated bronze astrolabe rings, cool moonlit alabaster, condensed white-gold starlight lumen, quiet void; ancient astronomical, melancholic, weather-worn. Soil and starlight only, NO generic blue crystals or sci-fi gas geysers, NO text or watermarks, NO StarCraft/Blizzard shapes.",
        "palette": [
            {"name": "Basalt", "hex": "#2A2F36", "roughness": 0.8, "metallic": 0.0},
            {"name": "Patinated Astrolabe Bronze", "hex": "#9C845B", "roughness": 0.45, "metallic": 0.75},
            {"name": "Moonlit Alabaster", "hex": "#D6DCE2", "roughness": 0.5, "metallic": 0.0},
            {"name": "Starlight Lumen", "hex": "#FFF2C2", "roughness": 0.2, "metallic": 0.0, "emissive": True},
            {"name": "Quiet Void", "hex": "#090C12", "roughness": 0.9, "metallic": 0.0},
        ],
        "lighting": "Quiet moonlit starlight framing dark weathered basalt and bronze astrolabe rings; melancholic ancient astronomical atmosphere.",
    },
}

CHARACTERS = [
    ("chancellor_wen_sora", "Chancellor Wen Sora", "earthans", "Late-40s diaspora stateswoman of steel and quiet burden; silver-streaked hair pinned with a carved celadon jade comb, high-collared ivory-porcelain and lacquer-red ceremonial mantle with subtle gold memory-circuit embroidery; warm amber bridge lighting, cool starlight rim."),
    ("general_han_rui", "General Han Rui", "earthans", "Seasoned 50s field commander; sharp weathered features, neat close-cropped hair, worn porcelain-and-slate lamellar commander's gorget with subtle battle scratches, calm honorable gaze; warm field-lantern lighting against blurred war-camp banners."),
    ("archivist_ye", "Archivist Ye", "earthans", "Thoughtful 60s scholar-keeper of the Concord Memory archives; gentle luminous eyes behind delicate round gold-wire diagnostic lenses, dark slate robes draped with glowing golden memory-scroll ribbons; soft amber archival holo-glyphs floating in foreground."),
    ("sable_of_nine_flights", "Sable-of-Nine-Flights", "choir", "Expressive, sharp-witted raven-corvid speaker in 3/4 portrait; sleek iridescent blue-black feathers accented with mineral-dyed teal tips, delicate braided vine-and-coral acoustic band across the breast, skeptical piercing dark eye; dappled canopy mist light."),
    ("mother_thistle", "Mother Thistle", "choir", "Monumental, ancient mammoth matriarch framed closely on her wise weathered brow, gentle amber eye, mossy forehead garlands, and massive ivory tusks ringed with carved heartwood protector bands; warm golden-green forest shafts behind."),
    ("the_understory", "the Understory", "choir", "Not a human face! A serene, luminous living botanical server-heart: intertwining silvery heartwood roots weaving into an intricate glowing emerald-and-gold mycelial neural mandala inside an ancient hollow tree-trunk, gentle bioluminescent pollen drifting outward."),
    ("the_first_voice", "the First Voice", "rorgh", "Deeply tired, profoundly gentle elder reliquary presence; tall smooth bone-white porcelain cowl framed by a subtle fractured-and-repaired kintsugi gold seam, soft warm golden starlight glowing peacefully across a curved smoked-obsidian faceplate, delicate halo arc behind."),
    ("cantor_ilun", "Cantor Ilun", "rorgh", "Former Earthan volunteer: white Rorgh porcelain cowl and golden Chorus filigree gracefully merged with a visible translucent amber-jade cheek inlay and a faint Earthan lacquer scarf-ribbon tucked beneath her collar; warm compassionate gaze."),
    ("the_overchorus", "the Overchorus", "rorgh", "Hardline internal faction: three interlocking overlapping porcelain visors arranged in austere symmetrical triad beneath a blindingly bright razor-edged gold starburst halo and harsh cold violet-gold refraction — imposing, uncompromising unity."),
    ("quill", "Quill", "unwritten", "Youthful, earnest escaped possibility; agile unfinished ivory-plaster features mostly solid around bright curious cyan-lit eyes, delicate graphite sketch lines trailing off windswept hair and folded parchment scout-collar, small vermilion margin mark on lapel."),
    ("the_draughtsman", "the Draughtsman", "unwritten", "Wise, melancholic founder of the Unwritten; older classical-sculpture alabaster visage half-merged with intricate compass arcs and blueprint elevation lines, holding a glowing cyan drafting divider near the lower frame, calm philosophical eyes."),
    ("the_redactor", "the Redactor", "unwritten", "Cold, surgical hardliner; razor-sharp angular unfinished marble mask bisected cleanly by a vivid vermilion redline strike-bar, stark empty graphite-hatched eyes glowing harsh cyan-white, razor-edged origami collar and floating editorial brackets."),
    ("the_curator", "the Curator", "curator", "Ancient, sorrowful, archaic guardian AI of the Long Garden — a wound with a job description. A symmetrical weathered-basalt and moonlit-alabaster precursor astrolabe visage surrounded by slowly drifting patinated-bronze orbital rings representing the nine Hearthline worlds, with one cracked segment fading into the dark starless Quiet."),
]

BIOMES = [
    ("hearthline_meadow", "Hearthline Meadow", "Muted mossy highland grass, soft terraced loam footpaths, subtle wildflower/pebble macro variation; translucent turquoise shallows with pebble bed and white ford foam, Prussian-teal deep river; layered slate-grey cliffs; warm golden late-morning Hearth sunlight with cool sky fill."),
    ("drowned_terrace", "Drowned Terrace", "Pale coastal limestone flagstones, damp mossy beach sand, weathered tidal steps; vivid aquamarine reef shallows with coral/sand caustics and deep sapphire open bay; sea-carved pale limestone cliffs; bright crisp coastal afternoon light."),
    ("highland_canal", "Highland Canal", "Cool alpine slate-grass plateaus, carved stone canal embankments, dressed cobblestone ramps; clear glacier-jade canal shallows and dark steel-blue deep reservoirs; sharp dark basalt vertical strata with bronze precursor drainage vents; crisp high-altitude sun."),
    ("glass_flats", "Glass Flats", "Pale wind-swept salt-slate and subtly reflective vitrified glass dust, faint precursor grid scars; silvery-cyan mirror shallows and deep midnight-indigo basins; fractured obsidian-glass ridges; cool ethereal silver-gold twilight lighting."),
    ("ember_basin", "Ember Basin", "Dark volcanic ash-loam veined with sprouting bright green fire-renewal moss and warm slate; smoky bronze-teal mineral ponds and deep charcoal thermal waters; cracked charcoal basalt with warm under-glow seams; dramatic amber-ochre dusk sun."),
    ("ninefold_sanctum", "Ninefold Sanctum", "Ancient Long Garden mosaic paving half-reclaimed by living moss, concentric bronze astrolabe floor inlays; luminous clear starlight-reflecting canals and deep cosmos-blue central lake; monumental carved precursor stone terraces; dramatic dying-star golden-amber key light with violet Quiet shadows."),
]

ROSETTA = ["earthans.banner_guard", "choir.wolfpack", "rorgh.willbearer", "unwritten.skirmisher"]


def slugify(game_id: str) -> str:
    return game_id.replace(".", "_")


def load_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, data) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def write_text(path: Path, text: str, force: bool = False) -> None:
    if path.exists() and not force:
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text.rstrip() + "\n", encoding="utf-8")


def parse_units_bible():
    text = (DESIGN / "02-unit-and-character-roster-bible.md").read_text(encoding="utf-8")
    sections = {}
    pattern = re.compile(r"^###\s+\d+\.\d+\s+`([^`]+)`\s+—\s+(.+?)\s+\*\((.*?)\)\*\s*$", re.M)
    matches = list(pattern.finditer(text))
    for i, m in enumerate(matches):
        start = m.start()
        end = matches[i + 1].start() if i + 1 < len(matches) else len(text)
        block = text[start:end].split("\n## ", 1)[0].strip()
        # split next top-level "## " section if any
        block = re.split(r"\n##\s+", block, maxsplit=1)[0].strip()
        fields = {}
        for bm in re.finditer(r"^\*\s+\*\*(.+?):\*\*\s*(.+)$", block, re.M):
            fields[bm.group(1).strip()] = bm.group(2).strip()
        sections[m.group(1)] = {
            "displayName": m.group(2).strip(),
            "roleLine": m.group(3).strip(),
            "fields": fields,
            "block": block,
        }
    return sections


def parse_characters_bible():
    text = (DESIGN / "02-unit-and-character-roster-bible.md").read_text(encoding="utf-8")
    rows = {}
    for line in text.splitlines():
        if re.match(r"^\|\s*\d+\s*\|", line) and "**" in line:
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if len(cells) >= 4:
                name = re.sub(r"\*\*", "", cells[1]).strip()
                rows[name] = cells[3]
    return rows


def parse_buildings_bible():
    text = (DESIGN / "03-buildings-resources-and-world-bible.md").read_text(encoding="utf-8")
    rows = {}
    for line in text.splitlines():
        if "`" not in line or not line.lstrip().startswith("|"):
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) < 6:
            continue
        m = re.match(r"`([a-z0-9_.]+)`", cells[1])
        if not m:
            continue
        game_id = m.group(1)
        rows[game_id] = {
            "nameRole": re.sub(r"\*\*|\*", "", cells[2]).strip(),
            "architecture": cells[3],
            "portrait": cells[4],
            "budgetHooks": cells[5],
        }
    return rows


def parse_character_from_rows(name):
    # fallback mapping for the 13th design character (Overchorus is in the doc table)
    return None


def make_anchor(force: bool) -> None:
    for slug, info in FACTIONS.items():
        d = ART / "_anchors" / slug
        d.mkdir(parents=True, exist_ok=True)
        write_text(d / "prompt_prefix.txt", info["promptPrefix"], force)
        palette = {
            "schemaVersion": 1,
            "faction": slug,
            "displayName": info["displayName"],
            "ethos": info["ethos"],
            "license": "CC-BY-SA-4.0",
            "palette": info["palette"],
            "lightingMood": info["lighting"],
        }
        if force or not (d / "palette.json").exists():
            write_json(d / "palette.json", palette)
        spec = {
            "schemaVersion": 1,
            "entityKind": "anchor",
            "gameId": f"anchor.{slug}",
            "slug": f"anchor_{slug}",
            "race": slug,
            "displayName": f"{info['displayName']} Faction Style Anchor",
            "role": "Faction Style & Material Anchor Board",
            "silhouetteClass": "faction_style_anchor_board",
            "visualDesign": {
                "coreConcept": f"Master style board and material callout sheet for {info['displayName']} — {info['ethos']}.",
                "palette": info["palette"],
                "lightingMood": info["lighting"],
                "promptPrefix": info["promptPrefix"],
            },
            "openRouter": {
                "styleAnchor": f"art_source/_anchors/{slug}/style_anchor.png",
                "turnaroundAspectRatio": "16:9",
                "portraitAspectRatio": "1:1",
            },
        }
        write_json(d / "spec.json", spec)
        approval = {
            "schemaVersion": 1,
            "gameId": f"anchor.{slug}",
            "artifacts": {
                "style_anchor": {
                    "path": "style_anchor.png",
                    "status": "approved" if (d / "style_anchor.png").exists() else "pending",
                    "model": None,
                    "seed": None,
                    "inputReferences": [],
                    "approvedAt": None,
                    "reviewerNotes": "Faction style anchor board; lock before generating entity turnarounds.",
                }
            },
        }
        if not (d / "approval.json").exists() or force:
            write_json(d / "approval.json", approval)


def make_entity(entity_kind, race, slug, game_id, display_name, role, core_concept, silhouette_hooks, portrait_framing,
                team_color_zones, materials, design_md, tri_budget, texture_res, required_nodes, required_materials,
                planned_clips, extra_artifacts=None, force=False):
    if entity_kind == "unit":
        base = ART / "units" / race / slug
    elif entity_kind == "building":
        base = ART / "buildings" / race / slug
    elif entity_kind == "addon":
        base = ART / "addons" / slug
    elif entity_kind == "resource":
        base = ART / "resources" / slug
    elif entity_kind == "prop":
        base = ART / "props" / slug
    elif entity_kind == "character":
        base = ART / "characters" / slug
    elif entity_kind == "biome":
        base = ART / "biomes" / slug
    else:
        base = ART / "misc" / slug
    (base / "2d").mkdir(parents=True, exist_ok=True)
    if entity_kind in ("unit", "building", "addon", "resource", "prop"):
        (base / "3d").mkdir(parents=True, exist_ok=True)
    style_anchor = f"art_source/_anchors/{race if race in FACTIONS else 'curator'}/style_anchor.png"
    spec = {
        "schemaVersion": 1,
        "entityKind": entity_kind,
        "gameId": game_id,
        "slug": slug,
        "race": race,
        "displayName": display_name,
        "role": role,
        "silhouetteClass": f"{entity_kind}_{slug}",
        "visualDesign": {
            "coreConcept": core_concept,
            "silhouetteHooks": silhouette_hooks,
            "materials": materials,
            "teamColorZones": team_color_zones,
            "portraitFraming": portrait_framing,
        },
        "model3d": {
            "triangleBudget": tri_budget,
            "textureResolution": texture_res,
            "requiredMaterials": required_materials,
            "requiredNodes": required_nodes,
            "plannedClips": planned_clips,
        },
        "openRouter": {
            "styleAnchor": style_anchor,
            "turnaroundAspectRatio": "16:9",
            "portraitAspectRatio": "1:1",
            "iconAspectRatio": "1:1",
        },
    }
    if force or not (base / "spec.json").exists():
        write_json(base / "spec.json", spec)
    write_text(base / "design.md", design_md, force)
    artifacts = {}
    if entity_kind in ("unit", "building", "addon", "resource", "prop"):
        artifacts["turnaround_sheet"] = {"path": "2d/turnaround_sheet.png", "status": "pending", "model": None, "seed": None, "inputReferences": [style_anchor], "approvedAt": None, "reviewerNotes": ""}
        artifacts["portrait_master"] = {"path": "2d/portrait_master.png", "status": "pending", "model": None, "seed": None, "inputReferences": [f"art_source/{entity_kind}s/{race}/{slug}/2d/turnaround_sheet.png" if entity_kind in ("unit", "building") else f"art_source/{entity_kind}s/{slug}/2d/turnaround_sheet.png", style_anchor], "approvedAt": None, "reviewerNotes": ""}
        artifacts["icon_master"] = {"path": "2d/icon_master.png", "status": "pending", "model": None, "seed": None, "inputReferences": [f"art_source/{entity_kind}s/{race}/{slug}/2d/portrait_master.png" if entity_kind in ("unit", "building") else f"art_source/{entity_kind}s/{slug}/2d/portrait_master.png"], "approvedAt": None, "reviewerNotes": ""}
        artifacts["model_3d"] = {"path": "3d/export.glb", "status": "pending", "triangles": None, "textureResolution": None, "validatedHooks": [], "approvedAt": None, "reviewerNotes": "Falls back to existing deterministic glTF until a baked model is approved."}
    elif entity_kind == "character":
        artifacts["portrait_master"] = {"path": "2d/portrait_master.png", "status": "pending", "model": None, "seed": None, "inputReferences": [style_anchor], "approvedAt": None, "reviewerNotes": ""}
        artifacts["bust_study"] = {"path": "2d/bust_study.png", "status": "pending", "model": None, "seed": None, "inputReferences": [style_anchor], "approvedAt": None, "reviewerNotes": ""}
    elif entity_kind == "biome":
        artifacts["mood_sheet"] = {"path": "2d/mood_sheet.png", "status": "pending", "model": None, "seed": None, "inputReferences": [style_anchor], "approvedAt": None, "reviewerNotes": ""}
    if extra_artifacts:
        artifacts.update(extra_artifacts)
    approval_path = base / "approval.json"
    if not approval_path.exists() or force:
        write_json(approval_path, {"schemaVersion": 1, "gameId": game_id, "artifacts": artifacts})
    return base / "approval.json"


def ensure_approval_artifact(approval_path: Path, artifact_name: str, artifact: dict) -> None:
    data = load_json(approval_path)
    if artifact_name not in data.setdefault("artifacts", {}):
        data["artifacts"][artifact_name] = artifact
        write_json(approval_path, data)


def scaffold(force: bool = False) -> dict:
    ART.mkdir(exist_ok=True)
    make_anchor(force)
    rosters = load_json(ROOT / "data/races/poc_rosters.json")
    match = load_json(ROOT / "data/match/poc_match.json")
    roster_units = {}
    for race in rosters["races"]:
        for u in race["units"]:
            roster_units[u["id"]] = (race["id"], u)
    units_bible = parse_units_bible()
    buildings_bible = parse_buildings_bible()
    chars_bible = parse_characters_bible()

    counts = {"anchor": len(FACTIONS), "unit": 0, "building": 0, "addon": 0, "resource": 0, "prop": 0, "character": 0, "biome": 0, "icon": 0}

    for game_id, stats in match["unitStats"].items():
        race, roster = roster_units.get(game_id, (game_id.split(".")[0], {"name": game_id.split(".")[-1].replace("_", " ").title(), "role": "Unit"}))
        bible = units_bible.get(game_id, {})
        fields = bible.get("fields", {})
        display = bible.get("displayName") or roster.get("name", game_id)
        role_line = bible.get("roleLine") or roster.get("role", "Unit")
        role = role_line.split("|")[0].strip()
        core = fields.get("Visual Concept", f"{display} — {role}.")
        hooks_raw = fields.get("Silhouette Hook", "Distinct readable RTS silhouette.")
        hooks = [hooks_raw]
        portrait = fields.get("Selection Portrait", f"Heroic chest-up selection portrait of {display}.")
        team = fields.get("Team-Color (`Owner*`) & Rig Hooks") or fields.get("Team-Color & Rig Hooks") or fields.get("Team-Color & Rig Hooks:") or fields.get("Water & Rig Hooks") or "OwnerPrimary banner/trim; OwnerSecondary sash/panel; OwnerAccent glowing emblem."
        block = bible.get("block") or f"# {display}\n\n## Visual concept\n{core}\n\n## Silhouette hook\n{hooks_raw}\n\n## Selection portrait\n{portrait}\n\n## Team color and rig\n{team}"
        materials = [
            "Satin porcelain/ivory ceramic" if race == "earthans" else ("Living heartwood, moss, chitin and bioluminescent mycelium" if race == "choir" else ("Glazed porcelain, smoked obsidian and burnished gold" if race == "rorgh" else "Unfinished ivory-vellum, graphite, cyan blueprint and vermilion redline")),
            f"Team-color zones: {team}",
        ]
        tri_match = re.search(r"([\d,]+)\s*tris", role_line)
        tri = int(tri_match.group(1).replace(",", "")) if tri_match else 1800
        approval = make_entity("unit", race, game_id.split(".", 1)[1], game_id, display, role, core, hooks, portrait,
                               team, materials, block, tri, 1024,
                               ["Root", "LegL", "LegR", "Muzzle", "Glow"] if roster.get("movementClass") != "air" else ["Root", "WingL", "WingR", "Muzzle", "Glow"],
                               ["BodyPBR", "OwnerPrimary", "OwnerSecondary", "OwnerAccent"],
                               ["idle", "move", "attack", "death"], force=force)
        # enrich spec with simReference/scale
        spec_path = approval.parent / "spec.json"
        spec = load_json(spec_path)
        spec["simReference"] = {
            "movementClass": roster.get("movementClass", "terrestrial"),
            "radiusTiles": roster.get("radius", 0.25),
            "mass": roster.get("mass", 1.0),
            "supply": roster.get("supply", 1),
            "loam": roster.get("loam", 0),
            "lumen": roster.get("lumen", 0),
            "maxHp": stats.get("maxHp"),
            "armor": stats.get("armor"),
            "tags": stats.get("tags", []),
            "abilities": stats.get("abilities", []),
        }
        spec["scale"] = {"heightMeters": 2.15 if roster.get("movementClass") == "terrestrial" else 2.6, "footprintDiameterTiles": round(roster.get("radius", 0.25) * 2, 2)}
        spec["rosettaStone"] = game_id in ROSETTA
        write_json(spec_path, spec)
        counts["unit"] += 1

    for b in match["buildings"]:
        race = b["race"]
        slug = b["id"].split(".", 1)[1]
        bib = buildings_bible.get(b["id"], {})
        name = b["name"]
        role = b.get("role", "building")
        arch = bib.get("architecture") or f"A {role} structure for {race}: {name}."
        portrait = bib.get("portrait") or f"Heroic architectural portrait of the {name} with faction materials and glowing accents."
        budget = bib.get("budgetHooks") or ""
        tri_match = re.search(r"([\d,]+)\s*tris", budget)
        tri = int(tri_match.group(1).replace(",", "")) if tri_match else 3000
        hooks = [arch]
        materials = ["Faction architectural PBR materials", "OwnerPrimary / OwnerSecondary / OwnerAccent zones"]
        block = f"# {name} (`{b['id']}`)\n\n## Role\n{role} — cost {b.get('loam', 0)} Loam / {b.get('lumen', 0)} Lumen, {b.get('maxHp', 0)} HP.\n\n## Silhouette & Architecture\n{arch}\n\n## Selection Portrait\n{portrait}\n\n## Tri Budget & Hooks\n{budget or '3000 tris; Root, Spin, Glow'}\n\n## Grounding Rules\nBase skirt 0.15 tiles below y=0; roof-first readability; live construction/training/damage states; see Vol. 3."
        approval = make_entity("building", race, slug, b["id"], name, role, arch, hooks, portrait,
                               "OwnerPrimary roof eaves/banners; OwnerSecondary trim/fascia; OwnerAccent glowing seal/emblem.",
                               materials, block, tri, 2048, ["Root", "Spin", "Glow"], ["BuildingPBR", "OwnerPrimary", "OwnerSecondary", "OwnerAccent"],
                               ["idle", "build_scaffold"], force=force)
        spec_path = approval.parent / "spec.json"
        spec = load_json(spec_path)
        spec["simReference"] = {k: v for k, v in b.items() if k not in ("id", "race", "name") and not isinstance(v, (dict, list))}
        spec["simReference"]["trains"] = b.get("trains", [])
        spec["simReference"]["researches"] = b.get("researches", [])
        spec["simReference"]["addons"] = b.get("addons", [])
        spec["scale"] = {"footprintDiameterTiles": round(b.get("radius", 1.0) * 2, 2), "baseSkirtDepthTiles": 0.15}
        write_json(spec_path, spec)
        counts["building"] += 1

    for a in match["addons"]:
        race = a["race"]
        slug = a["id"]
        display = a["name"]
        desc = a.get("description", "Production/tech add-on")
        arch = desc
        portrait = f"Tight architectural close-up of the {display} add-on, matching its parent building's faction materials and glowing accent."
        block = f"# {display} (`{a['id']}`)\n\n## Role\n{desc}\nAttaches to `{a.get('attachesTo', '')}`; cost {a.get('loam', 0)} Loam / {a.get('lumen', 0)} Lumen, {a.get('maxHp', 0)} HP.\n\n## Visual Direction\n{arch}\n\n## Selection Portrait\n{portrait}"
        approval = make_entity("addon", race, slug, a["id"], display, "Add-on", arch, [arch], portrait,
                               "OwnerPrimary outer trim; OwnerSecondary base band; OwnerAccent glowing core.",
                               ["Snap-on faction materials matching parent building"], block, 1100, 1024, ["Root", "Glow"],
                               ["AddonPBR", "OwnerPrimary", "OwnerSecondary"], ["idle"], force=force)
        spec_path = approval.parent / "spec.json"
        spec = load_json(spec_path)
        spec["simReference"] = {k: v for k, v in a.items() if k not in ("id", "race", "name", "description")}
        write_json(spec_path, spec)
        counts["addon"] += 1

    # Resources / props
    resource_defs = [
        ("resource", "neutral", "loam_bed", "loam_bed", "Loam Bed", "Common Resource Node (Loam)",
         "Stepped organic dark-peat terraced living soil mound ringed by smooth river-worn basalt border stones, topped with lush celadon-jade shoots, curling miniature ferns and slow upward-drifting emerald-gold nutrient spore motes.",
         ["Terraced living soil mound with jade shoots and nutrient motes"],
         "Rich painterly close-up of dark terraced living Hearthline soil sprouting luminous jade botanical shoots with warm floating golden-green motes.",
         "owner_primary: Loam shoots glow; owner_secondary: border stones; owner_accent: nutrient motes.",
         ["Dark peat soil", "River-worn basalt", "Celadon jade botanical shoots", "Emerald-gold motes"], "curator", 1400),
        ("resource", "neutral", "hearthwell", "hearthwell", "Hearthwell", "Rare Resource Node (Lumen; requires Hearthtap)",
         "Sunken circular Long Garden precursor basin carved from weathered dark basalt and inlaid with patinated bronze astrolabe arcs, filled with luminous swirling white-gold liquid starlight (Lumen) and ringed by gently levitating starlight droplets orbiting above the pool. Strictly soil-and-starlight aesthetic — NO sci-fi gas geysers or generic blue crystal spikes.",
         ["Carved stepped dark basalt rim with bronze astrolabe rings", "Radiant swirling white-gold liquid starlight pool visible from 35-degree RTS camera", "Levitating ring of luminous starlight droplets (SpinShards)"],
         "Mesmerizing close-up 3/4 view down into the carved dark-basalt and patinated-bronze Hearthwell basin brimming with luminous swirling white-gold liquid starlight, delicate floating golden light motes drifting upward into cool twilight shadow.",
         "owner_primary: bronze astrolabe ring inlays; owner_secondary: basalt rim; owner_accent: starlight motes.",
         ["Weathered dark precursor basalt (#2A2F36)", "Patinated ancient bronze astrolabe inlays (#9C845B)", "Swirling incandescent white-gold condensed starlight (#FFF2C2 / #FFD97D emissive)"], "curator", 1600),
    ]
    for kind, race, slug, game_id, display, role, core, hooks, portrait, team, materials, anchor_race, tri in resource_defs:
        block = f"# {display} (`{slug}`)\n\n## Role\n{role}\n\n## Visual Concept\n{core}\n\n## Silhouette Hooks\n" + "\n".join(f"- {h}" for h in hooks) + f"\n\n## Selection Portrait\n{portrait}\n\n## Depletion State\nSee Vol. 3 resource states (full / half-harvested / depleted). No generic blue crystals or sci-fi gas geysers."
        extra = {}
        if slug == "loam_bed":
            extra["portrait_depleted"] = {"path": "2d/portrait_depleted.png", "status": "pending", "model": None, "seed": None, "inputReferences": [], "approvedAt": None, "reviewerNotes": "Depleted state portrait: quiet desaturated bare excavated soil basin with dormant mossy border stones."}
        if slug == "hearthwell":
            extra["portrait_depleted"] = {"path": "2d/portrait_depleted.png", "status": "pending", "model": None, "seed": None, "inputReferences": [], "approvedAt": None, "reviewerNotes": "Depleted state portrait: dark quiet empty precursor stone well with extinguished bronze rings under cold shadow."}
        make_entity(kind, anchor_race, slug, game_id, display, role, core, hooks, portrait, team, materials, block, tri, 1024,
                    ["Root", "SpinShards", "GlowCore"] if slug == "hearthwell" else ["Root", "Glow"], ["BasaltBronzePBR", "LumenLiquidEmissive"] if slug == "hearthwell" else ["LoamPBR", "ShootsPBR"], ["idle_active", "depleted"], extra_artifacts=extra, force=force)
        counts["resource"] += 1

    prop_defs = [
        ("watchtower", "Precursor Astrolabe Watchtower", "Precursor neutral map object: slender weathered basalt-and-bronze pillar supporting a suspended floating astrolabe sighting sphere inside concentric bronze rings (Spin). Sphere and capture ring shift from cool alabaster to team color or pulse amber when contested.",
         "Heroic architectural portrait of a weathered basalt-and-bronze precursor watchtower with a luminous floating astrolabe sphere and concentric bronze rings."),
        ("destructible_rocks", "Shattered Basalt Outcrop", "Clustered angular dark-slate volcanic/precursor ruin boulders wedged with mossy cracks and bronze surveyor pins; cracks appear below 50% HP and collapse into rubble decals when destroyed.",
         "Dramatic close-up of clustered angular dark basalt ruin boulders with mossy cracks and bronze precursor survey pins."),
        ("bridge_segments", "Modular Hearthline Span Bridges", "Warm weathered timber-and-dressed-sandstone bridge deck segments with low carved side-parapets, bronze bollard lanterns at bridgeheads and stone piers plunging into water; unmistakable from shallow fords.",
         "Warm golden-hour close-up of a weathered sandstone-and-timber Hearthline bridge with bronze lantern bollards over turquoise water."),
    ]
    for slug, display, core, portrait in prop_defs:
        block = f"# {display} (`{slug}`)\n\n## Visual Direction\n{core}\n\n## Selection Portrait\n{portrait}"
        make_entity("prop", "curator", slug, slug, display, "Neutral Map Object", core, [core], portrait,
                    "team controller color on watchtower rings/optics", ["Basalt", "Patinated bronze", "Weathered timber", "Sandstone"], block,
                    1600, 1024, ["Root", "Spin", "Glow"], ["PropPBR"], ["idle"], force=force)
        counts["prop"] += 1

    # Characters
    for idx, (slug, name, race, brief) in enumerate(CHARACTERS, 1):
        block = f"# {name} (`{slug}`)\n\n## Faction\n{race}\n\n## Portrait Brief\n{brief}\n\n## Deliverables\nSelection portrait `2d/portrait_master.png` (1024x1024 -> 256x256 runtime) and optional bust study; conditioned on faction Style Anchor."
        anchors = [f"art_source/_anchors/{race}/style_anchor.png"]
        make_entity("character", race, slug, f"character.{slug}", name, "Campaign Character Portrait", brief, [brief], brief,
                    "faction portrait accents", [f"{race} faction style anchor materials"], block, 0, 1024, [], [],
                    [], extra_artifacts={}, force=force)
        # refresh approval input references and speaker mapping
        p = ART / "characters" / slug / "approval.json"
        data = load_json(p)
        for art in data["artifacts"].values():
            art["inputReferences"] = anchors
        write_json(p, data)
        sp = ART / "characters" / slug / "spec.json"
        spec = load_json(sp)
        spec["speakerId"] = name
        spec["openRouter"]["styleAnchor"] = anchors[0]
        write_json(sp, spec)
        counts["character"] += 1

    # Biomes
    for slug, name, brief in BIOMES:
        block = f"# {name} biome (`{slug}`)\n\n## Mood & Palette Brief\n{brief}\n\n## Deliverables\n16:9 biome mood sheet + seamless terrain/water tile textures; feeds WorldView3D biome splatmap/water shader."
        make_entity("biome", "curator", slug, f"biome.{slug}", name, "Map Biome", brief, [brief], brief,
                    "biome ground textures", ["terrain/water PBR tiles"], block, 0, 1024, [], [], [], force=force)
        counts["biome"] += 1

    # UI main menu key art specs
    ui_main = ART / "ui" / "main_menu"
    ui_main.mkdir(parents=True, exist_ok=True)
    keyart = [
        ("bg_hearthline_default", "The glowing dying golden star Hearth framed by the ancient bronze precursor orbital ring of the Long Garden over a misty jade-and-water valley; left third intentionally dark/quiet negative space so title and navigation rail remain legible."),
        ("bg_earthans", "Sweeping porcelain-and-vermilion Dragon Junk fleet and terraced pagoda sky-docks floating above golden lantern clouds; left third dark/quiet for title/nav negative space."),
        ("bg_choir", "Towering bioluminescent Hearthroot cathedral-forest with a Skyherd gliding over turquoise shallows and a Mammoth herd below; left third dark/quiet."),
        ("bg_rorgh", "Floating bone-white porcelain Reliquary spires and golden Procession rings suspended above mirrored obsidian water under warm cathedral starlight; left third dark/quiet."),
        ("bg_unwritten", "Half-drawn soaring ivory Cathedral emerging out of glowing cyan architectural blueprint lines and floating vermilion proof-marks at the edge of the starry Margin; left third dark/quiet."),
    ]
    for slug, brief in keyart:
        folder = ui_main / slug
        folder.mkdir(parents=True, exist_ok=True)
        write_json(folder / "spec.json", {
            "schemaVersion": 1, "entityKind": "keyart", "gameId": f"ui.main_menu.{slug}", "slug": slug,
            "race": "curator" if slug.endswith("default") else ("earthans" if "earthans" in slug else ("choir" if "choir" in slug else ("rorgh" if "rorgh" in slug else "unwritten"))),
            "displayName": slug.replace("bg_", "").replace("_", " ").title(),
            "role": "Main Menu Key Art (16:9, 1920x1080)",
            "visualDesign": {"coreConcept": brief, "silhouetteHooks": ["16:9 panoramic key art with dark quiet left third"], "portraitFraming": brief},
            "openRouter": {"styleAnchor": f"art_source/_anchors/{'curator' if slug.endswith('default') else slug.split('_')[1]}/style_anchor.png", "turnaroundAspectRatio": "16:9"},
        })
        write_text(folder / "design.md", f"# {slug}\n\n## Brief\n{brief}", force)
        if not (folder / "approval.json").exists() or force:
            write_json(folder / "approval.json", {"schemaVersion": 1, "gameId": f"ui.main_menu.{slug}", "artifacts": {"key_art": {"path": "key_art.png", "status": "pending", "model": None, "inputReferences": [], "approvedAt": None, "reviewerNotes": ""}}})

    ui_skins = ART / "ui" / "hud_skins"
    for race in ["earthans", "choir", "rorgh", "unwritten"]:
        p = ui_skins / race
        p.mkdir(parents=True, exist_ok=True)
        write_json(p / "spec.json", {"schemaVersion": 1, "entityKind": "hud_skin", "gameId": f"ui.hud_skins.{race}", "slug": race, "race": race, "displayName": f"{FACTIONS[race]['displayName']} HUD Skin", "role": "Faction Battle HUD 9-slice skin", "palette": FACTIONS[race]["palette"]})
        if not (p / "approval.json").exists() or force:
            write_json(p / "approval.json", {"schemaVersion": 1, "gameId": f"ui.hud_skins.{race}", "artifacts": {"chrome_kit": {"path": "chrome_kit.png", "status": "pending", "reviewerNotes": "9-slice frame kit."}}})

    # Ability / upgrade / resource emblems scaffold
    for kind, items in [("icons_abilities", match["abilities"]), ("icons_upgrades", match["upgrades"])]:
        base = ART / "ui" / kind
        base.mkdir(parents=True, exist_ok=True)
        for item in items:
            gid = item["id"]
            folder = base / gid.replace(".", "_")
            folder.mkdir(parents=True, exist_ok=True)
            desc = item.get("description") or item.get("name") or gid
            write_json(folder / "spec.json", {"schemaVersion": 1, "entityKind": "ability_icon" if "abilities" in kind else "upgrade_icon", "gameId": gid, "slug": gid.replace(".", "_"), "race": item.get("race", "neutral"), "displayName": item.get("name", gid), "role": kind, "visualDesign": {"coreConcept": desc, "portraitFraming": f"Crisp high-contrast stylized RTS command-card icon representing {item.get('name', gid)}: {desc}. Centered bold graphic focal subject filling 78% of frame, dark atmospheric radial vignette backdrop, luminous faction accent rim, no text, no borders."}})
            write_text(folder / "design.md", f"# {item.get('name', gid)} (`{gid}`)\n\n{desc}\n\nIcon brief: centered bold emblem on dark radial vignette, readable at 48x48, no text or borders.", force)
            if not (folder / "approval.json").exists() or force:
                write_json(folder / "approval.json", {"schemaVersion": 1, "gameId": gid, "artifacts": {"icon_master": {"path": "icon_master.png", "status": "pending", "model": None, "inputReferences": [], "approvedAt": None, "reviewerNotes": ""}}})
            counts["icon"] += 1

    # pipeline config
    config = {
        "schemaVersion": 1,
        "license": "CC-BY-SA-4.0",
        "apiBaseUrl": "https://openrouter.ai/api/v1",
        "imagesEndpoint": "/images",
        "modelsEndpoint": "/images/models",
        "modelsCacheHours": 24,
        "budget": {
            "maxRunCostUsd": 5.0,
            "maxTotalSpendUsd": 18.0,
            "estimateUsd": {
                "google/gemini-3.1-flash-image": {"16:9": 0.09, "1:1": 0.08},
                "google/gemini-3-pro-image": {"16:9": 0.18, "1:1": 0.16},
                "google/gemini-3.1-flash-lite-image": {"16:9": 0.05, "1:1": 0.045},
                "bytedance-seed/seedream-5-0-flash": {"16:9": 0.02, "1:1": 0.02},
                "meta/muse-image-2": {"16:9": 0.012, "1:1": 0.012}
            }
        },
        "tiers": {
            "anchor": {"model": "google/gemini-3.1-flash-image", "resolution": "1K", "aspectRatio": "16:9", "candidates": 1},
            "turnaround": {"model": "google/gemini-3-pro-image", "resolution": "1K", "aspectRatio": "16:9", "candidates": 2},
            "portrait": {"model": "google/gemini-3.1-flash-image", "resolution": "1K", "aspectRatio": "1:1", "candidates": 1},
            "icon": {"model": "google/gemini-3.1-flash-image", "resolution": "512", "aspectRatio": "1:1", "candidates": 1},
            "orthos": {"model": "google/gemini-3.1-flash-image", "resolution": "1K", "aspectRatio": "1:1", "candidates": 1},
            "character": {"model": "google/gemini-3.1-flash-image", "resolution": "1K", "aspectRatio": "1:1", "candidates": 1},
            "biome": {"model": "google/gemini-3.1-flash-image", "resolution": "1K", "aspectRatio": "16:9", "candidates": 1},
            "keyart": {"model": "google/gemini-3.1-flash-image", "resolution": "1K", "aspectRatio": "16:9", "candidates": 2},
            "ability_icon": {"model": "google/gemini-3.1-flash-image", "resolution": "512", "aspectRatio": "1:1", "candidates": 1},
            "upgrade_icon": {"model": "google/gemini-3.1-flash-image", "resolution": "512", "aspectRatio": "1:1", "candidates": 1},
        },
        "defaults": {"resolution": "1K", "aspectRatio": "16:9", "candidates": 1},
    }
    write_json(ART / "pipeline_config.json", config)
    staging = ART / "_staging"
    staging.mkdir(parents=True, exist_ok=True)
    write_text(staging / ".gitignore", "*\n!.gitignore\n", force=True)
    return counts


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--force", action="store_true", help="Overwrite existing spec/design/approval scaffold files")
    args = ap.parse_args()
    counts = scaffold(force=args.force)
    print("art_source scaffold:", ", ".join(f"{k}={v}" for k, v in counts.items()))
    print("anchors:", ", ".join(FACTIONS.keys()))
    print("rosetta stone units:", ", ".join(ROSETTA))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
