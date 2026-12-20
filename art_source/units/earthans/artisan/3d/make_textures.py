#!/usr/bin/env python3
"""Paints the deterministic 1024px 8x8 texture atlas for earthans.artisan."""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from atlas_paint import (  # noqa: E402
    Atlas, crackle, edge_frame, fill, lamellar_rows, patina, roof_tiles, seal,
    speckles, stripes, swirl, veins, wood_grain,
)

CELLS = {
    "porcelain": (0, 0),
    "porcelain_trim": (1, 0),
    "porcelain_dark": (2, 0),
    "jade": (3, 0),
    "jade_swirl": (4, 0),
    "jade_bright": (5, 0),
    "lacquer": (6, 0),
    "lacquer_bright": (7, 0),
    "lacquer_dark": (0, 1),
    "gold": (1, 1),
    "gold_bright": (2, 1),
    "gold_dark": (3, 1),
    "steel": (4, 1),
    "emblem_gold": (5, 1),
    "wood": (6, 1),
    "wood_light": (7, 1),
    "leather": (0, 2),
    "leather_brown": (1, 2),
    "rope": (2, 2),
    "cloth_indigo": (3, 2),
    "cloth_indigo_dark": (4, 2),
    "pannier_weave": (5, 2),
    "pannier_weave_dark": (6, 2),
    "hair_dark": (7, 2),
    "skin": (0, 3),
    "skin_shadow": (1, 3),
    "face_shadow": (2, 3),
    "eye_dark": (3, 3),
    "goggle_lens": (4, 3),
    "cloth_weave": (5, 3),
    "bronze": (6, 3),
    "dark_metal": (7, 3),
}


def cell_porcelain(c, rng):
    fill(c, "#e9e3d4", top="#f3ecdd", bottom="#d1c9b6", noise=0.02, seed=1101)
    crackle(c, "#a9a18e", count=20, seed=1102, alpha=0.2, width=1.0)
    patina(c, "#bbab8b", alpha=0.1, seed=1103, blobs=5)
    speckles(c, "#fffaef", 75, seed=1104, size=1, alpha=0.18)
    edge_frame(c, "#c7bca4", width=2, alpha=0.4)


def cell_porcelain_trim(c, rng):
    lamellar_rows(c, base="#e7e0ce", edge="#827863", highlight="#fffdf4", rows=5, cols=6, seed=1111, noise=0.018)
    patina(c, "#d6ccb4", alpha=0.08, seed=1112, blobs=4)
    speckles(c, "#8e7b52", 45, seed=1113, size=1, alpha=0.22)


def cell_porcelain_dark(c, rng):
    fill(c, "#b9b09f", top="#c8bfae", bottom="#988e7d", noise=0.022, seed=1121)
    crackle(c, "#807665", count=14, seed=1122, alpha=0.2, width=1.0)
    speckles(c, "#ddd6c5", 50, seed=1123, size=1, alpha=0.18)


def cell_jade(c, rng):
    fill(c, "#4f9a82", top="#6db69c", bottom="#35705f", noise=0.024, seed=1131)
    swirl(c, center=(0.5, 0.5), radius=0.34, color="#a9dcc4", turns=2.2, width=0.03, alpha=0.36)
    veins(c, "#2d6352", count=4, seed=1132, alpha=0.24, vertical=True, width=1.5)
    speckles(c, "#c9efdc", 45, seed=1133, size=1, alpha=0.24)


def cell_jade_swirl(c, rng):
    fill(c, "#4c9a81", top="#69b79c", bottom="#33705e", noise=0.024, seed=1141)
    swirl(c, center=(0.5, 0.5), radius=0.36, color="#d2f0df", turns=2.7, width=0.036, alpha=0.58)
    swirl(c, center=(0.5, 0.5), radius=0.20, color="#285f4f", turns=1.8, width=0.028, alpha=0.45)
    speckles(c, "#e2f6ea", 40, seed=1142, size=1, alpha=0.24)
    edge_frame(c, "#2b6150", width=2, alpha=0.45)


def cell_jade_bright(c, rng):
    fill(c, "#7cc4a9", top="#a2dfc3", bottom="#4f977f", noise=0.022, seed=1151)
    swirl(c, center=(0.5, 0.5), radius=0.30, color="#e6fbf0", turns=2.3, width=0.032, alpha=0.45)
    veins(c, "#397663", count=3, seed=1152, alpha=0.22, vertical=True, width=1.5)
    speckles(c, "#effcf5", 45, seed=1153, size=1, alpha=0.26)


