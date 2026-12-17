#!/usr/bin/env python3
"""Builds the Blender-authored loam_bed model (resource, <=1400 tris)."""
from __future__ import annotations

import math
import sys
from pathlib import Path

from mathutils import Vector

TOOLS_DIR = Path(__file__).resolve().parents[4] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import blender_common as bc  # noqa: E402


def add_between(mb, name, p0, p1, r0, r1, vertices, material, cell=None, parent=None, cap=False):
    v0 = Vector(p0)
    v1 = Vector(p1)
    delta = v1 - v0
    length = delta.length
    if length <= 1e-6:
        return None
    mid = (v0 + v1) * 0.5
    bm = bc.bm_cylinder(vertices, r0, r1, length, cap=cap)
    rot = delta.normalized().to_track_quat("Z", "Y").to_euler()
    return mb.add_mesh(name, bm, material, cell=cell, parent=parent, location=tuple(mid),
                       rotation=(rot.x, rot.y, rot.z))


def perturb(bm, seed: int, radial_amp: float = 0.055, z_amp: float = 0.012):
    for v in bm.verts:
        ang = math.atan2(v.co.y, v.co.x)
        r = math.hypot(v.co.x, v.co.y)
        if r > 1e-5:
            factor = 1.0 + radial_amp * math.sin(ang * 3.0 + seed) + radial_amp * 0.5 * math.cos(ang * 5.0 + seed * 1.7)
            v.co.x *= factor
            v.co.y *= factor
            v.co.z += z_amp * math.sin(ang * 4.0 + seed * 0.7)
    return bm


