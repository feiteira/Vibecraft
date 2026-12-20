#!/usr/bin/env python3
"""Paints the deterministic 2048px 8x8 texture atlas for choir.hearthroot."""
from __future__ import annotations

import math
import sys
from pathlib import Path

import numpy as np

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from atlas_paint import (  # noqa: E402
    Atlas, brush_line, brush_polyline, crackle, edge_frame, fill, patina,
    speckles, stripes, swirl, veins, wood_grain,
)

CELLS = {
    "bark_dark": (0, 0), "bark_mid": (1, 0), "bark_light": (2, 0), "bark_moss": (3, 0),
    "bone_bark": (4, 0), "root_red": (5, 0), "leaf_deep": (6, 0), "leaf_mid": (7, 0),
    "leaf_light": (0, 1), "leaf_teal": (1, 1), "moss_ground": (2, 1), "soil": (3, 1),
    "stone_moss": (4, 1), "glow_fleck": (5, 1), "gold_resin": (6, 1), "blossom_coral": (7, 1),
    "blossom_cream": (0, 2), "mushroom_cap": (1, 2), "mushroom_gill": (2, 2),
    "hollow_dark": (3, 2), "rune_stone": (4, 2), "canopy_under": (5, 2),
    "spore_gold": (6, 2), "leaf_vein": (7, 2),
}


