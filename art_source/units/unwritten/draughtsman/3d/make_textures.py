#!/usr/bin/env python3
"""Paints the deterministic 1024px 8x8 texture atlas for unwritten.draughtsman.

Unfinished carved ivory-plaster with graphite anatomical grids and crosshatch,
origami vellum with cyan blueprint marks, brushed brass instrument metal,
margin ink, and vermilion editorial redlines.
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
    # Row 0 - plaster & vellum
    "plaster_smooth": (0, 0), "plaster_grid": (1, 0), "plaster_hatch": (2, 0),
    "plaster_dark": (3, 0), "vellum": (4, 0), "vellum_grid": (5, 0),
    "vellum_fold": (6, 0), "vellum_blueprint": (7, 0),
    # Row 1 - graphite, brass, ink
    "graphite": (0, 1), "graphite_light": (1, 1), "graphite_dark": (2, 1),
    "brass": (3, 1), "brass_bright": (4, 1), "brass_dark": (5, 1),
    "ink_void": (6, 1), "ink_blue": (7, 1),
    # Row 2 - redline, blueprint, cloth
    "redline": (0, 2), "redline_dark": (1, 2), "blueprint": (2, 2),
    "blueprint_bright": (3, 2), "blueprint_dark": (4, 2), "cloth_parchment": (5, 2),
    "white_chalk": (6, 2), "seal_wax": (7, 2),
    # Row 3 - supports
    "wood_light": (0, 3), "wood_dark": (1, 3), "stone_gray": (2, 3),
    "silver": (3, 3), "silver_dark": (4, 3), "brass_etched": (5, 3),
    "vellum_edge": (6, 3), "graphite_hatch": (7, 3),
}


def _plaster(c, seed, base, top, bottom, line="#b6aa92"):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    h, w = c.shape[:2]
    rng = np.random.default_rng(seed + 1)
    for _ in range(36):
        x0, y0 = float(rng.uniform(4, w - 4)), float(rng.uniform(4, h - 4))
        ang = float(rng.uniform(0, math.tau))
        ln = float(rng.uniform(5, 16))
        col = "#ffffff" if rng.random() < 0.55 else line
        brush_line(c, (x0, y0), (x0 + math.cos(ang) * ln, y0 + math.sin(ang) * ln),
                   col, width=float(rng.uniform(1.0, 2.2)), alpha=float(rng.uniform(0.10, 0.22)))
    patina(c, "#d6cbb6", alpha=0.12, seed=seed + 2, blobs=4)
    speckles(c, "#fffdf7", 26, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, line, width=2, alpha=0.24)


def cell_plaster_smooth(c, rng):
    _plaster(c, 5101, "#eee6d4", "#fbf5e6", "#d3c8b1")


def cell_plaster_dark(c, rng):
    _plaster(c, 5111, "#c9bea8", "#d9cfba", "#a79b84", line="#92866f")
    crackle(c, "#8d8069", count=6, seed=5115, alpha=0.18, width=1.0)


def _grid_lines(c, color, spacing=24, width=1.5, alpha=0.55, offset=12):
    h, w = c.shape[:2]
    for x in range(offset, w, spacing):
        brush_line(c, (x, 2), (x, h - 2), color, width=width, alpha=alpha)
    for y in range(offset, h, spacing):
        brush_line(c, (2, y), (w - 2, y), color, width=width, alpha=alpha)


def cell_plaster_grid(c, rng):
    _plaster(c, 5121, "#eee6d4", "#fbf5e6", "#d3c8b1")
    _grid_lines(c, "#3c424c", spacing=24, width=1.5, alpha=0.50, offset=12)
    _grid_lines(c, "#7d8796", spacing=24, width=1.0, alpha=0.34, offset=24)
    for x in (12, 60, 108):
        for y in (12, 60, 108):
            brush_line(c, (x - 4, y), (x + 4, y), "#4fe3ff", width=1.8, alpha=0.50)
            brush_line(c, (x, y - 4), (x, y + 4), "#4fe3ff", width=1.8, alpha=0.50)
    speckles(c, "#4fe3ff", 16, seed=5123, size=1, alpha=0.35)


def cell_plaster_hatch(c, rng):
    _plaster(c, 5131, "#ece3d0", "#f8f1e2", "#cfc3ab")
    h, w = c.shape[:2]
    for i in range(-10, 18):
        x = i * 11
        brush_line(c, (x, 0), (x + 92, h), "#414651", width=1.5, alpha=0.44)
        brush_line(c, (x + 5, 0), (x - 86, h), "#5b616d", width=1.1, alpha=0.32)
    speckles(c, "#2f333c", 36, seed=5133, size=1, alpha=0.36)


def cell_graphite_hatch(c, rng):
    fill(c, "#2d313a", top="#3b404b", bottom="#20232a", noise=0.014, seed=5141)
    for i in range(-10, 18):
        x = i * 11
        brush_line(c, (x, 0), (x + 92, 128), "#6b7380", width=1.3, alpha=0.40)
        brush_line(c, (x + 4, 0), (x - 84, 128), "#16181d", width=1.2, alpha=0.44)
    speckles(c, "#8f97a5", 22, seed=5142, size=1, alpha=0.26)


def _vellum(c, seed, base, top, bottom, edge="#a58d62", fibers=True):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    if fibers:
        h, w = c.shape[:2]
        rng = np.random.default_rng(seed + 1)
        for _ in range(55):
            x0, y0 = float(rng.uniform(0, w)), float(rng.uniform(0, h))
            ang = float(rng.uniform(-0.25, 0.25))
            ln = float(rng.uniform(8, 24))
            col = "#fff8e6" if rng.random() < 0.5 else "#b79d72"
            brush_line(c, (x0, y0), (x0 + math.cos(ang) * ln, y0 + math.sin(ang) * ln),
                       col, width=1.0, alpha=float(rng.uniform(0.12, 0.24)))
    patina(c, "#f4e7c8", alpha=0.14, seed=seed + 2, blobs=4)
    speckles(c, "#a48b61", 22, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, edge, width=2, alpha=0.34)


def cell_vellum(c, rng):
    _vellum(c, 5151, "#e8d6b1", "#f7e9ca", "#cab488")


def cell_vellum_fold(c, rng):
    _vellum(c, 5161, "#d8c39a", "#ead7b4", "#b69e72")
    for i in range(3):
        x = 24 + i * 36
        brush_line(c, (x, 2), (x + 18, 126), "#8d7550", width=2.4, alpha=0.34)
        brush_line(c, (x + 5, 2), (x + 23, 126), "#fff4da", width=1.8, alpha=0.38)


def _blueprint_marks(c, seed, color="#48c6e2", alpha=0.55):
    # Compass arcs and construction geometry.
    for r, cx, cy, w in ((0.34, 0.50, 0.50, 2.0), (0.24, 0.50, 0.50, 1.5), (0.16, 0.34, 0.62, 1.4)):
        pts = [(64 + r * 62 * math.cos(a), 64 + r * 62 * math.sin(a))
               for a in np.linspace(0.0, math.tau, 36)]
        brush_polyline(c, pts, color, width=w, alpha=alpha)
    brush_line(c, (64, 6), (64, 122), color, width=1.8, alpha=alpha * 0.85)
    brush_line(c, (6, 64), (122, 64), color, width=1.8, alpha=alpha * 0.85)
    brush_line(c, (16, 104), (74, 16), color, width=1.6, alpha=alpha * 0.75)
    brush_line(c, (74, 16), (112, 86), color, width=1.6, alpha=alpha * 0.75)
    brush_line(c, (112, 86), (16, 104), color, width=1.6, alpha=alpha * 0.75)
    speckles(c, "#d9f8ff", 20, seed=seed, size=1, alpha=0.34)


def cell_vellum_grid(c, rng):
    _vellum(c, 5171, "#e8d6b1", "#f7e9ca", "#cab488")
    _grid_lines(c, "#3b9cb6", spacing=16, width=1.2, alpha=0.42, offset=8)
    _grid_lines(c, "#7ac9db", spacing=32, width=1.0, alpha=0.36, offset=0)


def cell_vellum_blueprint(c, rng):
    _vellum(c, 5181, "#e5d3ae", "#f4e6c7", "#c6b083", edge="#8f7650")
    _grid_lines(c, "#3a95ae", spacing=16, width=1.2, alpha=0.36, offset=8)
    _blueprint_marks(c, 5182, color="#3aa7c3", alpha=0.58)
    # A vermilion proof corner mark.
    brush_polyline(c, [(8, 16), (8, 8), (18, 8)], "#e14d37", width=2.4, alpha=0.8)
    brush_polyline(c, [(110, 120), (120, 120), (120, 110)], "#e14d37", width=2.4, alpha=0.8)


def cell_vellum_edge(c, rng):
    _vellum(c, 5191, "#e8d6b1", "#f7e9ca", "#cab488", edge="#7a6647")
    edge_frame(c, "#2f3540", width=2, alpha=0.4)
    edge_frame(c, "#3b9cb6", width=1, alpha=0.5)


def _graphite(c, seed, base, top, bottom, light, dark):
    fill(c, base, top=top, bottom=bottom, noise=0.014, seed=seed)
    h, w = c.shape[:2]
    rng = np.random.default_rng(seed + 1)
    for _ in range(34):
        y0 = float(rng.uniform(2, h - 2))
        x0 = float(rng.uniform(0, w * 0.5))
        ln = float(rng.uniform(16, 62))
        col = light if rng.random() < 0.5 else dark
        brush_line(c, (x0, y0), (x0 + ln, y0 + float(rng.uniform(-3, 3))), col,
                   width=float(rng.uniform(1.0, 2.0)), alpha=float(rng.uniform(0.14, 0.26)))
    speckles(c, light, 24, seed=seed + 2, size=1, alpha=0.24)
    edge_frame(c, bottom, width=2, alpha=0.34)


def cell_graphite(c, rng):
    _graphite(c, 5201, "#30343d", "#3d424d", "#23262c", "#5c636f", "#17191e")


def cell_graphite_light(c, rng):
    _graphite(c, 5211, "#4f5664", "#616978", "#3a404b", "#8b94a4", "#2b3038")


def cell_graphite_dark(c, rng):
    _graphite(c, 5221, "#1d2027", "#282c35", "#121419", "#3d444f", "#0b0c10")


def _brass(c, seed, base, top, bottom, pat, edge):
    fill(c, base, top=top, bottom=bottom, noise=0.011, seed=seed)
    stripes(c, top, base, period=11, vertical=False, duty=0.48, seed=seed + 1, noise=0.008)
    patina(c, pat, alpha=0.13, seed=seed + 2, blobs=5)
    speckles(c, edge, 22, seed=seed + 3, size=1, alpha=0.22)
    edge_frame(c, edge, width=2, alpha=0.30)


def cell_brass(c, rng):
    _brass(c, 5231, "#c39a50", "#dbb86c", "#9c7839", "#705627", "#f0d38e")


def cell_brass_bright(c, rng):
    _brass(c, 5241, "#e0bd6e", "#f3d993", "#b58f48", "#8d6d32", "#ffecb8")


def cell_brass_dark(c, rng):
    _brass(c, 5251, "#8d6f3c", "#a5844a", "#6b5229", "#50401f", "#c1a05d")


def cell_brass_etched(c, rng):
    _brass(c, 5261, "#c39a50", "#ddb96e", "#9a7637", "#6e5426", "#f0d38e")
    for r, alpha in ((0.34, 0.55), (0.22, 0.45)):
        pts = [(64 + r * 62 * math.cos(a), 64 + r * 62 * math.sin(a))
               for a in np.linspace(0, math.tau, 32)]
        brush_polyline(c, pts, "#6f5225", width=2.0, alpha=alpha)
    _grid_lines(c, "#6f5225", spacing=24, width=1.3, alpha=0.36, offset=12)
    brush_line(c, (64, 8), (64, 120), "#fff0c0", width=1.4, alpha=0.34)


def cell_ink_void(c, rng):
    fill(c, "#10131b", top="#1d2534", bottom="#07090e", noise=0.010, seed=5271)
    swirl(c, center=(0.58, 0.40), radius=0.34, color="#2e405f", turns=1.2, width=0.075, alpha=0.32)
    speckles(c, "#5c7ca4", 18, seed=5272, size=1, alpha=0.30)
    edge_frame(c, "#05060a", width=4, alpha=0.5)


def cell_ink_blue(c, rng):
    fill(c, "#1a2b43", top="#2d486b", bottom="#0e1826", noise=0.012, seed=5281)
    swirl(c, center=(0.40, 0.44), radius=0.30, color="#4f82b4", turns=1.1, width=0.07, alpha=0.34)
    speckles(c, "#9bc8ef", 20, seed=5282, size=1, alpha=0.30)


def cell_redline(c, rng):
    fill(c, "#df4833", top="#f76b52", bottom="#a53122", noise=0.014, seed=5291)
    stripes(c, "#f57a60", "#c43c2b", period=9, vertical=True, duty=0.42, seed=5292, noise=0.010)
    patina(c, "#ffb199", alpha=0.14, seed=5293, blobs=4)
    speckles(c, "#ffd9cd", 20, seed=5294, size=1, alpha=0.25)
    edge_frame(c, "#7a2418", width=2, alpha=0.36)


def cell_redline_dark(c, rng):
    fill(c, "#9a2f22", top="#b23b2c", bottom="#681c14", noise=0.014, seed=5301)
    stripes(c, "#b54636", "#842519", period=10, vertical=True, duty=0.42, seed=5302, noise=0.010)
    edge_frame(c, "#53150f", width=2, alpha=0.38)


def _blueprint(c, seed, base, top, bottom, line, bright):
    fill(c, base, top=top, bottom=bottom, noise=0.012, seed=seed)
    _grid_lines(c, line, spacing=16, width=1.3, alpha=0.45, offset=8)
    pts = [(64 + 0.34 * 62 * math.cos(a), 64 + 0.34 * 62 * math.sin(a))
           for a in np.linspace(0, math.tau, 34)]
    brush_polyline(c, pts, bright, width=2.2, alpha=0.48)
    brush_line(c, (64, 6), (64, 122), bright, width=1.8, alpha=0.42)
    brush_line(c, (6, 64), (122, 64), bright, width=1.8, alpha=0.42)
    speckles(c, bright, 28, seed=seed + 1, size=1, alpha=0.32)
    edge_frame(c, bottom, width=2, alpha=0.42)


def cell_blueprint(c, rng):
    _blueprint(c, 5311, "#3f8aa3", "#5fb7d2", "#286175", "#8bd3e8", "#d6f7ff")


def cell_blueprint_bright(c, rng):
    _blueprint(c, 5321, "#63c2dc", "#93e7f8", "#3b8aa3", "#b3e9f6", "#f0fdff")


def cell_blueprint_dark(c, rng):
    _blueprint(c, 5331, "#245068", "#356d89", "#163545", "#5da2bd", "#a9def0")


def cell_cloth_parchment(c, rng):
    fill(c, "#ddceb0", top="#eadcc0", bottom="#c2b08d", noise=0.014, seed=5341)
    stripes(c, "#f0e4ca", "#c7b593", period=8, vertical=True, duty=0.42, seed=5342, noise=0.010)
    stripes(c, "#d4c3a2", "#e5d7ba", period=8, vertical=False, duty=0.40, seed=5343, noise=0.008)
    edge_frame(c, "#a9946f", width=2, alpha=0.34)


def cell_white_chalk(c, rng):
    fill(c, "#f2eddf", top="#fffdf6", bottom="#d6cdb9", noise=0.014, seed=5351)
    patina(c, "#e6dfcf", alpha=0.16, seed=5352, blobs=5)
    speckles(c, "#ffffff", 34, seed=5353, size=1, alpha=0.28)
    edge_frame(c, "#bcb29c", width=2, alpha=0.26)


def cell_seal_wax(c, rng):
    fill(c, "#b1382b", top="#d04d3c", bottom="#741f17", noise=0.014, seed=5361)
    swirl(c, center=(0.42, 0.40), radius=0.30, color="#ffb7a2", turns=1.2, width=0.06, alpha=0.38)
    speckles(c, "#ffd1c2", 20, seed=5362, size=1, alpha=0.26)
    edge_frame(c, "#55140f", width=3, alpha=0.45)


def cell_wood_light(c, rng):
    wood_grain(c, "#b59b73", "#6e583c", seed=5371, vertical=True, grain=0.07, overwrite=True)
    patina(c, "#d7bd94", alpha=0.16, seed=5372, blobs=5)
    edge_frame(c, "#6b563b", width=2, alpha=0.32)


def cell_wood_dark(c, rng):
    wood_grain(c, "#6f5a40", "#392c1e", seed=5381, vertical=True, grain=0.08, overwrite=True)
    patina(c, "#96805f", alpha=0.14, seed=5382, blobs=5)


def cell_stone_gray(c, rng):
    fill(c, "#7c8088", top="#9499a2", bottom="#5d6068", noise=0.02, seed=5391)
    patina(c, "#b6bcc4", alpha=0.14, seed=5392, blobs=6)
    speckles(c, "#d4d9df", 28, seed=5393, size=1, alpha=0.22)
    edge_frame(c, "#4d5057", width=2, alpha=0.34)


def cell_silver(c, rng):
    fill(c, "#c4c9d2", top="#eef2f7", bottom="#9299a4", noise=0.012, seed=5401)
    stripes(c, "#e8edf3", "#c4c9d2", period=10, vertical=False, duty=0.46, seed=5402, noise=0.008)
    patina(c, "#8a929e", alpha=0.14, seed=5403, blobs=5)
    edge_frame(c, "#737b88", width=2, alpha=0.32)


def cell_silver_dark(c, rng):
    fill(c, "#7f8794", top="#98a1af", bottom="#5f6672", noise=0.012, seed=5411)
    stripes(c, "#99a2b0", "#818997", period=10, vertical=False, duty=0.44, seed=5412, noise=0.008)
    patina(c, "#5a616c", alpha=0.14, seed=5413, blobs=5)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(1024, CELLS, cols=8, rows=8, seed=5200)
    painters = {
        "plaster_smooth": cell_plaster_smooth,
        "plaster_grid": cell_plaster_grid,
        "plaster_hatch": cell_plaster_hatch,
        "plaster_dark": cell_plaster_dark,
        "vellum": cell_vellum,
        "vellum_grid": cell_vellum_grid,
        "vellum_fold": cell_vellum_fold,
        "vellum_blueprint": cell_vellum_blueprint,
        "graphite": cell_graphite,
        "graphite_light": cell_graphite_light,
        "graphite_dark": cell_graphite_dark,
        "brass": cell_brass,
        "brass_bright": cell_brass_bright,
        "brass_dark": cell_brass_dark,
        "ink_void": cell_ink_void,
        "ink_blue": cell_ink_blue,
        "redline": cell_redline,
        "redline_dark": cell_redline_dark,
        "blueprint": cell_blueprint,
        "blueprint_bright": cell_blueprint_bright,
        "blueprint_dark": cell_blueprint_dark,
        "cloth_parchment": cell_cloth_parchment,
        "white_chalk": cell_white_chalk,
        "seal_wax": cell_seal_wax,
        "wood_light": cell_wood_light,
        "wood_dark": cell_wood_dark,
        "stone_gray": cell_stone_gray,
        "silver": cell_silver,
        "silver_dark": cell_silver_dark,
        "brass_etched": cell_brass_etched,
        "vellum_edge": cell_vellum_edge,
        "graphite_hatch": cell_graphite_hatch,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 1024)")


if __name__ == "__main__":
    main()
