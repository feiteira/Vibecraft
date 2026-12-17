#!/usr/bin/env python3
"""Paints the deterministic 1024px 8x8 texture atlas for earthans.banner_guard."""
from __future__ import annotations

import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from atlas_paint import (  # noqa: E402
    Atlas, bricks, brush_line, crackle, edge_frame, fill, horizontal_gradient,
    lamellar_rows, noise_grain, panel_grid, patina, rgb, seal, speckles, stripes,
    swirl, veins, wood_grain,
)

CELLS = {
    "porcelain": (0, 0),
    "porcelain_trim": (1, 0),
    "lacquer": (2, 0),
    "iron": (3, 0),
    "skin": (4, 0),
    "gold": (5, 0),
    "jade": (6, 0),
    "steel": (7, 0),
    "wood": (0, 1),
    "leather": (1, 1),
    "cloth_dark": (2, 1),
    "lacquer_dark": (3, 1),
    "jade_dark": (4, 1),
    "gold_dark": (5, 1),
    "skin_shadow": (6, 1),
    "iron_trim": (7, 1),
    "porcelain_edge": (0, 2),
    "jade_swirl": (1, 2),
    "cloth_weave": (2, 2),
    "banner_trim": (3, 2),
    "porcelain_dark": (4, 2),
    "jade_bright": (5, 2),
    "gold_bright": (6, 2),
    "eye_dark": (7, 2),
    "lacquer_bright": (0, 3),
    "face_shadow": (1, 3),
    "wood_light": (2, 3),
    "cloth_light": (3, 3),
}


def cell_porcelain(c, rng):
    fill(c, "#e7e2d5", top="#f0ebdf", bottom="#d4cdbd", noise=0.02, seed=11)
    crackle(c, "#aaa392", count=22, seed=12, alpha=0.22, width=1.0)
    patina(c, "#b9a98a", alpha=0.10, seed=13, blobs=5)
    speckles(c, "#fffaf0", 80, seed=14, size=1, alpha=0.18)
    edge_frame(c, "#c9bfa8", width=2, alpha=0.4)


def cell_porcelain_trim(c, rng):
    lamellar_rows(c, base="#e6e0cf", edge="#857c68", highlight="#fffdf4", rows=5, cols=6, seed=21, noise=0.018)
    patina(c, "#d8cfb8", alpha=0.08, seed=22, blobs=4)
    speckles(c, "#8f7d54", 50, seed=23, size=1, alpha=0.25)


def cell_lacquer(c, rng):
    fill(c, "#b73f2d", top="#c74a34", bottom="#8f2d22", noise=0.025, seed=31)
    wood_grain(c, "#b73f2d", "#6f2019", seed=32, vertical=True, grain=0.06, overwrite=False)
    stripes(c, "#c2533a", "#b73f2d", period=14, vertical=True, duty=0.35, seed=33, noise=0.01)
    patina(c, "#e37a55", alpha=0.12, seed=34, blobs=5)
    edge_frame(c, "#7a241b", width=2, alpha=0.45)


def cell_iron(c, rng):
    fill(c, "#3c4149", top="#464c55", bottom="#2c3037", noise=0.03, seed=41)
    stripes(c, "#343940", "#40454d", period=9, vertical=False, duty=0.45, seed=42, noise=0.02)
    patina(c, "#58606a", alpha=0.15, seed=43, blobs=6)


def cell_skin(c, rng):
    fill(c, "#c89673", top="#d6a985", bottom="#ab7c5a", noise=0.02, seed=51)
    patina(c, "#b07b58", alpha=0.12, seed=52, blobs=5)
    speckles(c, "#8d6046", 40, seed=53, size=1, alpha=0.18)


def cell_gold(c, rng):
    fill(c, "#d8ab52", top="#e8c36f", bottom="#b58a3c", noise=0.025, seed=61)
    stripes(c, "#e8c36f", "#c79c46", period=7, vertical=False, duty=0.4, seed=62, noise=0.015)
    patina(c, "#8d6a2e", alpha=0.12, seed=63, blobs=5)
    edge_frame(c, "#f5dc94", width=2, alpha=0.35)


def cell_jade(c, rng):
    fill(c, "#4f9a82", top="#6db69c", bottom="#35705f", noise=0.025, seed=71)
    swirl(c, center=(0.5, 0.5), radius=0.33, color="#a9dcc4", turns=2.1, width=0.03, alpha=0.35)
    veins(c, "#2d6352", count=4, seed=72, alpha=0.25, vertical=True, width=1.5)
    speckles(c, "#c9efdc", 45, seed=73, size=1, alpha=0.25)


