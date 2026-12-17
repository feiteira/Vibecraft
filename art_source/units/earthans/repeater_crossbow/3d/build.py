#!/usr/bin/env python3
"""Builds the Blender-authored earthans.repeater_crossbow model (unit, <=5000 tris)."""
from __future__ import annotations

import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from unit_models import build_unit  # noqa: E402

UNIT_ID = "earthans.repeater_crossbow"


def build():
    return build_unit(UNIT_ID, Path(__file__).resolve().parent / "textures")


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
