#!/usr/bin/env python3
"""Paints the deterministic 2048px 8x8 texture atlas for unwritten.scriptorium."""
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
    speckles, stripes, swirl, wood_grain,
)

CELLS = {
    "plaster_solid": (0, 0), "plaster_grid": (1, 0), "plaster_hatch": (2, 0),
    "plaster_dark": (3, 0), "vellum": (4, 0), "vellum_blueprint": (5, 0),
    "vellum_fold": (6, 0), "blueprint_floor": (7, 0),
    "blueprint_holo": (0, 1), "blueprint_dark": (1, 1), "graphite": (2, 1),
    "graphite_light": (3, 1), "brass": (4, 1), "brass_bright": (5, 1),
    "brass_dark": (6, 1), "redline": (7, 1),
    "ink_void": (0, 2), "ink_blue": (1, 2), "stone_gray": (2, 2),
    "cloth_parchment": (3, 2), "seal_wax": (4, 2), "plaster_edge": (5, 2),
    "brass_etched": (6, 2), "cyan_ink": (7, 2),
}


def _plaster(c, seed, base, top, bottom, line="#b6aa92"):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    h, w = c.shape[:2]
    rng = np.random.default_rng(seed + 1)
    for _ in range(52):
        x0, y0 = float(rng.uniform(6, w - 6)), float(rng.uniform(6, h - 6))
        ang = float(rng.uniform(0, math.tau))
        ln = float(rng.uniform(8, 26))
        col = "#ffffff" if rng.random() < 0.55 else line
        brush_line(c, (x0, y0), (x0 + math.cos(ang) * ln, y0 + math.sin(ang) * ln),
                   col, width=float(rng.uniform(1.5, 3.0)), alpha=float(rng.uniform(0.10, 0.20)))
    patina(c, "#d6cbb6", alpha=0.12, seed=seed + 2, blobs=5)
    speckles(c, "#fffdf7", 46, seed=seed + 3, size=2, alpha=0.22)
    edge_frame(c, line, width=4, alpha=0.24)


def cell_plaster_solid(c, rng):
    _plaster(c, 8101, "#eee6d4", "#fbf5e6", "#d3c8b1")


def cell_plaster_grid(c, rng):
    _plaster(c, 8111, "#eee6d4", "#fbf5e6", "#d3c8b1")
    h, w = c.shape[:2]
    for x in range(24, w, 48):
        brush_line(c, (x, 4), (x, h - 4), "#3c424c", width=3.0, alpha=0.50)
    for y in range(24, h, 48):
        brush_line(c, (4, y), (w - 4, y), "#3c424c", width=3.0, alpha=0.50)
    for x in (24, 120, 216):
        for y in (24, 120, 216):
            brush_line(c, (x - 8, y), (x + 8, y), "#4fe3ff", width=3.2, alpha=0.50)
            brush_line(c, (x, y - 8), (x, y + 8), "#4fe3ff", width=3.2, alpha=0.50)
    speckles(c, "#4fe3ff", 30, seed=8123, size=2, alpha=0.35)


def cell_plaster_hatch(c, rng):
    _plaster(c, 8131, "#ece3d0", "#f8f1e2", "#cfc3ab")
    for i in range(-10, 20):
        x = i * 22
        brush_line(c, (x, 0), (x + 184, 256), "#414651", width=2.6, alpha=0.42)
        brush_line(c, (x + 10, 0), (x - 172, 256), "#5b616d", width=2.0, alpha=0.30)
    speckles(c, "#2f333c", 60, seed=8133, size=2, alpha=0.34)


def cell_plaster_dark(c, rng):
    _plaster(c, 8141, "#c9bea8", "#d9cfba", "#a79b84", line="#92866f")
    crackle(c, "#8d8069", count=10, seed=8145, alpha=0.18, width=2.0)


def cell_plaster_edge(c, rng):
    _plaster(c, 8151, "#e4dac4", "#f3ebd9", "#c2b59b", line="#9e927c")
    edge_frame(c, "#3a404b", width=10, alpha=0.55)
    edge_frame(c, "#4fe3ff", width=4, alpha=0.55)


