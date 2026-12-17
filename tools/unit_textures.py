#!/usr/bin/env python3
"""Deterministic shared faction atlas painter for all Blender-authored units.

Every race uses the same semantic 32-cell 8x8 layout so shared archetype builders
can reference consistent cell names across all 46 units.
"""
from __future__ import annotations

import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import numpy as np  # noqa: E402

from atlas_paint import (  # noqa: E402
    Atlas, crackle, edge_frame, fill, lamellar_rows, patina, roof_tiles, seal,
    speckles, strata, stripes, swirl, veins, wood_grain,
)

CELL_ORDER = [
    "porcelain", "porcelain_trim", "porcelain_dark", "accent",
    "accent_bright", "accent_dark", "core", "core_swirl",
    "core_bright", "gold", "gold_bright", "gold_dark",
    "metal", "metal_dark", "metal_bright", "wood",
    "wood_light", "wood_dark", "leather", "leather_dark",
    "cloth", "cloth_dark", "cloth_weave", "weave",
    "weave_dark", "skin", "skin_shadow", "face_shadow",
    "eye", "hair", "glass", "emblem",
]
CELLS = {name: (i % 8, i // 8) for i, name in enumerate(CELL_ORDER)}

PALETTES = {
    "earthans": {
        "shell": ("#e9e3d4", "#f4eddf", "#cfc7b4", "#a59c8a", "#c8bda5"),
        "shell_trim": ("#e7e0ce", "#7f7561", "#fffdf4", "#d6ccb4"),
        "shell_dark": ("#b8af9e", "#c8bfae", "#968c7b", "#7c7261", "#9c927f"),
        "accent": ("#b93b27", "#cc4932", "#8a281d", "#6b2118", "#dc6b4a"),
        "accent_bright": ("#d4553b", "#e66a4e", "#a43626", "#7f2a1f", "#ee8a64"),
        "accent_dark": ("#6f2a20", "#83362a", "#4d1a14", "#3a120e", "#9a4b38"),
        "core": ("#4c9a81", "#69b79c", "#33705e", "#285f4f", "#d2f0df"),
        "core_swirl": ("#4c9a81", "#69b79c", "#33705e", "#285f4f", "#e0f7e8"),
        "core_bright": ("#7cc4a9", "#a2dfc3", "#4f977f", "#397663", "#effcf5"),
        "gold": ("#d8ab52", "#e8c36f", "#b58a3c", "#8d6a2e"),
        "gold_bright": ("#efd07c", "#fae4a8", "#caa34d", "#a17f3d"),
        "gold_dark": ("#987336", "#ad8847", "#775a2a", "#5f461f"),
        "metal": ("#b9c3cc", "#d3dce3", "#8d98a3", "#6f7a85"),
        "metal_dark": ("#3c4149", "#464c55", "#2c3037", "#58606a"),
        "metal_bright": ("#d6dde3", "#eef3f6", "#a9b3bc", "#8e9aa5"),
        "wood": ("#5b3d2a", "#2f2017", "#7a5437", "#3a261a"),
        "wood_light": ("#7c5a3d", "#432d1e", "#987452", "#4a3322"),
        "wood_dark": ("#3f2a1d", "#1f140e", "#5b3d2a", "#2a1a12"),
        "leather": ("#6d4b35", "#7c583f", "#513727", "#3c281c"),
        "leather_dark": ("#4a3223", "#5a3e2b", "#342318", "#261810"),
        "cloth": ("#465365", "#566578", "#313a47", "#526178"),
        "cloth_dark": ("#2f3741", "#3a4350", "#222830", "#3a4451"),
        "cloth_weave": ("#3d4757", "#4b576b", "#2c3542", "#556278"),
        "weave": ("#8b6a43", "#a07c52", "#6c5031", "#c19a68"),
        "weave_dark": ("#6a4f32", "#7d5f3e", "#4f3a23", "#98764d"),
        "skin": ("#e2ae86", "#efbf99", "#bf8b66", "#c9926c"),
        "skin_shadow": ("#a77858", "#b58966", "#875e45", "#8b6046"),
        "face_shadow": ("#996b4e", "#a87a5b", "#7d5841", "#7b543d"),
        "eye": ("#1f1815", "#2a211d", "#12100e", "#302520"),
        "hair": ("#241e1b", "#332a25", "#15110f", "#0d0a09"),
        "glass": ("#d39a3c", "#f4cf76", "#7c5621", "#fff1bf"),
        "emblem": ("#c89b42", "#e2bb66", "#9b742e", "#f6dd96"),
        "flavor": "lacquer",
    },
    "choir": {
        "shell": ("#d8ceb8", "#e9dfcb", "#b8ad94", "#82765f", "#f4ecdb"),
        "shell_trim": ("#d9cfb9", "#6d6049", "#fbf4e2", "#b2a58a"),
        "shell_dark": ("#aa9f86", "#bdb197", "#877b63", "#655b48", "#9a8d74"),
        "accent": ("#b85f43", "#cb6e50", "#8d452f", "#6c3324", "#dc8a66"),
        "accent_bright": ("#d87858", "#e98d6c", "#a9573c", "#85422d", "#f2a887"),
        "accent_dark": ("#7b3a28", "#8e4832", "#58281c", "#421d14", "#a55e45"),
        "core": ("#3f7347", "#528a59", "#2c5534", "#1f3d26", "#9ed7a0"),
        "core_swirl": ("#3f7347", "#528a59", "#2c5534", "#1f3d26", "#b6ecb8"),
        "core_bright": ("#69a86c", "#87c58a", "#457e4c", "#2f5d37", "#dcf7d8"),
        "gold": ("#b98d4e", "#d0a665", "#8f6936", "#6b4d27"),
        "gold_bright": ("#d6b070", "#ebc98c", "#ad844a", "#87663a"),
        "gold_dark": ("#846133", "#9c7742", "#634823", "#4d371a"),
        "metal": ("#8b7a62", "#a08e74", "#695b48", "#4f4435"),
        "metal_dark": ("#473a2d", "#584838", "#332920", "#5e4d3b"),
        "metal_bright": ("#c4b598", "#dcd0b3", "#9b8c70", "#83755c"),
        "wood": ("#4a382c", "#2b1f17", "#644c3a", "#33241a"),
        "wood_light": ("#6c523d", "#3c2b1f", "#86684e", "#472f22"),
        "wood_dark": ("#3b2e26", "#1e1611", "#544035", "#281c15"),
        "leather": ("#6c5038", "#7d5e43", "#503a29", "#3b2a1e"),
        "leather_dark": ("#493426", "#594030", "#32231a", "#251912"),
        "cloth": ("#4e6b45", "#627f56", "#374f31", "#7b9a6a"),
        "cloth_dark": ("#334a30", "#425c3d", "#253723", "#53704c"),
        "cloth_weave": ("#47603f", "#58754e", "#32462d", "#6d8c5d"),
        "weave": ("#8d7048", "#a48658", "#6d5534", "#c4a370"),
        "weave_dark": ("#6b5335", "#7e6341", "#503c26", "#9a7c52"),
        "skin": ("#c89b74", "#dab089", "#a67d59", "#b2835d"),
        "skin_shadow": ("#9b7454", "#ad8462", "#7e5d43", "#8b664c"),
        "face_shadow": ("#8d664b", "#9c7558", "#72523c", "#78563e"),
        "eye": ("#171310", "#221b17", "#0e0b09", "#2b211c"),
        "hair": ("#2b211a", "#3a2d24", "#19120e", "#110c09"),
        "glass": ("#c98f48", "#e8b76a", "#7d592b", "#fff0b8"),
        "emblem": ("#b78c4e", "#d6ae6a", "#8b6837", "#f1d79a"),
        "flavor": "organic",
    },
    "rorgh": {
        "shell": ("#f0ece4", "#fbf9f3", "#d6d0c3", "#9f988b", "#fffdf7"),
        "shell_trim": ("#efeae0", "#8c8476", "#ffffff", "#d8d0c0"),
        "shell_dark": ("#c0b9ac", "#d0c9bc", "#9a9285", "#777065", "#ada496"),
        "accent": ("#46335a", "#584369", "#332441", "#261b32", "#7c6296"),
        "accent_bright": ("#6a5287", "#80669c", "#4e3968", "#3a2a4d", "#a88cff"),
        "accent_dark": ("#2f223f", "#3d2d50", "#21172d", "#170f20", "#5d4878"),
        "core": ("#c9a04c", "#e5bc66", "#987333", "#755628", "#ffe7a5"),
        "core_swirl": ("#c9a04c", "#e5bc66", "#987333", "#755628", "#fff0c0"),
        "core_bright": ("#edc971", "#f9df9c", "#c09a4d", "#97783a", "#fff7d8"),
        "gold": ("#d8b25a", "#edca7a", "#b18a3e", "#886a2e"),
        "gold_bright": ("#f0d282", "#fbe6ab", "#c9a350", "#9e7d3c"),
        "gold_dark": ("#94753a", "#ab8948", "#745b2c", "#5c4721"),
        "metal": ("#4b4f5a", "#5d6270", "#343741", "#606875"),
        "metal_dark": ("#151821", "#222635", "#0c0e15", "#343b4d"),
        "metal_bright": ("#827d90", "#9d97ac", "#615d70", "#6d6880"),
        "wood": ("#4c3f58", "#2c2434", "#685878", "#382e42"),
        "wood_light": ("#6a5b78", "#3f344a", "#887596", "#4a3e58"),
        "wood_dark": ("#302740", "#1a1524", "#453856", "#241c31"),
        "leather": ("#5d4a6b", "#705a80", "#45354f", "#322539"),
        "leather_dark": ("#3c2f47", "#4b3b59", "#2a2033", "#1f1727"),
        "cloth": ("#46335a", "#584369", "#332441", "#7b6194"),
        "cloth_dark": ("#2f223f", "#3d2d50", "#21172d", "#5a4573"),
        "cloth_weave": ("#3e2d50", "#4f3b63", "#2b1e3a", "#725b8c"),
        "weave": ("#7a6a8a", "#91809f", "#5c4e6b", "#b6a5c7"),
        "weave_dark": ("#5b4c6a", "#6d5c7d", "#43374f", "#8a78a0"),
        "skin": ("#d7bfae", "#e8d2c2", "#b09a8a", "#c7ad9a"),
        "skin_shadow": ("#a68f80", "#b9a292", "#857064", "#957d6d"),
        "face_shadow": ("#947b6d", "#a58a7a", "#756055", "#80685c"),
        "eye": ("#0f1118", "#1d2230", "#07080c", "#2a3142"),
        "hair": ("#2a2433", "#3a3146", "#1a1620", "#120f17"),
        "glass": ("#9b84d9", "#c3aef7", "#6d5aa6", "#efe3ff"),
        "emblem": ("#d6ad58", "#f0ce80", "#a9813a", "#fff1c4"),
        "flavor": "reliquary",
    },
    "unwritten": {
        "shell": ("#e9e0ce", "#f4ecdc", "#cfc4ae", "#8d8371", "#fbf5e8"),
        "shell_trim": ("#e6dcc8", "#847a67", "#fff9ec", "#cfc2a9"),
        "shell_dark": ("#b7ab95", "#c9bda8", "#928672", "#6b6152", "#a39782"),
        "accent": ("#d94b36", "#ed644c", "#a43526", "#7c281c", "#f68168"),
        "accent_bright": ("#f05a42", "#ff7c63", "#bd4130", "#932f22", "#ff9f8b"),
        "accent_dark": ("#8e3023", "#a83e2f", "#682217", "#4e1810", "#c15a47"),
        "core": ("#3f9fb8", "#5abdd5", "#2c7388", "#1d5060", "#bff3ff"),
        "core_swirl": ("#3f9fb8", "#5abdd5", "#2c7388", "#1d5060", "#d5f7ff"),
        "core_bright": ("#64c8de", "#8ce0f1", "#3d94ab", "#2a6c80", "#effdff"),
        "gold": ("#b9924d", "#d3aa63", "#8f6d35", "#6a5027"),
        "gold_bright": ("#dcb56e", "#efcd8d", "#b38c4c", "#8c6b38"),
        "gold_dark": ("#866530", "#9e7b3f", "#644a21", "#4d3818"),
        "metal": ("#4b525d", "#5d6674", "#373d47", "#646e7e"),
        "metal_dark": ("#252a32", "#343a45", "#16191f", "#414957"),
        "metal_bright": ("#8c93a1", "#a5adbd", "#6d7482", "#7a8292"),
        "wood": ("#9c8767", "#5e4e39", "#b7a17f", "#6d5b42"),
        "wood_light": ("#b5a07f", "#6f5c43", "#d0bb98", "#806c50"),
        "wood_dark": ("#6e5d45", "#3c3123", "#8a775b", "#4c3e2c"),
        "leather": ("#7a6a54", "#8c7b63", "#5d4f3e", "#443a2d"),
        "leather_dark": ("#544737", "#655643", "#3c3226", "#2c241b"),
        "cloth": ("#d5c8ae", "#e6d9bf", "#b3a68c", "#f0e6d0"),
        "cloth_dark": ("#3b414c", "#4b5260", "#2b3038", "#5d6676"),
        "cloth_weave": ("#c9bb9f", "#dacdb2", "#a89a80", "#e9dfc9"),
        "weave": ("#c9b28c", "#dfc8a3", "#a18d6c", "#f0ddbd"),
        "weave_dark": ("#8f7d61", "#a59071", "#6e5f49", "#bba587"),
        "skin": ("#d8c3ad", "#ead8c4", "#b49d88", "#c6ae98"),
        "skin_shadow": ("#a8907b", "#bba38d", "#866f5e", "#977f6c"),
        "face_shadow": ("#927b69", "#a68e7b", "#705d50", "#7b6658"),
        "eye": ("#12161d", "#1d232d", "#090b0f", "#2a323f"),
        "hair": ("#2d3138", "#3e444e", "#1d2026", "#14171b"),
        "glass": ("#42b0cc", "#74d6ec", "#2c7f95", "#e4fbff"),
        "emblem": ("#b8914c", "#d8b36c", "#8b6c37", "#f6e0ad"),
        "flavor": "blueprint",
    },
}

RACE_SEEDS = {"earthans": 1024, "choir": 2048, "rorgh": 3072, "unwritten": 4096}


def _cell_painter(race: str, name: str):
    p = PALETTES[race]
    flavor = p["flavor"]
    idx = CELL_ORDER.index(name)

    def paint(c, rng):
        seed = RACE_SEEDS[race] + idx * 17
        if name == "porcelain":
            a, b, d, line, pat = p["shell"]
            fill(c, a, top=b, bottom=d, noise=0.02, seed=seed)
            crackle(c, line, count=14, seed=seed + 1, alpha=0.18, width=1.0)
            patina(c, pat, alpha=0.10, seed=seed + 2, blobs=5)
            speckles(c, b, 55, seed=seed + 3, size=1, alpha=0.2)
            edge_frame(c, line, width=2, alpha=0.35)
        elif name == "porcelain_trim":
            base, edge, hi, pat = p["shell_trim"]
            lamellar_rows(c, base=base, edge=edge, highlight=hi, rows=5, cols=6, seed=seed, noise=0.018)
            patina(c, pat, alpha=0.08, seed=seed + 1, blobs=4)
            speckles(c, edge, 40, seed=seed + 2, size=1, alpha=0.22)
        elif name == "porcelain_dark":
            a, b, d, line, pat = p["shell_dark"]
            fill(c, a, top=b, bottom=d, noise=0.022, seed=seed)
            crackle(c, line, count=12, seed=seed + 1, alpha=0.2, width=1.0)
            patina(c, pat, alpha=0.10, seed=seed + 2, blobs=4)
        elif name in ("accent", "accent_bright", "accent_dark"):
            a, b, d, dark, pat = p[name]
            fill(c, a, top=b, bottom=d, noise=0.024, seed=seed)
            if flavor == "organic":
                veins(c, dark, count=5, seed=seed + 1, alpha=0.30, vertical=True, width=2.0)
                swirl(c, center=(0.5, 0.5), radius=0.33, color=pat, turns=1.8, width=0.03, alpha=0.28)
            elif flavor == "reliquary":
                stripes(c, b, a, period=14, vertical=True, duty=0.36, seed=seed + 1, noise=0.012)
                veins(c, dark, count=3, seed=seed + 2, alpha=0.20, vertical=True, width=1.5)
            elif flavor == "blueprint":
                stripes(c, b, a, period=16, vertical=False, duty=0.30, seed=seed + 1, noise=0.01)
                veins(c, dark, count=4, seed=seed + 2, alpha=0.22, vertical=True, width=1.5)
            else:
                wood_grain(c, a, dark, seed=seed + 1, vertical=True, grain=0.055, overwrite=False)
                stripes(c, b, a, period=12, vertical=True, duty=0.34, seed=seed + 2, noise=0.01)
            patina(c, pat, alpha=0.12, seed=seed + 3, blobs=5)
        elif name in ("core", "core_swirl", "core_bright"):
            a, b, d, dark, hi = p[name]
            fill(c, a, top=b, bottom=d, noise=0.022, seed=seed)
            swirl(c, center=(0.5, 0.5), radius=0.35, color=hi, turns=2.4 if name == "core_swirl" else 2.0,
                  width=0.032, alpha=0.45 if name != "core" else 0.32)
            if name == "core_swirl":
                swirl(c, center=(0.5, 0.5), radius=0.20, color=dark, turns=1.8, width=0.026, alpha=0.42)
                seal(c, center=(0.5, 0.5), radius=0.34, color=hi, bg=a, sides=8, glyph_color=hi)
            veins(c, dark, count=3, seed=seed + 1, alpha=0.22, vertical=True, width=1.5)
            speckles(c, hi, 45, seed=seed + 2, size=1, alpha=0.25)
        elif name in ("gold", "gold_bright", "gold_dark"):
            a, b, d, pat = p[name]
            fill(c, a, top=b, bottom=d, noise=0.022, seed=seed)
            stripes(c, b, a, period=7, vertical=False, duty=0.42, seed=seed + 1, noise=0.014)
            patina(c, pat, alpha=0.12, seed=seed + 2, blobs=5)
            edge_frame(c, b, width=2, alpha=0.30)
        elif name in ("metal", "metal_dark", "metal_bright"):
            a, b, d, pat = p[name]
            fill(c, a, top=b, bottom=d, noise=0.022, seed=seed)
            stripes(c, b, a, period=8, vertical=False, duty=0.45, seed=seed + 1, noise=0.015)
            patina(c, pat, alpha=0.15, seed=seed + 2, blobs=5)
        elif name in ("wood", "wood_light", "wood_dark"):
            a, dark, pat, d2 = p[name]
            wood_grain(c, a, dark, seed=seed, vertical=True, grain=0.075, overwrite=True)
            patina(c, pat, alpha=0.12, seed=seed + 1, blobs=5)
        elif name in ("leather", "leather_dark"):
            a, b, d, dark = p[name]
            fill(c, a, top=b, bottom=d, noise=0.028, seed=seed)
            patina(c, b, alpha=0.14, seed=seed + 1, blobs=5)
            crackle(c, dark, count=9, seed=seed + 2, alpha=0.17, width=1.0)
        elif name in ("cloth", "cloth_dark", "cloth_weave"):
            a, b, d, line = p[name]
            fill(c, a, top=b, bottom=d, noise=0.02, seed=seed)
            stripes(c, line, a, period=5, vertical=True, duty=0.48, seed=seed + 1, noise=0.012)
            stripes(c, b, d, period=5, vertical=False, duty=0.40, seed=seed + 2, noise=0.0)
        elif name in ("weave", "weave_dark"):
            a, b, d, hi = p[name]
            fill(c, a, top=b, bottom=d, noise=0.028, seed=seed)
            stripes(c, hi, a, period=16, vertical=True, duty=0.42, seed=seed + 1, noise=0.014)
            stripes(c, d, b, period=16, vertical=False, duty=0.34, seed=seed + 2, noise=0.012)
            speckles(c, hi, 45, seed=seed + 3, size=1, alpha=0.22)
            edge_frame(c, d, width=2, alpha=0.38)
        elif name in ("skin", "skin_shadow", "face_shadow"):
            a, b, d, pat = p[name]
            fill(c, a, top=b, bottom=d, noise=0.02, seed=seed)
            patina(c, pat, alpha=0.11, seed=seed + 1, blobs=5)
            speckles(c, d, 28, seed=seed + 2, size=1, alpha=0.15)
        elif name in ("eye", "hair"):
            a, b, d, line = p[name]
            fill(c, a, top=b, bottom=d, noise=0.016, seed=seed)
            stripes(c, line, a, period=8, vertical=True, duty=0.35, seed=seed + 1, noise=0.008)
        elif name == "glass":
            a, b, d, hi = p[name]
            fill(c, a, top=b, bottom=d, noise=0.022, seed=seed)
            swirl(c, center=(0.5, 0.5), radius=0.32, color=hi, turns=2.0, width=0.04, alpha=0.4)
            speckles(c, hi, 55, seed=seed + 1, size=1, alpha=0.3)
            edge_frame(c, d, width=3, alpha=0.5)
        elif name == "emblem":
            a, b, d, hi = p[name]
            fill(c, a, top=b, bottom=d, noise=0.022, seed=seed)
            seal(c, center=(0.5, 0.5), radius=0.40, color=hi, bg=a, sides=8, glyph_color=hi)
            swirl(c, center=(0.5, 0.5), radius=0.28, color=hi, turns=2.2, width=0.032, alpha=0.5)
            speckles(c, hi, 45, seed=seed + 1, size=1, alpha=0.24)
            edge_frame(c, b, width=2, alpha=0.4)
        else:
            fill(c, "#888888")
    return paint


def paint_unit_atlas(out_dir: Path | str, unit_id: str) -> dict:
    race = unit_id.split(".")[0]
    if race not in PALETTES:
        raise ValueError(f"Unknown race for unit '{unit_id}'")
    atlas = Atlas(1024, CELLS, cols=8, rows=8, seed=RACE_SEEDS[race])
    for name in CELL_ORDER:
        atlas.paint(name, _cell_painter(race, name))
    atlas.save(Path(out_dir), image_name="atlas.png", json_name="atlas.json")
    return atlas.layout()


def main(argv=None) -> int:
    import argparse
    parser = argparse.ArgumentParser(description="Paint shared per-race unit atlas.")
    parser.add_argument("--race", required=True, choices=sorted(PALETTES))
    parser.add_argument("--out", required=True)
    args = parser.parse_args(argv)
    paint_unit_atlas(args.out, f"{args.race}.preview")
    print(f"painted {args.race} atlas -> {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
