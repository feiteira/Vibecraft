#!/usr/bin/env python3
"""Paints the deterministic 1024px 8x8 texture atlas for choir.forager.

The atlas is hand-tuned for the badger-pangolin forager: layered fur tones,
ivory pangolin scutes, root-wicker baskets, gourd harvests and bioluminescent
lichen surfaces. All cells are deterministic (seeded) for reproducible bakes.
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
    # Row 0 - fur & face
    "fur_dark": (0, 0), "fur_mid": (1, 0), "fur_cream": (2, 0), "fur_tan": (3, 0),
    "stripe_dark": (4, 0), "fur_roan": (5, 0), "nose": (6, 0), "ear_pink": (7, 0),
    # Row 1 - pangolin scutes & wicker
    "scute_bone": (0, 1), "scute_warm": (1, 1), "scute_dark": (2, 1), "wicker": (3, 1),
    "wicker_dark": (4, 1), "wicker_light": (5, 1), "root_bark": (6, 1), "root_light": (7, 1),
    # Row 2 - flora, gourds, lichen
    "moss": (0, 2), "leaf": (1, 2), "leaf_dark": (2, 2), "gourd_orange": (3, 2),
    "gourd_gold": (4, 2), "gourd_teal": (5, 2), "mushroom_stem": (6, 2), "mushroom_gill": (7, 2),
    # Row 3 - harness hardware, beads, claws
    "leather": (0, 3), "leather_dark": (1, 3), "rope": (2, 3), "cloth_weave": (3, 3),
    "bead_coral": (4, 3), "bead_gold": (5, 3), "claw_bone": (6, 3), "seed_gold": (7, 3),
    # Row 4 - secondary accents
    "paw_pad": (0, 4), "eye_amber": (1, 4), "cloth_dark": (2, 4), "mushroom_dark": (3, 4),
    "leaf_light": (4, 4), "wood_dark": (5, 4), "glow_fleck": (6, 4), "flower_cream": (7, 4),
}


def _fur(c, base, dark, light, seed, top=None, bottom=None, strokes=150):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    h, w = c.shape[:2]
    rng = np.random.default_rng(seed + 3)
    for _ in range(strokes):
        x = float(rng.uniform(2, w - 2))
        y = float(rng.uniform(4, h - 2))
        ln = float(rng.uniform(8, 20))
        lean = float(rng.uniform(-0.28, 0.28))
        col = light if rng.random() < 0.48 else dark
        brush_line(c, (x, y), (x + lean * ln, y - ln), col,
                   width=float(rng.uniform(0.8, 1.8)), alpha=float(rng.uniform(0.10, 0.26)))
    speckles(c, light, 24, seed=seed + 7, size=1, alpha=0.16)
    edge_frame(c, dark, width=2, alpha=0.18)


def cell_fur_dark(c, rng):
    _fur(c, "#3c2c22", "#211711", "#6a4e39", 3101, top="#4a372b", bottom="#2c1f18")


def cell_fur_mid(c, rng):
    _fur(c, "#6d4f39", "#3c2b20", "#a6815a", 3102, top="#7d5c43", bottom="#543b2a")


def cell_fur_cream(c, rng):
    _fur(c, "#e3d5ba", "#a89474", "#fff8e8", 3103, top="#efe3cc", bottom="#cbb894", strokes=120)


def cell_fur_tan(c, rng):
    _fur(c, "#b58e60", "#785a38", "#e2c391", 3104, top="#c29b6d", bottom="#916d45")


def cell_stripe_dark(c, rng):
    _fur(c, "#261d18", "#120d0a", "#4a3729", 3105, top="#2e231d", bottom="#1a1410", strokes=100)


def cell_fur_roan(c, rng):
    _fur(c, "#7f6a55", "#4a3a2d", "#c0a98c", 3106, top="#8c7862", bottom="#645142", strokes=180)


def cell_nose(c, rng):
    fill(c, "#221816", top="#3a2a26", bottom="#140e0d", noise=0.02, seed=3121)
    swirl(c, center=(0.40, 0.36), radius=0.26, color="#8a746a", turns=0.9, width=0.055, alpha=0.34)
    speckles(c, "#b3a39a", 18, seed=3122, size=1, alpha=0.35)
    edge_frame(c, "#0d0908", width=3, alpha=0.5)


def cell_ear_pink(c, rng):
    fill(c, "#bd6a51", top="#d88a6e", bottom="#7c3a2d", noise=0.018, seed=3131)
    h, w = c.shape[:2]
    for i in range(6):
        x = 12 + i * 19
        brush_line(c, (x, 10), (x + 4, h - 12), "#f0b298" if i % 2 == 0 else "#8a4434",
                   width=2.2, alpha=0.22)
    speckles(c, "#f4c2aa", 20, seed=3132, size=1, alpha=0.22)
    edge_frame(c, "#6d3024", width=3, alpha=0.42)


def _scute(c, seed, top, base, bottom, rim, ring):
    fill(c, base, top=top, bottom=bottom, noise=0.016, seed=seed)
    # Growth bands across the plate.
    for i, yy in enumerate((34, 58, 80, 100)):
        pts = [(4, yy + 3), (32, yy - 3), (64, yy), (96, yy - 4), (124, yy + 2)]
        brush_polyline(c, pts, ring, width=2.2, alpha=0.30 - i * 0.035)
    wood_grain(c, base, ring, seed=seed + 1, vertical=True, grain=0.035, overwrite=False)
    speckles(c, top, 34, seed=seed + 2, size=1, alpha=0.26)
    speckles(c, rim, 16, seed=seed + 3, size=2, alpha=0.20)
    edge_frame(c, rim, width=4, alpha=0.62)
    edge_frame(c, top, width=1, alpha=0.32)


def cell_scute_bone(c, rng):
    _scute(c, 3141, "#faf0d8", "#d8c7a3", "#b29a70", "#6f5a3c", "#a38a62")


def cell_scute_warm(c, rng):
    _scute(c, 3142, "#efd7aa", "#c6a675", "#98774d", "#634a2c", "#8a6a44")


def cell_scute_dark(c, rng):
    _scute(c, 3143, "#c2a274", "#927350", "#634a31", "#42301e", "#5c432b")


def _wicker(c, seed, base, dark, light, mortar, cell_px=16, rib_px=20):
    h, w = c.shape[:2]
    fill(c, mortar, noise=0.015, seed=seed)
    rng = np.random.default_rng(seed + 1)
    rows = h // cell_px
    for r in range(rows):
        y0, y1 = r * cell_px, min(h, (r + 1) * cell_px)
        offset = (rib_px // 2) if r % 2 else 0
        cols = w // rib_px + 2
        for col in range(-1, cols):
            x0 = col * rib_px + offset
            x1 = x0 + rib_px
            cx0, cx1 = max(0, x0 + 1), min(w, x1 - 1)
            if cx1 <= cx0:
                continue
            highlight = (r + col) % 2 == 0
            col_a = np.array([int((light if highlight else base)[i:i + 2], 16) / 255.0 for i in (1, 3, 5)])
            col_b = np.array([int((base if highlight else dark)[i:i + 2], 16) / 255.0 for i in (1, 3, 5)])
            t = np.linspace(0, 1, y1 - y0, dtype=np.float32)[:, None, None]
            block = col_a[None, None, :] * (1 - t) + col_b[None, None, :] * t
            block = np.clip(block + rng.normal(0, 0.018, (y1 - y0, cx1 - cx0, 1)), 0, 1)
            c[y0:y1, cx0:cx1] = block
            c[y0:y0 + 1, cx0:cx1] = np.clip(col_a * 1.12, 0, 1)
            c[y1 - 1:y1, cx0:cx1] = np.clip(col_b * 0.68, 0, 1)
            c[y0:y1, cx0:cx0 + 1] = np.clip(col_b * 0.72, 0, 1)
    edge_frame(c, dark, width=3, alpha=0.36)


def cell_wicker(c, rng):
    _wicker(c, 3151, "#a27c49", "#70512d", "#cdaa70", "#3e2c19")


def cell_wicker_dark(c, rng):
    _wicker(c, 3152, "#765732", "#4b351e", "#9b7b4c", "#2c1e11")


def cell_wicker_light(c, rng):
    _wicker(c, 3153, "#c6a46c", "#8f6e42", "#e6cb99", "#5c4327")


def cell_root_bark(c, rng):
    wood_grain(c, "#573c29", "#2a1b12", seed=3161, vertical=True, grain=0.09, overwrite=True)
    h, w = c.shape[:2]
    for i in range(5):
        x = 14 + i * 24
        brush_line(c, (x, 6), (x + (i % 2) * 14 - 7, h - 6), "#7a583c", width=2.6, alpha=0.28)
    speckles(c, "#9a7651", 22, seed=3162, size=1, alpha=0.24)
    edge_frame(c, "#2a1b12", width=2, alpha=0.4)


def cell_root_light(c, rng):
    wood_grain(c, "#9a744d", "#523923", seed=3163, vertical=True, grain=0.07, overwrite=True)
    patina(c, "#c09a6d", alpha=0.16, seed=3164, blobs=5)
    edge_frame(c, "#5b4128", width=2, alpha=0.35)


def cell_moss(c, rng):
    fill(c, "#447044", top="#5b8c53", bottom="#2c4e34", noise=0.02, seed=3171)
    patina(c, "#88b36b", alpha=0.24, seed=3172, blobs=8)
    patina(c, "#234028", alpha=0.22, seed=3173, blobs=7)
    speckles(c, "#c6dfa0", 50, seed=3174, size=1, alpha=0.30)


def cell_leaf(c, rng):
    fill(c, "#5d9355", top="#7cb56b", bottom="#3a6b3e", noise=0.018, seed=3181)
    brush_line(c, (64, 6), (62, 122), "#c7e0a0", width=3.0, alpha=0.50)
    for i in range(5):
        y = 20 + i * 21
        brush_line(c, (63, y + 10), (16, y), "#a9d18a", width=1.8, alpha=0.38)
        brush_line(c, (64, y + 10), (112, y), "#a9d18a", width=1.8, alpha=0.38)
        brush_line(c, (63, y + 13), (24, y + 6), "#315c36", width=1.4, alpha=0.30)
        brush_line(c, (64, y + 13), (104, y + 6), "#315c36", width=1.4, alpha=0.30)
    speckles(c, "#d5ecb4", 24, seed=3182, size=1, alpha=0.22)


def cell_leaf_dark(c, rng):
    fill(c, "#365d3b", top="#487649", bottom="#24422b", noise=0.018, seed=3191)
    brush_line(c, (64, 6), (62, 122), "#7fa870", width=2.6, alpha=0.42)
    for i in range(5):
        y = 22 + i * 20
        brush_line(c, (63, y + 8), (18, y), "#6f9c66", width=1.6, alpha=0.32)
        brush_line(c, (64, y + 8), (110, y), "#6f9c66", width=1.6, alpha=0.32)
    speckles(c, "#9cc287", 20, seed=3192, size=1, alpha=0.18)


def cell_leaf_light(c, rng):
    fill(c, "#7cb067", top="#9dcc80", bottom="#548b4f", noise=0.018, seed=3201)
    brush_line(c, (64, 8), (62, 120), "#e6f5c2", width=2.8, alpha=0.46)
    for i in range(4):
        y = 26 + i * 23
        brush_line(c, (63, y + 9), (20, y), "#d3eaaf", width=1.6, alpha=0.34)
        brush_line(c, (64, y + 9), (108, y), "#d3eaaf", width=1.6, alpha=0.34)


def _gourd(c, seed, base, top, bottom, rib, light):
    fill(c, base, top=top, bottom=bottom, noise=0.016, seed=seed)
    for i in range(7):
        x = 10 + i * 18
        brush_line(c, (x, 4), (x + (3 if i % 2 else -3), 124), rib, width=2.4, alpha=0.38)
        brush_line(c, (x + 5, 4), (x + 5, 124), light, width=1.4, alpha=0.28)
    patina(c, light, alpha=0.14, seed=seed + 1, blobs=5)
    speckles(c, light, 26, seed=seed + 2, size=1, alpha=0.26)
    edge_frame(c, rib, width=3, alpha=0.42)


def cell_gourd_orange(c, rng):
    _gourd(c, 3211, "#c96a3e", "#e58a58", "#93452a", "#72331e", "#ffc194")


def cell_gourd_gold(c, rng):
    _gourd(c, 3212, "#d3a247", "#edc46c", "#9f742d", "#75541f", "#fff0ba")


def cell_gourd_teal(c, rng):
    _gourd(c, 3213, "#65ad94", "#8dd2b7", "#3d7765", "#2c5b4e", "#d6f7e8")


def cell_mushroom_stem(c, rng):
    fill(c, "#d8ead9", top="#f2fbf0", bottom="#a7c6b1", noise=0.014, seed=3221)
    h, w = c.shape[:2]
    for i in range(8):
        x = 8 + i * 16
        brush_line(c, (x, 4), (x + 2, h - 4), "#87b59d", width=1.8, alpha=0.26)
    speckles(c, "#ffffff", 28, seed=3222, size=1, alpha=0.28)
    edge_frame(c, "#7fa591", width=2, alpha=0.28)


def cell_mushroom_gill(c, rng):
    fill(c, "#cde7d8", top="#eef9f1", bottom="#92bca7", noise=0.012, seed=3231)
    h, w = c.shape[:2]
    for i in range(20):
        x = 4 + i * 6.4
        brush_line(c, (x, 3), (64 + (x - 64) * 0.24, h - 3), "#5d967f" if i % 2 else "#f8fffb",
                   width=2.4, alpha=0.36)
    edge_frame(c, "#7ca892", width=2, alpha=0.35)


def cell_leather(c, rng):
    fill(c, "#654733", top="#785942", bottom="#473123", noise=0.02, seed=3241)
    patina(c, "#96704f", alpha=0.18, seed=3242, blobs=6)
    crackle(c, "#33231a", count=10, seed=3243, alpha=0.24, width=1.4)
    speckles(c, "#b18a64", 18, seed=3244, size=1, alpha=0.2)
    edge_frame(c, "#38261b", width=3, alpha=0.4)


def cell_leather_dark(c, rng):
    fill(c, "#3f2c21", top="#4f392b", bottom="#2a1c15", noise=0.02, seed=3251)
    patina(c, "#6c503a", alpha=0.16, seed=3252, blobs=5)
    crackle(c, "#1d130e", count=9, seed=3253, alpha=0.26, width=1.2)


def cell_rope(c, rng):
    fill(c, "#ad8b5a", top="#c9a674", bottom="#83653d", noise=0.02, seed=3261)
    h, w = c.shape[:2]
    for i in range(-2, 11):
        x0 = i * 16
        brush_line(c, (x0, 0), (x0 + 62, h), "#e0bf8c", width=4.6, alpha=0.38)
        brush_line(c, (x0 + 7, 0), (x0 + 69, h), "#5f4728", width=3.2, alpha=0.36)
    speckles(c, "#f0d4a3", 22, seed=3262, size=1, alpha=0.24)
    edge_frame(c, "#5e4628", width=2, alpha=0.35)


def cell_cloth_weave(c, rng):
    fill(c, "#496a50", top="#5b8061", bottom="#334d3b", noise=0.016, seed=3271)
    stripes(c, "#80a67c", "#34513c", period=8, vertical=True, duty=0.42, seed=3272, noise=0.01)
    stripes(c, "#3f5d47", "#658a68", period=8, vertical=False, duty=0.40, seed=3273, noise=0.008)
    # Soft woven chevrons.
    for i in range(5):
        yy = 18 + i * 24
        brush_polyline(c, [(8, yy + 8), (34, yy), (64, yy + 9), (94, yy), (120, yy + 8)],
                       "#a4c49a", width=2.2, alpha=0.26)
    edge_frame(c, "#2c4434", width=2, alpha=0.35)


def cell_cloth_dark(c, rng):
    fill(c, "#334434", top="#415745", bottom="#243226", noise=0.016, seed=3281)
    stripes(c, "#526b54", "#263629", period=8, vertical=True, duty=0.42, seed=3282, noise=0.01)
    stripes(c, "#2d3e30", "#486049", period=8, vertical=False, duty=0.38, seed=3283, noise=0.008)


def _bead(c, seed, base, top, bottom, glint):
    fill(c, base, top=top, bottom=bottom, noise=0.012, seed=seed)
    swirl(c, center=(0.36, 0.34), radius=0.30, color=glint, turns=1.1, width=0.06, alpha=0.45)
    speckles(c, glint, 22, seed=seed + 1, size=1, alpha=0.3)
    edge_frame(c, bottom, width=3, alpha=0.45)


def cell_bead_coral(c, rng):
    _bead(c, 3291, "#c75e3f", "#e88762", "#8a3a26", "#ffd5bd")


def cell_bead_gold(c, rng):
    _bead(c, 3292, "#d4a64c", "#efcd7c", "#98702d", "#fff2c4")


def cell_claw_bone(c, rng):
    fill(c, "#e7dbc0", top="#fbf3df", bottom="#b6a381", noise=0.014, seed=3301)
    h, w = c.shape[:2]
    for i in range(5):
        x = 12 + i * 25
        brush_line(c, (x, 4), (x + (i - 2) * 4, h - 6), "#9f8a68", width=1.8, alpha=0.32)
    speckles(c, "#fffaf0", 26, seed=3302, size=1, alpha=0.28)
    edge_frame(c, "#806c4f", width=3, alpha=0.42)


def cell_seed_gold(c, rng):
    fill(c, "#c99b45", top="#e8c06b", bottom="#94702c", noise=0.016, seed=3311)
    rng2 = np.random.default_rng(3312)
    for _ in range(26):
        x = float(rng2.uniform(10, 118)); y = float(rng2.uniform(10, 118))
        rx, ry = float(rng2.uniform(4, 8)), float(rng2.uniform(7, 12))
        y0, y1 = max(0, int(y - ry - 2)), min(128, int(y + ry + 2))
        x0, x1 = max(0, int(x - rx - 2)), min(128, int(x + rx + 2))
        m = ((np.arange(x0, x1)[None, :] - x) / rx) ** 2 + ((np.arange(y0, y1)[:, None] - y) / ry) ** 2 <= 1.0
        col = np.array([0.94, 0.80, 0.44], dtype=np.float32) if rng2.random() < 0.6 else np.array([0.66, 0.46, 0.19], dtype=np.float32)
        c[y0:y1, x0:x1][m] = c[y0:y1, x0:x1][m] * 0.35 + col[None, :] * 0.65
    edge_frame(c, "#6e5122", width=2, alpha=0.4)


def cell_paw_pad(c, rng):
    fill(c, "#33261f", top="#49382c", bottom="#201713", noise=0.018, seed=3321)
    patina(c, "#725a48", alpha=0.22, seed=3322, blobs=5)
    speckles(c, "#a48c76", 22, seed=3323, size=1, alpha=0.22)
    edge_frame(c, "#1b1310", width=3, alpha=0.5)


def cell_eye_amber(c, rng):
    fill(c, "#b3762b", top="#f0c05a", bottom="#5a3713", noise=0.012, seed=3331)
    # Radial iris fibres.
    for i in range(20):
        ang = i * math.tau / 20.0
        x0, y0 = 64 + 14 * math.cos(ang), 64 + 14 * math.sin(ang)
        x1, y1 = 64 + 52 * math.cos(ang), 64 + 52 * math.sin(ang)
        brush_line(c, (x0, y0), (x1, y1), "#ffe39a" if i % 2 else "#6e4315", width=2.2, alpha=0.42)
    swirl(c, center=(0.5, 0.5), radius=0.20, color="#3d2610", turns=1.0, width=0.08, alpha=0.7)
    speckles(c, "#fff4c8", 18, seed=3332, size=1, alpha=0.45)
    edge_frame(c, "#24160a", width=7, alpha=0.85)


def cell_mushroom_dark(c, rng):
    fill(c, "#3f8f79", top="#59b196", bottom="#276355", noise=0.016, seed=3341)
    patina(c, "#9de4c8", alpha=0.26, seed=3342, blobs=6)
    speckles(c, "#d2f8e6", 44, seed=3343, size=1, alpha=0.34)


def cell_glow_fleck(c, rng):
    fill(c, "#7fe4bb", top="#b6f7dc", bottom="#3f9a7d", noise=0.016, seed=3351)
    speckles(c, "#f2fff8", 80, seed=3352, size=2, alpha=0.5)
    speckles(c, "#276a59", 24, seed=3353, size=1, alpha=0.28)


def cell_flower_cream(c, rng):
    fill(c, "#e9dfc6", top="#fff8e8", bottom="#b9a585", noise=0.014, seed=3361)
    for i in range(5):
        ang = i * math.tau / 5.0
        cx, cy = 64 + 22 * math.cos(ang), 64 + 22 * math.sin(ang)
        swirl(c, center=(cx / 128, cy / 128), radius=0.16, color="#fffdf5", turns=1.4, width=0.07, alpha=0.65)
    swirl(c, center=(0.5, 0.5), radius=0.13, color="#d9ab4f", turns=1.2, width=0.085, alpha=0.85)
    speckles(c, "#8a7657", 18, seed=3362, size=1, alpha=0.24)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(1024, CELLS, cols=8, rows=8, seed=3160)
    painters = {
        "fur_dark": cell_fur_dark,
        "fur_mid": cell_fur_mid,
        "fur_cream": cell_fur_cream,
        "fur_tan": cell_fur_tan,
        "stripe_dark": cell_stripe_dark,
        "fur_roan": cell_fur_roan,
        "nose": cell_nose,
        "ear_pink": cell_ear_pink,
        "scute_bone": cell_scute_bone,
        "scute_warm": cell_scute_warm,
        "scute_dark": cell_scute_dark,
        "wicker": cell_wicker,
        "wicker_dark": cell_wicker_dark,
        "wicker_light": cell_wicker_light,
        "root_bark": cell_root_bark,
        "root_light": cell_root_light,
        "moss": cell_moss,
        "leaf": cell_leaf,
        "leaf_dark": cell_leaf_dark,
        "gourd_orange": cell_gourd_orange,
        "gourd_gold": cell_gourd_gold,
        "gourd_teal": cell_gourd_teal,
        "mushroom_stem": cell_mushroom_stem,
        "mushroom_gill": cell_mushroom_gill,
        "leather": cell_leather,
        "leather_dark": cell_leather_dark,
        "rope": cell_rope,
        "cloth_weave": cell_cloth_weave,
        "bead_coral": cell_bead_coral,
        "bead_gold": cell_bead_gold,
        "claw_bone": cell_claw_bone,
        "seed_gold": cell_seed_gold,
        "paw_pad": cell_paw_pad,
        "eye_amber": cell_eye_amber,
        "cloth_dark": cell_cloth_dark,
        "mushroom_dark": cell_mushroom_dark,
        "leaf_light": cell_leaf_light,
        "wood_dark": cell_root_bark,
        "glow_fleck": cell_glow_fleck,
        "flower_cream": cell_flower_cream,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 1024)")


if __name__ == "__main__":
    main()
