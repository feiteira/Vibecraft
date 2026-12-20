#!/usr/bin/env python3
"""Paints the deterministic 2048px 8x8 texture atlas for earthans.chancery."""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from atlas_paint import (  # noqa: E402
    Atlas, bricks, crackle, edge_frame, fill, horizontal_gradient, noise_grain,
    patina, panel_grid, roof_tiles, seal, speckles, strata, stripes, swirl,
    veins, wood_grain,
)

CELLS = {
    "stone": (0, 0),
    "stone_dark": (1, 0),
    "plaster": (2, 0),
    "vermilion_roof": (3, 0),
    "gold": (4, 0),
    "jade": (5, 0),
    "wood_door": (6, 0),
    "pillar_red": (7, 0),
    "plaster_trim": (0, 1),
    "roof_eave": (1, 1),
    "banner_gold": (2, 1),
    "stone_moss": (3, 1),
    "jade_inlay": (4, 1),
    "bronze_trim": (5, 1),
    "plaster_shadow": (6, 1),
    "foundation": (7, 1),
    "silk_jade": (0, 2),
    "silk_azure": (1, 2),
    "silk_amber": (2, 2),
    "roof_ridge": (3, 2),
}


def cell_stone(c, rng):
    bricks(c, base="#c9c2b2", mortar="#8a8478", rows=5, cols=3, seed=301, jitter=0.075, mortar_px=3, highlight=0.07)
    patina(c, "#9a9488", alpha=0.12, seed=302, blobs=5)
    speckles(c, "#e4ded0", 60, seed=303, size=1, alpha=0.2)


def cell_stone_dark(c, rng):
    bricks(c, base="#5b6069", mortar="#393d44", rows=5, cols=3, seed=311, jitter=0.08, mortar_px=3, highlight=0.10)
    patina(c, "#7b828c", alpha=0.12, seed=312, blobs=5)
    speckles(c, "#2e3238", 55, seed=313, size=1, alpha=0.25)


def cell_plaster(c, rng):
    fill(c, "#e9e0cc", top="#f3ecdb", bottom="#cec3ac", noise=0.022, seed=321)
    patina(c, "#d6c9ab", alpha=0.14, seed=322, blobs=7)
    crackle(c, "#9d917b", count=14, seed=323, alpha=0.16, width=1.2)
    speckles(c, "#faf4e6", 70, seed=324, size=1, alpha=0.2)
    edge_frame(c, "#bfb197", width=3, alpha=0.35)


def cell_vermilion_roof(c, rng):
    roof_tiles(c, base="#bd452f", ridge="#ee8258", shadow="#7c2c1e", rows=9, cols=7, seed=331, noise=0.024)
    patina(c, "#e07b4f", alpha=0.16, seed=332, blobs=7)
    speckles(c, "#ffb07c", 50, seed=333, size=1, alpha=0.18)
    edge_frame(c, "#8f3222", width=3, alpha=0.35)


def cell_gold(c, rng):
    fill(c, "#d9ae54", top="#edca7c", bottom="#b3883a", noise=0.022, seed=341)
    stripes(c, "#eac372", "#c69a44", period=9, vertical=False, duty=0.42, seed=342, noise=0.015)
    patina(c, "#8f6a2d", alpha=0.12, seed=343, blobs=6)
    edge_frame(c, "#f5dd95", width=2, alpha=0.35)


def cell_jade(c, rng):
    fill(c, "#56a089", top="#74bea5", bottom="#357462", noise=0.024, seed=351)
    swirl(c, center=(0.5, 0.5), radius=0.36, color="#b0e0ca", turns=2.2, width=0.032, alpha=0.34)
    veins(c, "#2b6252", count=4, seed=352, alpha=0.22, vertical=True, width=2.0)
    speckles(c, "#cef0de", 55, seed=353, size=1, alpha=0.22)


def cell_wood_door(c, rng):
    panel_grid(c, base="#703a27", line="#361a12", cols=2, rows=5, seed=361, stud_color="#e0b768", stud_px=3, grain=0.07)
    patina(c, "#8a4d33", alpha=0.12, seed=362, blobs=5)
    edge_frame(c, "#2f160f", width=3, alpha=0.45)