def cell_lacquer(c, rng):
    fill(c, "#a43a29", top="#b74532", bottom="#7c281e", noise=0.024, seed=1161)
    wood_grain(c, "#a43a29", "#651f17", seed=1162, vertical=True, grain=0.06, overwrite=False)
    stripes(c, "#b54935", "#96301f", period=14, vertical=True, duty=0.34, seed=1163, noise=0.01)
    patina(c, "#cf6244", alpha=0.10, seed=1164, blobs=5)


def cell_lacquer_bright(c, rng):
    fill(c, "#b93b27", top="#cc4932", bottom="#8a281d", noise=0.024, seed=1171)
    wood_grain(c, "#b93b27", "#6b2118", seed=1172, vertical=True, grain=0.06, overwrite=False)
    stripes(c, "#c74d35", "#a83422", period=12, vertical=True, duty=0.34, seed=1173, noise=0.01)
    patina(c, "#dc6b4a", alpha=0.10, seed=1174, blobs=5)


def cell_lacquer_dark(c, rng):
    fill(c, "#6f2a20", top="#83362a", bottom="#4d1a14", noise=0.024, seed=1181)
    wood_grain(c, "#6f2a20", "#3a120e", seed=1182, vertical=True, grain=0.06, overwrite=False)
    stripes(c, "#7d3226", "#5d2119", period=18, vertical=True, duty=0.4, seed=1183, noise=0.01)


def cell_gold(c, rng):
    fill(c, "#d8ab52", top="#e8c36f", bottom="#b58a3c", noise=0.024, seed=1191)
    stripes(c, "#e8c36f", "#c79c46", period=7, vertical=False, duty=0.4, seed=1192, noise=0.015)
    patina(c, "#8d6a2e", alpha=0.12, seed=1193, blobs=5)
    edge_frame(c, "#f5dc94", width=2, alpha=0.35)


def cell_gold_bright(c, rng):
    fill(c, "#efd07c", top="#fae4a8", bottom="#caa34d", noise=0.02, seed=1201)
    stripes(c, "#f8e0a0", "#d7b25d", period=6, vertical=False, duty=0.45, seed=1202, noise=0.012)
    patina(c, "#a17f3d", alpha=0.1, seed=1203, blobs=4)
    edge_frame(c, "#fff0bc", width=2, alpha=0.4)


def cell_gold_dark(c, rng):
    fill(c, "#987336", top="#ad8847", bottom="#775a2a", noise=0.024, seed=1211)
    stripes(c, "#b08c4a", "#896832", period=8, vertical=False, duty=0.42, seed=1212, noise=0.015)
    patina(c, "#5f461f", alpha=0.15, seed=1213, blobs=5)


def cell_steel(c, rng):
    fill(c, "#b9c3cc", top="#d3dce3", bottom="#8d98a3", noise=0.02, seed=1221)
    stripes(c, "#cfd8df", "#a7b2bc", period=6, vertical=False, duty=0.5, seed=1222, noise=0.015)
    patina(c, "#6f7a85", alpha=0.1, seed=1223, blobs=4)


def cell_emblem_gold(c, rng):
    fill(c, "#c89b42", top="#e2bb66", bottom="#9b742e", noise=0.022, seed=1231)
    seal(c, center=(0.5, 0.5), radius=0.42, color="#f6dd96", bg="#7d5c24", sides=8, glyph_color="#fbeebc")
    swirl(c, center=(0.5, 0.5), radius=0.30, color="#fff0bd", turns=2.4, width=0.035, alpha=0.55)
    # Stylized phoenix-wing strokes
    for i in range(5):
        x = 0.22 + i * 0.14
        stripes(c, "#f9e5a6", "#c89b42", period=10, vertical=True, duty=0.12, seed=1232 + i, noise=0.01)
        c[:, int(x * 255):int(x * 255) + 3] = c[:, int(x * 255):int(x * 255) + 3] * 0.4 + np.array([0.98, 0.90, 0.64], dtype=np.float32) * 0.6
    speckles(c, "#fff3c4", 55, seed=1233, size=1, alpha=0.25)
    edge_frame(c, "#f2d58d", width=2, alpha=0.4)