def cell_steel(c, rng):
    fill(c, "#b9c3cc", top="#d3dce3", bottom="#8d98a3", noise=0.02, seed=81)
    stripes(c, "#cfd8df", "#a7b2bc", period=6, vertical=False, duty=0.5, seed=82, noise=0.015)
    patina(c, "#6f7a85", alpha=0.10, seed=83, blobs=4)


def cell_wood(c, rng):
    wood_grain(c, "#5b3d2a", "#2f2017", seed=91, vertical=True, grain=0.08, overwrite=True)
    patina(c, "#7a5437", alpha=0.12, seed=92, blobs=5)


def cell_leather(c, rng):
    fill(c, "#6d4b35", top="#7c583f", bottom="#513727", noise=0.03, seed=101)
    patina(c, "#8d6848", alpha=0.14, seed=102, blobs=6)
    crackle(c, "#3c281c", count=10, seed=103, alpha=0.18, width=1.0)


def cell_cloth_dark(c, rng):
    fill(c, "#2f3741", top="#3a4350", bottom="#222830", noise=0.02, seed=111)
    stripes(c, "#3a4451", "#2a313a", period=4, vertical=True, duty=0.5, seed=112, noise=0.01)
    stripes(c, "#4b5665", "#2f3741", period=4, vertical=False, duty=0.4, seed=113, noise=0.0)


def cell_lacquer_dark(c, rng):
    fill(c, "#7a2a20", top="#8f3428", bottom="#551a14", noise=0.025, seed=121)
    wood_grain(c, "#7a2a20", "#40120e", seed=122, vertical=True, grain=0.06, overwrite=False)


def cell_jade_dark(c, rng):
    fill(c, "#2b6454", top="#387d69", bottom="#1d473c", noise=0.025, seed=131)
    swirl(c, center=(0.5, 0.5), radius=0.30, color="#78b8a2", turns=2.0, width=0.025, alpha=0.3)


def cell_gold_dark(c, rng):
    fill(c, "#987336", top="#ad8847", bottom="#775a2a", noise=0.025, seed=141)
    stripes(c, "#b08c4a", "#896832", period=8, vertical=False, duty=0.42, seed=142, noise=0.015)
    patina(c, "#5f461f", alpha=0.15, seed=143, blobs=5)


def cell_skin_shadow(c, rng):
    fill(c, "#9c6f52", top="#aa7c5e", bottom="#825a42", noise=0.02, seed=151)
    speckles(c, "#6c4a36", 35, seed=152, size=1, alpha=0.2)


def cell_iron_trim(c, rng):
    lamellar_rows(c, base="#454b54", edge="#22262c", highlight="#7c8794", rows=5, cols=6, seed=161, noise=0.02)


def cell_porcelain_edge(c, rng):
    fill(c, "#ece7da", top="#f5f0e4", bottom="#d8d1c0", noise=0.02, seed=171)
    stripe_w = 10
    canvas_h, canvas_w = c.shape[:2]
    for x in range(0, canvas_w, stripe_w * 2):
        c[:, x:x + stripe_w] = c[:, x:x + stripe_w] * 0.85 + rgb("#d5b25f") * 0.15
    crackle(c, "#a39c8a", count=12, seed=172, alpha=0.16, width=1.0)
    edge_frame(c, "#b08d45", width=2, alpha=0.5)


def cell_jade_swirl(c, rng):
    fill(c, "#4c9a81", top="#69b79c", bottom="#33705e", noise=0.025, seed=181)
    swirl(c, center=(0.5, 0.5), radius=0.36, color="#d2f0df", turns=2.6, width=0.034, alpha=0.55)
    swirl(c, center=(0.5, 0.5), radius=0.20, color="#285f4f", turns=1.8, width=0.026, alpha=0.45)
    speckles(c, "#e2f6ea", 40, seed=182, size=1, alpha=0.25)
    edge_frame(c, "#2b6150", width=2, alpha=0.45)


def cell_cloth_weave(c, rng):
    fill(c, "#3a4350", top="#465264", bottom="#2a323d", noise=0.02, seed=191)
    stripes(c, "#4a5668", "#333c49", period=5, vertical=True, duty=0.5, seed=192, noise=0.015)
    stripes(c, "#56647a", "#38414e", period=5, vertical=False, duty=0.45, seed=193, noise=0.0)


def cell_banner_trim(c, rng):
    fill(c, "#b48a3f", top="#c9a35a", bottom="#8f6a2e", noise=0.02, seed=201)
    stripes(c, "#e2c17c", "#a47e37", period=10, vertical=True, duty=0.35, seed=202, noise=0.01)
    seal(c, center=(0.5, 0.5), radius=0.27, color="#f4d98c", bg="#7a5a27", sides=6, glyph_color="#f8e6ac")
    edge_frame(c, "#5e451e", width=2, alpha=0.4)


