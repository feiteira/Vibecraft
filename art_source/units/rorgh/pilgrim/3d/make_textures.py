#!/usr/bin/env python3
"""Paints the deterministic 1024px 8x8 texture atlas for rorgh.pilgrim.

Glazed bone-porcelain, kintsugi seams, smoked obsidian, burnished liturgical
gold and velvet plum cloth tuned for the hooded acolyte-automaton and its
levitating filigree censer.
"""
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
    patina, seal, speckles, stripes, swirl, veins,
)

CELLS = {
    # Row 0 - porcelain, gold, obsidian
    "porcelain_smooth": (0, 0), "porcelain_panel": (1, 0), "porcelain_crackle": (2, 0),
    "porcelain_dark": (3, 0), "gold": (4, 0), "gold_bright": (5, 0), "gold_dark": (6, 0),
    "obsidian": (7, 0),
    # Row 1 - plum cloth, silver, glass, censer interior
    "cloth_plum": (0, 1), "cloth_plum_dark": (1, 1), "cloth_plum_light": (2, 1),
    "cloth_plum_weave": (3, 1), "silver": (4, 1), "violet_glass": (5, 1),
    "censer_dark": (6, 1), "halo_etch": (7, 1),
    # Row 2 - seals, clay, inlays
    "emblem_celestial": (0, 2), "emblem_moon": (1, 2), "clay_loam": (2, 2),
    "clay_ember": (3, 2), "ash": (4, 2), "wax_cream": (5, 2), "ink_glass": (6, 2),
    "pearl": (7, 2),
    # Row 3 - extra accents
    "porcelain_rib": (0, 3), "gold_filigree": (1, 3), "plum_velvet": (2, 3),
    "obsidian_matte": (3, 3), "rose_glass": (4, 3), "clay_pale": (5, 3),
    "silver_dark": (6, 3), "porcelain_lavender": (7, 3),
}


def _porcelain(c, seed, base, top, bottom, crack_color="#a79f8e", crack_count=12, crack_alpha=0.16):
    fill(c, base, top=top, bottom=bottom, noise=0.012, seed=seed)
    crackle(c, crack_color, count=crack_count, seed=seed + 1, alpha=crack_alpha, width=1.2)
    patina(c, "#d8d0c0", alpha=0.10, seed=seed + 2, blobs=4)
    speckles(c, "#ffffff", 36, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, crack_color, width=2, alpha=0.24)


def cell_porcelain_smooth(c, rng):
    _porcelain(c, 4101, "#f1ede4", "#fffdf8", "#d8d1c2")


def cell_porcelain_panel(c, rng):
    lamellar_rows(c, base="#ece7dc", edge="#9a9283", highlight="#fffdf7", rows=5, cols=5,
                  seed=4111, noise=0.012)
    patina(c, "#d8cfbd", alpha=0.08, seed=4112, blobs=4)
    edge_frame(c, "#b0a694", width=2, alpha=0.28)


def cell_porcelain_crackle(c, rng):
    _porcelain(c, 4121, "#efeae0", "#fcf9f2", "#d4ccbc", crack_color="#b5934b",
               crack_count=9, crack_alpha=0.46)


def cell_porcelain_dark(c, rng):
    _porcelain(c, 4131, "#cbc3b4", "#dbd3c4", "#b0a797", crack_color="#8f8778",
               crack_count=10, crack_alpha=0.18)


def cell_porcelain_rib(c, rng):
    _porcelain(c, 4141, "#efeae0", "#fdfbf5", "#d4cdbf")
    h, w = c.shape[:2]
    for i in range(8):
        x = 8 + i * 16
        brush_line(c, (x, 3), (x, h - 3), "#b6ad9c", width=2.0, alpha=0.24)
        brush_line(c, (x + 4, 3), (x + 4, h - 3), "#ffffff", width=1.6, alpha=0.30)


def cell_porcelain_lavender(c, rng):
    fill(c, "#e4deec", top="#f4f0fa", bottom="#c6bed5", noise=0.012, seed=4151)
    crackle(c, "#9d92b0", count=8, seed=4152, alpha=0.18, width=1.1)
    speckles(c, "#ffffff", 30, seed=4153, size=1, alpha=0.25)
    edge_frame(c, "#a39ab3", width=2, alpha=0.26)


