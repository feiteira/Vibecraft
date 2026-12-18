#!/usr/bin/env python3
"""Deterministic compiler from approved art_source/ assets into data/assets/.

- Reads only artifacts with "status": "approved" in each entity's approval.json.
- Resizes approved portraits to 256x256 and icons to 64x64 PNGs with Lanczos.
- Publishes approved key art into data/assets/textures/ui/main_menu/.
- Rebuilds data/assets/manifest.json schemaVersion 2 while preserving the
  base generated models/audio/legacy faction portraits.
- Publishes approved Blender-authored 3D models (artifacts.model_3d) as .glb,
  embedding the original procedural .gltf manifest entry as fallback so bakes
  stay idempotent and --reset restores the procedural model.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "art_source"
BAKED_BY = "tools/bake_assets.py"

import model_validation  # noqa: E402


def utc_now() -> str:
    from datetime import datetime, timezone
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def load_json(path: Path, default=None):
    if not path.exists():
        return default
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, data) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def resize_png(src: Path, dst: Path, size: int) -> tuple[int, int]:
    img = Image.open(src)
    if img.mode not in ("RGB", "RGBA"):
        img = img.convert("RGBA" if "A" in img.getbands() else "RGB")
    img = img.resize((size, size), Image.Resampling.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    img.save(dst, format="PNG", optimize=True)
    with Image.open(dst) as check:
        return check.width, check.height


def copy_png(src: Path, dst: Path) -> tuple[int, int]:
    dst.parent.mkdir(parents=True, exist_ok=True)
    img = Image.open(src)
    if img.mode not in ("RGB", "RGBA"):
        img = img.convert("RGBA" if "A" in img.getbands() else "RGB")
    img.save(dst, format="PNG", optimize=True)
    with Image.open(dst) as check:
        return check.width, check.height


def resize_cover_png(src: Path, dst: Path, width: int, height: int) -> tuple[int, int]:
    """Center-crop to the exact target aspect ratio and LANCZOS-resize."""
    dst.parent.mkdir(parents=True, exist_ok=True)
    img = Image.open(src)
    if img.mode not in ("RGB", "RGBA"):
        img = img.convert("RGBA" if "A" in img.getbands() else "RGB")
    target_ratio = width / height
    src_ratio = img.width / img.height
    if abs(src_ratio - target_ratio) > 1e-4:
        if src_ratio > target_ratio:
            new_w = int(round(img.height * target_ratio))
            left = (img.width - new_w) // 2
            img = img.crop((left, 0, left + new_w, img.height))
        else:
            new_h = int(round(img.width / target_ratio))
            top = (img.height - new_h) // 2
            img = img.crop((0, top, img.width, top + new_h))
    img = img.resize((width, height), Image.Resampling.LANCZOS)
    img.save(dst, format="PNG", optimize=True)
    with Image.open(dst) as check:
        return check.width, check.height


def iter_approved_entities():
    if not ART.exists():
        return
    for approval_path in sorted(ART.rglob("approval.json")):
        if "_staging" in approval_path.parts:
            continue
        base = approval_path.parent
        spec_path = base / "spec.json"
        if not spec_path.exists():
            continue
        spec = load_json(spec_path, {})
        approval = load_json(approval_path, {})
        yield base, spec, approval


def bake(data_dir: Path) -> dict:
    data_dir = data_dir.resolve()
    assets = data_dir / "assets"
    manifest_path = assets / "manifest.json"
    manifest = load_json(manifest_path)
    if not manifest:
        raise SystemExit(f"error: base manifest missing: {manifest_path} (run tools/generate_original_assets.py --data {data_dir} first)")
    # Preserve base collections; drop prior baked entries so re-runs are deterministic.
    base_portraits = [p for p in manifest.get("portraits", []) if p.get("bakedBy") != BAKED_BY]
    # Unbake models: a previously baked entry restores its embedded procedural fallback.
    base_models: list[dict] = []
    for model_entry in manifest.get("models", []):
        if model_entry.get("bakedBy") == BAKED_BY:
            fallback_entry = model_entry.get("fallback")
            if isinstance(fallback_entry, dict):
                base_models.append(json.loads(json.dumps(fallback_entry)))
        else:
            base_models.append(model_entry)
    base_audio = [a for a in manifest.get("audio", []) if a.get("bakedBy") != BAKED_BY]
    base_textures = [t for t in manifest.get("textures", []) if t.get("bakedBy") != BAKED_BY]

    portraits = list(base_portraits)
    icons: list[dict] = []
    textures = list(base_textures)
    published: list[str] = []
    counts = {"portraits": 0, "portraitVideos": 0, "icons": 0, "textures": 0, "skipped": 0, "modelsBaked": 0}

    def remove_if_exists(path: Path):
        if path.exists():
            try:
                path.unlink()
            except Exception:
                pass

    # Remove stale baked directories so re-runs mirror approvals exactly.
    for sub in ["portraits/units", "portraits/buildings", "portraits/addons", "portraits/resources",
                "portraits/props", "portraits/characters", "portraits/videos/units", "portraits/videos/buildings",
                "portraits/videos/addons", "portraits/videos/resources", "portraits/videos/props",
                "icons/units", "icons/buildings",
                "icons/addons", "icons/abilities", "icons/upgrades", "icons/resources", "icons/props",
                "textures/ui/main_menu"]:
        target = assets / sub
        if target.exists():
            shutil.rmtree(target)

    def artifact_source(base: Path, approval: dict, name: str) -> tuple[dict | None, Path | None]:
        art = approval.get("artifacts", {}).get(name)
        if not art or art.get("status") != "approved":
            return art, None
        rel = art.get("path")
        if not rel:
            return art, None
        src = base / rel
        if not src.exists():
            print(f"warning: approved {name} missing file {src.relative_to(ROOT)}; skipping", file=sys.stderr)
            return art, None
        return art, src

    for base, spec, approval in iter_approved_entities():
        kind = spec.get("entityKind")
        game_id = spec.get("gameId", "")
        race = spec.get("race", "neutral")
        slug = spec.get("slug") or game_id.replace(".", "_")
        file_stem = game_id.replace(".", "_") if game_id else slug
        source_base = str(base.relative_to(ROOT))

        def provenance(art: dict, src: Path) -> dict:
            return {
                "source": str(src.relative_to(ROOT)),
                "model": art.get("model"),
                "seed": art.get("seed"),
                "costUsd": art.get("costUsd"),
                "approvedAt": art.get("approvedAt"),
                "license": "CC-BY-SA-4.0",
            }

        if kind in ("unit", "building", "addon", "resource", "prop"):
            folder_map = {"unit": "units", "building": "buildings", "addon": "addons", "resource": "resources", "prop": "props"}
            folder = folder_map[kind]
            art, src = artifact_source(base, approval, "portrait_master")
            if src is not None:
                dst = assets / "portraits" / folder / f"{file_stem}.png"
                w, h = resize_png(src, dst, 256)
                raw = dst.read_bytes()
                entry = {
                    "id": f"{folder}_{file_stem}",
                    "kind": kind,
                    "gameId": game_id,
                    "race": race,
                    "file": f"portraits/{folder}/{file_stem}.png",
                    "width": w, "height": h,
                    "sha256": sha256_bytes(raw),
                    "bakedBy": BAKED_BY,
                    "provenance": provenance(art, src),
                }
                if kind == "resource":
                    entry["id"] = file_stem
                video_art, video_src = artifact_source(base, approval, "headshot_video")
                if video_src is not None:
                    atlas_rel = video_art.get("atlasPath")
                    atlas_src = base / atlas_rel if atlas_rel else None
                    if atlas_src is None or not atlas_src.exists():
                        print(f"warning: approved headshot_video missing atlas for {game_id}; skipping video bake", file=sys.stderr)
                    else:
                        dst_atlas = assets / "portraits" / "videos" / folder / f"{file_stem}.jpg"
                        dst_atlas.parent.mkdir(parents=True, exist_ok=True)
                        with Image.open(atlas_src) as atlas_img:
                            atlas_w, atlas_h = atlas_img.size
                            is_rgb_jpeg = atlas_img.format == "JPEG" and atlas_img.mode == "RGB"
                            if not is_rgb_jpeg:
                                atlas_img.convert("RGB").save(
                                    dst_atlas, format="JPEG", quality=82, optimize=True, subsampling=2
                                )
                        if is_rgb_jpeg:
                            shutil.copyfile(atlas_src, dst_atlas)
                        atlas_raw = dst_atlas.read_bytes()
                        entry["video"] = {
                            "file": f"portraits/videos/{folder}/{file_stem}.jpg",
                            "width": atlas_w,
                            "height": atlas_h,
                            "frames": int(video_art.get("frames", 192)),
                            "fps": float(video_art.get("fps", 24.0)),
                            "columns": int(video_art.get("columns", 16)),
                            "rows": int(video_art.get("rows", 12)),
                            "frameSize": int(video_art.get("frameSize", 128)),
                            "durationSeconds": int(video_art.get("durationSeconds", 8)),
                            "sha256": sha256_bytes(atlas_raw),
                            "bakedBy": BAKED_BY,
                            "provenance": {
                                "source": str(video_src.relative_to(ROOT)),
                                "sourceAtlas": str(atlas_src.relative_to(ROOT)),
                                "model": video_art.get("model"),
                                "seed": video_art.get("seed"),
                                "costUsd": video_art.get("costUsd"),
                                "jobId": video_art.get("jobId"),
                                "approvedAt": video_art.get("approvedAt"),
                                "license": "CC-BY-SA-4.0",
                                "reviewerNotes": video_art.get("reviewerNotes"),
                            },
                        }
                        published.append(entry["video"]["file"])
                        counts["portraitVideos"] += 1
                portraits.append(entry)
                published.append(entry["file"])
                counts["portraits"] += 1

            art, src = artifact_source(base, approval, "portrait_depleted")
            if src is not None:
                dst = assets / "portraits" / folder / f"{file_stem}_depleted.png"
                w, h = resize_png(src, dst, 256)
                raw = dst.read_bytes()
                entry = {
                    "id": f"{file_stem}_depleted",
                    "kind": kind,
                    "gameId": f"{game_id}_depleted",
                    "race": race,
                    "file": f"portraits/{folder}/{file_stem}_depleted.png",
                    "width": w, "height": h,
                    "sha256": sha256_bytes(raw),
                    "bakedBy": BAKED_BY,
                    "provenance": provenance(art, src),
                }
                portraits.append(entry)
                published.append(entry["file"])
                counts["portraits"] += 1

            art, src = artifact_source(base, approval, "icon_master")
            if src is not None and kind in ("unit", "building", "addon"):
                dst = assets / "icons" / folder / f"{file_stem}.png"
                w, h = resize_png(src, dst, 64)
                raw = dst.read_bytes()
                entry = {
                    "id": f"{folder}_{file_stem}",
                    "kind": kind,
                    "gameId": game_id,
                    "race": race,
                    "file": f"icons/{folder}/{file_stem}.png",
                    "width": w, "height": h,
                    "sha256": sha256_bytes(raw),
                    "bakedBy": BAKED_BY,
                    "provenance": provenance(art, src),
                }
                icons.append(entry)
                published.append(entry["file"])
                counts["icons"] += 1
        elif kind == "character":
            art, src = artifact_source(base, approval, "portrait_master")
            if src is not None:
                dst = assets / "portraits" / "characters" / f"{slug}.png"
                w, h = resize_png(src, dst, 256)
                raw = dst.read_bytes()
                entry = {
                    "id": slug,
                    "kind": "character",
                    "gameId": game_id,
                    "race": race,
                    "speaker": spec.get("speakerId") or spec.get("displayName"),
                    "file": f"portraits/characters/{slug}.png",
                    "width": w, "height": h,
                    "sha256": sha256_bytes(raw),
                    "bakedBy": BAKED_BY,
                    "provenance": provenance(art, src),
                }
                portraits.append(entry)
                published.append(entry["file"])
                counts["portraits"] += 1
        elif kind in ("ability_icon", "upgrade_icon"):
            art, src = artifact_source(base, approval, "icon_master")
            if src is not None:
                folder = "abilities" if kind == "ability_icon" else "upgrades"
                dst = assets / "icons" / folder / f"{file_stem}.png"
                w, h = resize_png(src, dst, 64)
                raw = dst.read_bytes()
                entry = {
                    "id": f"{folder}_{file_stem}",
                    "kind": "ability" if kind == "ability_icon" else "upgrade",
                    "gameId": game_id,
                    "race": race,
                    "file": f"icons/{folder}/{file_stem}.png",
                    "width": w, "height": h,
                    "sha256": sha256_bytes(raw),
                    "bakedBy": BAKED_BY,
                    "provenance": provenance(art, src),
                }
                icons.append(entry)
                published.append(entry["file"])
                counts["icons"] += 1
        elif kind == "keyart":
            art, src = artifact_source(base, approval, "key_art")
            if src is not None:
                dst = assets / "textures" / "ui" / "main_menu" / f"{slug}.png"
                w, h = resize_cover_png(src, dst, 1280, 720)
                raw = dst.read_bytes()
                entry = {
                    "id": f"keyart_{slug}",
                    "kind": "keyart",
                    "gameId": game_id,
                    "file": f"textures/ui/main_menu/{slug}.png",
                    "width": w, "height": h,
                    "sha256": sha256_bytes(raw),
                    "bakedBy": BAKED_BY,
                    "provenance": provenance(art, src),
                }
                textures.append(entry)
                published.append(entry["file"])
                counts["textures"] += 1

    # Publish approved Blender-authored 3D models (.glb) with embedded fallback entries.
    published_model_files: set[str] = set()
    for base, spec, approval in iter_approved_entities():
        kind = spec.get("entityKind")
        if kind not in ("unit", "building", "resource"):
            continue
        art = approval.get("artifacts", {}).get("model_3d")
        if not isinstance(art, dict) or art.get("status") != "approved":
            continue
        rel = art.get("path") or "3d/export.glb"
        src = base / rel
        if not src.exists():
            print(f"warning: approved model_3d missing file {src.relative_to(ROOT)}; skipping model bake", file=sys.stderr)
            continue
        validation_errors = model_validation.validate_model_against_spec(src, spec, require_all_clips=True)
        if validation_errors:
            raise SystemExit(
                f"error: approved model_3d invalid for {spec.get('gameId') or base.name}: "
                + "; ".join(validation_errors)
            )
        model = model_validation.analyze_model(src)
        game_id = spec.get("gameId", "")
        slug = spec.get("slug") or game_id.replace(".", "_")
        file_stem = game_id.replace(".", "_") if game_id else slug
        folder = {"unit": "units", "building": "buildings", "resource": ""}[kind]
        rel_dest = f"models/{folder + '/' if folder else ''}{file_stem}.glb"
        dst = assets / rel_dest
        dst.parent.mkdir(parents=True, exist_ok=True)
        raw = src.read_bytes()
        dst.write_bytes(raw)
        published_model_files.add(rel_dest)

        fallback_index = None
        for index, entry in enumerate(base_models):
            if kind == "resource":
                if entry.get("kind") == "resource" and entry.get("id") == file_stem:
                    fallback_index = index
                    break
            else:
                if entry.get("kind") == kind and entry.get("gameId") == game_id:
                    fallback_index = index
                    break
        if fallback_index is None:
            raise SystemExit(
                f"error: no procedural fallback manifest entry for {kind} {game_id or file_stem} "
                f"(run tools/generate_original_assets.py first)"
            )
        fallback = json.loads(json.dumps(base_models[fallback_index]))
        fields = model_validation.manifest_fields_from_meta(model)
        replacement = {
            "id": fallback.get("id"),
            "kind": fallback.get("kind"),
            "gameId": fallback.get("gameId"),
            "file": rel_dest,
            "purpose": fallback.get("purpose"),
            "gltfVersion": fields["gltfVersion"],
            "bytes": fields["bytes"],
            "nodes": fields["nodes"],
            "meshes": fields["meshes"],
            "materials": fields["materials"],
            "triangles": fields["triangles"],
            "animations": fields["animations"],
            "animationClips": fields["animationClips"],
            "textureResolution": fields["textureResolution"],
            "bounds": fields["bounds"],
            "sha256": fields["sha256"],
            "bakedBy": BAKED_BY,
            "provenance": {
                "source": str(src.relative_to(ROOT)) if src.is_relative_to(ROOT) else str(src),
                "approvedAt": art.get("approvedAt"),
                "license": "CC-BY-SA-4.0",
                "reviewerNotes": art.get("reviewerNotes"),
            },
            "fallback": fallback,
        }
        base_models[fallback_index] = replacement
        counts["modelsBaked"] += 1

    # Remove stale baked .glb files no longer approved.
    models_root = assets / "models"
    if models_root.exists():
        for glb in sorted(models_root.rglob("*.glb")):
            rel_glb = glb.relative_to(assets).as_posix()
            if rel_glb not in published_model_files:
                glb.unlink()

    # manifest schemaVersion 2 keeps all base fields, adds icons and provenance metadata.
    manifest["schemaVersion"] = 2
    manifest["generator"] = "tools/generate_original_assets.py + tools/bake_assets.py"
    manifest["note"] = "Original deterministic asset pack + baked approved OpenRouter-assisted CC-BY-SA-4.0 art; no third-party ripped assets."
    manifest["models"] = base_models
    manifest["portraits"] = portraits
    manifest["icons"] = icons
    manifest["audio"] = base_audio
    manifest["textures"] = textures
    manifest["bake"] = {"bakedBy": BAKED_BY, "schemaVersion": 2}
    write_json(manifest_path, manifest)
    return {
        "published": len(published),
        **counts,
        "portraitsTotal": len(portraits),
        "portraitVideosTotal": counts["portraitVideos"],
        "iconsTotal": len(icons),
        "texturesTotal": len(textures),
        "modelsTotal": len(base_models),
        "manifest": str(manifest_path.relative_to(ROOT)),
    }


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--data", default=str(ROOT / "data"), help="Data root (default: ../data)")
    ap.add_argument("--write-golden", action="store_true", help="Update data/validation/golden_snapshot.json via DataValidator")
    ap.add_argument("--dotnet", default=None, help="dotnet binary for --write-golden")
    args = ap.parse_args()
    data_dir = Path(args.data)
    result = bake(data_dir)
    print(
        f"baked assets: published={result['published']} newPortraits={result['portraits']} newPortraitVideos={result['portraitVideos']} newIcons={result['icons']} "
        f"newTextures={result['textures']} newModels={result['modelsBaked']} totalPortraits={result['portraitsTotal']} "
        f"totalPortraitVideos={result['portraitVideosTotal']} totalIcons={result['iconsTotal']} totalTextures={result['texturesTotal']} totalModels={result['modelsTotal']} "
        f"manifest={result['manifest']}"
    )
    if args.write_golden:
        dotnet = args.dotnet or shutil.which("dotnet") or "/tmp/opencode/dotnet/dotnet"
        if not Path(dotnet).exists():
            raise SystemExit(f"error: dotnet not found for --write-golden: {dotnet}")
        golden = data_dir / "validation" / "golden_snapshot.json"
        cmd = [dotnet, "run", "--project", str(ROOT / "tools" / "Vibecraft.DataValidator" / "Vibecraft.DataValidator.csproj"), "-c", "Release", "--", "--data", str(data_dir), "--write-golden", str(golden)]
        print("running:", " ".join(cmd))
        subprocess.run(cmd, check=True, cwd=str(ROOT))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