def cell_pillar_red(c, rng):
    fill(c, "#a83a2a", top="#bd4734", bottom="#7c281d", noise=0.024, seed=371)
    wood_grain(c, "#a83a2a", "#5e1b14", seed=372, vertical=True, grain=0.06, overwrite=False)
    stripes(c, "#c04b36", "#9e3527", period=22, vertical=True, duty=0.35, seed=373, noise=0.01)
    patina(c, "#d06a4a", alpha=0.12, seed=374, blobs=5)


def cell_plaster_trim(c, rng):
    fill(c, "#eee5d2", top="#f7f0e0", bottom="#d4c9b2", noise=0.02, seed=381)
    canvas_h, canvas_w = c.shape[:2]
    gold = ("#d8ac52")
    # Horizontal gold bands with inlaid lozenge motif.
    for y_frac in (0.20, 0.50, 0.80):
        yc = int(canvas_h * y_frac)
        band = 8
        c[max(0, yc - band):min(canvas_h, yc + band), :] = (
            c[max(0, yc - band):min(canvas_h, yc + band), :] * 0.30 + np.array([0.85, 0.68, 0.33], dtype=np.float32) * 0.70
        )
        for x in range(0, canvas_w, 48):
            seal(c, center=((x + 24) / canvas_w, y_frac), radius=0.055, color="#f4dc96", bg="#9c7833", sides=4, glyph=False)
    crackle(c, "#aa9c82", count=10, seed=382, alpha=0.14, width=1.0)
    edge_frame(c, "#c2a15a", width=3, alpha=0.4)


def cell_roof_eave(c, rng):
    fill(c, "#6f2b22", top="#83362a", bottom="#4f1c17", noise=0.025, seed=391)
    stripes(c, "#2f5f55", "#6f2b22", period=32, vertical=True, duty=0.28, seed=392, noise=0.015)
    for x in range(16, 256, 48):
        seal(c, center=(x / 256.0, 0.5), radius=0.10, color="#d9b15b", bg="#4f2019", sides=4, glyph=False)
    patina(c, "#9a4d34", alpha=0.12, seed=393, blobs=5)


def cell_banner_gold(c, rng):
    fill(c, "#d3a64a", top="#e8c370", bottom="#aa7f32", noise=0.022, seed=401)
    stripes(c, "#edd08a", "#c1943f", period=12, vertical=True, duty=0.34, seed=402, noise=0.012)
    seal(c, center=(0.5, 0.5), radius=0.30, color="#f7e3a3", bg="#8a6527", sides=8, glyph_color="#fbeebd")
    veins(c, "#8a6527", count=3, seed=403, alpha=0.18, vertical=False, width=1.5)
    edge_frame(c, "#f4dc96", width=3, alpha=0.35)


def cell_stone_moss(c, rng):
    bricks(c, base="#bdb7a7", mortar="#7c776c", rows=5, cols=3, seed=411, jitter=0.075, mortar_px=3, highlight=0.07)
    patina(c, "#6f8a55", alpha=0.34, seed=412, blobs=9, spread=0.18)
    speckles(c, "#9db77c", 55, seed=413, size=1, alpha=0.25)


def cell_jade_inlay(c, rng):
    fill(c, "#3f8572", top="#58a892", bottom="#286151", noise=0.022, seed=421)
    seal(c, center=(0.5, 0.5), radius=0.36, color="#e3c273", bg="#2f6a5a", sides=8, glyph_color="#c9ebd9")
    stripes(c, "#e3c273", "#3f8572", period=32, vertical=False, duty=0.10, seed=422, noise=0.012)
    speckles(c, "#d3f2e2", 40, seed=423, size=1, alpha=0.2)


def cell_bronze_trim(c, rng):
    fill(c, "#a47d3c", top="#bd9550", bottom="#7d5c29", noise=0.024, seed=431)
    stripes(c, "#bf9752", "#926e34", period=8, vertical=False, duty=0.42, seed=432, noise=0.015)
    patina(c, "#64491f", alpha=0.14, seed=433, blobs=6)
    edge_frame(c, "#cba55f", width=2, alpha=0.35)


