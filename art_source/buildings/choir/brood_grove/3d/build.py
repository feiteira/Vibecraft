#!/usr/bin/env python3
"""Builds the Blender-authored choir.brood_grove model (production building, <=3000 tris).

"A Cradle Amphitheater of the Understory": a low, warm amphitheater of five curved
ribbed coral-and-wood nesting cradles wrapped around a luminous shallow nursery
pool. Each cradle nestles a glowing incubation pod beneath a team-coloured
leaf-silk canopy, while a bone-and-root bower arches over the pool's rear rim,
spore motes drift in a slow ring (Spin), and a floating nursery heart blossoms
at the pool's centre (Glow).

Adversarial design/review notes:
- The old procedural tower (stacked hive + floating pods) read like a small
  Hearthroot and hid its pool; this rebuild makes the pool the luminous centre
  and the five ribbed cradles the unmistakable radial silhouette.
- Every surface is grounded on a terraced mossy mound (base skirt to -0.14) and
  every face carries an atlas cell or a clear Owner* team-colour/material zone.
- Tri budget is respected by using low-segment ribs/rings, faceted pods and
  selective outer foliage; the five cradles share profiles and vary in scale,
  canopy cell and pod count for organic rhythm without duplicating tris.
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


def _rib(mb, name, pts, radii, cells, parent, mat="BuildingPBR", verts=4, smooth=True):
    for i in range(len(pts) - 1):
        cell = cells if isinstance(cells, str) else cells[i % len(cells)]
        _between(mb, f"{name}_{i}", pts[i], pts[i + 1], radii[i], radii[i + 1], verts,
                 cell, parent=parent, mat=mat, cap=(i == len(pts) - 2), smooth=smooth)


def _leaf_blade_pts(length, rise=0.10, droop=0.12):
    return [(-0.04, 0.0), (length * 0.42, rise * 0.58), (length, rise),
            (length * 0.55, rise * 0.44 - droop), (length * 0.18, -droop * 0.45)]


def _spore_ring(mb, parent, z, radius, count, materials, phase=0.0):
    for i in range(count):
        a = phase + i * math.tau / count
        rr = radius * (0.84 + 0.16 * math.sin(i * 2.3 + 0.7))
        px, py = rr * math.cos(a), rr * math.sin(a)
        pz = z + 0.11 * math.sin(i * 1.7 + 0.4)
        mb.add_octa(f"PollenOrb{i}", 0.052 if i % 2 == 0 else 0.040, materials[i % len(materials)],
                    parent=parent, location=(px, py, pz), rotation=(0.0, 0.0, a),
                    scale_xyz=(0.85, 0.85, 1.35))
        if i % 3 == 0:
            pts = [(-0.08, 0.0), (0.05, 0.045), (0.15, 0.0), (0.05, -0.038)]
            mb.add_prism(f"PollenLeaf{i}", pts, 0.028, "BuildingPBR", cell="leaf_light",
                         parent=parent, location=(px * 0.94, py * 0.94, pz + 0.05),
                         rotation=(0.45, 0.30, a))


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BuildingPBR", "atlas.png", atlas="default", roughness=0.76, metallic=0.02)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.62)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.58)
    mb.add_solid_material("GlowMint", "#6ff0b4", roughness=0.30,
                          emission_color="#6ff0b4", emission_strength=1.25)
    mb.add_solid_material("GlowGold", "#ffd27a", roughness=0.32,
                          emission_color="#ffd27a", emission_strength=1.10)

    root = mb.make_empty("Root")

    # ======================================================== terraced mossy mound
    mb.add_cylinder("FoundationSkirt", 12, 1.36, 1.22, 0.28, "BuildingPBR", cell="soil",
                    parent=root, location=(0.0, 0.0, 0.0))
    mb.add_cylinder("FoundationMoss", 12, 1.25, 1.11, 0.16, "BuildingPBR", cell="moss_ground",
                    parent=root, location=(0.0, 0.0, 0.12))
    mb.add_cylinder("FoundationLush", 10, 1.04, 0.95, 0.065, "BuildingPBR", cell="moss_lush",
                    parent=root, location=(0.0, 0.0, 0.175))
    mb.add_cylinder("FoundationRootBand", 12, 1.285, 1.27, 0.035, "BuildingPBR", cell="root_red",
                    parent=root, location=(0.0, 0.0, 0.105), smooth=True)

    # Four gripping root toes with mossy tips (kept low and clear of the porch).
    root_toes = ((28.0, 1.56), (66.0, 1.50), (136.0, 1.58), (210.0, 1.52))
    for i, (ang, end_r) in enumerate(root_toes):
        a = math.radians(ang)
        p0 = (1.06 * math.cos(a), 1.06 * math.sin(a), 0.22)
        pm = (1.34 * math.cos(a + 0.07), 1.34 * math.sin(a + 0.07), 0.12)
        p1 = (end_r * math.cos(a + 0.05), end_r * math.sin(a + 0.05), 0.035)
        c0, c1 = ("root_red", "bark_mid") if i % 2 == 0 else ("bark_mid", "root_red")
        _between(mb, f"RootToeA{i}", p0, pm, 0.115, 0.085, 4, c0, parent=root,
                 cap=False, smooth=True)
        _between(mb, f"RootToeB{i}", pm, p1, 0.085, 0.030, 4, c1, parent=root, smooth=True)
        mb.add_octa(f"RootMoss{i}", 0.13, "BuildingPBR", cell="moss_lush" if i % 2 == 0 else "moss_ground",
                    parent=root, location=(pm[0] * 0.96, pm[1] * 0.96, 0.145),
                    rotation=(0.0, 0.0, a), scale_xyz=(1.25, 1.0, 0.50))

    # ============================================================ nursery pool
    mb.add_cylinder("PoolRim", 12, 0.86, 0.81, 0.085, "BuildingPBR", cell="pool_rim",
                    parent=root, location=(0.0, 0.0, 0.255), cap=False, smooth=True)
    mb.add_cylinder("PoolWater", 12, 0.78, 0.78, 0.035, "BuildingPBR", cell="pool_water",
                    parent=root, location=(0.0, 0.0, 0.225))
    mb.add_cylinder("PoolGlow", 10, 0.61, 0.59, 0.026, "BuildingPBR", cell="pool_glow",
                    parent=root, location=(0.0, 0.0, 0.244))
    mb.add_cylinder("PoolGlowRing", 12, 0.505, 0.495, 0.018, "GlowMint", parent=root,
                    location=(0.0, 0.0, 0.262), cap=False, smooth=True)

    # Rim stones / coral chunks, leaving the front entrance clear.
    rim_specs = ((-34.0, "stone_moss"), (8.0, "coral_pore"), (54.0, "bone_shell"),
                 (102.0, "stone_moss"), (150.0, "coral_pore"), (216.0, "pool_rim"))
    for i, (ang, cell) in enumerate(rim_specs):
        px, py, _ = radial(ang, 0.83, 0.275)
        mb.add_octa(f"RimStone{i}", 0.125, "BuildingPBR", cell=cell, parent=root,
                    location=(px, py, 0.275), rotation=(0.0, 0.0, math.radians(ang + 30)),
                    scale_xyz=(1.25, 0.88, 0.62))

    # Floating lily pads and two tiny glowing nursery buds inside the pool.
    lily_specs = ((0.47, -0.34, 0.265, 0.13, 0.35), (-0.44, -0.30, 0.267, 0.115, 1.2),
                  (-0.34, 0.42, 0.266, 0.125, 2.0), (0.38, 0.38, 0.265, 0.105, 0.8))
    for i, (lx, ly, lz, lr, rot) in enumerate(lily_specs):
        mb.add_octa(f"LilyPad{i}", lr, "BuildingPBR", cell="lily_pad", parent=root,
                    location=(lx, ly, lz), rotation=(0.0, 0.0, rot), scale_xyz=(1.25, 1.05, 0.10))
        if i in (1, 3):
            mb.add_octa(f"LilyBud{i}", 0.060, "BuildingPBR", cell="blossom_coral" if i == 3 else "blossom_cream",
                        parent=root, location=(lx + 0.03, ly - 0.02, lz + 0.060),
                        scale_xyz=(1.0, 1.0, 0.75))
            mb.add_octa(f"LilyBudGlow{i}", 0.034, "GlowGold", parent=root,
                        location=(lx + 0.03, ly - 0.02, lz + 0.095), scale_xyz=(0.85, 0.85, 1.15))

    # ======================================================= cradle amphitheater
    # Five cradles evenly spaced around the back/sides, leaving a 72-degree front
    # opening at -90 degrees for the porch steps and gateway.
    cradle_angles = (-54.0, 18.0, 90.0, 162.0, 234.0)
    cradle_scales = (0.84, 0.92, 0.99, 0.92, 0.84)
    leaf_cells = ("leaf_mid", "leaf_teal", "leaf_mid", "leaf_teal", "leaf_mid")
    for i, (ang, s) in enumerate(zip(cradle_angles, cradle_scales)):
        cradle = mb.make_empty(f"Cradle{i}", parent=root)
        cradle.rotation_euler = (0.0, 0.0, math.radians(ang))
        cradle.scale = (s, s, s)

        # Lower cradle bowl: a thick pale bone-coral scooped seat.
        bowl_pts = [
            (0.70, 0.20), (0.70, 0.36), (0.88, 0.52),
            (1.12, 0.57), (1.33, 0.38), (1.16, 0.15),
        ]
        mb.add_prism(f"CradleBowl{i}", bowl_pts, 0.60, "BuildingPBR", cell="coral_warm", parent=cradle)
        # Team-coloured inner lip / trim band hugging the pool-facing bowl edge.
        lip_pts = [(0.68, 0.32), (0.73, 0.43), (0.88, 0.51), (1.00, 0.53),
                   (1.00, 0.46), (0.78, 0.35)]
        mb.add_prism(f"CradleLip{i}", lip_pts, 0.64, "OwnerSecondary", parent=cradle)
        # Tall ribbed back petal (pale bone-coral shell), leaning out then curling inward.
        back_pts = [
            (1.22, 0.18), (1.42, 0.42), (1.42, 0.86), (1.26, 1.22),
            (1.10, 1.47), (1.01, 1.30), (1.16, 0.66),
        ]
        mb.add_prism(f"CradleBack{i}", back_pts, 0.54, "BuildingPBR", cell="bone_shell", parent=cradle)

        # Curved root/coral ribs climbing the back of each cradle.
        _rib(mb, f"SpineRib{i}",
             [(1.25, 0.0, 0.20), (1.41, 0.0, 0.58), (1.41, 0.0, 1.02), (1.12, 0.0, 1.46)],
             [0.085, 0.070, 0.052, 0.026], "root_red", cradle)
        mb.add_octa(f"SpineBead{i}", 0.062, "BuildingPBR", cell="gold_resin", parent=cradle,
                    location=(1.12, 0.0, 1.46), scale_xyz=(0.85, 0.85, 1.25))
        for side, tag in ((1.0, "L"), (-1.0, "R")):
            _rib(mb, f"SideRib{tag}{i}",
                 [(1.22, side * 0.255, 0.20), (1.39, side * 0.27, 0.76), (1.07, side * 0.20, 1.39)],
                 [0.070, 0.052, 0.022], ("coral_warm", "bark_mid"), cradle)

        # Leaf-textured hood sweeping outward, then a pointed team-coloured leaf-silk canopy.
        leaf_profile = [(1.06, 0.98), (1.34, 1.11), (1.62, 1.04),
                        (1.80, 0.84), (1.50, 0.88), (1.12, 0.94)]
        mb.add_prism(f"LeafHood{i}", leaf_profile, 0.56, "BuildingPBR", cell=leaf_cells[i], parent=cradle)
        silk_profile = [(1.05, 1.10), (1.24, 1.24), (1.46, 1.22), (1.62, 1.13),
                        (1.74, 0.95), (1.48, 0.99), (1.10, 1.04)]
        mb.add_prism(f"OwnerCanopy{i}", silk_profile, 0.44, "OwnerPrimary", parent=cradle)
        mb.add_octa(f"CanopySeal{i}", 0.105, "OwnerAccent", parent=cradle,
                    location=(1.37, 0.0, 1.225), scale_xyz=(0.95, 0.65, 1.10))

        # Incubation pod: a warm glowing sac nestled in the cradle seat.
        pod_glow_mat = "GlowMint" if i % 2 == 0 else "GlowGold"
        pod_x, pod_z, pod_r = 0.94, 0.65, 0.265
        mb.add_icosphere(f"PodBody{i}", 1, pod_r, "BuildingPBR", cell="pod_membrane",
                         parent=cradle, location=(pod_x, 0.0, pod_z), scale=(0.86, 0.86, 1.26),
                         smooth=True)
        # Top crown / opening with a bright inner glow visible from the RTS camera.
        mb.add_cylinder(f"PodCrown{i}", 6, 0.135, 0.082, 0.115, "BuildingPBR", cell="pod_shell",
                        parent=cradle, location=(pod_x, 0.0, pod_z + 0.325), cap=False, smooth=True)
        mb.add_cylinder(f"PodCrownRim{i}", 8, 0.112, 0.108, 0.032, "OwnerAccent", parent=cradle,
                        location=(pod_x, 0.0, pod_z + 0.382), cap=False, smooth=True)
        mb.add_octa(f"PodGlowTop{i}", 0.080, pod_glow_mat, parent=cradle,
                    location=(pod_x, 0.0, pod_z + 0.415), scale_xyz=(0.95, 0.95, 1.10))
        # Harness ring around the sac + inner-facing glowing membrane window.
        mb.add_cylinder(f"PodHarness{i}", 8, 0.238, 0.232, 0.045, "OwnerAccent", parent=cradle,
                        location=(pod_x, 0.0, pod_z + 0.015), cap=False, smooth=True)
        mb.add_octa(f"PodWindow{i}", 0.095, pod_glow_mat, parent=cradle,
                    location=(pod_x - 0.19, 0.0, pod_z + 0.02), scale_xyz=(0.48, 0.95, 1.45))

        # One smaller incubation bud tucked beside the main sac on alternating cradles.
        if i in (0, 2, 4):
            side = 1.0 if i != 4 else -1.0
            bx, by, bz, br = 1.00, side * 0.225, 0.455, 0.135
            mb.add_icosphere(f"BudBody{i}", 1, br, "BuildingPBR", cell="egg_shell", parent=cradle,
                             location=(bx, by, bz), scale=(0.88, 0.88, 1.24), smooth=True)
            mb.add_octa(f"BudGlow{i}", 0.045, pod_glow_mat, parent=cradle,
                        location=(bx, by, bz + br * 1.10), scale_xyz=(0.85, 0.85, 1.20))

    # =============================================== rear bower arch (back cradle)
    # Slender root-and-bone ribs arc from the back cradle toward the pool, giving
    # the low amphitheater a memorable crown and two hanging glow sacs.
    back = mb.nodes["Cradle2"]
    for side, tag in ((1.0, "L"), (-1.0, "R")):
        _rib(mb, f"BowerRib{tag}",
             [(1.24, side * 0.22, 0.86), (1.27, side * 0.23, 1.48), (1.02, side * 0.21, 1.82),
              (0.68, side * 0.18, 1.95), (0.43, side * 0.13, 1.90)],
             [0.070, 0.058, 0.048, 0.036, 0.022], ("bone_rib", "bark_mid"), back)
        mb.add_octa(f"BowerTip{tag}", 0.055, "BuildingPBR", cell="gold_resin", parent=back,
                    location=(0.43, side * 0.13, 1.90), scale_xyz=(0.85, 0.85, 1.25))
        _between(mb, f"BowerCurl{tag}", (0.86, side * 0.20, 1.86), (0.74, side * 0.33, 2.00),
                 0.025, 0.012, 4, "bark_light", parent=back, smooth=True)
        mb.add_octa(f"BowerCurlGlow{tag}", 0.036, "GlowMint" if side > 0 else "GlowGold", parent=back,
                    location=(0.74, side * 0.33, 2.00), scale_xyz=(0.80, 0.80, 1.30))
        # Hanging lantern sac suspended beneath the bower arch.
        hang = (0.86, side * 0.19, 1.62)
        _between(mb, f"HangVine{tag}", (0.90, side * 0.20, 1.80), hang, 0.016, 0.012, 4,
                 "leaf_vein", parent=back, cap=False, smooth=True)
        mb.add_icosphere(f"HangSac{tag}", 1, 0.092, "BuildingPBR", cell="pod_shell", parent=back,
                         location=(hang[0], hang[1], hang[2] - 0.07), scale=(0.86, 0.86, 1.18),
                         smooth=True)
        mb.add_octa(f"HangGlow{tag}", 0.048, "GlowGold" if side > 0 else "GlowMint", parent=back,
                    location=(hang[0], hang[1], hang[2] - 0.155), scale_xyz=(0.85, 0.85, 1.25))

    # ====================================================== front porch / gateway
    step_specs = ((0.88, 0.30, 0.12, -0.98, 0.145), (1.00, 0.29, 0.12, -1.235, 0.085),
                  (1.14, 0.27, 0.11, -1.465, 0.028))
    for i, (w, d, h, y, z) in enumerate(step_specs):
        mb.add_box(f"PorchStep{i}", (w, d, h), "BuildingPBR", cell="stone_moss", parent=root,
                   location=(0.0, y, z))
        if i < 2:
            mb.add_box(f"StepGlowInlay{i}", (0.34, 0.026, 0.022), "GlowMint", parent=root,
                       location=(0.0, y - 0.02, z + h * 0.5 + 0.012))
    # Low curved root cheek walls flanking the steps.
    for side, tag in ((1.0, "L"), (-1.0, "R")):
        _rib(mb, f"StepCheek{tag}",
             [(side * 0.62, -0.78, 0.20), (side * 0.72, -1.02, 0.14), (side * 0.78, -1.28, 0.07),
              (side * 0.84, -1.48, 0.03)],
             [0.095, 0.082, 0.064, 0.032], ("root_red", "bark_mid"), root)
        mb.add_octa(f"StepMoss{tag}", 0.16, "BuildingPBR", cell="moss_lush", parent=root,
                    location=(side * 0.75, -1.12, 0.15), scale_xyz=(1.15, 1.35, 0.42))

    # Curved tusk-like bone gateway horns arching over the porch.
    for side, tag in ((1.0, "L"), (-1.0, "R")):
        _rib(mb, f"GateHorn{tag}",
             [(side * 0.70, -0.63, 0.20), (side * 0.84, -0.78, 0.54), (side * 0.78, -0.88, 0.88),
              (side * 0.61, -0.89, 1.08), (side * 0.43, -0.85, 1.17)],
             [0.105, 0.095, 0.075, 0.052, 0.024], ("bone_rib", "coral_warm", "bone_rib"), root)
        mb.add_octa(f"GateHornTip{tag}", 0.060, "OwnerAccent", parent=root,
                    location=(side * 0.43, -0.85, 1.17), scale_xyz=(0.85, 0.85, 1.30))
        # Hanging glow lantern under each horn.
        lx, ly, lz = side * 0.62, -0.92, 0.86
        _between(mb, f"GateLanternVine{tag}", (side * 0.67, -0.87, 1.04), (lx, ly, lz + 0.10),
                 0.014, 0.010, 4, "leaf_vein", parent=root, cap=False, smooth=True)
        mb.add_icosphere(f"GateLantern{tag}", 1, 0.070, "BuildingPBR", cell="egg_shell", parent=root,
                         location=(lx, ly, lz), scale=(0.88, 0.88, 1.25), smooth=True)
        mb.add_octa(f"GateLanternGlow{tag}", 0.042, "GlowGold" if side > 0 else "GlowMint", parent=root,
                    location=(lx, ly, lz - 0.10), scale_xyz=(0.82, 0.82, 1.25))

    # ============================================================ team banners
    banner = mb.make_empty("Banner", parent=root, location=(0.0, 0.0, 0.0))
    banner_pts = [(-0.125, 0.29), (0.125, 0.29), (0.150, 0.085),
                  (0.100, -0.175), (0.0, -0.37), (-0.100, -0.175), (-0.150, 0.085)]
    banner_border = [(x * 1.14, z * 1.08 + (0.006 if z > 0 else -0.006)) for x, z in banner_pts]
    # Entrance banners hang just inside the gateway horns, moved outboard so the
    # luminous nursery pool stays readable through the front opening.
    entrance_banners = ((-0.84, -0.79, 0.58), (0.84, -0.79, 0.58))
    for i, (bx, by, bz) in enumerate(entrance_banners):
        mb.add_prism(f"PorchBannerTrim{i}", banner_border, 0.018, "OwnerSecondary", parent=banner,
                     location=(bx * 0.992, by - 0.012, bz))
        mb.add_prism(f"PorchBanner{i}", banner_pts, 0.024, "OwnerPrimary", parent=banner,
                     location=(bx, by, bz))
        mb.add_octa(f"PorchBannerSealBase{i}", 0.058, "BuildingPBR", cell="gold_resin", parent=banner,
                    location=(bx, by - 0.022, bz + 0.045), scale_xyz=(0.95, 0.32, 1.10))
        mb.add_octa(f"PorchBannerSeal{i}", 0.040, "OwnerAccent", parent=banner,
                    location=(bx, by - 0.034, bz + 0.045), scale_xyz=(0.95, 0.30, 1.10))
        mb.add_octa(f"PorchBannerBead{i}", 0.028, "BuildingPBR", cell="gold_resin", parent=banner,
                    location=(bx, by, bz - 0.42), scale_xyz=(0.80, 0.80, 1.25))

    # =========================================================== pool-side details
    # Glowing mushrooms and ferns around the outer base.
    mush_specs = ((-0.92, -0.92, 0.16, 0.12), (0.94, -0.88, 0.16, 0.115),
                  (-1.13, 0.42, 0.14, 0.125), (1.10, 0.52, 0.14, 0.12))
    for i, (mx, my, mz, mr) in enumerate(mush_specs):
        mb.add_cylinder(f"MushStem{i}", 4, 0.035, 0.026, 0.20, "BuildingPBR", cell="bone_rib",
                        parent=root, location=(mx, my, mz + 0.10), cap=False, smooth=True)
        mb.add_octa(f"MushCap{i}", mr, "BuildingPBR", cell="mushroom_cap", parent=root,
                    location=(mx, my, mz + 0.21), scale_xyz=(1.25, 1.25, 0.65))

    for i, ang in enumerate((40.0, 125.0, 196.0, 318.0)):
        a = math.radians(ang)
        r0 = 1.06 + 0.10 * (i % 2)
        z0 = 0.225 if i % 2 == 0 else 0.235
        pts = _leaf_blade_pts(0.46 + 0.07 * ((i + 1) % 3), rise=0.11, droop=0.12)
        mb.add_prism(f"Fern{i}", pts, 0.055, "BuildingPBR",
                     cell=("leaf_mid", "fern_green", "leaf_light")[i % 3],
                     parent=root, location=(r0 * math.cos(a), r0 * math.sin(a), z0),
                     rotation=(0.0, 0.0, a))

    for i, (ang, rr, zz, cell) in enumerate(((64.0, 1.17, 0.30, "blossom_coral"),
                                              (-72.0, 1.12, 0.28, "blossom_cream"))):
        px, py, _ = radial(ang, rr, zz)
        mb.add_octa(f"Blossom{i}", 0.12, "BuildingPBR", cell=cell, parent=root,
                    location=(px, py, zz), rotation=(0.2, 0.15, math.radians(ang)),
                    scale_xyz=(1.05, 1.05, 0.58))
        mb.add_octa(f"BlossomGlow{i}", 0.035, "GlowGold" if i % 2 == 0 else "GlowMint", parent=root,
                    location=(px, py, zz + 0.06), scale_xyz=(0.80, 0.80, 1.20))

    # =================================================== nursery heart (Glow) & spores
    glow = mb.make_empty("Glow", parent=root, location=(0.0, 0.0, 0.52))
    mb.add_icosphere("NurseryHeart", 1, 0.155, "GlowMint", parent=glow,
                     location=(0.0, 0.0, 0.08), scale=(0.88, 0.88, 1.30), smooth=True)
    mb.add_cylinder("NurseryHeartRing", 10, 0.205, 0.198, 0.040, "OwnerAccent", parent=glow,
                    location=(0.0, 0.0, 0.08), cap=False, smooth=True)
    for i in range(4):
        a = i * math.pi * 0.5 + 0.4
        px, py = 0.195 * math.cos(a), 0.195 * math.sin(a)
        mb.add_octa(f"HeartPetal{i}", 0.075, "OwnerAccent", parent=glow,
                    location=(px, py, 0.015), rotation=(0.0, 0.0, a),
                    scale_xyz=(1.15, 0.46, 0.85))
    mb.add_octa("NurseryHeartCrown", 0.075, "GlowGold", parent=glow,
                location=(0.0, 0.0, 0.275), scale_xyz=(0.85, 0.85, 1.25))
    spin = mb.make_empty("Spin", parent=root, location=(0.0, 0.0, 1.32))
    _spore_ring(mb, spin, 0.0, 0.88, 7, ("GlowMint", "GlowGold"), phase=0.2)

    # ================================================================== clips
    def z_spin(turns, steps, start_frame, end_frame):
        keys = []
        for i in range(steps + 1):
            frame = round(start_frame + (end_frame - start_frame) * i / steps)
            keys.append((frame, (0.0, 0.0, turns * math.tau * i / steps)))
        return keys

    mb.add_clip("idle", {
        "Spin": {"rotation_euler": z_spin(1.0, 8, 1, 48)},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.13, 1.13, 1.13)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (16, (0.022, 0, 0.018)),
                                      (34, (-0.018, 0, -0.014)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Spin": {"rotation_euler": z_spin(1.0, 6, 1, 36)},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.06, 1.06, 1.06)), (24, (0.98, 0.98, 0.98)),
                            (36, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (12, (0.08, 0, 0.035)),
                                      (24, (-0.06, 0, -0.028)), (36, (0, 0, 0))]},
    })
    mb.add_clip("attack", {
        "Spin": {"rotation_euler": z_spin(2.0, 6, 1, 24)},
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.40, 1.40, 1.40)), (12, (1.20, 1.20, 1.20)),
                           (24, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (6, (0.05, 0, 0.04)),
                                      (12, (-0.04, 0, -0.03)), (24, (0, 0, 0))]},
    })
    mb.add_clip("cast", {
        "Spin": {"rotation_euler": z_spin(2.0, 8, 1, 36)},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.42, 1.42, 1.42)), (24, (1.28, 1.28, 1.28)),
                            (36, (1, 1, 1))]},
        "Root": {"location": [(1, (0, 0, 0)), (18, (0, 0, 0.045)), (36, (0, 0, 0))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (18, (-0.08, 0, 0.04)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Root": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.035, 0, 0.025)), (30, (0.08, 0, 0.045))],
                 "location": [(1, (0, 0, 0)), (30, (0, 0, -0.055))]},
        "Glow": {"scale": [(1, (1.1, 1.1, 1.1)), (14, (0.95, 0.95, 0.95)), (30, (0.20, 0.20, 0.20))]},
        "Spin": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.0, 0.0, 0.28))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.32, 0, 0.12))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.08, 0.92),
        "preview_ortho_scale": 3.85,
        "preview_ground_z": -0.15,
        "preview_resolution": 512,
        "preview_samples": 24,
        "preview_views": [
            ("front", 0.0, 12.0),
            ("three_quarter", 35.0, 28.0),
            ("rts_iso", 35.0, 52.0),
            ("back", 180.0, 20.0),
        ],
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
