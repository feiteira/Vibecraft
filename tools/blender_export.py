#!/usr/bin/env python3
"""System-Python CLI to export Blender-authored entity models to GLB and validate them."""
from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
ROOT = TOOLS_DIR.parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import model_validation  # noqa: E402


def load_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, data) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def find_blender() -> str:
    candidate = os.environ.get("BLENDER_BIN")
    if candidate and Path(candidate).exists():
        return candidate
    for name in ("blender", "blender4", "blender-4.0"):
        found = shutil.which(name)
        if found:
            return found
    if Path("/usr/bin/blender").exists():
        return "/usr/bin/blender"
    raise SystemExit("error: Blender binary not found (set BLENDER_BIN).")


def iter_entities() -> list[Path]:
    entities = []
    for build_path in sorted((ROOT / "art_source").rglob("3d/build.py")):
        if "_staging" in build_path.parts:
            continue
        entities.append(build_path.parent.parent)
    return entities


def resolve_entity(value: str) -> Path:
    path = Path(value)
    if not path.is_absolute():
        path = (Path.cwd() / path)
    path = path.resolve()
    if path.name == "3d":
        path = path.parent
    if not (path / "3d" / "build.py").exists():
        raise SystemExit(f"error: entity build script not found: {path / '3d' / 'build.py'}")
    return path


def export_entity(entity: Path, preview: bool, validate: bool) -> int:
    build_path = entity / "3d" / "build.py"
    out_path = entity / "3d" / "export.glb"
    spec_path = entity / "spec.json"
    preview_path = entity / "3d" / "preview_sheet.png"
    if not build_path.exists():
        print(f"error: missing build.py for {entity}", file=sys.stderr)
        return 1
    blender = find_blender()
    cmd = [
        blender,
        "--background",
        "--factory-startup",
        "--python-exit-code",
        "1",
        "--python",
        str(TOOLS_DIR / "blender_runner.py"),
        "--",
        "--build",
        str(build_path),
        "--out",
        str(out_path),
    ]
    if preview:
        cmd += ["--preview", str(preview_path)]
    completed = subprocess.run(cmd, cwd=str(ROOT))
    if completed.returncode != 0 or not out_path.exists():
        print(f"error: Blender export failed for {entity.name} (exit {completed.returncode})", file=sys.stderr)
        return 1

    spec = load_json(spec_path)
    errors: list[str] = []
    model = None
    try:
        model = model_validation.analyze_model(out_path)
    except Exception as exc:  # noqa: BLE001
        errors.append(f"parse error: {exc}")
    if validate and model is not None:
        errors = model_validation.validate_model_against_spec(out_path, spec, require_all_clips=True)

    meta = {
        "schemaVersion": 1,
        "entity": spec.get("gameId") or spec.get("slug") or entity.name,
        "file": str(out_path.relative_to(ROOT)) if out_path.is_relative_to(ROOT) else str(out_path),
        "spec": str(spec_path.relative_to(ROOT)) if spec_path.is_relative_to(ROOT) else str(spec_path),
        "model": model,
        "validation": {"ok": len(errors) == 0, "errors": errors},
    }
    if model is not None:
        meta["manifestFields"] = model_validation.manifest_fields_from_meta(model)
    write_json(entity / "3d" / "export.meta.json", meta)

    if model is not None:
        b = model["bounds"]
        print(
            f"{meta['entity']}: tris={model['triangles']} nodes={model['nodes']} meshes={model['meshes']} "
            f"materials={model['materials']} images={len(model['images'])} texRes={model['textureResolution']} "
            f"clips={','.join(model['animationClips'])} "
            f"bounds=({b['size'][0]:.2f} x {b['size'][1]:.2f} x {b['size'][2]:.2f}) "
            f"minY={b['min'][1]:.3f} centerXZ=({b['center'][0]:.3f},{b['center'][2]:.3f})"
        )
    if errors:
        print(f"validation FAILED for {meta['entity']}:")
        for error in errors:
            print(f"  - {error}")
        return 1
    if validate:
        print(f"validation OK for {meta['entity']}")
    return 0


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="Export Vibecraft entity models via Blender and validate.")
    parser.add_argument("--entity", help="Entity directory containing 3d/build.py and spec.json")
    parser.add_argument("--all", action="store_true", help="Export all entities with 3d/build.py")
    parser.add_argument("--preview", action="store_true", help="Render Cycles CPU preview_sheet.png")
    parser.add_argument("--no-validate", action="store_true", help="Skip spec validation after export")
    args = parser.parse_args(argv)
    if not args.entity and not args.all:
        parser.error("provide --entity <dir> or --all")
    entities = [resolve_entity(args.entity)] if args.entity else []
    if args.all:
        entities.extend(iter_entities())
    seen = set()
    status = 0
    for entity in entities:
        if entity in seen:
            continue
        seen.add(entity)
        result = export_entity(entity, preview=args.preview, validate=not args.no_validate)
        if result != 0:
            status = result
    return status


if __name__ == "__main__":
    raise SystemExit(main())
