#!/usr/bin/env python3
"""Paints the deterministic 2048px 8x8 texture atlas for rorgh.reliquary."""
from __future__ import annotations

import math
import sys
from pathlib import Path

import numpy as np

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from atlas_paint import (  # noqa: E402
    Atlas, brush_line, brush_polyline, crackle, edge_frame, fill, lamellar_rows,
    patina, seal, speckles, stripes, swirl,
)

CELLS = {
    "porcelain_smooth": (0, 0), "porcelain_ribbed": (1, 0), "porcelain_crackle": (2, 0),
    "porcelain_dark": (3, 0), "gold": (4, 0), "gold_bright": (5, 0), "gold_dark": (6, 0),
    "obsidian": (7, 0),
    "obsidian_dark": (0, 1), "cloth_plum": (1, 1), "cloth_plum_light": (2, 1),
    "cloth_plum_dark": (3, 1), "pearl": (4, 1), "violet_glass": (5, 1), "rose_glass": (6, 1),
    "incense_gold": (7, 1),
    "porcelain_floor": (0, 2), "mosaic_gold": (1, 2), "porcelain_lavender": (2, 2),
    "censer_dark": (3, 2), "wax_cream": (4, 2), "filigree": (5, 2),
    "porcelain_shadow": (6, 2), "gold_etched": (7, 2),
}


def _porcelain(c, seed, base, top, bottom, crack="#a79f8e", count=14, alpha=0.16):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    crackle(c, crack, count=count, seed=seed + 1, alpha=alpha, width=1.6)
    patina(c, "#dad2c2", alpha=0.10, seed=seed + 2, blobs=5)
    speckles(c, "#ffffff", 70, seed=seed + 3, size=2, alpha=0.22)
    edge_frame(c, crack, width=4, alpha=0.24)


def cell_porcelain_smooth(c, rng):
    _porcelain(c, 7101, "#f1ede4", "#fffdf8", "#d8d1c2")


def cell_porcelain_ribbed(c, rng):
    lamellar_rows(c, base="#ece7dc", edge="#9a9283", highlight="#fffdf7", rows=5, cols=5,
                  seed=7111, noise=0.012)
    patina(c, "#d8cfbd", alpha=0.08, seed=7112, blobs=4)
    edge_frame(c, "#b0a694", width=4, alpha=0.28)


def cell_porcelain_crackle(c, rng):
    _porcelain(c, 7121, "#efeae0", "#fcf9f2", "#d4ccbc", crack="#b5934b", count=10, alpha=0.46)


def cell_porcelain_dark(c, rng):
    _porcelain(c, 7131, "#cbc3b4", "#dbd3c4", "#b0a797", crack="#8f8778", count=10, alpha=0.18)


def cell_porcelain_shadow(c, rng):
    fill(c, "#b9b1a2", top="#c9c1b2", bottom="#9d9484", noise=0.014, seed=7141)
    patina(c, "#8f8778", alpha=0.14, seed=7142, blobs=6)
    speckles(c, "#e2dbcc", 40, seed=7143, size=2, alpha=0.2)


def cell_porcelain_lavender(c, rng):
    fill(c, "#e3ddec", top="#f4f0fa", bottom="#c5bdd4", noise=0.012, seed=7151)
    crackle(c, "#9d92b0", count=10, seed=7152, alpha=0.18, width=1.4)
    speckles(c, "#ffffff", 50, seed=7153, size=2, alpha=0.25)
    edge_frame(c, "#a39ab3", width=4, alpha=0.26)


def _gold(c, seed, base, top, bottom, pat, edge):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    stripes(c, top, base, period=14, vertical=False, duty=0.48, seed=seed + 1, noise=0.008)
    patina(c, pat, alpha=0.13, seed=seed + 2, blobs=6)
    speckles(c, edge, 44, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, edge, width=4, alpha=0.30)


def cell_gold(c, rng):
    _gold(c, 7161, "#d3aa52", "#e8c472", "#b0893d", "#8c6b2e", "#f4dc98")


def cell_gold_bright(c, rng):
    _gold(c, 7171, "#efcf7a", "#fbe6ab", "#c9a24f", "#a07e3a", "#fff2c8")


def cell_gold_dark(c, rng):
    _gold(c, 7181, "#987739", "#af8c48", "#765a2a", "#5c451f", "#c9a75e")