def _gold(c, seed, base, top, bottom, pat, edge):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    # Soft brushed sheen rather than high-contrast candy stripes, so thin trim
    # ribbons read as solid burnished gold.
    stripes(c, top, base, period=11, vertical=False, duty=0.48, seed=seed + 1, noise=0.008)
    patina(c, pat, alpha=0.14, seed=seed + 2, blobs=5)
    speckles(c, edge, 22, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, edge, width=2, alpha=0.30)


def cell_gold(c, rng):
    _gold(c, 4161, "#d3aa52", "#e8c472", "#b0893d", "#8c6b2e", "#f4dc98")


def cell_gold_bright(c, rng):
    _gold(c, 4171, "#efcf7a", "#fbe6ab", "#c9a24f", "#a07e3a", "#fff2c8")


def cell_gold_dark(c, rng):
    _gold(c, 4181, "#987739", "#af8c48", "#765a2a", "#5c451f", "#c9a75e")


def cell_gold_filigree(c, rng):
    fill(c, "#cfa551", top="#e8c575", bottom="#9e7934", noise=0.012, seed=4191)
    for i in range(4):
        cx = 20 + i * 30
        swirl(c, center=(cx / 128, 0.36 + (i % 2) * 0.26), radius=0.20, color="#fff0bd",
              turns=1.9, width=0.05, alpha=0.50)
        swirl(c, center=(cx / 128, 0.36 + (i % 2) * 0.26), radius=0.11, color="#6f5122",
              turns=1.3, width=0.035, alpha=0.34)
    speckles(c, "#fff3c8", 28, seed=4192, size=1, alpha=0.26)
    edge_frame(c, "#7a5b27", width=2, alpha=0.36)


def cell_obsidian(c, rng):
    fill(c, "#171a25", top="#282d40", bottom="#0a0c13", noise=0.010, seed=4201)
    swirl(c, center=(0.62, 0.34), radius=0.36, color="#4c577d", turns=1.2, width=0.085, alpha=0.30)
    swirl(c, center=(0.38, 0.62), radius=0.22, color="#6f5fa4", turns=1.0, width=0.050, alpha=0.24)
    speckles(c, "#b7abe8", 18, seed=4202, size=1, alpha=0.34)
    edge_frame(c, "#04050a", width=4, alpha=0.55)


def cell_ink_glass(c, rng):
    fill(c, "#11141d", top="#20263a", bottom="#080a0f", noise=0.010, seed=4211)
    swirl(c, center=(0.36, 0.40), radius=0.28, color="#3e486b", turns=0.9, width=0.07, alpha=0.26)
    speckles(c, "#8680bf", 14, seed=4212, size=1, alpha=0.3)


def cell_obsidian_matte(c, rng):
    fill(c, "#252937", top="#32384a", bottom="#171a22", noise=0.014, seed=4221)
    patina(c, "#4f5872", alpha=0.16, seed=4222, blobs=5)
    speckles(c, "#7b83a3", 20, seed=4223, size=1, alpha=0.22)


def _plum(c, seed, base, top, bottom, hi, line, pattern=True):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    stripes(c, hi, bottom, period=8, vertical=True, duty=0.42, seed=seed + 1, noise=0.012)
    if pattern:
        for i in range(4):
            yy = 16 + i * 28
            brush_polyline(c, [(8, yy + 10), (36, yy), (64, yy + 12), (92, yy), (120, yy + 10)],
                           line, width=2.2, alpha=0.26)
            brush_polyline(c, [(8, yy + 3), (36, yy - 7), (64, yy + 5), (92, yy - 7), (120, yy + 3)],
                           hi, width=1.4, alpha=0.20)
    speckles(c, hi, 22, seed=seed + 2, size=1, alpha=0.20)
    edge_frame(c, bottom, width=2, alpha=0.38)


def cell_cloth_plum(c, rng):
    _plum(c, 4231, "#46335a", "#58436f", "#332444", "#7c6298", "#2d2040")


def cell_cloth_plum_dark(c, rng):
    _plum(c, 4241, "#2f223f", "#3d2d50", "#21172d", "#5b4575", "#1d1429")


def cell_cloth_plum_light(c, rng):
    _plum(c, 4251, "#66507f", "#7a6394", "#4b3964", "#a086bc", "#402f58")