def cell_plaster_shadow(c, rng):
    fill(c, "#cfc4ad", top="#d9cfb9", bottom="#b6aa92", noise=0.022, seed=441)
    patina(c, "#b6a685", alpha=0.15, seed=442, blobs=6)
    crackle(c, "#857962", count=16, seed=443, alpha=0.2, width=1.2)


def cell_foundation(c, rng):
    bricks(c, base="#9a958a", mortar="#5f5b53", rows=4, cols=2, seed=451, jitter=0.09, mortar_px=4, highlight=0.09)
    patina(c, "#7d786d", alpha=0.14, seed=452, blobs=6)
    speckles(c, "#c4bfb2", 60, seed=453, size=1, alpha=0.2)


def cell_silk_jade(c, rng):
    fill(c, "#3d8a78", top="#5fb09a", bottom="#276153", noise=0.02, seed=461)
    stripes(c, "#7fc4ae", "#2f7060", period=12, vertical=True, duty=0.38, seed=462, noise=0.012)
    seal(c, center=(0.5, 0.5), radius=0.26, color="#f1d58e", bg="#2b6557", sides=8, glyph_color="#d9f3e5")
    speckles(c, "#d7f4e5", 34, seed=463, size=1, alpha=0.22)
    edge_frame(c, "#e2c375", width=3, alpha=0.4)


def cell_silk_azure(c, rng):
    fill(c, "#356a98", top="#568fbe", bottom="#22476a", noise=0.02, seed=471)
    stripes(c, "#79add4", "#2a557c", period=12, vertical=True, duty=0.38, seed=472, noise=0.012)
    seal(c, center=(0.5, 0.5), radius=0.26, color="#f2d183", bg="#254f75", sides=8, glyph_color="#dcefff")
    speckles(c, "#d5eafb", 34, seed=473, size=1, alpha=0.22)
    edge_frame(c, "#e4c57a", width=3, alpha=0.4)


def cell_silk_amber(c, rng):
    fill(c, "#d5943c", top="#efbb64", bottom="#9e6825", noise=0.02, seed=481)
    stripes(c, "#f5ce7f", "#b97d2f", period=12, vertical=True, duty=0.38, seed=482, noise=0.012)
    seal(c, center=(0.5, 0.5), radius=0.26, color="#fff0bc", bg="#a56e28", sides=8, glyph_color="#fff6d8")
    speckles(c, "#fff0c7", 34, seed=483, size=1, alpha=0.24)
    edge_frame(c, "#f6dc9c", width=3, alpha=0.42)


def cell_roof_ridge(c, rng):
    fill(c, "#6f2a20", top="#873a2b", bottom="#4c1a13", noise=0.02, seed=491)
    roof_tiles(c, base="#9d3b2a", ridge="#de7650", shadow="#5b2118", rows=10, cols=3, seed=492, noise=0.02)
    patina(c, "#e2a35f", alpha=0.14, seed=493, blobs=6)
    edge_frame(c, "#d8ab52", width=4, alpha=0.55)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(2048, CELLS, cols=8, rows=8, seed=2048)
    painters = {
        "stone": cell_stone,
        "stone_dark": cell_stone_dark,
        "plaster": cell_plaster,
        "vermilion_roof": cell_vermilion_roof,
        "gold": cell_gold,
        "jade": cell_jade,
        "wood_door": cell_wood_door,
        "pillar_red": cell_pillar_red,
        "plaster_trim": cell_plaster_trim,
        "roof_eave": cell_roof_eave,
        "banner_gold": cell_banner_gold,
        "stone_moss": cell_stone_moss,
        "jade_inlay": cell_jade_inlay,
        "bronze_trim": cell_bronze_trim,
        "plaster_shadow": cell_plaster_shadow,
        "foundation": cell_foundation,
        "silk_jade": cell_silk_jade,
        "silk_azure": cell_silk_azure,
        "silk_amber": cell_silk_amber,
        "roof_ridge": cell_roof_ridge,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 2048)")


if __name__ == "__main__":
    main()
