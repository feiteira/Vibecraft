#!/usr/bin/env python3
"""Approve or reset an entity's model_3d artifact after spec validation."""
from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
ROOT = TOOLS_DIR.parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import model_validation  # noqa: E402

DEFAULT_PENDING_NOTE = "Falls back to existing deterministic glTF until a baked model is approved."


def load_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, data) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def utc_now() -> str:
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def resolve_entity(value: str) -> Path:
    path = Path(value)
    if not path.is_absolute():
        path = Path.cwd() / path
    path = path.resolve()
    if path.name == "3d":
        path = path.parent
    if not (path / "spec.json").exists():
        raise SystemExit(f"error: spec.json not found in entity directory: {path}")
    return path


def iter_entities() -> list[Path]:
    entities = []
    for build_path in sorted((ROOT / "art_source").rglob("3d/build.py")):
        if "_staging" in build_path.parts:
            continue
        entities.append(build_path.parent.parent)
    return entities


def approve(entity: Path, notes: str | None) -> int:
    spec = load_json(entity / "spec.json")
    approval_path = entity / "approval.json"
    approval = load_json(approval_path) if approval_path.exists() else {"schemaVersion": 1, "gameId": spec.get("gameId", ""), "artifacts": {}}
    artifacts = approval.setdefault("artifacts", {})
    model_rel = "3d/export.glb"
    model_path = entity / model_rel
    if not model_path.exists():
        print(f"error: export missing: {model_path} (run tools/blender_export.py first)", file=sys.stderr)
        return 1
    errors = model_validation.validate_model_against_spec(model_path, spec, require_all_clips=True)
    if errors:
        print(f"error: refusing to approve {entity.name}; validation failed:", file=sys.stderr)
        for error in errors:
            print(f"  - {error}", file=sys.stderr)
        return 1
    model = model_validation.analyze_model(model_path)
    required_nodes = spec.get("model3d", {}).get("requiredNodes", [])
    present = set(model["nodeNames"])
    hooks = [name for name in required_nodes if name in present]
    if len(hooks) != len(required_nodes):
        missing = [name for name in required_nodes if name not in present]
        print(f"error: refusing to approve {entity.name}; missing hooks: {', '.join(missing)}", file=sys.stderr)
        return 1
    entry = artifacts.get("model_3d", {}) if isinstance(artifacts.get("model_3d"), dict) else {}
    entry.update({
        "path": model_rel,
        "status": "approved",
        "triangles": model["triangles"],
        "textureResolution": model["textureResolution"],
        "validatedHooks": hooks,
        "approvedAt": utc_now(),
        "sha256": model["sha256"],
        "reviewerNotes": notes if notes else "Approved via tools/approve_model.py after spec validation and preview review.",
    })
    artifacts["model_3d"] = entry
    approval["schemaVersion"] = approval.get("schemaVersion", 1)
    if "gameId" not in approval:
        approval["gameId"] = spec.get("gameId", "")
    write_json(approval_path, approval)
    print(
        f"approved model_3d for {approval.get('gameId') or entity.name}: "
        f"triangles={model['triangles']} texRes={model['textureResolution']} "
        f"hooks={','.join(hooks)} sha256={model['sha256'][:12]}..."
    )
    return 0


def reset(entity: Path) -> int:
    approval_path = entity / "approval.json"
    if not approval_path.exists():
        print(f"error: approval.json missing: {approval_path}", file=sys.stderr)
        return 1
    approval = load_json(approval_path)
    artifacts = approval.setdefault("artifacts", {})
    entry = artifacts.get("model_3d", {}) if isinstance(artifacts.get("model_3d"), dict) else {}
    entry.update({
        "path": entry.get("path") or "3d/export.glb",
        "status": "pending",
        "triangles": None,
        "textureResolution": None,
        "validatedHooks": [],
        "approvedAt": None,
        "sha256": None,
        "reviewerNotes": DEFAULT_PENDING_NOTE,
    })
    artifacts["model_3d"] = entry
    write_json(approval_path, approval)
    print(f"reset model_3d to pending for {approval.get('gameId') or entity.name}")
    return 0


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="Approve or reset model_3d artifacts.")
    parser.add_argument("--entity", help="Entity directory containing spec.json and 3d/export.glb")
    parser.add_argument("--all", action="store_true", help="Apply to every entity with 3d/build.py")
    parser.add_argument("--notes", default=None, help="Reviewer notes recorded on approval")
    parser.add_argument("--reset", action="store_true", help="Reset model_3d artifact back to pending")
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
        status |= reset(entity) if args.reset else approve(entity, args.notes)
    return status


if __name__ == "__main__":
    raise SystemExit(main())