def cell_wood(c, rng):
    wood_grain(c, "#5b3d2a", "#2f2017", seed=1241, vertical=True, grain=0.08, overwrite=True)
    patina(c, "#7a5437", alpha=0.12, seed=1242, blobs=5)


def cell_wood_light(c, rng):
    wood_grain(c, "#7c5a3d", "#432d1e", seed=1251, vertical=True, grain=0.07, overwrite=True)
    patina(c, "#987452", alpha=0.12, seed=1252, blobs=5)


def cell_leather(c, rng):
    fill(c, "#6d4b35", top="#7c583f", bottom="#513727", noise=0.03, seed=1261)
    patina(c, "#8d6848", alpha=0.14, seed=1262, blobs=6)
    crackle(c, "#3c281c", count=10, seed=1263, alpha=0.18, width=1.0)


def cell_leather_brown(c, rng):
    fill(c, "#8a5d3c", top="#9c6d48", bottom="#68432b", noise=0.03, seed=1271)
    patina(c, "#b08057", alpha=0.15, seed=1272, blobs=6)
    crackle(c, "#4d301f", count=8, seed=1273, alpha=0.16, width=1.0)


def cell_rope(c, rng):
    fill(c, "#9a7d52", top="#b09163", bottom="#765e3c", noise=0.03, seed=1281)
    stripes(c, "#d0b37e", "#6d5737", period=10, vertical=False, duty=0.42, seed=1282, noise=0.015)
    speckles(c, "#e3ca9a", 50, seed=1283, size=1, alpha=0.22)


def cell_cloth_indigo(c, rng):
    fill(c, "#2f3f54", top="#3b4d66", bottom="#222e3d", noise=0.022, seed=1291)
    stripes(c, "#3d4f68", "#293647", period=5, vertical=True, duty=0.5, seed=1292, noise=0.012)
    stripes(c, "#4a5e7b", "#304056", period=5, vertical=False, duty=0.4, seed=1293, noise=0.0)


def cell_cloth_indigo_dark(c, rng):
    fill(c, "#232f40", top="#2c3a4e", bottom="#18212c", noise=0.022, seed=1301)
    stripes(c, "#2e3c50", "#1e2835", period=5, vertical=True, duty=0.5, seed=1302, noise=0.012)
    stripes(c, "#38485f", "#253142", period=5, vertical=False, duty=0.4, seed=1303, noise=0.0)


def cell_pannier_weave(c, rng):
    fill(c, "#8b6a43", top="#a07c52", bottom="#6c5031", noise=0.03, seed=1311)
    stripes(c, "#c19a68", "#6d5032", period=18, vertical=True, duty=0.45, seed=1312, noise=0.016)
    stripes(c, "#5e452b", "#a17e53", period=18, vertical=False, duty=0.36, seed=1313, noise=0.012)
    speckles(c, "#d6b37f", 55, seed=1314, size=1, alpha=0.24)
    edge_frame(c, "#5a4128", width=2, alpha=0.4)


def cell_pannier_weave_dark(c, rng):
    fill(c, "#6a4f32", top="#7d5f3e", bottom="#4f3a23", noise=0.03, seed=1321)
    stripes(c, "#98764d", "#4d3822", period=16, vertical=True, duty=0.44, seed=1322, noise=0.015)
    stripes(c, "#3d2c1b", "#7a5c3b", period=16, vertical=False, duty=0.36, seed=1323, noise=0.012)


def cell_hair_dark(c, rng):
    fill(c, "#241e1b", top="#332a25", bottom="#15110f", noise=0.02, seed=1331)
    wood_grain(c, "#241e1b", "#0d0a09", seed=1332, vertical=True, grain=0.05, overwrite=False)
    stripes(c, "#3b302a", "#1e1815", period=9, vertical=True, duty=0.35, seed=1333, noise=0.01)


def cell_skin(c, rng):
    fill(c, "#edbc94", top="#f8d0aa", bottom="#d8a27a", noise=0.018, seed=1341)
    patina(c, "#d29d77", alpha=0.10, seed=1342, blobs=5)
    speckles(c, "#b88462", 24, seed=1343, size=1, alpha=0.13)
    speckles(c, "#ffe2c4", 18, seed=1344, size=1, alpha=0.16)


