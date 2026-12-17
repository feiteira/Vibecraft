#!/usr/bin/env python3
"""Paints the deterministic 1024px loam and shoots atlases for loam_bed."""
from __future__ import annotations

import json
import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[4] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from atlas_paint import (  # noqa: E402
    Atlas, crackle, edge_frame, fill, patina, seal, speckles, strata, stripes,
    swirl, veins,
)

LOAM_CELLS = {
    "peat_dark": (0, 0),
    "peat_mid": (1, 0),
    "soil_light": (2, 0),
    "moss": (3, 0),
    "basalt": (4, 0),
    "basalt_light": (5, 0),
    "basalt_moss": (6, 0),
    "soil_edge": (7, 0),
    "jade_glyph": (0, 1),
}

SHOOTS_CELLS = {
    "jade_stem": (0, 0),
    "jade_leaf": (1, 0),
    "jade_bright": (2, 0),
    "fern": (3, 0),
    "fern_tip": (4, 0),
    "jade_leaf_dark": (5, 0),
}


def cell_peat_dark(c, rng):
    strata(c, ["#2c231d", "#352a22", "#241c17", "#3c2f25"], seed=501, horizontal=True, wobble=0.08, noise=0.035)
    speckles(c, "#544334", 90, seed=502, size=2, alpha=0.22)
    speckles(c, "#15100d", 70, seed=503, size=2, alpha=0.28)


def cell_peat_mid(c, rng):
    strata(c, ["#43342a", "#4d3c2f", "#392c23", "#574436"], seed=511, horizontal=True, wobble=0.09, noise=0.03)
    speckles(c, "#6b5540", 80, seed=512, size=2, alpha=0.24)
    patina(c, "#2a2019", alpha=0.16, seed=513, blobs=7)


def cell_soil_light(c, rng):
    fill(c, "#66513c", top="#756046", bottom="#513f2f", noise=0.035, seed=521)
    strata(c, ["#66513c", "#725c45", "#5b4836"], seed=522, horizontal=True, wobble=0.1, noise=0.03)
    speckles(c, "#8b7355", 80, seed=523, size=2, alpha=0.26)
    speckles(c, "#3e3024", 50, seed=524, size=1, alpha=0.25)


def cell_moss(c, rng):
    fill(c, "#5a7842", top="#6d8b50", bottom="#445d32", noise=0.035, seed=531)
    patina(c, "#8aa85c", alpha=0.35, seed=532, blobs=10, spread=0.16)
    patina(c, "#3c552b", alpha=0.25, seed=533, blobs=8, spread=0.14)
    speckles(c, "#a9c577", 90, seed=534, size=1, alpha=0.3)


def cell_basalt(c, rng):
    fill(c, "#50545a", top="#5c6168", bottom="#3d4146", noise=0.035, seed=541)
    strata(c, ["#4a4e54", "#565b62", "#42464c", "#5e646b"], seed=542, horizontal=True, wobble=0.07, noise=0.03)
    speckles(c, "#7a8088", 60, seed=543, size=1, alpha=0.25)
    speckles(c, "#2c2f33", 60, seed=544, size=1, alpha=0.28)


def cell_basalt_light(c, rng):
    fill(c, "#7d838b", top="#90969e", bottom="#636970", noise=0.032, seed=551)
    strata(c, ["#7d838b", "#878e96", "#70767d"], seed=552, horizontal=True, wobble=0.08, noise=0.028)
    veins(c, "#b4bcc4", count=5, seed=553, alpha=0.3, vertical=False, width=2.0)
    speckles(c, "#aab1b8", 50, seed=554, size=1, alpha=0.25)


def cell_basalt_moss(c, rng):
    fill(c, "#5a605c", top="#666c66", bottom="#474c48", noise=0.032, seed=561)
    strata(c, ["#585e59", "#636963", "#4c524e"], seed=562, horizontal=True, wobble=0.08, noise=0.03)
    patina(c, "#6f8f52", alpha=0.42, seed=563, blobs=10, spread=0.17)
    speckles(c, "#93b26b", 60, seed=564, size=2, alpha=0.28)


def cell_soil_edge(c, rng):
    strata(c, ["#3a2d23", "#44352a", "#2e241d"], seed=571, horizontal=True, wobble=0.09, noise=0.035)
    speckles(c, "#5d4a39", 60, seed=572, size=1, alpha=0.22)


