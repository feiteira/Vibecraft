#!/usr/bin/env python3
"""OpenRouter Unified Image API runner for Vibecraft's art_source pipeline.

Implements the CLI described in docs/design/01-asset-folder-and-openrouter-pipeline.md:
  models   [--refresh]
  generate <anchor|turnaround|portrait|orthos|icon|character|biome|keyart|ability_icon|upgrade_icon>
           (--target <id> | --race <race>) [--candidates N] [--dry-run]
  approve  <kind> --target <id> --pick N [--artifact <name>] [--note TEXT]
  review   [--open]
  status   [--json]

The API key is read from OPENROUTER_API_KEY or the gitignored
.opencode/openrouter.key file. No raw AI output is published automatically:
candidates stay in art_source/_staging/ until `approve` is run.
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import io
import json
import os
import re
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "art_source"
STAGING = ART / "_staging"
CONFIG_PATH = ART / "pipeline_config.json"
COST_LOG = STAGING / "cost_log.jsonl"
SPEND_SUMMARY = STAGING / "spend_summary.json"
MODELS_CACHE = STAGING / "models_cache.json"
ICON_ANCHOR_CANDIDATES = [
    ART / "_anchors" / "_icons" / "icon_style_anchor.png",
    ART / "_anchors" / "_icons" / "style_anchor.png",
]

KINDS = [
    "anchor", "turnaround", "portrait", "orthos", "icon", "character",
    "biome", "keyart", "ability_icon", "upgrade_icon",
]

TIER_FOR_KIND = {
    "anchor": "anchor",
    "turnaround": "turnaround",
    "portrait": "portrait",
    "orthos": "orthos",
    "icon": "icon",
    "character": "character",
    "biome": "biome",
    "keyart": "keyart",
    "ability_icon": "ability_icon",
    "upgrade_icon": "upgrade_icon",
}

# Explicit turnaround archetypes keyed from spec.json silhouetteClass so wolf packs,
# serpents, hover platforms and airships never receive a generic humanoid A-pose prompt.
UNIT_ARCHETYPE_BY_SILHOUETTE = {
    "unit_artisan": "humanoid",
    "unit_augur": "humanoid",
    "unit_banner_guard": "humanoid",
    "unit_censor": "humanoid",
    "unit_repeater_crossbow": "humanoid",
    "unit_chorister": "humanoid",
    "unit_scythe_mantis": "humanoid",
    "unit_cantor": "humanoid",
    "unit_pilgrim": "humanoid",
    "unit_willbearer": "humanoid",
    "unit_draughtsman": "humanoid",
    "unit_eraser": "humanoid",
    "unit_redactor": "humanoid",
    "unit_skirmisher": "humanoid",
    "unit_blastcap_beetle": "quadruped_beast",
    "unit_forager": "quadruped_beast",
    "unit_mammoth": "quadruped_beast",
    "unit_quillback": "quadruped_beast",
    "unit_rootweaver": "quadruped_beast",
    "unit_spitter": "quadruped_beast",
    "unit_wolfpack": "quadruped_beast",
    "unit_tide_serpent": "serpent_aquatic",
    "unit_firecart": "hover_vehicle",
    "unit_dragon_cannon": "hover_vehicle",
    "unit_chanter": "hover_vehicle",
    "unit_herald": "hover_vehicle",
    "unit_hymn": "hover_vehicle",
    "unit_visitor": "hover_vehicle",
    "unit_marginal": "hover_vehicle",
    "unit_dragon_junk": "airship_flyer",
    "unit_sky_kite": "airship_flyer",
    "unit_sky_lantern": "airship_flyer",
    "unit_hornet_cloud": "airship_flyer",
    "unit_skyherd": "airship_flyer",
    "unit_storm_owl": "airship_flyer",
    "unit_seraph": "airship_flyer",
    "unit_shepherd": "airship_flyer",
    "unit_palewing": "airship_flyer",
    "unit_skyfold": "airship_flyer",
    "unit_surveyor": "airship_flyer",
    "unit_treatise": "airship_flyer",
    "unit_jade_ox": "heavy_walker",
    "unit_censer": "heavy_walker",
    "unit_weaver": "heavy_walker",
    "unit_draft_golem": "heavy_walker",
    "unit_revisionist": "heavy_walker",
}

TURNAROUND_ARCHETYPES = {
    "humanoid": (
        "BIPEDAL / HUMANOID BODY PLAN: upright bipedal character silhouette standing on its legs "
        "(insectoid/avian bipeds keep stilt legs and folded wings/arms clearly separated), neutral "
        "A-pose with all arms and legs separated from the torso for rigging — not a low quadruped, "
        "vehicle or floating orb."
    ),
    "quadruped_beast": (
        "QUADRUPED BEAST BODY PLAN: low-slung four-legged animal/creature standing naturally on all "
        "fours with all four legs distinct and separated, readable tail and head profile, paws/hooves "
        "and back line clear. Do NOT anthropomorphize it, do NOT stand it upright as a biped and do "
        "NOT give it human arms or hands."
    ),
    "serpent_aquatic": (
        "SERPENTINE AQUATIC BODY PLAN: elongated sinuous legless swimmer shown as a full-body side "
        "profile with curling tail, fins, frills or whiskers; also include a head-on front view and a "
        "top/back view. No legs, no arms, no bipedal torso, no upright stance."
    ),
    "hover_vehicle": (
        "HOVER / VEHICLE PLATFORM BODY PLAN: floating or low-slung vehicle, war-platform, artillery "
        "carriage or construct with no walking legs; show symmetrical front, back and side engineering "
        "views with readable hover emitters, wheels/skids, keel and crew station where described."
    ),
    "airship_flyer": (
        "AIRSHIP / FLYING UNIT BODY PLAN: airborne winged craft, creature, swarm or ship with wings, "
        "fins, envelope or rotors fully spread symmetrically; show a top-down plan view plus front, "
        "back and side elevations with flight rigging readable. No ground stance and no wheels."
    ),
    "heavy_walker": (
        "HEAVY WALKER BODY PLAN: massive multi-legged/strut-legged walking hull or behemoth with "
        "planted legs/struts clearly separated, visible joints and ground-contact pads; emphasize "
        "heavy mass, broad chassis and layered armor in front, back and side orthographic views."
    ),
}


def utc_now() -> str:
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def load_json(path: Path, default=None):
    if not path.exists():
        return default
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, data: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def find_key() -> str:
    env = os.environ.get("OPENROUTER_API_KEY", "").strip()
    if env:
        return env
    for candidate in [ROOT / ".opencode" / "openrouter.key", Path.home() / ".opencode" / "openrouter.key"]:
        if candidate.exists():
            key = candidate.read_text(encoding="utf-8").strip()
            if key:
                return key
    raise SystemExit(
        "error: OPENROUTER_API_KEY is not set and .opencode/openrouter.key was not found. "
        "Set the env var or create the gitignored key file."
    )


def load_config() -> dict:
    cfg = load_json(CONFIG_PATH)
    if not cfg:
        raise SystemExit(f"error: missing {CONFIG_PATH.relative_to(ROOT)} (run tools/art_source_init.py)")
    return cfg


def api_request(cfg: dict, path: str, method: str = "GET", payload: dict | None = None, timeout: int = 180, auth: bool = True) -> dict:
    key = find_key() if auth else None
    url = cfg["apiBaseUrl"].rstrip("/") + path
    headers = {"Accept": "application/json"}
    if key:
        headers["Authorization"] = f"Bearer {key}"
    data = None
    if payload is not None:
        data = json.dumps(payload).encode("utf-8")
        headers["Content-Type"] = "application/json"
    last_error = None
    for attempt in range(3):
        req = urllib.request.Request(url, data=data, headers=headers, method=method)
        try:
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                return json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            body = exc.read().decode("utf-8", errors="replace")
            if exc.code in (429, 500, 502, 503, 504) and attempt < 2:
                time.sleep(2 * (attempt + 1))
                last_error = f"HTTP {exc.code}: {body[:300]}"
                continue
            raise SystemExit(f"error: OpenRouter HTTP {exc.code} for {url}: {body[:800]}")
        except urllib.error.URLError as exc:
            last_error = str(exc)
            if attempt < 2:
                time.sleep(2 * (attempt + 1))
                continue
            raise SystemExit(f"error: OpenRouter request failed for {url}: {exc}")
    raise SystemExit(f"error: OpenRouter request failed: {last_error}")


def load_models(cfg: dict, refresh: bool = False) -> list[dict]:
    now = time.time()
    cache = load_json(MODELS_CACHE)
    cache_ok = False
    if cache and not refresh:
        age = now - cache.get("fetchedAtEpoch", 0)
        if age < cfg.get("modelsCacheHours", 24) * 3600:
            cache_ok = True
    if cache_ok:
        return cache["models"]
    try:
        data = api_request(cfg, cfg.get("modelsEndpoint", "/images/models"))
    except SystemExit:
        if cache:
            print("warning: model refresh failed; using stale cache", file=sys.stderr)
            return cache["models"]
        raise
    models = data.get("data", data if isinstance(data, list) else [])
    write_json(MODELS_CACHE, {"fetchedAtEpoch": now, "fetchedAtUtc": utc_now(), "count": len(models), "models": models})
    return models


def model_by_id(models: list[dict], model_id: str) -> dict | None:
    return next((m for m in models if m.get("id") == model_id), None)


def endpoint_pricing(cfg: dict, model_id: str) -> list[dict]:
    try:
        data = api_request(cfg, f"{cfg.get('modelsEndpoint', '/images/models')}/{model_id}/endpoints")
        return data.get("endpoints", [])
    except SystemExit:
        return []


def cmd_models(args) -> int:
    cfg = load_config()
    models = load_models(cfg, refresh=args.refresh)
    if args.json:
        print(json.dumps(models, indent=2))
        return 0
    print(f"OpenRouter image models: {len(models)} (cache: {MODELS_CACHE.relative_to(ROOT)})")
    configured = {tier: spec.get("model") for tier, spec in cfg.get("tiers", {}).items()}
    for model_id in sorted(set(configured.values())):
        m = model_by_id(models, model_id)
        if not m:
            print(f"  CONFIGURED MODEL MISSING: {model_id}")
            continue
        params = m.get("supported_parameters", {})
        ar = params.get("aspect_ratio", {}).get("values", [])
        refs = params.get("input_references", {})
        print(f"  configured {model_id}: aspect_ratios={len(ar)} input_refs_max={refs.get('max')} resolutions={params.get('resolution', {}).get('values')}")
    if args.list:
        for m in models:
            params = m.get("supported_parameters", {})
            print(f"{m.get('id')} | {m.get('name')} | aspect={params.get('aspect_ratio', {}).get('values')} | refs_max={params.get('input_references', {}).get('max')} | resolution={params.get('resolution', {}).get('values')}")
    return 0


def iter_specs() -> list[tuple[Path, dict]]:
    results = []
    if not ART.exists():
        return results
    for path in sorted(ART.rglob("spec.json")):
        if "_staging" in path.parts:
            continue
        try:
            spec = load_json(path)
        except Exception:
            continue
        if isinstance(spec, dict) and spec.get("gameId"):
            results.append((path.parent, spec))
    return results


class Target:
    def __init__(self, base: Path, spec: dict, approval_path: Path, kind: str, game_id: str, race: str, display: str):
        self.base = base
        self.spec = spec
        self.approval_path = approval_path
        self.kind = kind
        self.game_id = game_id
        self.race = race
        self.display = display

    @property
    def slug(self) -> str:
        return self.spec.get("slug") or self.game_id.replace(".", "_")

    @property
    def approval(self) -> dict:
        return load_json(self.approval_path, {})


def resolve_targets(kind: str, target: str | None, race: str | None) -> list[Target]:
    cfg = load_config()
    specs = iter_specs()
    by_game = {spec["gameId"]: (base, spec) for base, spec in specs}
    by_slug = {spec.get("slug", ""): (base, spec) for base, spec in specs}

    def from_spec(base: Path, spec: dict) -> Target:
        approval_path = base / "approval.json"
        return Target(base, spec, approval_path, spec.get("entityKind", "unknown"), spec["gameId"], spec.get("race", "neutral"), spec.get("displayName", spec["gameId"]))

    selected: list[Target] = []
    if target:
        names = [target]
    elif race:
        names = None
    else:
        raise SystemExit("error: provide --target <id> or --race <race>")

    if names is not None:
        for name in names:
            if kind == "anchor":
                slug = name.replace("anchor.", "")
                base = ART / "_anchors" / slug
                spec = load_json(base / "spec.json")
                if not spec:
                    raise SystemExit(f"error: unknown anchor '{name}'")
                selected.append(from_spec(base, spec))
                continue
            found = by_game.get(name) or by_slug.get(name)
            if not found:
                # allow human speaker names / keyart folder names
                t = name.strip().lower()
                for base, spec in specs:
                    if spec.get("displayName", "").lower() == t or base.name.lower() == t:
                        found = (base, spec)
                        break
            if not found:
                raise SystemExit(f"error: target '{name}' not found in art_source specs")
            selected.append(from_spec(*found))
    else:
        want_kinds = {
            "anchor": {"anchor"},
            "turnaround": {"unit", "building", "addon", "resource", "prop"},
            "portrait": {"unit", "building", "addon", "resource", "prop", "character"},
            "character": {"character"},
            "icon": {"unit", "building", "addon"},
            "orthos": {"unit", "building"},
            "biome": {"biome"},
            "keyart": {"keyart"},
            "ability_icon": {"ability_icon"},
            "upgrade_icon": {"upgrade_icon"},
        }.get(kind, set())
        for base, spec in specs:
            if spec.get("entityKind") in want_kinds and spec.get("race") == race:
                selected.append(from_spec(base, spec))

    # filter by compatibility with requested kind
    compatible = {
        "anchor": {"anchor"},
        "turnaround": {"unit", "building", "addon", "resource", "prop"},
        "portrait": {"unit", "building", "addon", "resource", "prop", "character"},
        "character": {"character"},
        "icon": {"unit", "building", "addon"},
        "orthos": {"unit", "building"},
        "biome": {"biome"},
        "keyart": {"keyart"},
        "ability_icon": {"ability_icon"},
        "upgrade_icon": {"upgrade_icon"},
    }[kind]
    selected = [t for t in selected if t.kind in compatible]
    if not selected:
        raise SystemExit(f"error: no compatible targets for kind '{kind}'")
    return selected


def artifact_spec_for(kind: str, target: Target, artifact_override: str | None = None) -> tuple[str, str, str]:
    """Return (artifact_name, relative_dest_from_base, aspect_ratio_key)."""
    if artifact_override:
        artifact = artifact_override
    elif kind == "anchor":
        artifact = "style_anchor"
    elif kind == "turnaround":
        artifact = "turnaround_sheet"
    elif kind in ("portrait", "character"):
        artifact = "portrait_master"
    elif kind == "icon":
        artifact = "icon_master"
    elif kind in ("ability_icon", "upgrade_icon"):
        artifact = "icon_master"
    elif kind == "biome":
        artifact = "mood_sheet"
    elif kind == "keyart":
        artifact = "key_art"
    elif kind == "orthos":
        artifact = artifact_override or "ortho_front"
    else:
        artifact = "image"
    approval = target.approval
    art = approval.get("artifacts", {}).get(artifact, {})
    rel = art.get("path")
    if not rel:
        if artifact == "style_anchor":
            rel = "style_anchor.png"
        elif artifact == "key_art":
            rel = "key_art.png"
        elif artifact in ("ortho_front", "ortho_back", "ortho_side", "ortho_top", "iso_preview"):
            rel = f"2d/{artifact}.png"
        elif artifact == "mood_sheet":
            rel = "2d/mood_sheet.png"
        else:
            rel = f"2d/{artifact}.png"
    aspect = "16:9" if kind in ("anchor", "turnaround", "biome", "keyart") or artifact == "turnaround_sheet" else "1:1"
    return artifact, rel, aspect


def read_prompt_prefix(race: str) -> str:
    p = ART / "_anchors" / race / "prompt_prefix.txt"
    if p.exists():
        return p.read_text(encoding="utf-8").strip()
    return "Hand-painted stylized PBR mythic sci-fi RTS concept art, original IP, no text, no watermarks."


def read_palette(race: str) -> list[dict]:
    data = load_json(ART / "_anchors" / race / "palette.json", {})
    return data.get("palette", [])


def style_anchor_path(race: str) -> Path:
    return ART / "_anchors" / race / "style_anchor.png"


def bullet_list(items) -> str:
    if isinstance(items, str):
        items = [items]
    return "\n".join(f"- {str(item).strip()}" for item in items if str(item).strip())


def unit_turnaround_archetype(target: Target) -> str:
    spec = target.spec
    silhouette = str(spec.get("silhouetteClass", "")).lower()
    if silhouette in UNIT_ARCHETYPE_BY_SILHOUETTE:
        return UNIT_ARCHETYPE_BY_SILHOUETTE[silhouette]
    gid = target.game_id.lower()
    if gid in UNIT_ARCHETYPE_BY_SILHOUETTE:
        return UNIT_ARCHETYPE_BY_SILHOUETTE[gid]
    movement = str(spec.get("simReference", {}).get("movementClass", "")).lower()
    role = str(spec.get("role", "")).lower()
    core = str(spec.get("visualDesign", {}).get("coreConcept", "")).lower()
    if movement == "air":
        return "airship_flyer"
    if movement == "aquatic":
        return "serpent_aquatic"
    if movement == "hover" or any(word in role for word in ("hover", "vehicle", "artillery", "siege")):
        return "hover_vehicle"
    if any(word in role for word in ("walker", "golem")) or "walker" in core:
        return "heavy_walker"
    if any(word in core for word in ("quadruped", "wolf", "mammoth", "beast", "ox ", "oxen", "beetle", "boar")):
        return "quadruped_beast"
    if any(word in core for word in ("serpent", "eel", "sea-dragon", "aquatic")):
        return "serpent_aquatic"
    return "humanoid"


def minimum_turnaround_candidates(kind: str, candidates: int) -> int:
    if kind in ("turnaround", "keyart"):
        return max(2, candidates)
    return max(1, candidates)


def build_prompt_and_refs(kind: str, target: Target, artifact: str, seed: int | None = None) -> tuple[str, list[Path], str]:
    spec = target.spec
    vd = spec.get("visualDesign", {})
    race = target.race if (ART / "_anchors" / target.race).exists() else "curator"
    prefix = read_prompt_prefix(race)
    display = target.display
    role = spec.get("role", "")
    core = vd.get("coreConcept", "")
    hooks = vd.get("silhouetteHooks", [])
    materials = vd.get("materials", [])
    team = vd.get("teamColorZones", "")
    if isinstance(team, dict):
        team_text = "; ".join(f"{k}: {v}" for k, v in team.items())
    else:
        team_text = str(team)
    portrait = vd.get("portraitFraming", "")

    if kind == "anchor":
        palette = read_palette(target.race)
        palette_text = ", ".join(f"{p['name']} ({p['hex']})" for p in palette)
        prompt = (
            f'Master visual development style board and material callout sheet for an original mythic sci-fi RTS faction named "{display}" ({vd.get("ethos") or race}).\n'
            f"Art direction: Hand-painted stylized PBR concept art with crisp silhouettes, rich tactile brushwork, clean material separation, and warm atmospheric lighting — suitable for a 35-degree isometric RTS camera.\n"
            f"Locked color & material palette: {palette_text}.\n"
            f"Lighting & mood: {vd.get('lightingMood') or ''}\n"
            "Sheet layout: Left half shows an iconic sunlit environmental vignette establishing architecture and atmosphere; right half shows 5 neat material sphere swatches (primary armor/wall, secondary trim, accent metal/organic, emissive glow, team-color textile) and 3 small shape-language motif studies.\n"
            "Strict exclusions: NO text labels, NO letters, NO watermarks, NO Blizzard/StarCraft logos or armor shapes, NO blurry photo-collage artifacts."
        )
        return prompt, [], "16:9"

    style = style_anchor_path(race)
    if kind == "turnaround":
        if target.kind == "unit":
            archetype = unit_turnaround_archetype(target)
            archetype_instruction = TURNAROUND_ARCHETYPES[archetype]
            curation_note = ""
            if target.game_id == "unwritten.skirmisher":
                curation_note = (
                    "\nCuration requirement: show exactly two arms total, both holding the slender cyan "
                    "drafting-rule rifle cleanly; do NOT draw a stray duplicate arm behind the rifle; "
                    "show the rifle isolated in the bottom-right callout box."
                )
            prompt = (
                f"{prefix}\n"
                "Professional 3D game-production Orthographic Model Sheet (character/unit turnaround sheet) matching the exact hand-painted stylized PBR art style and materials of Reference Image 1.\n"
                f"Subject: {display} ({role}) — {core}\n"
                f"Archetype: {archetype} — {archetype_instruction}\n"
                f"Silhouette hooks: {bullet_list(hooks)}\n"
                f"Materials & colors: {bullet_list(materials)}\n"
                f"Team-color zones (rendered in vibrant neutral heraldic teal-blue so painters can mask them): {team_text}\n"
                "Layout on a clean flat neutral mid-grey (#7B8088) drafting background with aligned horizontal ground/body guidelines:\n"
                "- Left-to-center: three full-body orthographic views side by side — [1] FRONT view, [2] BACK view, [3] LEFT SIDE profile view — following the archetype body plan above with every limb separated for 3D rigging, flat even studio lighting with NO harsh cast shadows.\n"
                "- Top-right inset: close-up head/helm/face, cockpit or creature head bust detail study matching the archetype.\n"
                "- Middle-right inset: 35-degree top-down isometric game-camera readability preview.\n"
                "- Bottom-right inset: clean isolated close-up of primary weapon/tool, hull fixture or emblem/ability callout.\n"
                "Strict exclusions: NO dramatic dark shadow obscuring details on orthographic views, NO overlapping or duplicate limbs, NO anthropomorphizing a quadruped, NO legs added to an aquatic serpent/airship, NO garbled text or watermarks, NO cinematic background scenery."
                f"{curation_note}"
            )
        else:
            prompt = (
                f"{prefix}\n"
                "Professional 3D game-production Architectural / Environment Model Sheet matching the hand-painted stylized PBR art style and materials of Reference Image 1.\n"
                f"Subject: {display} ({role}) — {core}\n"
                f"Silhouette & roof hooks: {bullet_list(hooks)}\n"
                f"Materials: {bullet_list(materials)}\n"
                f"Team-color zones: {team_text}\n"
                "Layout on a clean flat neutral mid-grey (#7B8088) studio drafting background:\n"
                "- Left half (largest panel): 35-degree isometric game-camera beauty view showing grounded base skirt, roof silhouette, and glowing emissive accents.\n"
                "- Top-right: clean Front Elevation orthographic view + Side Elevation orthographic view.\n"
                "- Bottom-right: Top-Down Roof Plan orthographic view (critical for RTS footprint readability) + small add-on/socket or state detail callout.\n"
                "Even clear studio lighting revealing all architectural details; NO garbled text, NO watermarks, NO cluttered ground scenery outside the building plinth. Strictly soil-and-starlight fantasy materials; no generic blue crystals or sci-fi gas geysers."
            )
        refs = [style] if style.exists() else []
        return prompt, refs, "16:9"

    if kind in ("portrait", "character"):
        turnaround = target.base / "2d" / "turnaround_sheet.png"
        if target.kind == "character":
            prompt = (
                f"{prefix}\n"
                "High-craft RTS campaign character portrait (head-and-shoulders bust composition), 1:1 square format, matching the exact painterly stylized PBR art style, palette, and material language of Reference Image 1 (faction style anchor).\n"
                f"Subject: {display} — {portrait or core}\n"
                "Style: Hand-painted stylized PBR concept art with rich painterly brushwork, expressive characterful face, strong focal readability even when scaled down to 132x132 pixels, crisp rim light separating silhouette from soft atmospheric depth-of-field background.\n"
                "Strict exclusions: NO text, NO letters, NO UI frame or border, NO split panels, NO watermarks, NO extra faces."
            )
            refs = [style] if style.exists() else []
            return prompt, refs, "1:1"
        if target.game_id == "loam_bed":
            loam_refs = [turnaround] if turnaround.exists() else []
            prompt = (
                f"{prefix}\n"
                "High-craft RTS resource node selection portrait (1:1 square format) matching the hand-painted stylized PBR art style of Reference Image 1.\n"
                "Subject: Loam Bed — an organic, low-lying terraced living-soil mound of dark peat, ringed by smooth "
                "river-worn basalt border stones, topped with glowing celadon-jade botanical shoots, tiny curling ferns "
                "and drifting emerald-gold nutrient motes, lit with warm hearth light.\n"
                "Composition: low three-quarter close-up of the small gatherable soil patch filling ~65% of frame, rich dark peat "
                "and vibrant jade sprouts against a soft out-of-focus Hearthline soil background; strong focal readability at 132x132 pixels.\n"
                "Strict exclusions: NO buildings, NO precinct citadel or astrolabe, NO giant stone rings or architecture, NO people, "
                "NO text, NO letters, NO UI frame or border, NO watermarks."
            )
            return prompt, loam_refs, "1:1"
        refs = []
        if turnaround.exists():
            refs.append(turnaround)
        if style.exists():
            refs.append(style)
        ref_desc = "Reference Image 1 (the approved production model sheet)" if turnaround.exists() else "the unit description and faction style anchor"
        style_desc = "Reference Image 2 (faction style anchor)" if (turnaround.exists() and style.exists()) else ("Reference Image 1 (faction style anchor)" if style.exists() else "the faction style")
        if target.kind == "unit":
            comp = "High-craft RTS unit selection portrait (tight chest-up / head-and-shoulders bust composition), 1:1 square format."
        else:
            comp = "High-craft RTS selection portrait of this building/resource (dramatic architectural/environmental beauty shot), 1:1 square format."
        prompt = (
            f"{prefix}\n"
            f"{comp}\n"
            f"Subject: {display} — strictly preserve the exact forms, colors, materials, insignia and silhouette shown in {ref_desc}.\n"
            f"Composition & lighting: {portrait or ('Heroic atmospheric beauty shot of ' + display)}\n"
            f"Style: Hand-painted stylized PBR game portrait matching {style_desc}, rich painterly brushwork, strong focal readability even when scaled down to 132x132 pixels, crisp rim light separating silhouette from soft atmospheric depth-of-field background.\n"
            "Strict exclusions: NO text, NO letters, NO UI frame or border (the game engine renders faction UI frames separately), NO split panels, NO watermarks."
        )
        return prompt, refs, "1:1"

    if kind == "orthos":
        turnaround = target.base / "2d" / "turnaround_sheet.png"
        if not turnaround.exists():
            raise SystemExit(f"error: approved turnaround sheet missing for {target.game_id}: {turnaround.relative_to(ROOT)} (generate+approve turnaround first)")
        view_name = artifact.replace("ortho_", "").replace("iso_", "").replace("_", " ").title()
        if artifact == "iso_preview":
            view_desc = "45-degree yaw / 35.3-degree pitch in-game camera beauty preview"
        elif artifact == "ortho_top":
            view_desc = "Top-Down orthographic view"
        else:
            view_desc = f"{view_name} orthographic view"
        prompt = (
            f"Extract a single clean, full-body {view_desc} of the exact unit/building shown in Reference Image 1 (the approved production model sheet).\n"
            "Match every armor plate, silhouette proportion, weapon/detail, color, and material from Reference Image 1 with 100% fidelity.\n"
            "Center the entire subject cleanly with 10% breathing margin on a completely uniform flat neutral grey (#7B8088) background.\n"
            "Flat, soft, shadowless studio albedo lighting optimized for 3D modeling reference and multi-view 3D mesh reconstruction.\n"
            "Strict exclusions: NO other views, NO inset panels, NO grid lines, NO text, NO borders, NO cast floor shadows."
        )
        return prompt, [turnaround], "1:1"

    if kind in ("icon", "ability_icon", "upgrade_icon"):
        portrait_master = target.base / "2d" / "portrait_master.png"
        refs = []
        if portrait_master.exists():
            refs.append(portrait_master)
        icon_anchor = next((p for p in ICON_ANCHOR_CANDIDATES if p.exists()), None)
        if icon_anchor:
            refs.append(icon_anchor)
        elif style.exists():
            refs.append(style)
        if kind in ("ability_icon", "upgrade_icon"):
            subject = f'"{display}" emblem — {core}'
        else:
            subject = f'"{display}" — based on the exact silhouette and colors of {display}'
        prompt = (
            f"Crisp, high-contrast stylized RTS command-card icon (1:1 square) representing {subject}, directly inspired by the exact silhouette, colors and faction materials in Reference Image 1.\n"
            "Centered bold graphic focal subject filling 78% of the frame, clean dark atmospheric radial vignette backdrop, strong rim highlight in faction accent color, high readability at 48x48 pixels.\n"
            "Hand-painted stylized PBR emblem, luminous clarity, no muddy noise.\n"
            "Strict exclusions: NO text, NO letters, NO numbers, NO UI frames or borders, NO cluttered tiny background details."
        )
        return prompt, refs, "1:1"

    if kind == "biome":
        prompt = (
            f"{prefix}\n"
            "Master environment biome mood & material sheet for an RTS map biome, 16:9 panoramic concept art, matching the hand-painted stylized PBR art style of Reference Image 1.\n"
            f"Biome: {display} — {core}\n"
            "Show a sweeping isometric-friendly landscape vista with terrain, shoreline water depths, cliffs/paths, subtle macro variation, plus small material callout swatches for land, shallow water, deep water, and cliffs along one edge. Low-to-mid saturation mid-dark terrain values so units read clearly; warm/cool atmospheric lighting matching the biome.\n"
            "Strict exclusions: NO text, NO labels, NO watermarks, NO UI, NO characters or units dominating the frame."
        )
        refs = [style] if style.exists() else []
        return prompt, refs, "16:9"

    if kind == "keyart":
        prompt = (
            f"{prefix}\n"
            "Panoramic 16:9 RTS main-menu key art backdrop, hand-painted stylized PBR cinematic illustration matte painting, matching the faction style anchor mood.\n"
            f"Scene: {core}\n"
            "Composition: wide cinematic vista with the left third intentionally dark, quiet, low-contrast negative space for a title wordmark and navigation rail; focal vista right-of-center. Rich atmospheric depth, drifting light motes, mythic astronomical scale, crisp readable silhouettes, no UI elements.\n"
            "Strict exclusions: NO text, NO letters, NO logos, NO UI panels, NO watermarks, NO StarCraft/Blizzard imagery."
        )
        refs = [style] if style.exists() else []
        return prompt, refs, "16:9"

    raise SystemExit(f"error: unsupported generate kind '{kind}'")


def estimate_cost(cfg: dict, model_id: str, aspect: str, tier: str, override: float | None) -> float:
    if override is not None:
        return override
    est = cfg.get("budget", {}).get("estimateUsd", {})
    by_model = est.get(model_id, {})
    if aspect in by_model:
        return float(by_model[aspect])
    if by_model:
        return float(next(iter(by_model.values())))
    tier_est = {"anchor": 0.10, "turnaround": 0.18, "portrait": 0.10, "icon": 0.06, "orthos": 0.10, "character": 0.10, "biome": 0.10, "keyart": 0.10, "ability_icon": 0.06, "upgrade_icon": 0.06}
    return float(tier_est.get(tier, 0.12))


def total_spent() -> float:
    if not COST_LOG.exists():
        return 0.0
    spent = 0.0
    for line in COST_LOG.read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        try:
            spent += float(json.loads(line).get("costUsd", 0.0))
        except Exception:
            continue
    return spent


def record_cost(entry: dict) -> None:
    STAGING.mkdir(parents=True, exist_ok=True)
    with COST_LOG.open("a", encoding="utf-8") as fh:
        fh.write(json.dumps(entry, ensure_ascii=False) + "\n")
    summary = {
        "updatedAtUtc": utc_now(),
        "totalSpendUsd": round(total_spent(), 6),
        "entries": sum(1 for l in COST_LOG.read_text(encoding="utf-8").splitlines() if l.strip()),
    }
    write_json(SPEND_SUMMARY, summary)


def build_payload(models: list[dict], cfg: dict, model_id: str, prompt: str, aspect: str, refs: list[Path], resolution: str | None, seed: int | None) -> dict:
    model = model_by_id(models, model_id)
    if not model:
        raise SystemExit(f"error: model '{model_id}' is not in the OpenRouter image models catalog (run `models --refresh`)")
    supported = model.get("supported_parameters", {})
    payload: dict[str, Any] = {"model": model_id, "prompt": prompt, "n": 1}
    if "aspect_ratio" in supported:
        values = supported["aspect_ratio"].get("values", [])
        if values and aspect not in values:
            raise SystemExit(f"error: model {model_id} does not support aspect_ratio {aspect}; supported: {values}")
        payload["aspect_ratio"] = aspect
    if resolution and "resolution" in supported:
        values = supported["resolution"].get("values", [])
        chosen = resolution
        if values and chosen not in values:
            # pick closest sensible fallback only if explicitly requested value missing
            fallback = "1K" if "1K" in values else (values[0] if values else None)
            print(f"warning: {model_id} does not support resolution {resolution}; using {fallback}", file=sys.stderr)
            chosen = fallback
        if chosen:
            payload["resolution"] = chosen
    if seed is not None:
        if "seed" in supported:
            payload["seed"] = seed
        else:
            print(f"warning: {model_id} does not support seed parameter; ignoring seed {seed}", file=sys.stderr)
    refs_max = supported.get("input_references", {}).get("max", 0) if isinstance(supported.get("input_references"), dict) else 0
    if refs:
        if refs_max <= 0:
            raise SystemExit(f"error: model {model_id} does not support input_references (need {len(refs)})")
        if len(refs) > refs_max:
            raise SystemExit(f"error: model {model_id} supports at most {refs_max} input_references; got {len(refs)}")
        ref_payload = []
        for path in refs:
            if not path.exists():
                raise SystemExit(f"error: input reference missing: {path.relative_to(ROOT) if path.is_relative_to(ROOT) else path}")
            mime = "image/png"
            data = path.read_bytes()
            if data[:3] == b"\xff\xd8\xff":
                mime = "image/jpeg"
            elif data[:4] == b"RIFF" and data[8:12] == b"WEBP":
                mime = "image/webp"
            ref_payload.append({"type": "image_url", "image_url": {"url": f"data:{mime};base64,{base64.b64encode(data).decode('ascii')}"}})
        payload["input_references"] = ref_payload
    # Ask for png when the model advertises it; otherwise decode/converted to PNG locally.
    if "output_format" in supported:
        vals = supported["output_format"].get("values", [])
        if "png" in vals:
            payload["output_format"] = "png"
    return payload


def save_image_from_response(response: dict, out_path: Path) -> tuple[str, int, int]:
    items = response.get("data") or []
    if not items:
        raise SystemExit(f"error: OpenRouter returned no image data: {json.dumps(response)[:300]}")
    item = items[0]
    if item.get("b64_json"):
        raw = base64.b64decode(item["b64_json"])
        media = item.get("media_type") or "image/png"
    elif item.get("url"):
        url = item["url"]
        if url.startswith("data:"):
            header, b64 = url.split(",", 1)
            raw = base64.b64decode(b64)
            media = header.split(";")[0].replace("data:", "") or "image/png"
        else:
            with urllib.request.urlopen(url, timeout=120) as resp:
                raw = resp.read()
                media = resp.headers.get("Content-Type", "image/png")
    else:
        raise SystemExit(f"error: unsupported OpenRouter image item keys: {list(item.keys())}")
    img = Image.open(io.BytesIO(raw))
    if img.mode not in ("RGB", "RGBA"):
        img = img.convert("RGB")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_path, format="PNG")
    return media, img.width, img.height


def staging_dir_for(target: Target, kind: str, artifact: str) -> Path:
    return STAGING / kind / target.game_id.replace(".", "_").replace("/", "_") / artifact


def resolve_model_and_resolution(args, cfg: dict, kind: str, aspect: str, target: Target) -> tuple[str, str | None, int]:
    tier_name = TIER_FOR_KIND.get(kind, kind)
    tier_cfg = cfg.get("tiers", {}).get(tier_name, cfg.get("defaults", {}))
    spec_or = target.spec.get("openRouter", {})
    if kind == "turnaround" and spec_or.get("turnaroundModel"):
        tier_cfg = dict(tier_cfg)
        tier_cfg.setdefault("model", spec_or["turnaroundModel"])
    model_id = args.model or tier_cfg.get("model") or "google/gemini-3.1-flash-image"
    resolution = args.resolution if args.resolution is not None else tier_cfg.get("resolution", cfg.get("defaults", {}).get("resolution"))
    candidates = args.candidates if args.candidates is not None else int(tier_cfg.get("candidates", cfg.get("defaults", {}).get("candidates", 1)))
    candidates = minimum_turnaround_candidates(kind, candidates)
    if args.no_resolution:
        resolution = None
    return model_id, resolution, max(1, candidates)


def generate_single(args, cfg: dict, models: list[dict], target: Target, kind: str, artifact: str, rel_dest: str, aspect: str, prompt: str, refs: list[Path], model_id: str, resolution: str | None, candidates: int, run_state: dict, seed_base: int | None) -> dict:
    tier_name = TIER_FOR_KIND.get(kind, kind)
    payload = build_payload(models, cfg, model_id, prompt, aspect, refs, resolution, seed_base)
    est = estimate_cost(cfg, model_id, aspect, tier_name, args.estimate)
    if args.dry_run:
        print(f"[dry-run] {kind} {artifact} target={target.game_id} model={model_id} aspect={aspect} resolution={payload.get('resolution')} refs={len(refs)} candidates={candidates} est=${est:.3f}/image total~${est*candidates:.3f}")
        return {"dryRun": True, "estimatedUsd": est * candidates}
    budget = cfg.get("budget", {})
    max_total = args.max_total_cost if args.max_total_cost is not None else float(budget.get("maxTotalSpendUsd", 18.0))
    max_run = args.max_run_cost if args.max_run_cost is not None else float(budget.get("maxRunCostUsd", 5.0))
    spent_before = total_spent()
    out_dir = staging_dir_for(target, kind, artifact)
    out_dir.mkdir(parents=True, exist_ok=True)
    results = []
    for idx in range(1, candidates + 1):
        if spent_before + run_state["runCost"] + est > max_total + 1e-9:
            raise SystemExit(f"error: budget guard: estimated next call ${est:.3f} would exceed maxTotalSpendUsd=${max_total:.2f} (already spent ${spent_before + run_state['runCost']:.3f}). Use --max-total-cost or adjust pipeline_config.json.")
        if run_state["runCost"] + est > max_run + 1e-9:
            raise SystemExit(f"error: run budget guard: estimated next call ${est:.3f} would exceed maxRunCostUsd=${max_run:.2f} (this run ${run_state['runCost']:.3f}). Pass --max-run-cost to override.")
        call_payload = dict(payload)
        if seed_base is not None and "seed" in payload:
            call_payload["seed"] = seed_base + idx - 1
        started = time.time()
        response = api_request(cfg, cfg.get("imagesEndpoint", "/images"), method="POST", payload=call_payload, timeout=240)
        elapsed = round(time.time() - started, 2)
        usage = response.get("usage", {}) or {}
        cost = float(usage.get("cost", 0.0) or 0.0)
        if cost <= 0:
            cost = est
        out_png = out_dir / f"candidate_{idx}.png"
        media, width, height = save_image_from_response(response, out_png)
        sha = hashlib.sha256(out_png.read_bytes()).hexdigest()
        meta = {
            "schemaVersion": 1,
            "generatedAtUtc": utc_now(),
            "kind": kind,
            "artifact": artifact,
            "gameId": target.game_id,
            "race": target.race,
            "targetSpec": str((target.base / "spec.json").relative_to(ROOT)),
            "destination": str((target.base / rel_dest).relative_to(ROOT)),
            "candidate": idx,
            "model": model_id,
            "seed": call_payload.get("seed"),
            "aspectRatio": aspect,
            "resolution": call_payload.get("resolution"),
            "inputReferences": [str(p.relative_to(ROOT)) if p.is_relative_to(ROOT) else str(p) for p in refs],
            "prompt": prompt,
            "sourceMediaType": media,
            "width": width,
            "height": height,
            "sha256": sha,
            "file": str(out_png.relative_to(ROOT)),
            "elapsedSeconds": elapsed,
            "usage": usage,
            "costUsd": round(cost, 6),
        }
        write_json(out_dir / f"candidate_{idx}.json", meta)
        log_entry = {
            "timestampUtc": utc_now(), "gameId": target.game_id, "kind": kind, "artifact": artifact,
            "candidate": idx, "model": model_id, "costUsd": cost, "usage": usage, "file": meta["file"],
        }
        record_cost(log_entry)
        run_state["runCost"] += cost
        results.append(meta)
        print(f"generated {target.game_id} {artifact} candidate #{idx}: {width}x{height} ({media}) cost=${cost:.4f} elapsed={elapsed}s -> {out_png.relative_to(ROOT)}")
    return {"candidates": results}


def cmd_generate(args) -> int:
    cfg = load_config()
    models = load_models(cfg)
    kind = args.kind
    if kind not in KINDS:
        raise SystemExit(f"error: unknown generate kind '{kind}' (choose from {', '.join(KINDS)})")
    targets = resolve_targets(kind, args.target, args.race)
    if args.limit:
        targets = targets[: args.limit]
    run_state = {"runCost": 0.0}
    summary = []
    for target in targets:
        artifacts = [args.artifact] if args.artifact else [None]
        if kind == "orthos":
            if target.kind == "unit":
                default_views = ["ortho_front", "ortho_back", "ortho_side", "iso_preview"]
            else:
                default_views = ["ortho_front", "ortho_side", "ortho_top", "iso_preview"]
            view_map = {"front": "ortho_front", "back": "ortho_back", "side": "ortho_side", "top": "ortho_top", "iso": "iso_preview", "iso_preview": "iso_preview"}
            if args.view:
                views = []
                for v in args.view:
                    if v not in view_map:
                        raise SystemExit(f"error: unknown ortho view '{v}' (choose front/back/side/top/iso)")
                    views.append(view_map[v])
                artifacts = views
            else:
                artifacts = default_views
        for artifact_override in artifacts:
            artifact, rel_dest, aspect = artifact_spec_for(kind, target, artifact_override)
            # For character/biome/keyart/ability icons, artifact_spec_for already maps; for orthos override passes explicit name
            if kind == "orthos" and artifact_override:
                artifact = artifact_override
                rel_dest = f"2d/{artifact}.png"
                aspect = "1:1"
            prompt, refs, prompt_aspect = build_prompt_and_refs(kind, target, artifact)
            aspect = prompt_aspect if not args.aspect else args.aspect
            model_id, resolution, candidates = resolve_model_and_resolution(args, cfg, kind, aspect, target)
            if args.candidates is not None:
                candidates = minimum_turnaround_candidates(kind, args.candidates)
            print(f"==> {kind} {artifact}: {target.game_id} ({target.display}) model={model_id} refs={[str(p.relative_to(ROOT)) if p.is_relative_to(ROOT) else str(p) for p in refs]}")
            result = generate_single(args, cfg, models, target, kind, artifact, rel_dest, aspect, prompt, refs, model_id, resolution, candidates, run_state, args.seed)
            summary.append({"target": target.game_id, "kind": kind, "artifact": artifact, "result": result})
    if not args.dry_run:
        print(f"run spend: ${run_state['runCost']:.4f}; total logged spend: ${total_spent():.4f}")
    else:
        total_est = sum(s["result"].get("estimatedUsd", 0.0) for s in summary)
        print(f"dry-run estimated total: ${total_est:.3f} ({len(summary)} API calls)")
    return 0


def cmd_approve(args) -> int:
    cfg = load_config()
    kind = args.kind
    targets = resolve_targets(kind, args.target, None)
    if len(targets) != 1:
        raise SystemExit("error: approve requires a single --target")
    target = targets[0]
    artifact, rel_dest, aspect = artifact_spec_for(kind, target, args.artifact)
    if kind == "orthos" and args.artifact:
        artifact = args.artifact
        rel_dest = f"2d/{artifact}.png"
    out_dir = staging_dir_for(target, kind, artifact)
    pick = args.pick
    cand_png = out_dir / f"candidate_{pick}.png"
    cand_json = out_dir / f"candidate_{pick}.json"
    if not cand_png.exists() or not cand_json.exists():
        available = sorted(p.name for p in out_dir.glob("candidate_*.png")) if out_dir.exists() else []
        raise SystemExit(f"error: candidate #{pick} not found in {out_dir.relative_to(ROOT)} (available: {available or 'none'})")
    meta = load_json(cand_json)
    dest = target.base / rel_dest
    dest.parent.mkdir(parents=True, exist_ok=True)
    # ensure valid PNG on final destination (source candidate is already normalized PNG)
    img = Image.open(cand_png)
    if img.mode not in ("RGB", "RGBA"):
        img = img.convert("RGB")
    img.save(dest, format="PNG")
    approval = load_json(target.approval_path, {"schemaVersion": 1, "gameId": target.game_id, "artifacts": {}})
    artifacts = approval.setdefault("artifacts", {})
    entry = artifacts.get(artifact, {"path": rel_dest})
    entry.update({
        "path": rel_dest,
        "status": "approved",
        "model": meta.get("model"),
        "seed": meta.get("seed"),
        "inputReferences": meta.get("inputReferences", []),
        "approvedAt": utc_now(),
        "costUsd": meta.get("costUsd"),
        "sourceCandidate": str(cand_json.relative_to(ROOT)),
        "sha256": hashlib.sha256(dest.read_bytes()).hexdigest(),
    })
    if args.note:
        entry["reviewerNotes"] = args.note
    artifacts[artifact] = entry
    write_json(target.approval_path, approval)
    print(f"approved {kind} {artifact} for {target.game_id} -> {dest.relative_to(ROOT)} (model={meta.get('model')}, cost=${meta.get('costUsd', 0):.4f})")
    return 0


def cmd_review(args) -> int:
    STAGING.mkdir(parents=True, exist_ok=True)
    groups: dict[tuple[str, str, str], list[tuple[int, dict, Path]]] = {}
    if STAGING.exists():
        for meta_path in sorted(STAGING.rglob("candidate_*.json")):
            if "_staging" not in meta_path.parts:
                continue
            meta = load_json(meta_path, {})
            png = meta_path.with_suffix(".png")
            if not png.exists():
                continue
            key = (meta.get("gameId", "?"), meta.get("kind", "?"), meta.get("artifact", "?"))
            groups.setdefault(key, []).append((int(meta.get("candidate", 0)), meta, png))
    cards = []
    for (game_id, kind, artifact), items in sorted(groups.items()):
        items.sort(key=lambda x: x[0])
        cand_html = []
        for idx, meta, png in items:
            rel = png.relative_to(ART / "_staging").as_posix() if False else os.path.relpath(png, STAGING)
            cmd = f"python3 tools/art_gen.py approve {kind} --target {game_id} --pick {idx}" + (f" --artifact {artifact}" if artifact not in ("style_anchor", "turnaround_sheet", "portrait_master", "icon_master") else "")
            cand_html.append(
                f'<div class="cand"><a href="{rel}" target="_blank"><img src="{rel}" alt="{game_id} {artifact} #{idx}"></a>'
                f'<div class="meta">#{idx} · {meta.get("width")}x{meta.get("height")} · {meta.get("model")} · ${meta.get("costUsd", 0):.4f}<br>'
                f'<code>{cmd}</code></div></div>'
            )
        prompt = items[0][1].get("prompt", "")[:600]
        cards.append(f'<section><h2>{game_id} <span>{kind} / {artifact}</span></h2><div class="row">{"".join(cand_html)}</div><details><summary>Prompt</summary><pre>{prompt}</pre></details></section>')
    html = """<!doctype html><html><head><meta charset="utf-8"><title>Vibecraft Art Review</title>