def _bark(c, seed, base, dark, light, top=None, bottom=None, ridges=9):
    wood_grain(c, base, dark, seed=seed, vertical=True, grain=0.08, overwrite=True)
    h, w = c.shape[:2]
    for i in range(ridges):
        x = 10 + i * (w - 20) / max(1, ridges - 1)
        wob = 8.0
        pts = []
        for k in range(9):
            yy = k * (h - 1) / 8.0
            pts.append((x + math.sin(k * 1.3 + i * 0.8) * wob, yy))
        brush_polyline(c, pts, dark, width=4.0, alpha=0.30)
        brush_polyline(c, [(px + 4, py) for px, py in pts], light, width=2.2, alpha=0.26)
    if top is not None or bottom is not None:
        t = np.linspace(0, 1, h, dtype=np.float32)[:, None, None]
        c0 = np.array([int((top or base)[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], dtype=np.float32)
        c1 = np.array([int((bottom or base)[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], dtype=np.float32)
        # Blend a gentle top/bottom tint (60%) while keeping carved grain.
        c[:] = c * 0.5 + (c0[None, None, :] * (1 - t) + c1[None, None, :] * t) * 0.5
    patina(c, light, alpha=0.12, seed=seed + 1, blobs=6)
    speckles(c, light, 34, seed=seed + 2, size=2, alpha=0.20)
    edge_frame(c, dark, width=4, alpha=0.35)


def cell_bark_dark(c, rng):
    _bark(c, 6101, "#43312a", "#1d1310", "#7a5c47", top="#4f3a30", bottom="#2c1e19")


def cell_bark_mid(c, rng):
    _bark(c, 6111, "#6a4a36", "#35231a", "#a17c5c", top="#78583f", bottom="#4b3325")


def cell_bark_light(c, rng):
    _bark(c, 6121, "#967253", "#533b2a", "#c9a680", top="#a58262", bottom="#71553d")


def cell_bark_moss(c, rng):
    _bark(c, 6131, "#4d4430", "#241d15", "#8f8a54", top="#5a5a38", bottom="#322a1f", ridges=8)
    patina(c, "#4b7a42", alpha=0.42, seed=6135, blobs=11, spread=0.24)
    patina(c, "#87b36a", alpha=0.24, seed=6136, blobs=8, spread=0.16)
    speckles(c, "#bfe09e", 70, seed=6137, size=2, alpha=0.26)


def cell_root_red(c, rng):
    _bark(c, 6141, "#8f4b32", "#4b2417", "#cc7b55", top="#a75a3c", bottom="#6a331f", ridges=7)
    patina(c, "#e09a6a", alpha=0.14, seed=6145, blobs=6)


def cell_bone_bark(c, rng):
    fill(c, "#ded4c0", top="#f1e9d8", bottom="#b9ad95", noise=0.014, seed=6151)
    wood_grain(c, "#d6ccb6", "#9b8e76", seed=6152, vertical=True, grain=0.045, overwrite=False)
    crackle(c, "#8c8069", count=10, seed=6153, alpha=0.20, width=1.6)
    patina(c, "#c5b596", alpha=0.16, seed=6154, blobs=5)
    speckles(c, "#fffaf0", 46, seed=6155, size=1, alpha=0.26)
    edge_frame(c, "#9a8b70", width=3, alpha=0.35)


def _leaf(c, seed, base, top, bottom, vein_dark, vein_light, ribs=5):
    fill(c, base, top=top, bottom=bottom, noise=0.018, seed=seed)
    h, w = c.shape[:2]
    mid = w * 0.5
    brush_line(c, (mid, 6), (mid, h - 6), vein_light, width=6.0, alpha=0.44)
    for i in range(ribs):
        y = 26 + i * (h - 44) / max(1, ribs - 1)
        dx = 90 - i * 5
        brush_line(c, (mid, y + 22), (mid - dx, y - 14), vein_light, width=3.0, alpha=0.32)
        brush_line(c, (mid, y + 22), (mid + dx, y - 14), vein_light, width=3.0, alpha=0.32)
        brush_line(c, (mid, y + 28), (mid - dx * 0.85, y - 4), vein_dark, width=2.4, alpha=0.26)
        brush_line(c, (mid, y + 28), (mid + dx * 0.85, y - 4), vein_dark, width=2.4, alpha=0.26)
    patina(c, top, alpha=0.12, seed=seed + 1, blobs=6)
    speckles(c, vein_light, 40, seed=seed + 2, size=1, alpha=0.22)
    edge_frame(c, vein_dark, width=3, alpha=0.32)


def cell_leaf_deep(c, rng):
    _leaf(c, 6161, "#2d5136", "#3d6b45", "#1f3a29", "#173021", "#6fa06e")


def cell_leaf_mid(c, rng):
    _leaf(c, 6171, "#4a7c4e", "#639763", "#345d3d", "#274a30", "#98c889")


def cell_leaf_light(c, rng):
    _leaf(c, 6181, "#7ba85f", "#9bc779", "#577f49", "#3f6339", "#d4edb0")


def cell_leaf_teal(c, rng):
    _leaf(c, 6191, "#3f7a6a", "#5b9e8a", "#2b574d", "#1d433b", "#a0e0c9")


def cell_leaf_vein(c, rng):
    fill(c, "#5d8e56", top="#7fb271", bottom="#3e6945", noise=0.018, seed=6201)
    for i in range(-3, 5):
        x = i * 36
        brush_line(c, (x, 0), (x + 90, 256), "#d5eeb0", width=3.0, alpha=0.38)
        brush_line(c, (x + 12, 0), (x + 102, 256), "#274c31", width=2.2, alpha=0.32)
    speckles(c, "#e7f8c8", 40, seed=6202, size=1, alpha=0.24)


def cell_moss_ground(c, rng):
    fill(c, "#4e7438", top="#688f4b", bottom="#37582d", noise=0.022, seed=6211)
    patina(c, "#8db362", alpha=0.22, seed=6212, blobs=10)
    patina(c, "#2b4727", alpha=0.20, seed=6213, blobs=9)
    speckles(c, "#d2dfa0", 80, seed=6214, size=2, alpha=0.28)
    speckles(c, "#35522a", 60, seed=6215, size=1, alpha=0.26)


def cell_soil(c, rng):
    fill(c, "#4b3a2b", top="#5f4a38", bottom="#31241b", noise=0.02, seed=6221)
    patina(c, "#6f573f", alpha=0.16, seed=6222, blobs=7)
    speckles(c, "#8f7457", 46, seed=6223, size=2, alpha=0.22)
    speckles(c, "#211811", 36, seed=6224, size=1, alpha=0.24)


def cell_stone_moss(c, rng):
    fill(c, "#77766c", top="#939184", bottom="#57574f", noise=0.022, seed=6231)
    patina(c, "#557444", alpha=0.38, seed=6232, blobs=10, spread=0.20)
    patina(c, "#8fb170", alpha=0.20, seed=6233, blobs=6)
    crackle(c, "#3e3d37", count=10, seed=6234, alpha=0.22, width=1.4)
    speckles(c, "#c6c4b4", 46, seed=6235, size=1, alpha=0.20)


def cell_glow_fleck(c, rng):
    fill(c, "#69d6ac", top="#a4f2d1", bottom="#2f8a70", noise=0.016, seed=6241)
    patina(c, "#e4fff2", alpha=0.34, seed=6242, blobs=8, spread=0.2)
    speckles(c, "#ffffff", 90, seed=6243, size=2, alpha=0.42)
    speckles(c, "#1e6756", 44, seed=6244, size=1, alpha=0.26)


def cell_gold_resin(c, rng):
    fill(c, "#d3a146", top="#f0c873", bottom="#966d2b", noise=0.018, seed=6251)
    swirl(c, center=(0.42, 0.42), radius=0.32, color="#fff0bb", turns=1.5, width=0.07, alpha=0.40)
    stripes(c, "#ecc372", "#cb9941", period=22, vertical=False, duty=0.38, seed=6252, noise=0.012)
    speckles(c, "#fff5d2", 42, seed=6253, size=1, alpha=0.28)
    edge_frame(c, "#7b5621", width=3, alpha=0.40)


def _blossom(c, seed, base, top, bottom, glow):
    fill(c, base, top=top, bottom=bottom, noise=0.016, seed=seed)
    for i in range(5):
        a = i * math.tau / 5.0
        cx, cy = 0.5 + 0.20 * math.cos(a), 0.5 + 0.20 * math.sin(a)
        swirl(c, center=(cx, cy), radius=0.20, color=glow, turns=1.5, width=0.075, alpha=0.52)
    swirl(c, center=(0.5, 0.5), radius=0.16, color="#f3cf72", turns=1.2, width=0.085, alpha=0.80)
    speckles(c, glow, 40, seed=seed + 1, size=2, alpha=0.26)
    edge_frame(c, bottom, width=4, alpha=0.36)


def cell_blossom_coral(c, rng):
    _blossom(c, 6261, "#cd6b4f", "#e78d6d", "#8c402d", "#ffd2bd")


def cell_blossom_cream(c, rng):
    _blossom(c, 6271, "#e8ddc4", "#fdf5e4", "#b4a487", "#fffdf6")


def cell_mushroom_cap(c, rng):
    fill(c, "#59cba5", top="#93ecd0", bottom="#2b7f6c", noise=0.016, seed=6281)
    patina(c, "#e8fff5", alpha=0.32, seed=6282, blobs=10, spread=0.20)
    speckles(c, "#ffffff", 70, seed=6283, size=2, alpha=0.42)
    speckles(c, "#1d6557", 36, seed=6284, size=2, alpha=0.26)


def cell_mushroom_gill(c, rng):
    fill(c, "#cde8d6", top="#f0fbf3", bottom="#8fbba5", noise=0.012, seed=6291)
    for i in range(26):
        x = 4 + i * 10
        brush_line(c, (x, 4), (x + (32 if i % 2 else -32), 252), "#5f9a83", width=4.0, alpha=0.30)
    edge_frame(c, "#7fa892", width=4, alpha=0.34)


def cell_hollow_dark(c, rng):
    fill(c, "#121b18", top="#22342d", bottom="#070c0b", noise=0.014, seed=6301)
    patina(c, "#1d4a3f", alpha=0.30, seed=6302, blobs=7)
    speckles(c, "#5fc6a4", 36, seed=6303, size=2, alpha=0.25)
    edge_frame(c, "#050908", width=5, alpha=0.5)


def cell_rune_stone(c, rng):
    fill(c, "#394944", top="#4d6058", bottom="#25322f", noise=0.02, seed=6311)
    for i in range(5):
        x = 34 + i * 44
        brush_line(c, (x, 20), (x, 236), "#62d9b6", width=5.0, alpha=0.44)
        brush_line(c, (x, 120), (x + 26, 96), "#8fe9cd", width=4.0, alpha=0.38)
    swirl(c, center=(0.5, 0.5), radius=0.28, color="#8fe9cd", turns=1.5, width=0.05, alpha=0.42)
    speckles(c, "#b8f5e0", 46, seed=6312, size=2, alpha=0.26)


def cell_canopy_under(c, rng):
    fill(c, "#223e2f", top="#305746", bottom="#14261e", noise=0.02, seed=6321)
    patina(c, "#3f7357", alpha=0.26, seed=6322, blobs=8)
    speckles(c, "#77a681", 44, seed=6323, size=2, alpha=0.20)


def cell_spore_gold(c, rng):
    fill(c, "#d8a94f", top="#f5d187", bottom="#9a6e2f", noise=0.016, seed=6331)
    patina(c, "#fff0bc", alpha=0.32, seed=6332, blobs=10)
    speckles(c, "#fff8dc", 88, seed=6333, size=2, alpha=0.38)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(2048, CELLS, cols=8, rows=8, seed=6100)
    painters = {
        "bark_dark": cell_bark_dark, "bark_mid": cell_bark_mid, "bark_light": cell_bark_light,
        "bark_moss": cell_bark_moss, "bone_bark": cell_bone_bark, "root_red": cell_root_red,
        "leaf_deep": cell_leaf_deep, "leaf_mid": cell_leaf_mid, "leaf_light": cell_leaf_light,
        "leaf_teal": cell_leaf_teal, "moss_ground": cell_moss_ground, "soil": cell_soil,
        "stone_moss": cell_stone_moss, "glow_fleck": cell_glow_fleck, "gold_resin": cell_gold_resin,
        "blossom_coral": cell_blossom_coral, "blossom_cream": cell_blossom_cream,
        "mushroom_cap": cell_mushroom_cap, "mushroom_gill": cell_mushroom_gill,
        "hollow_dark": cell_hollow_dark, "rune_stone": cell_rune_stone,
        "canopy_under": cell_canopy_under, "spore_gold": cell_spore_gold, "leaf_vein": cell_leaf_vein,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 2048)")


if __name__ == "__main__":
    main()
