#!/usr/bin/env python3
"""Builds the Blender-authored choir.hearthroot model (building, <=3000 tris).

A monumental hollow banyan-sequoia sanctuary: sprawling buttress roots over a
mossy mound, a great heartwood trunk with pale bone-bark plates and a glowing
emerald-gold Understory server-heart in its arched front hollow, a broad
three-tier terraced mossy canopy of leaf shelves, hanging vines, team-coloured
leaf-silk banners and a drifting spore crown (Spin / Glow).
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

from mathutils import Vector

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import blender_common as bc  # noqa: E402


def radial(angle_deg: float, radius: float, z: float = 0.0):
    a = math.radians(angle_deg)
    return (radius * math.cos(a), radius * math.sin(a), z)


def _between(mb, name, p0, p1, r0, r1, verts, cell, parent=None, mat="BuildingPBR",
             cap=True, smooth=False):
    v0 = Vector(p0)
    v1 = Vector(p1)
    delta = v1 - v0
    length = delta.length
    if length <= 1e-6:
        return None
    mid = (v0 + v1) * 0.5
    bm = bc.bm_cylinder(verts, r0, r1, length, cap=cap)
    rot = delta.normalized().to_track_quat("Z", "Y").to_euler()
    return mb.add_mesh(name, bm, mat, cell=cell, parent=parent, location=tuple(mid),
                       rotation=(rot.x, rot.y, rot.z), smooth=smooth)


def arch_pts(w, h, shoulder=0.66):
    hw = w * 0.5
    return [
        (-hw, 0.0), (-hw, h * shoulder), (-hw * 0.56, h * 0.88),
        (0.0, h), (hw * 0.56, h * 0.88), (hw, h * shoulder), (hw, 0.0),
    ]


def leaf_shelf(mb, name, angle_deg, r_start, z, length, width, droop, cell, parent,
               rise=0.075):
    """Horizontal drooping canopy leaf shelf radiating outward at angle_deg."""
    L, W = length, droop
    pts = [
        (-0.10, 0.015), (L * 0.32, rise), (L * 0.80, rise * 0.62),
        (L, -W), (L * 0.52, -W * 0.34), (-0.08, -0.050),
    ]
    a = math.radians(angle_deg)
    return mb.add_prism(name, pts, width, "BuildingPBR", cell=cell, parent=parent,
                        location=((r_start * math.cos(a)), (r_start * math.sin(a)), z),
                        rotation=(0.0, 0.0, a))


def leaf_plume(mb, name, angle_deg, r_start, z, length, width, rise, cell, parent):
    L = length
    pts = [
        (-0.04, 0.0), (L * 0.46, rise * 0.44), (L, rise),
        (L * 0.58, rise * 0.46 - 0.10), (L * 0.20, -0.070),
    ]
    a = math.radians(angle_deg)
    return mb.add_prism(name, pts, width, "BuildingPBR", cell=cell, parent=parent,
                        location=(r_start * math.cos(a), r_start * math.sin(a), z),
                        rotation=(0.0, 0.0, a))


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BuildingPBR", "atlas.png", atlas="default", roughness=0.78, metallic=0.02)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.68)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.60)
    mb.add_solid_material("GlowMint", "#6ff0b4", roughness=0.30,
                          emission_color="#6ff0b4", emission_strength=1.25)
    mb.add_solid_material("GlowGold", "#ffd27a", roughness=0.32,
                          emission_color="#ffd27a", emission_strength=1.10)

    root = mb.make_empty("Root")

    # ================================================== mossy root mound & roots
    mb.add_cylinder("MoundBase", 12, 1.58, 1.20, 0.34, "BuildingPBR", cell="soil",
                    parent=root, location=(0.0, 0.0, 0.03))
    mb.add_cylinder("MoundMoss", 12, 1.24, 1.04, 0.13, "BuildingPBR", cell="moss_ground",
                    parent=root, location=(0.0, 0.0, 0.205))
    # Sprawling two-segment buttress roots.
    root_angles = (-155.0, -112.0, -66.0, -22.0, 28.0, 78.0, 128.0, 178.0)
    root_cells = ("root_red", "bark_mid", "root_red", "bark_mid", "root_red", "bark_mid",
                  "root_red", "bark_mid")
    for i, ang in enumerate(root_angles):
        a = math.radians(ang)
        p0 = (0.50 * math.cos(a), 0.50 * math.sin(a), 0.48)
        pm = (1.04 * math.cos(a + 0.10), 1.04 * math.sin(a + 0.10), 0.23)
        p1 = (1.54 * math.cos(a + 0.06), 1.54 * math.sin(a + 0.06), 0.065)
        _between(mb, f"RootA{i}", p0, pm, 0.165, 0.110, 5, root_cells[i], parent=root, smooth=True,
                 cap=False)
        _between(mb, f"RootB{i}", pm, p1, 0.110, 0.042, 5, root_cells[(i + 1) % 8], parent=root,
                 smooth=True, cap=False)
    # Four secondary grasping roots threading between the great roots.
    for i, ang in enumerate((-134.0, -44.0, 52.0, 154.0)):
        a = math.radians(ang)
        p0 = (0.68 * math.cos(a), 0.68 * math.sin(a), 0.36)
        p1 = (1.34 * math.cos(a - 0.16), 1.34 * math.sin(a - 0.16), 0.07)
        _between(mb, f"RootSmall{i}", p0, p1, 0.095, 0.035, 5, "root_red", parent=root,
                 smooth=True, cap=False)
    # Moss clumps hugging the roots.
    for i, (ang, rr, zz) in enumerate(((38.0, 1.22, 0.15), (-95.0, 1.20, 0.13),
                                        (160.0, 1.18, 0.16), (-12.0, 1.05, 0.20))):
        px, py, _ = radial(ang, rr, zz)
        mb.add_icosphere(f"RootMoss{i}", 1, 1.0, "BuildingPBR", cell="moss_ground", parent=root,
                         location=(px, py, zz), scale=(0.19, 0.15, 0.075),
                         rotation=(0.0, 0.0, math.radians(ang)), smooth=True)
    # Front mossy stone steps climbing to the porch.
    step_specs = ((0.92, 0.26, 0.10, -0.96, 0.33), (1.04, 0.26, 0.10, -1.18, 0.25),
                  (1.16, 0.26, 0.10, -1.40, 0.17), (1.28, 0.26, 0.10, -1.62, 0.09))
    for i, (sx, sy, sz, yy, zz) in enumerate(step_specs):
        mb.add_box(f"PorchStep{i}", (sx, sy, sz), "BuildingPBR", cell="stone_moss", parent=root,
                   location=(0.0, yy, zz))
    mb.add_box("StepGlowInlay", (0.46, 0.035, 0.026), "GlowMint", parent=root,
               location=(0.0, -0.84, 0.388))
    mb.add_box("StepGlowInlay2", (0.56, 0.035, 0.026), "GlowMint", parent=root,
               location=(0.0, -1.285, 0.306))

    # Luminescent mycelial veins threading along the upper buttress roots.
    vein_roots = ((-66.0, "GlowMint"), (-112.0, "GlowGold"), (-22.0, "GlowMint"),
                  (-155.0, "GlowGold"), (28.0, "GlowMint"), (160.0, "GlowMint"))
    for i, (ang, mat) in enumerate(vein_roots):
        a = math.radians(ang)
        v0 = (0.60 * math.cos(a), 0.60 * math.sin(a), 0.635)
        vm = (0.98 * math.cos(a + 0.10), 0.98 * math.sin(a + 0.10), 0.395)
        v1 = (1.30 * math.cos(a + 0.065), 1.30 * math.sin(a + 0.065), 0.235)
        _between(mb, f"RootVeinA{i}", v0, vm, 0.044, 0.032, 4, None, parent=root, mat=mat,
                 cap=False, smooth=True)
        _between(mb, f"RootVeinB{i}", vm, v1, 0.032, 0.013, 4, None, parent=root, mat=mat,
                 cap=False, smooth=True)
        mb.add_octa(f"RootVeinBud{i}", 0.044, mat, parent=root, location=v1, scale_xyz=(0.8, 0.8, 1.25))

    # ==================================================== ancient hollow trunk
    mb.add_cylinder("RootCollar", 10, 1.02, 0.70, 0.42, "BuildingPBR", cell="root_red",
                    parent=root, location=(0.0, 0.0, 0.43), smooth=True)
    mb.add_cylinder("TrunkCore", 10, 0.72, 0.50, 2.10, "BuildingPBR", cell="bark_dark",
                    parent=root, location=(0.0, 0.0, 1.42), smooth=True)
    # Subtle buttress ribs running up the trunk sides.
    for i, ang in enumerate((0.0, 55.0, 125.0, 180.0, -55.0, -125.0)):
        a = math.radians(ang)
        p0 = (0.78 * math.cos(a), 0.78 * math.sin(a), 0.62)
        p1 = (0.56 * math.cos(a), 0.56 * math.sin(a), 2.18)
        _between(mb, f"TrunkRib{i}", p0, p1, 0.105, 0.070, 5, "bark_mid", parent=root,
                 smooth=True, cap=False)
    # Pale bone-bark carved plates wrapped around the heartwood.
    plate_angles = (20.0, 82.0, 145.0, 215.0, 340.0)
    plate_pts = [(-0.22, 0.40), (-0.02, 0.52), (0.21, 0.38), (0.18, 0.04),
                 (0.07, -0.34), (0.0, -0.50), (-0.14, -0.22)]
    for i, ang in enumerate(plate_angles):
        px, py, _ = radial(ang, 0.635, 1.42)
        rot = (0.0, 0.0, math.radians(ang + 90.0))
        mb.add_prism(f"BonePlate{i}", plate_pts, 0.075, "BuildingPBR", cell="bone_bark", parent=root,
                     location=(px, py, 1.42), rotation=rot)
        gx, gy, _ = radial(ang, 0.685, 1.40)
        mb.add_box(f"BoneRune{i}", (0.038, 0.030, 0.42), "GlowMint", parent=root,
                   location=(gx, gy, 1.40), rotation=rot)

    # ==================================================== front hollow & heart
    hollow_outer = arch_pts(1.02, 1.38, 0.66)
    hollow_inner = arch_pts(0.76, 1.12, 0.64)
    mb.add_prism("HollowFrame", hollow_outer, 0.15, "BuildingPBR", cell="bone_bark", parent=root,
                 location=(0.0, -0.58, 0.32))
    mb.add_prism("HollowVoid", hollow_inner, 0.12, "BuildingPBR", cell="hollow_dark", parent=root,
                 location=(0.0, -0.682, 0.42))
    # Thick red roots curling over the bone arch.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        pts = [(s * 0.46, -0.60, 0.38), (s * 0.52, -0.66, 0.86), (s * 0.37, -0.655, 1.28),
               (s * 0.10, -0.62, 1.66)]
        for k in range(3):
            _between(mb, f"ArchRoot{tag}{k}", pts[k], pts[k + 1], 0.085 - k * 0.012,
                     0.073 - k * 0.012, 5, "root_red", parent=root, smooth=True, cap=False)
    # Emissive cyan veins branching down the porch threshold.
    for i, (x, y, z, h, ang) in enumerate(((-0.30, -0.69, 0.45, 0.34, 0.25), (0.30, -0.69, 0.45, 0.34, -0.25),
                                            (-0.12, -0.78, 0.32, 0.22, 0.10), (0.16, -0.80, 0.30, 0.20, -0.12))):
        mb.add_box(f"HeartVein{i}", (0.028, 0.030, h), "GlowMint", parent=root,
                   location=(x, y, z), rotation=(0.0, ang, 0.0))

    # Understory server-heart (Glow) nested inside the hollow.
    glow = mb.make_empty("Glow", parent=root, location=(0.0, -0.775, 0.985))
    mb.add_torus("HeartRingOuter", 0.178, 0.022, 10, 3, "GlowMint", parent=glow,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus("HeartRingInner", 0.108, 0.013, 8, 3, "BuildingPBR", cell="gold_resin", parent=glow,
                 location=(0.0, -0.028, 0.0), rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_icosphere("HeartOrb", 1, 0.070, "GlowGold", parent=glow, location=(0.0, -0.040, 0.0),
                     smooth=True)
    for i in range(6):
        a = i * math.tau / 6.0 + math.pi / 6.0
        px, pz = 0.178 * math.cos(a), 0.178 * math.sin(a)
        mb.add_octa(f"HeartNode{i}", 0.032, "GlowGold" if i % 2 == 0 else "GlowMint", parent=glow,
                    location=(px, 0.0, pz), rotation=(0.0, -a, 0.0), scale_xyz=(0.8, 0.65, 1.25))
    for i in range(4):
        a = i * math.tau / 4.0 + math.pi / 4.0
        _between(mb, f"HeartFilament{i}", (0.070 * math.cos(a), -0.020, 0.070 * math.sin(a)),
                 (0.122 * math.cos(a), -0.026, 0.122 * math.sin(a)), 0.012, 0.008, 4, "gold_resin",
                 parent=glow)

    # Small flanking side shrines tucked into the roots (+X and -X).
    for s, tag in ((1.0, "R"), (-1.0, "L")):
        ang = 0.0 if s > 0 else 180.0
        px, py, _ = radial(ang, 1.02, 0.0)
        rot = (0.0, 0.0, math.radians(ang + 90.0))
        mb.add_prism(f"ShrineFrame{tag}", arch_pts(0.34, 0.50, 0.66), 0.10, "BuildingPBR",
                     cell="bone_bark", parent=root, location=(px, py, 0.28), rotation=rot)
        ox, oy, _ = radial(ang, 1.075, 0.0)
        mb.add_prism(f"ShrineGlow{tag}", arch_pts(0.22, 0.38, 0.64), 0.055, "GlowMint",
                     parent=root, location=(ox, oy, 0.34), rotation=rot)
        tx, ty, _ = radial(ang, 1.06, 0.0)
        mb.add_prism(f"ShrineRoof{tag}", [(-0.23, 0.0), (0.0, 0.19), (0.23, 0.0), (0.0, 0.04)],
                     0.13, "BuildingPBR", cell="leaf_mid", parent=root,
                     location=(tx, ty, 0.77), rotation=rot)

    # Lantern mushrooms beside the porch steps.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        bx, by = s * 0.70, -0.92
        _between(mb, f"PorchMushStem{tag}", (bx, by, 0.17), (bx + s * 0.03, by - 0.02, 0.40),
                 0.036, 0.026, 5, "bone_bark", parent=root, smooth=True)
        mb.add_icosphere(f"PorchMushCap{tag}", 1, 1.0, "BuildingPBR", cell="mushroom_cap", parent=root,
                         location=(bx + s * 0.03, by - 0.02, 0.42), scale=(0.14, 0.14, 0.075),
                         smooth=True)
        mb.add_cylinder(f"PorchMushGill{tag}", 6, 0.115, 0.045, 0.020, "BuildingPBR",
                        cell="mushroom_gill", parent=root, location=(bx + s * 0.03, by - 0.02, 0.395))

    # ==================================================== terraced mossy canopy
    mb.add_cylinder("CanopyCoreLower", 10, 1.20, 0.82, 0.33, "BuildingPBR", cell="canopy_under",
                    parent=root, location=(0.0, 0.0, 2.27))
    mb.add_cylinder("CanopyCoreMid", 10, 0.91, 0.54, 0.35, "BuildingPBR", cell="leaf_deep",
                    parent=root, location=(0.0, 0.0, 2.59))
    mb.add_cylinder("CanopyCoreTop", 10, 0.57, 0.11, 0.47, "BuildingPBR", cell="leaf_mid",
                    parent=root, location=(0.0, 0.0, 2.92))
    # Broad drooping leaf shelves, three tiers.
    tier1_cells = ("leaf_mid", "leaf_deep", "leaf_teal", "leaf_light")
    for i in range(8):
        ang = 22.5 + i * 45.0
        leaf_shelf(mb, f"LeafTier1_{i}", ang, 0.36, 2.095, 1.44, 0.58, 0.265,
                   tier1_cells[i % 4], root, rise=0.095)
    tier2_cells = ("leaf_light", "leaf_mid", "leaf_vein", "leaf_teal")
    for i in range(8):
        ang = i * 45.0
        leaf_shelf(mb, f"LeafTier2_{i}", ang, 0.28, 2.50, 1.09, 0.46, 0.225,
                   tier2_cells[i % 4], root, rise=0.085)
    tier3_cells = ("leaf_light", "leaf_vein", "leaf_mid")
    for i in range(6):
        ang = 15.0 + i * 60.0
        leaf_shelf(mb, f"LeafTier3_{i}", ang, 0.16, 2.83, 0.82, 0.36, 0.185,
                   tier3_cells[i % 3], root, rise=0.080)
    # Upright crown plumes.
    plume_cells = ("leaf_light", "leaf_teal", "leaf_vein", "leaf_mid", "leaf_light")
    for i in range(5):
        ang = 36.0 + i * 72.0
        leaf_plume(mb, f"CrownPlume{i}", ang, 0.10, 3.06, 0.66, 0.15, 0.38,
                   plume_cells[i % 5], root)
    # A few coral / cream blossoms tucked into the crown for Choir accent color.
    blossom_specs = ((62.0, 1.16, 2.43, "blossom_coral"), (-118.0, 1.02, 2.58, "blossom_cream"),
                     (166.0, 0.86, 2.82, "blossom_coral"), (-28.0, 0.95, 2.70, "blossom_cream"))
    for i, (ang, rr, zz, cell) in enumerate(blossom_specs):
        px, py, _ = radial(ang, rr, zz)
        mb.add_icosphere(f"CanopyBlossom{i}", 1, 1.0, "BuildingPBR", cell=cell, parent=root,
                         location=(px, py, zz), scale=(0.145, 0.145, 0.080),
                         rotation=(0.25, 0.20, math.radians(ang)), smooth=True)

    # Hanging vines with glowing spore tips.
    vine_specs = ((18.0, 1.36, 2.02, 1.32), (58.0, 1.24, 2.06, 1.48), (112.0, 1.42, 2.04, 1.28),
                  (150.0, 1.20, 2.08, 1.54), (-112.0, 1.34, 2.03, 1.38),
                  (-52.0, 1.28, 2.05, 1.44), (-166.0, 1.16, 2.09, 1.52))
    for i, (ang, rr, zt, zb) in enumerate(vine_specs):
        px, py, _ = radial(ang, rr, 0.0)
        p0 = (px * 0.92, py * 0.92, zt)
        p1 = (px, py, (zt + zb) * 0.5)
        p2 = (px * 1.04, py * 1.04, zb)
        _between(mb, f"VineA{i}", p0, p1, 0.028, 0.021, 4, "bark_light", parent=root, smooth=True,
                 cap=False)
        _between(mb, f"VineB{i}", p1, p2, 0.021, 0.013, 4, "leaf_vein", parent=root, smooth=True,
                 cap=False)
        mb.add_octa(f"VineSpore{i}", 0.040, "GlowMint" if i % 2 == 0 else "GlowGold", parent=root,
                    location=p2, scale_xyz=(0.80, 0.80, 1.35))
    # Two hanging spore-pod mushrooms from the canopy rim.
    for i, (ang, rr, zt) in enumerate(((92.0, 1.30, 2.04), (-72.0, 1.25, 2.06))):
        px, py, _ = radial(ang, rr, 0.0)
        _between(mb, f"PodStem{i}", (px, py, zt), (px * 1.02, py * 1.02, zt - 0.30), 0.032, 0.024, 5,
                 "bone_bark", parent=root, smooth=True)
        mb.add_icosphere(f"PodCap{i}", 1, 1.0, "BuildingPBR", cell="mushroom_cap", parent=root,
                         location=(px * 1.02, py * 1.02, zt - 0.31), scale=(0.14, 0.14, 0.070),
                         smooth=True)
        mb.add_cylinder(f"PodGill{i}", 6, 0.112, 0.042, 0.020, "BuildingPBR", cell="mushroom_gill",
                        parent=root, location=(px * 1.02, py * 1.02, zt - 0.335))

    # ================================================= team-coloured leaf banners
    banner = mb.make_empty("Banner", parent=root, location=(0.0, 0.0, 0.0))
    banner_deg = (-55.0, -125.0, 55.0, 125.0)
    banner_pts = [(-0.155, 0.40), (0.155, 0.40), (0.185, 0.13), (0.130, -0.17),
                  (0.0, -0.48), (-0.130, -0.17), (-0.185, 0.13)]
    banner_border = [(x * 1.13, z * 1.075 + (0.006 if z > 0 else -0.006)) for x, z in banner_pts]
    for i, ang in enumerate(banner_deg):
        rr = 1.18
        px, py, _ = radial(ang, rr, 0.0)
        zc = 1.70
        rot = (0.0, 0.0, math.radians(ang + 90.0))
        mb.add_prism(f"BannerTrim{i}", banner_border, 0.018, "OwnerSecondary", parent=banner,
                     location=(px * 0.992, py * 0.992, zc), rotation=rot)
        mb.add_prism(f"LeafBanner{i}", banner_pts, 0.024, "OwnerPrimary", parent=banner,
                     location=(px, py, zc), rotation=rot)
        mb.add_octa(f"BannerSealBase{i}", 0.068, "BuildingPBR", cell="gold_resin", parent=banner,
                    location=(px * 1.03, py * 1.03, zc + 0.03), rotation=rot,
                    scale_xyz=(1.0, 0.30, 1.12))
        mb.add_octa(f"BannerSeal{i}", 0.046, "OwnerAccent", parent=banner,
                    location=(px * 1.044, py * 1.044, zc + 0.03), rotation=rot,
                    scale_xyz=(1.0, 0.28, 1.12))
        # Sacred bead tassel hanging from each banner tip.
        mb.add_octa(f"BannerBead{i}", 0.034, "BuildingPBR", cell="gold_resin", parent=banner,
                    location=(px * 1.0, py * 1.0, zc - 0.55), scale_xyz=(0.8, 0.8, 1.35))

    # ==================================================== drifting spore crown
    spin = mb.make_empty("Spin", parent=root, location=(0.0, 0.0, 2.92))
    spore_specs = [
        (12.0, 1.02, 0.14, "GlowMint", 0.052), (58.0, 1.24, -0.06, "GlowGold", 0.046),
        (102.0, 0.92, 0.24, "GlowMint", 0.040), (148.0, 1.18, 0.06, "GlowGold", 0.054),
        (195.0, 1.06, 0.18, "GlowMint", 0.044), (242.0, 1.28, -0.02, "GlowGold", 0.050),
        (290.0, 0.96, 0.22, "GlowMint", 0.042), (336.0, 1.16, 0.08, "GlowGold", 0.048),
    ]
    for i, (ang, rr, dz, mat, rad) in enumerate(spore_specs):
        px, py, _ = radial(ang, rr, dz)
        mb.add_octa(f"SporeOrb{i}", rad, mat, parent=spin, location=(px, py, dz),
                    rotation=(0.0, 0.0, math.radians(ang)), scale_xyz=(0.88, 0.88, 1.35))
    for i, (ang, rr, dz) in enumerate(((36.0, 1.10, 0.30), (128.0, 1.02, 0.34),
                                        (216.0, 1.14, -0.12), (310.0, 1.20, 0.26))):
        px, py, _ = radial(ang, rr, dz)
        a = math.radians(ang)
        pts = [(-0.10, 0.0), (0.06, 0.055), (0.17, 0.0), (0.06, -0.045)]
        mb.add_prism(f"SporeLeaf{i}", pts, 0.030, "BuildingPBR", cell="leaf_light", parent=spin,
                     location=(px, py, dz), rotation=(0.5, 0.35, a))
        mb.add_octa(f"SporeLeafGlow{i}", 0.026, "GlowMint" if i % 2 == 0 else "GlowGold",
                    parent=spin, location=(px * 1.08, py * 1.08, dz + 0.07),
                    scale_xyz=(0.85, 0.85, 1.20))

    # ------------------------------------------------------------- clips
    def z_spin(turns, steps, start_frame, end_frame):
        keys = []
        for i in range(steps + 1):
            frame = round(start_frame + (end_frame - start_frame) * i / steps)
            keys.append((frame, (0.0, 0.0, turns * math.tau * i / steps)))
        return keys

    mb.add_clip("idle", {
        "Spin": {"rotation_euler": z_spin(1.0, 8, 1, 48)},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.14, 1.14, 1.14)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (16, (0.030, 0, 0.022)),
                                      (34, (-0.022, 0, -0.018)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (12, (0.10, 0, 0.045)),
                                      (24, (-0.075, 0, -0.035)), (36, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(1.0, 6, 1, 36)},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.06, 1.06, 1.06)), (24, (0.98, 0.98, 0.98)),
                            (36, (1, 1, 1))]},
    })
    mb.add_clip("attack", {
        "Spin": {"rotation_euler": z_spin(2.0, 6, 1, 24)},
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.45, 1.45, 1.45)), (12, (1.22, 1.22, 1.22)),
                           (24, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (6, (0.05, 0, 0.05)),
                                      (12, (-0.04, 0, -0.03)), (24, (0, 0, 0))]},
    })
    mb.add_clip("cast", {
        "Spin": {"rotation_euler": z_spin(2.0, 8, 1, 36)},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.45, 1.45, 1.45)), (24, (1.32, 1.32, 1.32)),
                            (36, (1, 1, 1))]},
        "Root": {"location": [(1, (0, 0, 0)), (18, (0, 0, 0.06)), (36, (0, 0, 0))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (18, (-0.10, 0, 0.05)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Root": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.04, 0, 0.03)), (30, (0.09, 0, 0.05))],
                 "location": [(1, (0, 0, 0)), (30, (0, 0, -0.06))]},
        "Glow": {"scale": [(1, (1.2, 1.2, 1.2)), (14, (1.0, 1.0, 1.0)), (30, (0.22, 0.22, 0.22))]},
        "Spin": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.0, 0.0, 0.30))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.30, 0, 0.10))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.05, 1.78),
        "preview_ortho_scale": 4.55,
        "preview_ground_z": -0.15,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