<style>body{background:#0a0f16;color:#e7edf5;font-family:system-ui,sans-serif;margin:24px}h1{color:#e6b85c}h2{font-size:18px;margin-top:28px}h2 span{color:#93a4b8;font-size:13px;font-weight:400}.row{display:flex;flex-wrap:wrap;gap:16px}.cand{background:#121b26;border:1px solid #2b3948;border-radius:8px;padding:10px;max-width:420px}.cand img{max-width:400px;max-height:320px;display:block;border-radius:4px}.meta{font-size:12px;color:#93a4b8;margin-top:8px;word-break:break-all}code{color:#9ad47a;font-size:11px}details{margin-top:8px;color:#93a4b8}pre{white-space:pre-wrap;background:#0e151f;padding:10px;border-radius:6px;font-size:12px}</style></head>
<body><h1>Vibecraft Art Review Board</h1><p>Generated from art_source/_staging candidates. Approve only curated winners; nothing is published to data/assets until tools/bake_assets.py runs.</p>""" + ("".join(cards) if cards else "<p>No staging candidates found. Run tools/art_gen.py generate ...</p>") + "</body></html>"
    review_path = STAGING / "review.html"
    review_path.write_text(html, encoding="utf-8")
    print(f"wrote {review_path.relative_to(ROOT)} ({len(groups)} groups, {sum(len(v) for v in groups.values())} candidates)")
    if args.open:
        if os.environ.get("DISPLAY") or os.environ.get("WAYLAND_DISPLAY"):
            import webbrowser
            webbrowser.open(review_path.as_uri())
        else:
            print("no DISPLAY/WAYLAND_DISPLAY; open the file manually")
    return 0


def cmd_status(args) -> int:
    specs = iter_specs()
    artifacts_total = 0
    approved = 0
    pending = 0
    by_kind: dict[str, dict] = {}
    missing_files = []
    for base, spec in specs:
        kind = spec.get("entityKind", "unknown")
        row = by_kind.setdefault(kind, {"entities": 0, "artifacts": 0, "approved": 0, "pending": 0})
        row["entities"] += 1
        approval = load_json(base / "approval.json", {})
        for name, art in approval.get("artifacts", {}).items():
            artifacts_total += 1
            row["artifacts"] += 1
            if art.get("status") == "approved":
                approved += 1
                row["approved"] += 1
                p = base / art.get("path", "")
                if art.get("path") and not p.exists():
                    missing_files.append(str(p.relative_to(ROOT)))
            else:
                pending += 1
                row["pending"] += 1
    spend = total_spent()
    summary = {
        "schemaVersion": 1,
        "entities": len(specs),
        "artifacts": artifacts_total,
        "approved": approved,
        "pending": pending,
        "spendUsd": round(spend, 4),
        "rosettaStoneComplete": all(
            load_json(ART / "units" / gid.split(".")[0] / gid.split(".", 1)[1] / "approval.json", {}).get("artifacts", {}).get("turnaround_sheet", {}).get("status") == "approved"
            for gid in ["earthans.banner_guard", "choir.wolfpack", "rorgh.willbearer", "unwritten.skirmisher"]
        ),
        "byKind": by_kind,
        "missingApprovedFiles": missing_files,
    }
    if args.json:
        print(json.dumps(summary, indent=2))
    else:
        print(f"art_source: {len(specs)} entities, {artifacts_total} tracked artifacts, {approved} approved, {pending} pending")
        for kind, row in sorted(by_kind.items()):
            print(f"  {kind:12s} entities={row['entities']:3d} artifacts={row['artifacts']:3d} approved={row['approved']:3d} pending={row['pending']:3d}")
        print(f"logged OpenRouter spend: ${spend:.4f}")
        if missing_files:
            print("WARNING missing approved files:", ", ".join(missing_files))
    return 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="command", required=True)

    p = sub.add_parser("models", help="Inspect/cache OpenRouter image models")
    p.add_argument("--refresh", action="store_true")
    p.add_argument("--list", action="store_true", help="List all models and their parameter caps")
    p.add_argument("--json", action="store_true")
    p.set_defaults(func=cmd_models)

    p = sub.add_parser("generate", help="Generate candidates into art_source/_staging")
    p.add_argument("kind", choices=KINDS)
    p.add_argument("--target", help="gameId, slug, speaker, anchor race, or keyart slug")
    p.add_argument("--race", help="Generate for all entities of a race")
    p.add_argument("--artifact", help="Override artifact name (e.g. portrait_depleted or ortho_front)")
    p.add_argument("--view", action="append", choices=["front", "back", "side", "top", "iso", "iso_preview"], help="Ortho view(s) to generate (repeatable)")
    p.add_argument("--candidates", type=int, default=None)
    p.add_argument("--model", default=None)
    p.add_argument("--resolution", default=None)
    p.add_argument("--no-resolution", action="store_true")
    p.add_argument("--aspect", default=None)
    p.add_argument("--seed", type=int, default=None)
    p.add_argument("--limit", type=int, default=0, help="Limit number of targets for --race")
    p.add_argument("--dry-run", action="store_true")
    p.add_argument("--estimate", type=float, default=None, help="Override per-image cost estimate (USD) for budget guard")
    p.add_argument("--max-run-cost", type=float, default=None)
    p.add_argument("--max-total-cost", type=float, default=None)
    p.set_defaults(func=cmd_generate)

    p = sub.add_parser("approve", help="Promote a staging candidate to art_source and log approval")
    p.add_argument("kind", choices=KINDS)
    p.add_argument("--target", required=True)
    p.add_argument("--pick", type=int, default=1)
    p.add_argument("--artifact", default=None)
    p.add_argument("--note", default=None)
    p.set_defaults(func=cmd_approve)

    p = sub.add_parser("review", help="Build the static HTML review board")
    p.add_argument("--open", action="store_true")
    p.set_defaults(func=cmd_review)

    p = sub.add_parser("status", help="Show asset completion and spend")
    p.add_argument("--json", action="store_true")
    p.set_defaults(func=cmd_status)

    args = ap.parse_args()
    return args.func(args)


if __name__ == "__main__":
    raise SystemExit(main())
