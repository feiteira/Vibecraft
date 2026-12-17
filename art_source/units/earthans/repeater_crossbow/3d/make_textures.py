#!/usr/bin/env python3
"""Paints the deterministic shared faction atlas for earthans.repeater_crossbow (BodyPBR cell layout)."""
from __future__ import annotations

import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from unit_textures import paint_unit_atlas  # noqa: E402

UNIT_ID = "earthans.repeater_crossbow"


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    paint_unit_atlas(out_dir, UNIT_ID)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json for {UNIT_ID}")


if __name__ == "__main__":
    main()