def cell_cloth_plum_weave(c, rng):
    fill(c, "#40305a", top="#503e6a", bottom="#2e2143", noise=0.012, seed=4261)
    stripes(c, "#786291", "#322448", period=7, vertical=True, duty=0.42, seed=4262, noise=0.010)
    stripes(c, "#6a5584", "#38294f", period=7, vertical=False, duty=0.42, seed=4263, noise=0.010)
    for i in range(4):
        yy = 20 + i * 26
        brush_polyline(c, [(10, yy + 8), (42, yy), (64, yy + 8), (86, yy), (118, yy + 8)],
                       "#c0a6db", width=2.0, alpha=0.20)
    edge_frame(c, "#281c3a", width=2, alpha=0.36)


def cell_plum_velvet(c, rng):
    fill(c, "#4e3968", top="#634b80", bottom="#37274e", noise=0.016, seed=4271)
    patina(c, "#8d73ac", alpha=0.18, seed=4272, blobs=6)
    patina(c, "#2b1d3f", alpha=0.16, seed=4273, blobs=6)
    speckles(c, "#bda4dc", 34, seed=4274, size=1, alpha=0.22)
    edge_frame(c, "#2a1c3e", width=2, alpha=0.36)


def cell_silver(c, rng):
    fill(c, "#c8c3d2", top="#e9e4f1", bottom="#9c97a8", noise=0.014, seed=4281)
    stripes(c, "#e8e3f1", "#aaa5b6", period=7, vertical=False, duty=0.45, seed=4282, noise=0.012)
    patina(c, "#8a8597", alpha=0.14, seed=4283, blobs=5)
    edge_frame(c, "#7d788b", width=2, alpha=0.34)


def cell_silver_dark(c, rng):
    fill(c, "#8b8699", top="#a5a0b3", bottom="#696478", noise=0.014, seed=4291)
    stripes(c, "#a5a0b3", "#747084", period=8, vertical=False, duty=0.44, seed=4292, noise=0.012)
    patina(c, "#5b5669", alpha=0.16, seed=4293, blobs=5)


def cell_violet_glass(c, rng):
    fill(c, "#6f5aa8", top="#b39bf0", bottom="#47367a", noise=0.012, seed=4301)
    swirl(c, center=(0.42, 0.40), radius=0.32, color="#eadfff", turns=1.5, width=0.06, alpha=0.42)
    speckles(c, "#fbf7ff", 28, seed=4302, size=1, alpha=0.32)
    edge_frame(c, "#38285f", width=3, alpha=0.48)


def cell_rose_glass(c, rng):
    fill(c, "#b57aa8", top="#e7b0d8", bottom="#7e4b76", noise=0.012, seed=4311)
    swirl(c, center=(0.50, 0.48), radius=0.30, color="#ffe6fb", turns=1.3, width=0.055, alpha=0.38)
    speckles(c, "#fff5fd", 24, seed=4312, size=1, alpha=0.28)


def cell_halo_etch(c, rng):
    _porcelain(c, 4321, "#f0ebe1", "#fdfaf4", "#d6cebf", crack_color="#b5a98f",
               crack_count=6, crack_alpha=0.14)
    for i, r in enumerate((0.30, 0.20)):
        brush_polyline(c, [(64 + r * 62 * math.cos(a), 64 + r * 62 * math.sin(a))
                           for a in np.linspace(0, math.tau, 28)],
                       "#c79f4b", width=2.4, alpha=0.42)
    swirl(c, center=(0.5, 0.5), radius=0.14, color="#cfa650", turns=1.8, width=0.04, alpha=0.45)


def cell_censer_dark(c, rng):
    fill(c, "#1d1a24", top="#2d2938", bottom="#100e15", noise=0.016, seed=4331)
    patina(c, "#5f576f", alpha=0.22, seed=4332, blobs=5)
    speckles(c, "#c8a558", 28, seed=4333, size=1, alpha=0.28)
    edge_frame(c, "#0b0910", width=3, alpha=0.5)


def cell_emblem_celestial(c, rng):
    fill(c, "#c89e4a", top="#e5c06d", bottom="#9b742e", noise=0.014, seed=4341)
    seal(c, center=(0.5, 0.5), radius=0.42, color="#fbe7a6", bg="#80602a", sides=12,
         glyph_color="#fff4cd")
    swirl(c, center=(0.5, 0.5), radius=0.26, color="#fff2c1", turns=1.8, width=0.035, alpha=0.5)
    speckles(c, "#fff7d8", 30, seed=4342, size=1, alpha=0.26)
    edge_frame(c, "#6f5121", width=2, alpha=0.38)