def cell_skin_shadow(c, rng):
    fill(c, "#b88966", top="#c99c78", bottom="#956a50", noise=0.018, seed=1351)
    patina(c, "#96694e", alpha=0.12, seed=1352, blobs=5)


def cell_face_shadow(c, rng):
    fill(c, "#a27458", top="#b28365", bottom="#855d47", noise=0.018, seed=1361)


def cell_eye_dark(c, rng):
    fill(c, "#1f1815", top="#2a211d", bottom="#12100e", noise=0.015, seed=1371)


def cell_goggle_lens(c, rng):
    fill(c, "#e0a33e", top="#ffe49a", bottom="#926421", noise=0.02, seed=1381)
    swirl(c, center=(0.46, 0.44), radius=0.32, color="#fff7d9", turns=2.1, width=0.055, alpha=0.50)
    swirl(c, center=(0.66, 0.64), radius=0.20, color="#ffd77a", turns=1.4, width=0.045, alpha=0.38)
    speckles(c, "#fffbe9", 56, seed=1382, size=1, alpha=0.42)
    edge_frame(c, "#5d4219", width=4, alpha=0.62)


def cell_cloth_weave(c, rng):
    fill(c, "#3d4757", top="#4b576b", bottom="#2c3542", noise=0.02, seed=1391)
    stripes(c, "#556278", "#343e4d", period=5, vertical=True, duty=0.5, seed=1392, noise=0.012)
    stripes(c, "#667791", "#3f4a5c", period=5, vertical=False, duty=0.42, seed=1393, noise=0.0)


def cell_bronze(c, rng):
    fill(c, "#9d7739", top="#b88f4b", bottom="#765828", noise=0.024, seed=1401)
    stripes(c, "#b18a47", "#86652f", period=8, vertical=False, duty=0.42, seed=1402, noise=0.015)
    patina(c, "#5d441f", alpha=0.14, seed=1403, blobs=6)


def cell_dark_metal(c, rng):
    fill(c, "#33383f", top="#3f454e", bottom="#24282d", noise=0.028, seed=1411)
    stripes(c, "#2c3138", "#3a4048", period=9, vertical=False, duty=0.45, seed=1412, noise=0.018)
    patina(c, "#515a64", alpha=0.15, seed=1413, blobs=6)


def main() -> None:
    out_dir = Path(__file__).resolve().parent / "textures"
    atlas = Atlas(1024, CELLS, cols=8, rows=8, seed=2026)
    painters = {
        "porcelain": cell_porcelain,
        "porcelain_trim": cell_porcelain_trim,
        "porcelain_dark": cell_porcelain_dark,
        "jade": cell_jade,
        "jade_swirl": cell_jade_swirl,
        "jade_bright": cell_jade_bright,
        "lacquer": cell_lacquer,
        "lacquer_bright": cell_lacquer_bright,
        "lacquer_dark": cell_lacquer_dark,
        "gold": cell_gold,
        "gold_bright": cell_gold_bright,
        "gold_dark": cell_gold_dark,
        "steel": cell_steel,
        "emblem_gold": cell_emblem_gold,
        "wood": cell_wood,
        "wood_light": cell_wood_light,
        "leather": cell_leather,
        "leather_brown": cell_leather_brown,
        "rope": cell_rope,
        "cloth_indigo": cell_cloth_indigo,
        "cloth_indigo_dark": cell_cloth_indigo_dark,
        "pannier_weave": cell_pannier_weave,
        "pannier_weave_dark": cell_pannier_weave_dark,
        "hair_dark": cell_hair_dark,
        "skin": cell_skin,
        "skin_shadow": cell_skin_shadow,
        "face_shadow": cell_face_shadow,
        "eye_dark": cell_eye_dark,
        "goggle_lens": cell_goggle_lens,
        "cloth_weave": cell_cloth_weave,
        "bronze": cell_bronze,
        "dark_metal": cell_dark_metal,
    }
    for name, painter in painters.items():
        atlas.paint(name, painter)
    atlas.save(out_dir)
    print(f"wrote {out_dir / 'atlas.png'} and atlas.json ({len(painters)} cells @ 1024)")


if __name__ == "__main__":
    main()