def _vellum(c, seed, base, top, bottom, edge="#a58d62"):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    h, w = c.shape[:2]
    rng = np.random.default_rng(seed + 1)
    for _ in range(80):
        x0, y0 = float(rng.uniform(0, w)), float(rng.uniform(0, h))
        ang = float(rng.uniform(-0.25, 0.25))
        ln = float(rng.uniform(14, 42))
        col = "#fff8e6" if rng.random() < 0.5 else "#b79d72"
        brush_line(c, (x0, y0), (x0 + math.cos(ang) * ln, y0 + math.sin(ang) * ln),
                   col, width=1.8, alpha=float(rng.uniform(0.12, 0.24)))
    patina(c, "#f4e7c8", alpha=0.14, seed=seed + 2, blobs=5)
    speckles(c, "#a48b61", 44, seed=seed + 3, size=2, alpha=0.22)
    edge_frame(c, edge, width=4, alpha=0.34)


def cell_vellum(c, rng):
    _vellum(c, 8161, "#e8d6b1", "#f7e9ca", "#cab488")


def cell_vellum_fold(c, rng):
    _vellum(c, 8171, "#d8c39a", "#ead7b4", "#b69e72")
    for i in range(4):
        x = 44 + i * 62
        brush_line(c, (x, 4), (x + 34, 252), "#8d7550", width=4.0, alpha=0.34)
        brush_line(c, (x + 9, 4), (x + 43, 252), "#fff4da", width=3.0, alpha=0.38)


