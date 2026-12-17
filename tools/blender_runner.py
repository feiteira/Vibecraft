#!/usr/bin/env python3
"""Runs inside Blender: loads an entity build.py, builds, exports GLB, optional preview."""
from __future__ import annotations

import argparse
import importlib.util
import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import blender_common  # noqa: E402


def _load_module(build_path: Path):
    spec = importlib.util.spec_from_file_location("vibecraft_entity_build", str(build_path))
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load build module: {build_path}")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def main(argv=None) -> int:
    if argv is None:
        argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description="Blender entity builder runner")
    parser.add_argument("--build", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--preview", default=None)
    args = parser.parse_args(argv)

    build_path = Path(args.build).resolve()
    out_path = Path(args.out).resolve()
    textures_dir = build_path.parent / "textures"
    atlas_json = textures_dir / "atlas.json"
    if not atlas_json.exists():
        print(f"error: entity atlas layout missing: {atlas_json}", file=sys.stderr)
        return 1

    blender_common.reset_scene()
    module = _load_module(build_path)
    if not hasattr(module, "build"):
        print("error: build.py does not define build()", file=sys.stderr)
        return 1
    preview_info = module.build() or {}
    builder = preview_info.get("builder")
    if builder is None:
        # Fallback: build() may attach the active ModelBuilder to a module global.
        builder = getattr(module, "builder", None)
    if builder is None:
        # Last fallback: a single ModelBuilder instance tracked by blender_common.
        builder = getattr(blender_common, "_last_builder", None)
    if builder is None:
        print("error: build() must return {'builder': mb, ...} or set module-level builder", file=sys.stderr)
        return 1
    builder.export_glb(out_path)
    print(f"exported: {out_path}")
    if args.preview:
        target = preview_info.get("preview_target", (0.0, 0.0, 1.2))
        ortho_scale = preview_info.get("preview_ortho_scale", 2.9)
        ground_z = preview_info.get("preview_ground_z", 0.0)
        resolution = preview_info.get("preview_resolution", 512)
        samples = preview_info.get("preview_samples", 24)
        views = preview_info.get("preview_views")
        blender_common.render_contact_sheet(
            args.preview,
            target=target,
            ortho_scale=ortho_scale,
            ground_z=ground_z,
            resolution=resolution,
            samples=samples,
            views=views,
        )
        print(f"preview: {args.preview}")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except SystemExit:
        raise
    except Exception as exc:  # noqa: BLE001
        print(f"runner error: {exc}", file=sys.stderr)
        import traceback
        traceback.print_exc()
        raise SystemExit(1)