def cell_porcelain_dark(c, rng):
    fill(c, "#b9b2a2", top="#c9c2b1", bottom="#998f7e", noise=0.022, seed=211)
    crackle(c, "#847b6b", count=16, seed=212, alpha=0.2, width=1.0)
    speckles(c, "#ddd6c6", 55, seed=213, size=1, alpha=0.18)
    edge_frame(c, "#8a8070", width=2, alpha=0.4)


def cell_jade_bright(c, rng):
    fill(c, "#7cc4a9", top="#a2dfc3", bottom="#4f977f", noise=0.022, seed=221)
    swirl(c, center=(0.5, 0.5), radius=0.32, color="#e6fbf0", turns=2.4, width=0.032, alpha=0.48)
    veins(c, "#397663", count=3, seed=222, alpha=0.22, vertical=True, width=1.5)
    speckles(c, "#effcf5", 50, seed=223, size=1, alpha=0.28)


def cell_gold_bright(c, rng):
    fill(c, "#edcd7c", top="#fae4a8", bottom="#c9a24c", noise=0.02, seed=231)
    stripes(c, "#f8e0a0", "#d7b25d", period=6, vertical=False, duty=0.45, seed=232, noise=0.012)
    patina(c, "#a17f3d", alpha=0.10, seed=233, blobs=4)
    edge_frame(c, "#fff0bc", width=2, alpha=0.4)


def cell_eye_dark(c, rng):
    fill(c, "#211c1a", top="#2c2421", bottom="#141110", noise=0.018, seed=241)
    stripes(c, "#2f2724", "#1b1614", period=8, vertical=True, duty=0.4, seed=242, noise=0.01)
    speckles(c, "#3a302b", 35, seed=243, size=1, alpha=0.2)


def cell_lacquer_bright(c, rng):
    fill(c, "#d4553b", top="#e66a4e", bottom="#a43626", noise=0.025, seed=251)
    wood_grain(c, "#d4553b", "#7f2a1f", seed=252, vertical=True, grain=0.055, overwrite=False)
    stripes(c, "#df6649", "#c94933", period=12, vertical=True, duty=0.34, seed=253, noise=0.01)
    patina(c, "#ef8a66", alpha=0.14, seed=254, blobs=5)


def cell_face_shadow(c, rng):
    fill(c, "#a67959", top="#b38866", bottom="#875f46", noise=0.02, seed=261)
    patina(c, "#8d6247", alpha=0.13, seed=262, blobs=5)
    speckles(c, "#6f4d38", 35, seed=263, size=1, alpha=0.2)


def cell_wood_light(c, rng):
    wood_grain(c, "#77563b", "#402b1d", seed=271, vertical=True, grain=0.075, overwrite=True)
    patina(c, "#94704e", alpha=0.12, seed=272, blobs=5)


def cell_cloth_light(c, rng):
    fill(c, "#465365", top="#566578", bottom="#313a47", noise=0.02, seed=281)
    stripes(c, "#526178", "#3a4656", period=5, vertical=True, duty=0.5, seed=282, noise=0.012)
    stripes(c, "#5f6f88", "#465365", period=5, vertical=False, duty=0.42, seed=283, noise=0.0)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(1024, CELLS, cols=8, rows=8, seed=1024)
    painters = {
        "porcelain": cell_porcelain,
        "porcelain_trim": cell_porcelain_trim,
        "lacquer": cell_lacquer,
        "iron": cell_iron,
        "skin": cell_skin,
        "gold": cell_gold,
        "jade": cell_jade,
        "steel": cell_steel,
        "wood": cell_wood,
        "leather": cell_leather,
        "cloth_dark": cell_cloth_dark,
        "lacquer_dark": cell_lacquer_dark,
        "jade_dark": cell_jade_dark,
        "gold_dark": cell_gold_dark,
        "skin_shadow": cell_skin_shadow,
        "iron_trim": cell_iron_trim,
        "porcelain_edge": cell_porcelain_edge,
        "jade_swirl": cell_jade_swirl,
        "cloth_weave": cell_cloth_weave,
        "banner_trim": cell_banner_trim,
        "porcelain_dark": cell_porcelain_dark,
        "jade_bright": cell_jade_bright,
        "gold_bright": cell_gold_bright,
        "eye_dark": cell_eye_dark,
        "lacquer_bright": cell_lacquer_bright,
        "face_shadow": cell_face_shadow,
        "wood_light": cell_wood_light,
        "cloth_light": cell_cloth_light,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 1024)")


if __name__ == "__main__":
    main()