def cell_emblem_moon(c, rng):
    fill(c, "#4b3766", top="#624780", bottom="#35254a", noise=0.014, seed=4351)
    seal(c, center=(0.5, 0.5), radius=0.40, color="#f3d78e", bg="#2f2141", sides=8,
         glyph_color="#fff0bf")
    swirl(c, center=(0.5, 0.5), radius=0.24, color="#c9a95e", turns=1.4, width=0.04, alpha=0.42)


def _clay(c, seed, base, top, bottom, dark, light):
    fill(c, base, top=top, bottom=bottom, noise=0.02, seed=seed)
    patina(c, light, alpha=0.16, seed=seed + 1, blobs=5)
    patina(c, dark, alpha=0.18, seed=seed + 2, blobs=5)
    speckles(c, light, 26, seed=seed + 3, size=1, alpha=0.24)
    crackle(c, dark, count=7, seed=seed + 4, alpha=0.22, width=1.1)


def cell_clay_loam(c, rng):
    _clay(c, 4361, "#9a5f3f", "#b47450", "#6c3e2a", "#4d2a1c", "#d9a077")


def cell_clay_ember(c, rng):
    _clay(c, 4371, "#c7824a", "#e3a05f", "#8d572b", "#6d411f", "#ffd694")


def cell_clay_pale(c, rng):
    _clay(c, 4381, "#b99c7d", "#d6b998", "#8a6f54", "#6a523c", "#f1dcc4")


def cell_ash(c, rng):
    fill(c, "#6f6a72", top="#8b858f", bottom="#514d57", noise=0.022, seed=4391)
    patina(c, "#b5afb9", alpha=0.16, seed=4392, blobs=6)
    speckles(c, "#d5cfd8", 34, seed=4393, size=1, alpha=0.24)


def cell_wax_cream(c, rng):
    fill(c, "#e8d8ad", top="#fbf0ce", bottom="#c0aa7a", noise=0.014, seed=4401)
    swirl(c, center=(0.42, 0.38), radius=0.25, color="#fffbe8", turns=1.2, width=0.06, alpha=0.36)
    speckles(c, "#b49b68", 16, seed=4402, size=1, alpha=0.22)


def cell_pearl(c, rng):
    fill(c, "#e5deec", top="#fbf7ff", bottom="#bdb4ca", noise=0.012, seed=4411)
    swirl(c, center=(0.36, 0.32), radius=0.30, color="#ffffff", turns=1.4, width=0.065, alpha=0.50)
    swirl(c, center=(0.65, 0.68), radius=0.22, color="#c5b5e4", turns=1.1, width=0.05, alpha=0.34)
    speckles(c, "#ffffff", 24, seed=4412, size=1, alpha=0.3)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(1024, CELLS, cols=8, rows=8, seed=4160)
    painters = {
        "porcelain_smooth": cell_porcelain_smooth,
        "porcelain_panel": cell_porcelain_panel,
        "porcelain_crackle": cell_porcelain_crackle,
        "porcelain_dark": cell_porcelain_dark,
        "gold": cell_gold,
        "gold_bright": cell_gold_bright,
        "gold_dark": cell_gold_dark,
        "obsidian": cell_obsidian,
        "cloth_plum": cell_cloth_plum,
        "cloth_plum_dark": cell_cloth_plum_dark,
        "cloth_plum_light": cell_cloth_plum_light,
        "cloth_plum_weave": cell_cloth_plum_weave,
        "silver": cell_silver,
        "violet_glass": cell_violet_glass,
        "censer_dark": cell_censer_dark,
        "halo_etch": cell_halo_etch,
        "emblem_celestial": cell_emblem_celestial,
        "emblem_moon": cell_emblem_moon,
        "clay_loam": cell_clay_loam,
        "clay_ember": cell_clay_ember,
        "ash": cell_ash,
        "wax_cream": cell_wax_cream,
        "ink_glass": cell_ink_glass,
        "pearl": cell_pearl,
        "porcelain_rib": cell_porcelain_rib,
        "gold_filigree": cell_gold_filigree,
        "plum_velvet": cell_plum_velvet,
        "obsidian_matte": cell_obsidian_matte,
        "rose_glass": cell_rose_glass,
        "clay_pale": cell_clay_pale,
        "silver_dark": cell_silver_dark,
        "porcelain_lavender": cell_porcelain_lavender,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 1024)")


if __name__ == "__main__":
    main()
