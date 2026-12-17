#!/usr/bin/env python3
"""Dispatcher for Blender-authored unit models (runs inside Blender)."""
from __future__ import annotations

import importlib
import json
import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from unit_kit import UnitKit  # noqa: E402


def build_unit(unit_id: str, textures_dir: Path | str):
    textures_dir = Path(textures_dir)
    entity_dir = textures_dir.parent.parent
    spec = json.loads((entity_dir / "spec.json").read_text(encoding="utf-8"))
    required_nodes = list(spec.get("model3d", {}).get("requiredNodes", []))
    race, slug = unit_id.split(".", 1)
    module = importlib.import_module(f"unit_race_{race}")
    kit = UnitKit(unit_id, textures_dir)
    kit.required_nodes = required_nodes
    kit.needs_legs = "LegL" in required_nodes
    kit.needs_wings = "WingL" in required_nodes
    module.build(kit, slug)
    return kit.finish()