def _grid(c, color, spacing=32, width=2.4, alpha=0.45):
    h, w = c.shape[:2]
    for x in range(spacing // 2, w, spacing):
        brush_line(c, (x, 3), (x, h - 3), color, width=width, alpha=alpha)
    for y in range(spacing // 2, h, spacing):
        brush_line(c, (3, y), (w - 3, y), color, width=width, alpha=alpha)


def cell_vellum_blueprint(c, rng):
    _vellum(c, 8181, "#e5d3ae", "#f4e6c7", "#c6b083", edge="#8f7650")
    _grid(c, "#3a95ae", spacing=24, width=2.0, alpha=0.40)
    for r, w in ((0.36, 4.0), (0.26, 3.0), (0.16, 2.4)):
        pts = [(128 + r * 122 * math.cos(a), 128 + r * 122 * math.sin(a))
               for a in np.linspace(0, math.tau, 44)]
        brush_polyline(c, pts, "#2f9bb8", width=w, alpha=0.62)
    brush_line(c, (128, 8), (128, 248), "#2f9bb8", width=3.4, alpha=0.54)
    brush_line(c, (8, 128), (248, 128), "#2f9bb8", width=3.4, alpha=0.54)
    brush_line(c, (32, 210), (150, 30), "#2f9bb8", width=3.0, alpha=0.50)
    brush_line(c, (150, 30), (224, 174), "#2f9bb8", width=3.0, alpha=0.50)
    brush_line(c, (224, 174), (32, 210), "#2f9bb8", width=3.0, alpha=0.50)
    brush_polyline(c, [(14, 32), (14, 14), (34, 14)], "#e14d37", width=5.0, alpha=0.85)
    brush_polyline(c, [(222, 242), (242, 242), (242, 222)], "#e14d37", width=5.0, alpha=0.85)
    speckles(c, "#d9f8ff", 36, seed=8183, size=2, alpha=0.30)


def cell_blueprint_floor(c, rng):
    """Oversized luminous floorplan sheet painted as one full-bleed cell."""
    fill(c, "#1c4c62", top="#286a83", bottom="#113345", noise=0.014, seed=8191)
    _grid(c, "#65d5ee", spacing=32, width=2.2, alpha=0.38)
    _grid(c, "#9fe6f7", spacing=64, width=2.6, alpha=0.40)
    # Outer parchment/registration frame with vermilion corner brackets.
    for inset in (8, 13):
        brush_polyline(c, [(inset, inset), (256 - inset, inset), (256 - inset, 256 - inset),
                           (inset, 256 - inset), (inset, inset)], "#ead9b8", width=3.6, alpha=0.72)
    for cx, cy, sx, sy in ((24, 24, 1, 1), (232, 24, -1, 1), (232, 232, -1, -1), (24, 232, 1, -1)):
        brush_polyline(c, [(cx + sx * 26, cy), (cx, cy), (cx, cy + sy * 26)], "#f0503a", width=7.0, alpha=0.92)
    # Concentric compass / protractor rings spanning the exposed floor margins.
    for r, w, alpha, col in ((0.80, 5.6, 0.86, "#c7f6ff"), (0.73, 4.2, 0.78, "#8fe8fa"),
                              (0.63, 3.0, 0.66, "#6ed7ef"), (0.52, 3.6, 0.72, "#b9f3ff"),
                              (0.40, 3.0, 0.64, "#7fe2f6"), (0.28, 3.4, 0.68, "#b9f3ff"),
                              (0.15, 3.0, 0.62, "#7fe2f6"), (0.07, 4.5, 0.85, "#e6fbff")):
        pts = [(128 + r * 122 * math.cos(a), 128 + r * 122 * math.sin(a))
               for a in np.linspace(0, math.tau, 52)]
        brush_polyline(c, pts, col, width=w, alpha=alpha)
    for i in range(32):
        a = i * math.tau / 32.0
        if i % 2 == 0:
            r0, r1, wdt = 0.63, 0.80, 4.2
        else:
            r0, r1, wdt = 0.73, 0.80, 3.0
        brush_line(c, (128 + r0 * 122 * math.cos(a), 128 + r0 * 122 * math.sin(a)),
                   (128 + r1 * 122 * math.cos(a), 128 + r1 * 122 * math.sin(a)),
                   "#e4fbff", width=wdt, alpha=0.78)
    # Cardinal crosshair with compass-rose arrowheads.
    brush_line(c, (128, 12), (128, 244), "#a8eefc", width=3.4, alpha=0.66)
    brush_line(c, (12, 128), (244, 128), "#a8eefc", width=3.4, alpha=0.66)
    for ang in (0, 90, 180, 270, 45, 135, 225, 315):
        a = math.radians(ang)
        r0, r1 = (0.62, 0.84) if ang % 90 == 0 else (0.50, 0.73)
        brush_line(c, (128 + r0 * 122 * math.cos(a), 128 + r0 * 122 * math.sin(a)),
                   (128 + r1 * 122 * math.cos(a), 128 + r1 * 122 * math.sin(a)),
                   "#f0fdff", width=4.4, alpha=0.80)
    # Corner registration construction arcs and survey arrows.
    for cx, cy, sx, sy in ((34, 34, 1, 1), (222, 34, -1, 1), (222, 222, -1, -1), (34, 222, 1, -1)):
        pts = [(cx + sx * 46 * math.cos(a), cy + sy * 46 * math.sin(a))
               for a in np.linspace(0, math.tau * 0.25, 12)]
        brush_polyline(c, pts, "#9fe6f7", width=4.0, alpha=0.72)
        brush_line(c, (cx, cy), (cx + sx * 54, cy), "#e4fbff", width=3.0, alpha=0.62)
        brush_line(c, (cx, cy), (cx, cy + sy * 54), "#e4fbff", width=3.0, alpha=0.62)
    # Architectural footprint outlines (stepped pavilion plan, top view).
    for off, w, col in ((0, 5.0, "#d7f8ff"), (12, 2.8, "#6ed7ef")):
        brush_polyline(c, [(86 - off, 88 - off), (170 + off, 88 - off), (170 + off, 152 + off),
                           (150 + off, 172 + off), (86 - off, 172 + off), (86 - off, 88 - off)],
                       col, width=w, alpha=0.66)
    for y in (108, 128, 148):
        brush_line(c, (78, y), (112, y), "#f0503a", width=4.0, alpha=0.70)
    # Partially finished polygon hatch in one quadrant.
    for i in range(6):
        x0 = 150 + i * 12
        brush_line(c, (x0, 160), (x0 + 18, 206), "#8fe6ff", width=2.6, alpha=0.40)
    speckles(c, "#e4fbff", 80, seed=8192, size=2, alpha=0.34)
    speckles(c, "#0b2230", 44, seed=8193, size=2, alpha=0.22)


def cell_blueprint_holo(c, rng):
    fill(c, "#2b7d98", top="#54b6d3", bottom="#18526b", noise=0.012, seed=8201)
    _grid(c, "#b9f2ff", spacing=24, width=2.2, alpha=0.48)
    pts = [(128 + 0.34 * 122 * math.cos(a), 128 + 0.34 * 122 * math.sin(a))
           for a in np.linspace(0, math.tau, 40)]
    brush_polyline(c, pts, "#e6fbff", width=5.0, alpha=0.68)
    brush_line(c, (128, 16), (128, 240), "#b9f2ff", width=3.2, alpha=0.55)
    brush_line(c, (16, 128), (240, 128), "#b9f2ff", width=3.2, alpha=0.55)
    brush_polyline(c, [(52, 52), (92, 30), (120, 76), (82, 98), (52, 52)], "#e6fbff", width=3.6, alpha=0.60)
    speckles(c, "#e9fcff", 60, seed=8202, size=2, alpha=0.32)


def cell_blueprint_dark(c, rng):
    fill(c, "#173a4d", top="#245873", bottom="#0d2433", noise=0.014, seed=8211)
    _grid(c, "#4ea9c4", spacing=24, width=2.2, alpha=0.42)
    pts = [(128 + 0.34 * 122 * math.cos(a), 128 + 0.34 * 122 * math.sin(a))
           for a in np.linspace(0, math.tau, 40)]
    brush_polyline(c, pts, "#7fd9ee", width=4.2, alpha=0.48)
    speckles(c, "#9fe6f7", 40, seed=8212, size=2, alpha=0.28)


def cell_cyan_ink(c, rng):
    fill(c, "#3a93ad", top="#64c4dd", bottom="#236075", noise=0.014, seed=8221)
    _grid(c, "#b9f1ff", spacing=24, width=2.0, alpha=0.38)
    swirl(c, center=(0.5, 0.5), radius=0.32, color="#e6fcff", turns=1.5, width=0.05, alpha=0.44)
    speckles(c, "#f0fdff", 50, seed=8222, size=2, alpha=0.32)


def _graphite(c, seed, base, top, bottom, light, dark):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    h, w = c.shape[:2]
    rng = np.random.default_rng(seed + 1)
    for _ in range(52):
        y0 = float(rng.uniform(3, h - 3))
        x0 = float(rng.uniform(0, w * 0.5))
        ln = float(rng.uniform(28, 110))
        col = light if rng.random() < 0.5 else dark
        brush_line(c, (x0, y0), (x0 + ln, y0 + float(rng.uniform(-5, 5))), col,
                   width=float(rng.uniform(1.8, 3.2)), alpha=float(rng.uniform(0.14, 0.24)))
    speckles(c, light, 42, seed=seed + 2, size=2, alpha=0.22)
    edge_frame(c, bottom, width=4, alpha=0.34)


def cell_graphite(c, rng):
    _graphite(c, 8231, "#30343d", "#3d424d", "#23262c", "#5c636f", "#17191e")


def cell_graphite_light(c, rng):
    _graphite(c, 8241, "#4f5664", "#616978", "#3a404b", "#8b94a4", "#2b3038")


def _brass(c, seed, base, top, bottom, pat, edge):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    stripes(c, top, base, period=14, vertical=False, duty=0.48, seed=seed + 1, noise=0.008)
    patina(c, pat, alpha=0.13, seed=seed + 2, blobs=6)
    speckles(c, edge, 40, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, edge, width=4, alpha=0.30)


def cell_brass(c, rng):
    _brass(c, 8251, "#c39a50", "#dbb86c", "#9c7839", "#705627", "#f0d38e")


def cell_brass_bright(c, rng):
    _brass(c, 8261, "#e0bd6e", "#f3d993", "#b58f48", "#8d6d32", "#ffecb8")


def cell_brass_dark(c, rng):
    _brass(c, 8271, "#8d6f3c", "#a5844a", "#6b5229", "#50401f", "#c1a05d")


def cell_brass_etched(c, rng):
    _brass(c, 8281, "#c39a50", "#ddb96e", "#9a7637", "#6e5426", "#f0d38e")
    for r, alpha in ((0.36, 0.55), (0.24, 0.45)):
        pts = [(128 + r * 124 * math.cos(a), 128 + r * 124 * math.sin(a))
               for a in np.linspace(0, math.tau, 40)]
        brush_polyline(c, pts, "#6f5225", width=4.0, alpha=alpha)
    _grid(c, "#6f5225", spacing=32, width=2.2, alpha=0.34)
    brush_line(c, (128, 16), (128, 240), "#fff0c0", width=2.8, alpha=0.34)


def cell_redline(c, rng):
    fill(c, "#df4833", top="#f76b52", bottom="#a53122", noise=0.014, seed=8291)
    stripes(c, "#f57a60", "#c43c2b", period=16, vertical=True, duty=0.42, seed=8292, noise=0.010)
    patina(c, "#ffb199", alpha=0.14, seed=8293, blobs=4)
    speckles(c, "#ffd9cd", 40, seed=8294, size=2, alpha=0.25)
    edge_frame(c, "#7a2418", width=4, alpha=0.36)


def cell_ink_void(c, rng):
    fill(c, "#10131b", top="#1d2534", bottom="#07090e", noise=0.010, seed=8301)
    swirl(c, center=(0.58, 0.40), radius=0.34, color="#2e405f", turns=1.2, width=0.075, alpha=0.32)
    speckles(c, "#5c7ca4", 36, seed=8302, size=2, alpha=0.30)
    edge_frame(c, "#05060a", width=5, alpha=0.5)


def cell_ink_blue(c, rng):
    fill(c, "#1a2b43", top="#2d486b", bottom="#0e1826", noise=0.012, seed=8311)
    swirl(c, center=(0.40, 0.44), radius=0.30, color="#4f82b4", turns=1.1, width=0.07, alpha=0.34)
    speckles(c, "#9bc8ef", 40, seed=8312, size=2, alpha=0.30)


def cell_stone_gray(c, rng):
    fill(c, "#7c8088", top="#9499a2", bottom="#5d6068", noise=0.02, seed=8321)
    patina(c, "#b6bcc4", alpha=0.14, seed=8322, blobs=6)
    speckles(c, "#d4d9df", 52, seed=8323, size=2, alpha=0.22)
    edge_frame(c, "#4d5057", width=4, alpha=0.34)


def cell_cloth_parchment(c, rng):
    fill(c, "#ddceb0", top="#eadcc0", bottom="#c2b08d", noise=0.014, seed=8331)
    stripes(c, "#f0e4ca", "#c7b593", period=16, vertical=True, duty=0.42, seed=8332, noise=0.010)
    stripes(c, "#d4c3a2", "#e5d7ba", period=16, vertical=False, duty=0.40, seed=8333, noise=0.008)
    edge_frame(c, "#a9946f", width=4, alpha=0.34)


def cell_seal_wax(c, rng):
    fill(c, "#b1382b", top="#d04d3c", bottom="#741f17", noise=0.014, seed=8341)
    swirl(c, center=(0.42, 0.40), radius=0.30, color="#ffb7a2", turns=1.2, width=0.06, alpha=0.38)
    speckles(c, "#ffd1c2", 40, seed=8342, size=2, alpha=0.26)
    edge_frame(c, "#55140f", width=5, alpha=0.45)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(2048, CELLS, cols=8, rows=8, seed=8100)
    painters = {name: globals()[f"cell_{name}"] for name in CELLS}
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 2048)")


if __name__ == "__main__":
    main()
