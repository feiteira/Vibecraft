#!/usr/bin/env python3
"""Paints the deterministic 2048px 8x8 texture atlas for choir.brood_grove.

"A Cradle Amphitheater of the Understory": warm humus and moss, ribbed red-brown
heartwood and pale bone-coral cradle shells, living leaf-silk, and a luminous
turquoise nursery pool with glowing incubation membranes and spore flecks.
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
    Atlas, brush_line, brush_polyline, crackle, edge_frame, fill, patina,
    speckles, stripes, swirl, veins, wood_grain,
)

CELLS = {
    "bark_dark": (0, 0), "bark_mid": (1, 0), "bark_light": (2, 0), "root_red": (3, 0),
    "bark_moss": (4, 0), "bone_shell": (5, 0), "bone_rib": (6, 0), "coral_warm": (7, 0),
    "leaf_deep": (0, 1), "leaf_mid": (1, 1), "leaf_light": (2, 1), "leaf_teal": (3, 1),
    "leaf_vein": (4, 1), "moss_ground": (5, 1), "moss_lush": (6, 1), "soil": (7, 1),
    "pool_water": (0, 2), "pool_glow": (1, 2), "pool_rim": (2, 2), "stone_moss": (3, 2),
    "pod_membrane": (4, 2), "pod_shell": (5, 2), "pod_glow": (6, 2), "hollow_dark": (7, 2),
    "glow_fleck": (0, 3), "gold_resin": (1, 3), "spore_gold": (2, 3), "mushroom_cap": (3, 3),
    "mushroom_gill": (4, 3), "blossom_coral": (5, 3), "blossom_cream": (6, 3), "rune_stone": (7, 3),
    "canopy_under": (0, 4), "lily_pad": (1, 4), "pool_ripple": (2, 4), "egg_shell": (3, 4),
    "coral_pore": (4, 4), "moss_dark": (5, 4), "warm_resin": (6, 4), "fern_green": (7, 4),
}


def _bark(c, seed, base, dark, light, top=None, bottom=None, ridges=9):
    wood_grain(c, base, dark, seed=seed, vertical=True, grain=0.09, overwrite=True)
    h, w = c.shape[:2]
    for i in range(ridges):
        x = 10 + i * (w - 20) / max(1, ridges - 1)
        pts = []
        for k in range(9):
            yy = k * (h - 1) / 8.0
            pts.append((x + math.sin(k * 1.3 + i * 0.8) * 7.0, yy))
        brush_polyline(c, pts, dark, width=4.0, alpha=0.30)
        brush_polyline(c, [(px + 4, py) for px, py in pts], light, width=2.2, alpha=0.26)
    if top is not None or bottom is not None:
        t = np.linspace(0, 1, h, dtype=np.float32)[:, None, None]
        c0 = np.array([int((top or base)[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], dtype=np.float32)
        c1 = np.array([int((bottom or base)[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], dtype=np.float32)
        c[:] = c * 0.5 + (c0[None, None, :] * (1 - t) + c1[None, None, :] * t) * 0.5
    patina(c, light, alpha=0.12, seed=seed + 1, blobs=6)
    speckles(c, light, 34, seed=seed + 2, size=2, alpha=0.20)
    edge_frame(c, dark, width=4, alpha=0.35)


def cell_bark_dark(c, rng):
    _bark(c, 7101, "#43332b", "#1d1411", "#795e4a", top="#4f3b31", bottom="#2b1f1a")


def cell_bark_mid(c, rng):
    _bark(c, 7111, "#6a4a36", "#35231a", "#a17d5e", top="#77583f", bottom="#4b3325")


def cell_bark_light(c, rng):
    _bark(c, 7121, "#957254", "#533c2b", "#c9a783", top="#a68262", bottom="#70543c")


def cell_root_red(c, rng):
    _bark(c, 7131, "#944c33", "#4c2417", "#d17e57", top="#ab5c3d", bottom="#6a321e", ridges=7)
    patina(c, "#e59d6c", alpha=0.15, seed=7135, blobs=6)


def cell_bark_moss(c, rng):
    _bark(c, 7141, "#4d4530", "#251e15", "#908b55", top="#5c5c3a", bottom="#322b20", ridges=8)
    patina(c, "#4f8046", alpha=0.44, seed=7145, blobs=11, spread=0.24)
    patina(c, "#8cb86c", alpha=0.25, seed=7146, blobs=8, spread=0.16)
    speckles(c, "#c4e4a2", 72, seed=7147, size=2, alpha=0.26)


def cell_bone_shell(c, rng):
    """Pale bone-coral cradle shell: warm ivory with directional ribs and pores."""
    fill(c, "#d9cbb2", top="#f2e7d1", bottom="#ac9b7e", noise=0.014, seed=7151)
    h, w = c.shape[:2]
    for i in range(8):
        y = 12 + i * (h - 24) / 7.0
        pts = [(8, y + math.sin(i * 0.7) * 5), (w * 0.5, y - 7), (w - 8, y + math.cos(i * 0.9) * 6)]
        brush_polyline(c, pts, "#9d8868", width=4.0, alpha=0.28)
        brush_polyline(c, [(px, py + 3) for px, py in pts], "#fff6e4", width=2.2, alpha=0.30)
    crackle(c, "#8f7e65", count=9, seed=7153, alpha=0.18, width=1.4)
    patina(c, "#6f9c72", alpha=0.16, seed=7154, blobs=6)
    speckles(c, "#fffaf0", 44, seed=7155, size=1, alpha=0.28)
    edge_frame(c, "#8d7b61", width=3, alpha=0.34)


def cell_bone_rib(c, rng):
    fill(c, "#cfc0a6", top="#e9dcc5", bottom="#94836a", noise=0.014, seed=7161)
    h, w = c.shape[:2]
    for i in range(6):
        x = 22 + i * (w - 44) / 5.0
        brush_line(c, (x, 4), (x + math.sin(i) * 7, h - 4), "#8a7558", width=6.0, alpha=0.30)
        brush_line(c, (x + 4, 4), (x + 4 + math.sin(i) * 7, h - 4), "#fff2dc", width=2.6, alpha=0.28)
    patina(c, "#b39c7c", alpha=0.16, seed=7164, blobs=5)
    speckles(c, "#fff8ea", 38, seed=7165, size=1, alpha=0.26)
    edge_frame(c, "#7d6a51", width=3, alpha=0.38)


def cell_coral_warm(c, rng):
    fill(c, "#c26d4f", top="#df8a66", bottom="#834330", noise=0.018, seed=7171)
    for i in range(7):
        y = 14 + i * (c.shape[0] - 28) / 6.0
        brush_line(c, (8, y), (c.shape[1] - 8, y + 8), "#8f4b36", width=4.0, alpha=0.26)
        brush_line(c, (8, y + 4), (c.shape[1] - 8, y + 12), "#f3b08a", width=2.0, alpha=0.24)
    patina(c, "#e8a07c", alpha=0.18, seed=7173, blobs=8, spread=0.18)
    speckles(c, "#7a3d2c", 60, seed=7174, size=2, alpha=0.34)
    speckles(c, "#ffd0b5", 48, seed=7175, size=1, alpha=0.28)
    edge_frame(c, "#733a2a", width=3, alpha=0.36)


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
    _leaf(c, 7181, "#2c5237", "#3d6d47", "#1e3a29", "#173021", "#72a572")


def cell_leaf_mid(c, rng):
    _leaf(c, 7191, "#4a7d4f", "#649965", "#345e3e", "#274b31", "#9ccb8d")


def cell_leaf_light(c, rng):
    _leaf(c, 7201, "#7eac60", "#9fcc7c", "#587f4a", "#3f643a", "#d8efb4")


def cell_leaf_teal(c, rng):
    _leaf(c, 7211, "#3f7c6c", "#5ba18c", "#2b584e", "#1d433c", "#a4e4cd")


def cell_leaf_vein(c, rng):
    fill(c, "#5f9158", top="#82b674", bottom="#3f6b47", noise=0.018, seed=7221)
    for i in range(-3, 5):
        x = i * 36
        brush_line(c, (x, 0), (x + 90, 256), "#d9f0b5", width=3.0, alpha=0.38)
        brush_line(c, (x + 12, 0), (x + 102, 256), "#274c31", width=2.2, alpha=0.32)
    speckles(c, "#eafad0", 40, seed=7222, size=1, alpha=0.24)


def cell_moss_ground(c, rng):
    fill(c, "#4f773a", top="#6b934d", bottom="#375b2e", noise=0.022, seed=7231)
    patina(c, "#91b867", alpha=0.22, seed=7232, blobs=10)
    patina(c, "#2b4827", alpha=0.20, seed=7233, blobs=9)
    speckles(c, "#d7e4a5", 80, seed=7234, size=2, alpha=0.28)
    speckles(c, "#36552b", 60, seed=7235, size=1, alpha=0.26)


def cell_moss_lush(c, rng):
    fill(c, "#568f3f", top="#78b257", bottom="#3a6a30", noise=0.024, seed=7241)
    patina(c, "#a8d37f", alpha=0.26, seed=7242, blobs=10)
    patina(c, "#2d5528", alpha=0.18, seed=7243, blobs=8)
    speckles(c, "#e9f7c2", 90, seed=7244, size=2, alpha=0.30)
    speckles(c, "#5fc9a0", 26, seed=7245, size=1, alpha=0.26)


def cell_moss_dark(c, rng):
    fill(c, "#2c462d", top="#3c5b39", bottom="#1e3322", noise=0.022, seed=7251)
    patina(c, "#4d7351", alpha=0.22, seed=7252, blobs=8)
    speckles(c, "#7aa07d", 50, seed=7253, size=1, alpha=0.22)


def cell_soil(c, rng):
    fill(c, "#4c3b2c", top="#614c3a", bottom="#32251c", noise=0.02, seed=7261)
    patina(c, "#725a42", alpha=0.16, seed=7262, blobs=7)
    speckles(c, "#93785b", 46, seed=7263, size=2, alpha=0.22)
    speckles(c, "#211811", 36, seed=7264, size=1, alpha=0.24)


def cell_pool_water(c, rng):
    """Warm shallow nursery water: deep teal rim to luminous turquoise center."""
    fill(c, "#17666b", top="#2b9c99", bottom="#0f444b", noise=0.016, seed=7271)
    h, w = c.shape[:2]
    for i in range(7):
        y = 20 + i * (h - 40) / 6.0
        pts = []
        for k in range(9):
            x = 8 + k * (w - 16) / 8.0
            pts.append((x, y + math.sin(k * 1.1 + i * 0.8) * 11))
        brush_polyline(c, pts, "#7fe7dc", width=3.0, alpha=0.26)
        brush_polyline(c, [(px, py + 6) for px, py in pts], "#0d3b43", width=2.2, alpha=0.24)
    swirl(c, center=(0.48, 0.48), radius=0.32, color="#a8fff1", turns=1.6, width=0.055, alpha=0.34)
    patina(c, "#64d4ca", alpha=0.18, seed=7274, blobs=9)
    speckles(c, "#d6fff8", 60, seed=7275, size=2, alpha=0.32)
    speckles(c, "#0d3f46", 40, seed=7276, size=1, alpha=0.26)
    edge_frame(c, "#0b343c", width=4, alpha=0.36)


def cell_pool_glow(c, rng):
    fill(c, "#48d6bd", top="#9bf5dd", bottom="#1d887c", noise=0.016, seed=7281)
    swirl(c, center=(0.5, 0.5), radius=0.36, color="#e2fff8", turns=1.8, width=0.065, alpha=0.46)
    swirl(c, center=(0.5, 0.5), radius=0.20, color="#fff6c9", turns=1.2, width=0.050, alpha=0.42)
    patina(c, "#b7fbe9", alpha=0.26, seed=7282, blobs=9, spread=0.20)
    speckles(c, "#ffffff", 80, seed=7283, size=2, alpha=0.42)
    speckles(c, "#1b7d74", 36, seed=7284, size=1, alpha=0.24)


def cell_pool_ripple(c, rng):
    fill(c, "#36c2b0", top="#8ef1dd", bottom="#19776f", noise=0.014, seed=7291)
    for i in range(5):
        r = 28 + i * 22
        pts = []
        for k in range(25):
            a = k * math.tau / 24.0
            pts.append((128 + math.cos(a) * r, 128 + math.sin(a) * r))
        brush_polyline(c, pts, "#e6fffa", width=2.8, alpha=0.34)
    speckles(c, "#ffffff", 44, seed=7292, size=1, alpha=0.32)


def cell_pool_rim(c, rng):
    fill(c, "#5a5b50", top="#78796b", bottom="#3c3d36", noise=0.022, seed=7301)
    patina(c, "#4e7a52", alpha=0.38, seed=7302, blobs=10, spread=0.18)
    patina(c, "#76cfc1", alpha=0.25, seed=7303, blobs=7, spread=0.12)
    crackle(c, "#2f302a", count=11, seed=7304, alpha=0.22, width=1.5)
    speckles(c, "#c8d4c2", 46, seed=7305, size=1, alpha=0.22)


def cell_stone_moss(c, rng):
    fill(c, "#77776c", top="#949285", bottom="#57574f", noise=0.022, seed=7311)
    patina(c, "#557744", alpha=0.38, seed=7312, blobs=10, spread=0.20)
    patina(c, "#90b471", alpha=0.20, seed=7313, blobs=6)
    crackle(c, "#3e3d37", count=10, seed=7314, alpha=0.22, width=1.4)
    speckles(c, "#c6c4b4", 46, seed=7315, size=1, alpha=0.20)


def cell_pod_membrane(c, rng):
    """Translucent amber-rose incubation sac with fine branching feed-veins."""
    fill(c, "#c9765c", top="#e79d7c", bottom="#864437", noise=0.018, seed=7321)
    h, w = c.shape[:2]
    for i in range(5):
        x = 30 + i * (w - 60) / 4.0
        pts = [(x, 8), (x + math.sin(i) * 12, h * 0.5), (x - math.cos(i) * 9, h - 8)]
        brush_polyline(c, pts, "#f7c2a2", width=4.0, alpha=0.34)
        brush_polyline(c, [(px + 5, py) for px, py in pts], "#7d3e34", width=2.2, alpha=0.28)
    veins(c, "#ffd7b8", count=6, seed=7323, alpha=0.28)
    patina(c, "#f2b190", alpha=0.20, seed=7324, blobs=8, spread=0.18)
    speckles(c, "#fff1dc", 54, seed=7325, size=2, alpha=0.34)
    speckles(c, "#6d332b", 38, seed=7326, size=1, alpha=0.26)
    edge_frame(c, "#6e322a", width=4, alpha=0.38)


def cell_pod_shell(c, rng):
    """Thick ribbed shell wrapping each pod: warm cream-coral with growth rings."""
    fill(c, "#ddc9a8", top="#f4e5c8", bottom="#ad9675", noise=0.016, seed=7331)
    h, w = c.shape[:2]
    for i in range(7):
        y = 14 + i * (h - 28) / 6.0
        pts = [(8, y), (w * 0.5, y + 9), (w - 8, y - 4)]
        brush_polyline(c, pts, "#a98c63", width=4.0, alpha=0.30)
        brush_polyline(c, [(px, py - 4) for px, py in pts], "#fff8e8", width=2.4, alpha=0.28)
    patina(c, "#da9a72", alpha=0.20, seed=7334, blobs=8, spread=0.18)
    speckles(c, "#fffaf0", 44, seed=7335, size=1, alpha=0.28)
    edge_frame(c, "#927757", width=3, alpha=0.36)


def cell_pod_glow(c, rng):
    fill(c, "#e8d28e", top="#fff1ba", bottom="#b98a44", noise=0.016, seed=7341)
    swirl(c, center=(0.5, 0.5), radius=0.30, color="#fffbe8", turns=1.5, width=0.075, alpha=0.50)
    patina(c, "#ffe9a6", alpha=0.28, seed=7342, blobs=10, spread=0.20)
    speckles(c, "#ffffff", 76, seed=7343, size=2, alpha=0.40)
    speckles(c, "#c08c3f", 36, seed=7344, size=1, alpha=0.24)


def cell_egg_shell(c, rng):
    fill(c, "#e3cda4", top="#f7e8c6", bottom="#b6986a", noise=0.014, seed=7351)
    h, w = c.shape[:2]
    for i in range(5):
        y = 26 + i * (h - 52) / 4.0
        brush_line(c, (12, y), (w - 12, y + 10), "#b6986c", width=5.0, alpha=0.30)
        brush_line(c, (12, y - 4), (w - 12, y + 6), "#fffbf0", width=2.4, alpha=0.30)
    speckles(c, "#fff7e2", 70, seed=7353, size=2, alpha=0.32)
    speckles(c, "#9c7b50", 42, seed=7354, size=1, alpha=0.24)
    edge_frame(c, "#957750", width=3, alpha=0.34)


def cell_coral_pore(c, rng):
    fill(c, "#d08a63", top="#efa782", bottom="#8f5140", noise=0.018, seed=7361)
    for i in range(18):
        x = 18 + (i % 6) * 42 + (i % 2) * 12
        y = 22 + (i // 6) * 74 + (i % 3) * 14
        swirl(c, center=(x / 256.0, y / 256.0), radius=0.08, color="#8f4c38", turns=1.0, width=0.045, alpha=0.42)
        swirl(c, center=(x / 256.0, y / 256.0 - 0.015), radius=0.035, color="#ffd6b8", turns=0.7, width=0.025, alpha=0.36)
    speckles(c, "#ffe0c8", 48, seed=7362, size=1, alpha=0.26)


def cell_hollow_dark(c, rng):
    fill(c, "#111b18", top="#23362e", bottom="#070c0b", noise=0.014, seed=7371)
    patina(c, "#1d4b40", alpha=0.30, seed=7372, blobs=7)
    speckles(c, "#62c9a7", 36, seed=7373, size=2, alpha=0.25)
    edge_frame(c, "#050908", width=5, alpha=0.5)


def cell_glow_fleck(c, rng):
    fill(c, "#69d9ae", top="#a8f4d2", bottom="#2f8c72", noise=0.016, seed=7381)
    patina(c, "#e9fff4", alpha=0.34, seed=7382, blobs=8, spread=0.20)
    speckles(c, "#ffffff", 90, seed=7383, size=2, alpha=0.42)
    speckles(c, "#1e6756", 44, seed=7384, size=1, alpha=0.26)


def cell_gold_resin(c, rng):
    fill(c, "#d3a146", top="#f0c873", bottom="#966d2b", noise=0.018, seed=7391)
    swirl(c, center=(0.42, 0.42), radius=0.32, color="#fff0bb", turns=1.5, width=0.07, alpha=0.40)
    stripes(c, "#ecc372", "#cb9941", period=22, vertical=False, duty=0.38, seed=7392, noise=0.012)
    speckles(c, "#fff5d2", 42, seed=7393, size=1, alpha=0.28)
    edge_frame(c, "#7b5621", width=3, alpha=0.40)


def cell_warm_resin(c, rng):
    fill(c, "#b86e3f", top="#e19a63", bottom="#76442a", noise=0.016, seed=7401)
    swirl(c, center=(0.5, 0.5), radius=0.30, color="#ffd09e", turns=1.4, width=0.06, alpha=0.36)
    speckles(c, "#ffe4bf", 42, seed=7402, size=1, alpha=0.28)
    edge_frame(c, "#6e3d25", width=3, alpha=0.38)


def cell_spore_gold(c, rng):
    fill(c, "#d8a94f", top="#f5d187", bottom="#9a6e2f", noise=0.016, seed=7411)
    patina(c, "#fff0bc", alpha=0.32, seed=7412, blobs=10)
    speckles(c, "#fff8dc", 88, seed=7413, size=2, alpha=0.38)


def cell_mushroom_cap(c, rng):
    fill(c, "#59cba5", top="#93ecd0", bottom="#2b7f6c", noise=0.016, seed=7421)
    patina(c, "#e8fff5", alpha=0.32, seed=7422, blobs=10, spread=0.20)
    speckles(c, "#ffffff", 70, seed=7423, size=2, alpha=0.42)
    speckles(c, "#1d6557", 36, seed=7424, size=2, alpha=0.26)


def cell_mushroom_gill(c, rng):
    fill(c, "#cde8d6", top="#f0fbf3", bottom="#8fbba5", noise=0.012, seed=7431)
    for i in range(26):
        x = 4 + i * 10
        brush_line(c, (x, 4), (x + (32 if i % 2 else -32), 252), "#5f9a83", width=4.0, alpha=0.30)
    edge_frame(c, "#7fa892", width=4, alpha=0.34)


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
    _blossom(c, 7441, "#cd6b4f", "#e78d6d", "#8c402d", "#ffd2bd")


def cell_blossom_cream(c, rng):
    _blossom(c, 7451, "#e8ddc4", "#fdf5e4", "#b4a487", "#fffdf6")


def cell_rune_stone(c, rng):
    fill(c, "#394944", top="#4d6058", bottom="#25322f", noise=0.02, seed=7461)
    for i in range(5):
        x = 34 + i * 44
        brush_line(c, (x, 20), (x, 236), "#62d9b6", width=5.0, alpha=0.44)
        brush_line(c, (x, 120), (x + 26, 96), "#8fe9cd", width=4.0, alpha=0.38)
    swirl(c, center=(0.5, 0.5), radius=0.28, color="#8fe9cd", turns=1.5, width=0.05, alpha=0.42)
    speckles(c, "#b8f5e0", 46, seed=7462, size=2, alpha=0.26)


def cell_canopy_under(c, rng):
    fill(c, "#223f30", top="#305846", bottom="#14261e", noise=0.02, seed=7471)
    patina(c, "#3f7558", alpha=0.26, seed=7472, blobs=8)
    speckles(c, "#78a883", 44, seed=7473, size=2, alpha=0.20)


def cell_lily_pad(c, rng):
    fill(c, "#4b8f55", top="#6eb472", bottom="#2f5f3d", noise=0.018, seed=7481)
    h, w = c.shape[:2]
    for i in range(6):
        a = i * math.tau / 6.0
        brush_line(c, (w * 0.5, h * 0.5), (w * 0.5 + math.cos(a) * w * 0.42, h * 0.5 + math.sin(a) * h * 0.42),
                   "#b4de9d", width=4.0, alpha=0.32)
    swirl(c, center=(0.5, 0.5), radius=0.24, color="#d9f2be", turns=1.1, width=0.05, alpha=0.38)
    speckles(c, "#e7f8cd", 46, seed=7482, size=1, alpha=0.26)


def cell_fern_green(c, rng):
    fill(c, "#3c6f46", top="#58955d", bottom="#254b35", noise=0.02, seed=7491)
    h, w = c.shape[:2]
    for i in range(7):
        y = 20 + i * (h - 40) / 6.0
        brush_line(c, (10, y), (w - 10, y + 16), "#a4d08c", width=3.2, alpha=0.32)
        brush_line(c, (10, y + 6), (w - 10, y + 22), "#1f402d", width=2.2, alpha=0.26)
    speckles(c, "#d4edb8", 44, seed=7492, size=1, alpha=0.24)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(2048, CELLS, cols=8, rows=8, seed=7100)
    painters = {
        "bark_dark": cell_bark_dark, "bark_mid": cell_bark_mid, "bark_light": cell_bark_light,
        "root_red": cell_root_red, "bark_moss": cell_bark_moss, "bone_shell": cell_bone_shell,
        "bone_rib": cell_bone_rib, "coral_warm": cell_coral_warm, "leaf_deep": cell_leaf_deep,
        "leaf_mid": cell_leaf_mid, "leaf_light": cell_leaf_light, "leaf_teal": cell_leaf_teal,
        "leaf_vein": cell_leaf_vein, "moss_ground": cell_moss_ground, "moss_lush": cell_moss_lush,
        "soil": cell_soil, "pool_water": cell_pool_water, "pool_glow": cell_pool_glow,
        "pool_rim": cell_pool_rim, "stone_moss": cell_stone_moss, "pod_membrane": cell_pod_membrane,
        "pod_shell": cell_pod_shell, "pod_glow": cell_pod_glow, "hollow_dark": cell_hollow_dark,
        "glow_fleck": cell_glow_fleck, "gold_resin": cell_gold_resin, "spore_gold": cell_spore_gold,
        "mushroom_cap": cell_mushroom_cap, "mushroom_gill": cell_mushroom_gill,
        "blossom_coral": cell_blossom_coral, "blossom_cream": cell_blossom_cream,
        "rune_stone": cell_rune_stone, "canopy_under": cell_canopy_under,
        "lily_pad": cell_lily_pad, "pool_ripple": cell_pool_ripple, "egg_shell": cell_egg_shell,
        "coral_pore": cell_coral_pore, "moss_dark": cell_moss_dark, "warm_resin": cell_warm_resin,
        "fern_green": cell_fern_green,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 2048)")


if __name__ == "__main__":
    main()