def z_spin(turns: float, steps: int, start_frame: int, end_frame: int):
    keys = []
    for i in range(steps + 1):
        frame = round(start_frame + (end_frame - start_frame) * i / steps)
        keys.append((frame, (0.0, 0.0, turns * 2.0 * math.pi * i / steps)))
    return keys


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("loam", textures / "loam_atlas.json")
    mb.load_atlas("shoots", textures / "shoots_atlas.json")
    mb.add_pbr_material("LoamPBR", "loam_atlas.png", atlas="loam", roughness=0.86)
    mb.add_pbr_material("ShootsPBR", "shoots_atlas.png", atlas="shoots", roughness=0.55)
    mb.add_solid_material("MoteGlow", "#e6c86a", roughness=0.4, emission_color="#d8e06a", emission_strength=1.0)

    root = mb.make_empty("Root")

    # ---------------- Terraced living soil mound ----------------
    mound_base = perturb(bc.bm_cylinder(10, 0.355, 0.305, 0.14, cap=True), 1.0)
    mb.add_mesh("MoundBase", mound_base, "LoamPBR", cell="peat_dark", parent=root,
                location=(0, 0, 0.07), smooth=True)
    mound_mid = perturb(bc.bm_cylinder(10, 0.295, 0.228, 0.12, cap=True), 2.3)
    mb.add_mesh("MoundMid", mound_mid, "LoamPBR", cell="peat_mid", parent=root,
                location=(0, 0, 0.17), rotation=(0, 0, 0.35), smooth=True)
    mound_rim = perturb(bc.bm_cylinder(10, 0.31, 0.278, 0.042, cap=True), 3.1, radial_amp=0.045)
    mb.add_mesh("MoundRim", mound_rim, "LoamPBR", cell="soil_edge", parent=root,
                location=(0, 0, 0.145), smooth=True)
    mound_top = perturb(bc.bm_cylinder(8, 0.225, 0.14, 0.09, cap=True), 4.7)
    mb.add_mesh("MoundTop", mound_top, "LoamPBR", cell="soil_light", parent=root,
                location=(0, 0, 0.255), rotation=(0, 0, 0.5), smooth=True)

    # Soil clumps on the terraces
    clumps = [
        ((0.08, -0.06, 0.30), "peat_mid", (0.088, 0.074, 0.048), 0.3),
        ((-0.10, 0.04, 0.29), "soil_light", (0.08, 0.07, 0.043), 1.1),
        ((0.04, 0.11, 0.235), "peat_mid", (0.082, 0.07, 0.046), 2.0),
        ((-0.14, -0.10, 0.185), "moss", (0.088, 0.07, 0.043), 0.7),
        ((0.15, 0.05, 0.18), "peat_dark", (0.08, 0.074, 0.043), 1.6),
    ]
    for i, (loc, cell, scale, rot_z) in enumerate(clumps):
        mb.add_icosphere(f"SoilClump{i}", 1, 1.0, "LoamPBR", cell=cell, parent=root,
                         location=loc, rotation=(0.15 * math.sin(i), 0.1 * math.cos(i), rot_z),
                         scale=scale, smooth=True)

    # ---------------- River-worn basalt border stones ----------------
    stone_cells = ["basalt", "basalt_moss", "basalt_light", "basalt", "basalt_moss"]
    for i in range(10):
        ang = math.radians(-90.0 + i * 36.0)
        r = 0.315 + 0.018 * math.sin(i * 1.9 + 0.6)
        sx = 0.095 + 0.018 * (0.5 + 0.5 * math.sin(i * 2.3))
        sy = 0.082 + 0.014 * (0.5 + 0.5 * math.cos(i * 1.7 + 0.4))
        sz = 0.060 + 0.014 * (0.5 + 0.5 * math.sin(i * 1.3 + 1.0))
        cell = "jade_glyph" if i == 0 else stone_cells[i % len(stone_cells)]
        mb.add_icosphere(
            f"BorderStone{i}", 1, 1.0, "LoamPBR", cell=cell, parent=root,
            location=(r * math.cos(ang), r * math.sin(ang), 0.068 + 0.008 * math.sin(i * 2.1)),
            rotation=(0.22 * math.sin(i * 1.4), 0.18 * math.cos(i * 1.1), ang + 0.4 * i),
            scale=(sx, sy, sz), smooth=True,
        )

    # ---------------- Living jade shoots & ferns ----------------
    shoots = mb.make_empty("Shoots", parent=root)
    stems = [
        ((0.02, -0.01, 0.27), (0.05, -0.04, 0.49), "jade_stem", 3),
        ((-0.11, -0.07, 0.225), (-0.155, -0.115, 0.44), "jade_stem", 2),
        ((0.11, -0.10, 0.215), (0.16, -0.155, 0.41), "jade_stem", 2),
        ((0.14, 0.085, 0.215), (0.205, 0.14, 0.39), "jade_stem", 2),
        ((-0.145, 0.075, 0.215), (-0.215, 0.13, 0.40), "jade_stem", 2),
        ((0.03, -0.17, 0.145), (0.05, -0.25, 0.35), "jade_stem", 2),
        ((-0.085, 0.17, 0.145), (-0.13, 0.26, 0.33), "jade_stem", 1),
        ((0.205, -0.015, 0.132), (0.27, -0.035, 0.32), "jade_stem", 1),
    ]
    leaf_cells = ["jade_leaf", "jade_bright", "jade_leaf_dark", "jade_leaf"]
    for i, (base, top, stem_cell, leaf_count) in enumerate(stems):
        b = Vector(base)
        t = Vector(top)
        add_between(mb, f"Stem{i}", b, t, 0.020 if i == 0 else 0.017, 0.011, 5,
                    "ShootsPBR", cell=stem_cell, parent=shoots, cap=False)
        direction = (t - b)
        angle_z = math.atan2(direction.y, direction.x)
        perp = Vector((-direction.y, direction.x, 0.0)).normalized()
        for j in range(leaf_count):
            frac = 0.66 + 0.17 * j
            side = -1.0 if j % 2 == 0 else 1.0
            p = b.lerp(t, frac) + perp * (0.035 * side) * (1.0 + 0.25 * j)
            p.z += 0.012 * j
            cell = leaf_cells[(i + j) % len(leaf_cells)]
            mb.add_octa(f"Leaf{i}_{j}", 0.05, "ShootsPBR", cell=cell, parent=shoots,
                        location=tuple(p),
                        rotation=(0.0, -0.38 + 0.12 * j, angle_z + side * 0.95),
                        scale_xyz=(1.65, 0.66, 0.20), smooth=True)
        mb.add_octa(f"ShootTip{i}", 0.022, "ShootsPBR", cell="jade_bright" if i % 2 == 0 else "fern_tip",
                    parent=shoots, location=tuple(t), rotation=(0.0, -0.25, angle_z),
                    scale_xyz=(0.85, 0.85, 1.65), smooth=True)

    # Three curling fern fronds
    frond_angles = (25.0, 145.0, 265.0)
    for i, angle_deg in enumerate(frond_angles):
        ang = math.radians(angle_deg)
        dir_xy = Vector((math.cos(ang), math.sin(ang), 0.0))
        base = Vector((0.195 * dir_xy.x, 0.195 * dir_xy.y, 0.185 + 0.02 * math.sin(i * 1.3)))
        mid = base + dir_xy * 0.095 + Vector((0, 0, 0.145))
        tip = mid + dir_xy * 0.065 + Vector((0, 0, 0.07))
        add_between(mb, f"FernStem{i}_0", base, mid, 0.012, 0.009, 4,
                    "ShootsPBR", cell="fern", parent=shoots, cap=False)
        add_between(mb, f"FernStem{i}_1", mid, tip, 0.009, 0.004, 4,
                    "ShootsPBR", cell="fern_tip", parent=shoots, cap=False)
        angle_z = math.atan2(dir_xy.y, dir_xy.x)
        perp = Vector((-dir_xy.y, dir_xy.x, 0.0))
        for seg_index, (p0, p1) in enumerate(((base, mid), (mid, tip))):
            for j, frac in enumerate((0.42, 0.72, 0.95)):
                p = p0.lerp(p1, frac)
                for side in (-1.0, 1.0):
                    loc = p + perp * (0.042 * side) + Vector((0, 0, 0.012))
                    cell = "fern_tip" if (seg_index == 1 and j == 2) else "fern"
                    mb.add_octa(f"FernLeaf{i}_{seg_index}_{j}_{'L' if side < 0 else 'R'}", 0.036,
                                "ShootsPBR", cell=cell, parent=shoots, location=tuple(loc),
                                rotation=(0.25 * side, -0.35, angle_z + side * 1.35),
                                scale_xyz=(1.55, 0.55, 0.18), smooth=True)

    # ---------------- Central Glow calyx & orbiting motes ----------------
    glow = mb.make_empty("Glow", parent=root, location=(0.0, 0.0, 0.38))
    mb.add_octa("GlowSeed", 0.055, "MoteGlow", parent=glow, location=(0, 0, 0),
                scale_xyz=(0.9, 0.9, 1.25), smooth=True)
    for i in range(5):
        ang = i * 2.0 * math.pi / 5.0 + 0.2
        mb.add_octa(f"CalyxPetal{i}", 0.05, "ShootsPBR", cell="jade_leaf" if i % 2 == 0 else "jade_leaf_dark",
                    parent=glow, location=(0.062 * math.cos(ang), 0.062 * math.sin(ang), -0.022),
                    rotation=(0.55 * math.sin(ang), -0.55 * math.cos(ang), ang),
                    scale_xyz=(1.45, 0.52, 0.26), smooth=True)

    spin = mb.make_empty("Spin", parent=root, location=(0.0, 0.0, 0.40))
    for i in range(6):
        ang = i * math.pi / 3.0 + 0.45
        radius = 0.285 + 0.035 * math.sin(i * 1.7)
        z_off = -0.025 + 0.093 * (i % 3) / 2.0
        mb.add_octa(f"Mote{i}", 0.020 + 0.006 * (i % 2), "MoteGlow", parent=spin,
                    location=(radius * math.cos(ang), radius * math.sin(ang), z_off),
                    scale_xyz=(0.85, 0.85, 1.25), smooth=True)
    # small secondary glow bud nestled in the shoots
    mb.add_octa("GlowBud", 0.028, "MoteGlow", parent=shoots, location=(-0.10, -0.15, 0.39),
                scale_xyz=(0.85, 0.85, 1.35), smooth=True)

    # ---------------- Animation clips (all start/end at rest) ----------------
    mb.add_clip("idle", {
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.16, 1.16, 1.16)), (48, (1, 1, 1))]},
        "Spin": {"rotation_euler": z_spin(1.0, 8, 1, 48)},
        "Shoots": {"rotation_euler": [(1, (0, 0, 0)), (24, (0.015, 0, 0.02)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Shoots": {"rotation_euler": [(1, (0, 0, 0)), (8, (0.04, 0.02, 0)), (15, (0, 0, 0)),
                                       (22, (-0.04, -0.02, 0)), (28, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(1.0, 4, 1, 28)},
        "Glow": {"scale": [(1, (1, 1, 1)), (14, (1.06, 1.06, 1.06)), (28, (1, 1, 1))]},
    })
    mb.add_clip("attack", {
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.4, 1.4, 1.4)), (12, (1.2, 1.2, 1.2)), (18, (1, 1, 1))]},
        "Shoots": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.10, 0, 0)), (10, (0.02, 0, 0)), (18, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(1.0, 4, 1, 18)},
    })
    mb.add_clip("cast", {
        "Glow": {"scale": [(1, (1, 1, 1)), (18, (1.55, 1.55, 1.55)), (36, (1, 1, 1))]},
        "Spin": {"rotation_euler": z_spin(2.0, 8, 1, 36)},
        "Shoots": {"scale": [(1, (1, 1, 1)), (18, (1.03, 1.03, 1.12)), (36, (1, 1, 1))],
                   "rotation_euler": [(1, (0, 0, 0)), (18, (0.03, 0, 0.02)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Root": {"scale": [(1, (1, 1, 1)), (30, (1.05, 1.05, 0.90))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (30, (0.15, 0.15, 0.15))],
                 "location": [(1, (0.0, 0.0, 0.38)), (30, (0.0, 0.0, 0.25))]},
        "Shoots": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.32, 0, 0.05))],
                   "scale": [(1, (1, 1, 1)), (30, (1.0, 1.0, 0.86))]},
        "Spin": {"rotation_euler": [(1, (0, 0, 0)), (30, (0, 0, -0.25))],
                 "scale": [(1, (1, 1, 1)), (30, (0.55, 0.55, 0.55))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, 0.0, 0.24),
        "preview_ortho_scale": 1.15,
        "preview_ground_z": -0.018,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