def cell_gold_etched(c, rng):
    _gold(c, 7191, "#cfa551", "#e8c575", "#9e7934", "#7f602b", "#f0d38e")
    for r, alpha in ((0.36, 0.50), (0.24, 0.40)):
        pts = [(128 + r * 124 * math.cos(a), 128 + r * 124 * math.sin(a))
               for a in np.linspace(0, math.tau, 40)]
        brush_polyline(c, pts, "#6f5122", width=4.0, alpha=alpha)
    for i in range(12):
        a = i * math.tau / 12.0
        brush_line(c, (128 + 80 * math.cos(a), 128 + 80 * math.sin(a)),
                   (128 + 118 * math.cos(a), 128 + 118 * math.sin(a)), "#6f5122", width=3.0, alpha=0.4)
    edge_frame(c, "#7a5b27", width=4, alpha=0.36)


def cell_filigree(c, rng):
    fill(c, "#cfa551", top="#e8c575", bottom="#9e7934", noise=0.012, seed=7201)
    for i in range(3):
        cx = 42 + i * 86
        swirl(c, center=(cx / 256, 0.36 + (i % 2) * 0.26), radius=0.20, color="#fff0bd",
              turns=1.9, width=0.05, alpha=0.50)
        swirl(c, center=(cx / 256, 0.36 + (i % 2) * 0.26), radius=0.11, color="#6f5122",
              turns=1.3, width=0.035, alpha=0.34)
    speckles(c, "#fff3c8", 60, seed=7202, size=2, alpha=0.26)
    edge_frame(c, "#7a5b27", width=4, alpha=0.36)


def cell_obsidian(c, rng):
    fill(c, "#171a25", top="#2a3045", bottom="#0a0c13", noise=0.010, seed=7211)
    swirl(c, center=(0.62, 0.34), radius=0.36, color="#55648f", turns=1.2, width=0.085, alpha=0.32)
    swirl(c, center=(0.38, 0.62), radius=0.22, color="#7564ad", turns=1.0, width=0.050, alpha=0.26)
    speckles(c, "#b7abe8", 36, seed=7212, size=2, alpha=0.34)
    edge_frame(c, "#04050a", width=5, alpha=0.5)


def cell_obsidian_dark(c, rng):
    fill(c, "#10121a", top="#1e2435", bottom="#07080d", noise=0.012, seed=7221)
    swirl(c, center=(0.36, 0.42), radius=0.26, color="#394566", turns=0.9, width=0.07, alpha=0.26)
    speckles(c, "#7e7ec0", 28, seed=7222, size=2, alpha=0.3)


def _plum(c, seed, base, top, bottom, hi, line):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    stripes(c, hi, bottom, period=12, vertical=True, duty=0.42, seed=seed + 1, noise=0.010)
    for i in range(4):
        yy = 32 + i * 56
        brush_polyline(c, [(16, yy + 20), (72, yy), (128, yy + 24), (184, yy), (240, yy + 20)],
                       line, width=4.0, alpha=0.26)
        brush_polyline(c, [(16, yy + 6), (72, yy - 14), (128, yy + 10), (184, yy - 14), (240, yy + 6)],
                       hi, width=2.6, alpha=0.20)
    speckles(c, hi, 44, seed=seed + 2, size=2, alpha=0.20)
    edge_frame(c, bottom, width=4, alpha=0.38)


def cell_cloth_plum(c, rng):
    _plum(c, 7231, "#46335a", "#58436f", "#332444", "#7c6298", "#2d2040")


def cell_cloth_plum_light(c, rng):
    _plum(c, 7241, "#66507f", "#7a6394", "#4b3964", "#a086bc", "#402f58")


def cell_cloth_plum_dark(c, rng):
    _plum(c, 7251, "#2f223f", "#3d2d50", "#21172d", "#5b4575", "#1d1429")


def cell_pearl(c, rng):
    fill(c, "#e5deec", top="#fbf7ff", bottom="#bdb4ca", noise=0.012, seed=7261)
    swirl(c, center=(0.36, 0.32), radius=0.30, color="#ffffff", turns=1.4, width=0.065, alpha=0.50)
    swirl(c, center=(0.65, 0.68), radius=0.22, color="#c5b5e4", turns=1.1, width=0.05, alpha=0.34)
    speckles(c, "#ffffff", 50, seed=7262, size=2, alpha=0.3)