def cell_jade_glyph(c, rng):
    fill(c, "#5c9078", top="#71a88e", bottom="#40705e", noise=0.03, seed=581)
    seal(c, center=(0.5, 0.5), radius=0.34, color="#d9c27a", bg="#4d7f6b", sides=8, glyph_color="#e9dca8")
    swirl(c, center=(0.5, 0.5), radius=0.18, color="#bfe7d0", turns=1.8, width=0.026, alpha=0.45)
    speckles(c, "#e0f4e6", 40, seed=582, size=1, alpha=0.25)


def cell_jade_stem(c, rng):
    fill(c, "#4e9b7c", top="#6cba99", bottom="#35735c", noise=0.022, seed=601)
    stripes(c, "#66b592", "#438a6d", period=18, vertical=True, duty=0.45, seed=602, noise=0.015)
    speckles(c, "#a8e0c4", 50, seed=603, size=1, alpha=0.22)
    edge_frame(c, "#2f6652", width=2, alpha=0.35)


def cell_jade_leaf(c, rng):
    fill(c, "#78c497", top="#9ad9ad", bottom="#4f9570", noise=0.022, seed=611)
    veins(c, "#c9f0d3", count=4, seed=612, alpha=0.42, vertical=True, width=2.2)
    veins(c, "#3f7a5b", count=2, seed=613, alpha=0.26, vertical=True, width=1.5)
    speckles(c, "#d8f7de", 45, seed=614, size=1, alpha=0.25)


def cell_jade_bright(c, rng):
    fill(c, "#b4e7bb", top="#d7f7cf", bottom="#7fbf88", noise=0.02, seed=621)
    veins(c, "#eefbe6", count=3, seed=622, alpha=0.4, vertical=True, width=2.0)
    speckles(c, "#ffffff", 45, seed=623, size=1, alpha=0.25)


def cell_fern(c, rng):
    fill(c, "#4d8c58", top="#63a56a", bottom="#33673f", noise=0.024, seed=631)
    veins(c, "#82bd85", count=5, seed=632, alpha=0.36, vertical=True, width=2.0)
    veins(c, "#2b5635", count=3, seed=633, alpha=0.25, vertical=True, width=1.5)


def cell_fern_tip(c, rng):
    fill(c, "#98d38a", top="#bde8aa", bottom="#69ab66", noise=0.022, seed=641)
    veins(c, "#e1f8cf", count=4, seed=642, alpha=0.4, vertical=True, width=2.0)
    speckles(c, "#f0fbe4", 45, seed=643, size=1, alpha=0.25)


def cell_jade_leaf_dark(c, rng):
    fill(c, "#4c8f70", top="#63a987", bottom="#326950", noise=0.022, seed=651)
    veins(c, "#8fcaa9", count=4, seed=652, alpha=0.35, vertical=True, width=2.0)
    speckles(c, "#b6e6cb", 40, seed=653, size=1, alpha=0.22)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    loam = Atlas(1024, LOAM_CELLS, cols=8, rows=8, seed=1100)
    loam_painters = {
        "peat_dark": cell_peat_dark,
        "peat_mid": cell_peat_mid,
        "soil_light": cell_soil_light,
        "moss": cell_moss,
        "basalt": cell_basalt,
        "basalt_light": cell_basalt_light,
        "basalt_moss": cell_basalt_moss,
        "soil_edge": cell_soil_edge,
        "jade_glyph": cell_jade_glyph,
    }
    for name, painter in loam_painters.items():
        loam.paint(name, painter)
    loam.save(out_dir, image_name="loam_atlas.png", json_name="loam_atlas.json")
    # Primary atlas.json (plan contract) mirrors the loam layout.
    (out_dir / "atlas.json").write_text(
        json.dumps(loam.layout(image_name="loam_atlas.png"), indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )

    shoots = Atlas(1024, SHOOTS_CELLS, cols=8, rows=8, seed=1200)
    shoots_painters = {
        "jade_stem": cell_jade_stem,
        "jade_leaf": cell_jade_leaf,
        "jade_bright": cell_jade_bright,
        "fern": cell_fern,
        "fern_tip": cell_fern_tip,
        "jade_leaf_dark": cell_jade_leaf_dark,
    }
    for name, painter in shoots_painters.items():
        shoots.paint(name, painter)
    shoots.save(out_dir, image_name="shoots_atlas.png", json_name="shoots_atlas.json")
    print(
        f"wrote {out_dir / 'loam_atlas.png'}, {out_dir / 'shoots_atlas.png'}, atlas.json "
        f"({len(loam_painters)} loam cells, {len(shoots_painters)} shoot cells @ 1024)"
    )


if __name__ == "__main__":
    main()