def cell_violet_glass(c, rng):
    fill(c, "#6f5aa8", top="#b39bf0", bottom="#47367a", noise=0.012, seed=7271)
    swirl(c, center=(0.42, 0.40), radius=0.32, color="#eadfff", turns=1.5, width=0.06, alpha=0.42)
    speckles(c, "#fbf7ff", 56, seed=7272, size=2, alpha=0.32)
    edge_frame(c, "#38285f", width=5, alpha=0.48)


def cell_rose_glass(c, rng):
    fill(c, "#b57aa8", top="#e7b0d8", bottom="#7e4b76", noise=0.012, seed=7281)
    swirl(c, center=(0.50, 0.48), radius=0.30, color="#ffe6fb", turns=1.3, width=0.055, alpha=0.38)
    speckles(c, "#fff5fd", 46, seed=7282, size=2, alpha=0.28)


def cell_incense_gold(c, rng):
    fill(c, "#c9974a", top="#edc373", bottom="#8d642a", noise=0.014, seed=7291)
    patina(c, "#fff0bc", alpha=0.26, seed=7292, blobs=10)
    speckles(c, "#fff6d8", 70, seed=7293, size=2, alpha=0.32)
    edge_frame(c, "#6f4f21", width=4, alpha=0.4)


def cell_porcelain_floor(c, rng):
    _porcelain(c, 7301, "#ebe5d9", "#f8f4ec", "#cfc6b5")
    for r in (0.36, 0.24, 0.12):
        pts = [(128 + r * 122 * math.cos(a), 128 + r * 122 * math.sin(a))
               for a in np.linspace(0, math.tau, 40)]
        brush_polyline(c, pts, "#c49a49", width=5.0, alpha=0.60)
        pts2 = [(128 + (r - 0.035) * 122 * math.cos(a), 128 + (r - 0.035) * 122 * math.sin(a))
                for a in np.linspace(0, math.tau, 40)]
        brush_polyline(c, pts2, "#d8b46a", width=2.4, alpha=0.50)
    for i in range(8):
        a = i * math.tau / 8.0
        brush_line(c, (128 + 0.12 * 122 * math.cos(a), 128 + 0.12 * 122 * math.sin(a)),
                   (128 + 0.40 * 122 * math.cos(a), 128 + 0.40 * 122 * math.sin(a)),
                   "#b58b3f", width=4.0, alpha=0.48)
    speckles(c, "#fffaf0", 54, seed=7303, size=2, alpha=0.22)


def cell_mosaic_gold(c, rng):
    fill(c, "#c89e4a", top="#e5c06d", bottom="#9b742e", noise=0.014, seed=7311)
    seal(c, center=(0.5, 0.5), radius=0.42, color="#fbe7a6", bg="#80602a", sides=12,
         glyph_color="#fff4cd")
    swirl(c, center=(0.5, 0.5), radius=0.26, color="#fff2c1", turns=1.8, width=0.035, alpha=0.5)
    speckles(c, "#fff7d8", 56, seed=7312, size=2, alpha=0.26)
    edge_frame(c, "#6f5121", width=4, alpha=0.38)


def cell_censer_dark(c, rng):
    fill(c, "#1d1a24", top="#2d2938", bottom="#100e15", noise=0.016, seed=7321)
    patina(c, "#5f576f", alpha=0.22, seed=7322, blobs=5)
    speckles(c, "#c8a558", 48, seed=7323, size=2, alpha=0.28)
    edge_frame(c, "#0b0910", width=4, alpha=0.5)


def cell_wax_cream(c, rng):
    fill(c, "#e8d8ad", top="#fbf0ce", bottom="#c0aa7a", noise=0.014, seed=7331)
    swirl(c, center=(0.42, 0.38), radius=0.25, color="#fffbe8", turns=1.2, width=0.06, alpha=0.36)
    speckles(c, "#b49b68", 32, seed=7332, size=2, alpha=0.22)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(2048, CELLS, cols=8, rows=8, seed=7100)
    painters = {name: globals()[f"cell_{name}"] for name in CELLS}
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 2048)")


if __name__ == "__main__":
    main()
