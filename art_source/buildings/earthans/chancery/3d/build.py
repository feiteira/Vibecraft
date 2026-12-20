#!/usr/bin/env python3
"""Builds the Blender-authored earthans.chancery model (building, <=3000 tris).

A two-tier octagonal field-court pagoda on a stepped stone-and-jade foundation:
swept vermilion roofs with upturned corners, warm paper-lantern windows, four
stone lantern pagodas, a gilded Edict Mast carrying the wavy Great Edict Banner
with Mountain/River/Hearth silk streamers, and rotating Edict wind-vane rings.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

import bmesh
from mathutils import Vector

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import blender_common as bc  # noqa: E402

OCT_ROT = (0.0, 0.0, math.radians(22.5))


def radial(angle_deg: float, radius: float, z: float = 0.0):
    ang = math.radians(angle_deg)
    return (radius * math.cos(ang), radius * math.sin(ang), z)


def add_box_between(mb, name, p0, p1, width, thickness, material, cell=None, parent=None):
    v0 = Vector(p0)
    v1 = Vector(p1)
    delta = v1 - v0
    length = delta.length
    if length <= 1e-6:
        return None
    mid = (v0 + v1) * 0.5
    bm = bc.bm_box((width, thickness, length))
    rot = delta.normalized().to_track_quat("Z", "Y").to_euler()
    return mb.add_mesh(name, bm, material, cell=cell, parent=parent, location=tuple(mid),
                       rotation=(rot.x, rot.y, rot.z))


def add_cylinder_between(mb, name, p0, p1, r0, r1, verts, material, cell=None, parent=None,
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
    return mb.add_mesh(name, bm, material, cell=cell, parent=parent, location=tuple(mid),
                       rotation=(rot.x, rot.y, rot.z), smooth=smooth)


def swept_roof(mb, name, rings, cell, parent=None, cap_top=True):
    """Octagonal concave pagoda roof with upturned corners.

    rings: list of (r_corner, z_corner, r_mid, z_mid), bottom to top.
    Corners sit at 22.5+45k degrees to match the rotated octagonal walls.
    """
    bm = bmesh.new()
    rows = []
    for r_c, z_c, r_m, z_m in rings:
        ring = []
        for k in range(8):
            ac = math.radians(22.5 + 45.0 * k)
            am = math.radians(45.0 + 45.0 * k)
            ring.append(bm.verts.new((r_c * math.cos(ac), r_c * math.sin(ac), z_c)))
            ring.append(bm.verts.new((r_m * math.cos(am), r_m * math.sin(am), z_m)))
        rows.append(ring)
    for i in range(len(rows) - 1):
        for j in range(16):
            jn = (j + 1) % 16
            bm.faces.new((rows[i][j], rows[i][jn], rows[i + 1][jn], rows[i + 1][j]))
    if cap_top:
        try:
            bm.faces.new(list(reversed(rows[-1])))
        except ValueError:
            pass
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    if bm.faces:
        f = bm.faces[0]
        c = f.calc_center_median()
        # Roof outer normals should point outward/up from the roof axis.
        if f.normal.dot(Vector((c.x, c.y, 0.35))) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return mb.add_mesh(name, bm, "BuildingPBR", cell=cell, parent=parent,
                       location=(0.0, 0.0, 0.0), smooth=False)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BuildingPBR", "atlas.png", atlas="default", roughness=0.70, metallic=0.04)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.62)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.62)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.58)
    mb.add_solid_material("LanternGlow", "#ffd48a", roughness=0.35,
                          emission_color="#ffb347", emission_strength=1.15)
    mb.add_solid_material("SealGlow", "#ffe59c", roughness=0.30,
                          emission_color="#ffe08a", emission_strength=1.20)

    root = mb.make_empty("Root")

    # ================================================= stepped octagonal plinth
    mb.add_cylinder("FoundationBase", 8, 1.62, 1.56, 0.26, "BuildingPBR", cell="stone_dark",
                    parent=root, location=(0, 0, 0.0), rotation=OCT_ROT)
    mb.add_cylinder("FoundationMid", 8, 1.46, 1.40, 0.16, "BuildingPBR", cell="foundation",
                    parent=root, location=(0, 0, 0.21), rotation=OCT_ROT)
    mb.add_cylinder("FoundationTop", 8, 1.28, 1.24, 0.12, "BuildingPBR", cell="stone",
                    parent=root, location=(0, 0, 0.35), rotation=OCT_ROT)
    mb.add_cylinder("FoundationGoldBand", 8, 1.505, 1.505, 0.036, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 0.155), rotation=OCT_ROT)
    mb.add_cylinder("FoundationJadeBand", 8, 1.345, 1.345, 0.034, "BuildingPBR", cell="jade_inlay",
                    parent=root, location=(0, 0, 0.318), rotation=OCT_ROT)
    # Front staircase with stone cheek walls and jade caps.
    mb.add_box("StepUpper", (0.92, 0.26, 0.14), "BuildingPBR", cell="stone",
               parent=root, location=(0, -1.30, 0.34))
    mb.add_box("StepMid", (1.04, 0.26, 0.14), "BuildingPBR", cell="foundation",
               parent=root, location=(0, -1.54, 0.20))
    mb.add_box("StepLow", (1.16, 0.26, 0.14), "BuildingPBR", cell="stone_dark",
               parent=root, location=(0, -1.78, 0.06))
    mb.add_box("StepJadeTrim", (0.84, 0.07, 0.032), "BuildingPBR", cell="jade_inlay",
               parent=root, location=(0, -1.18, 0.425))
    for sign, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_box(f"StepCheek{tag}", (0.11, 0.78, 0.20), "BuildingPBR", cell="stone_dark",
                   parent=root, location=(0.575 * sign, -1.50, 0.16))
        mb.add_box(f"StepCheekCap{tag}", (0.14, 0.82, 0.045), "BuildingPBR", cell="jade_inlay",
                   parent=root, location=(0.575 * sign, -1.50, 0.282))

    # ==================================================== lower court hall
    mb.add_cylinder("LowerHall", 8, 1.01, 0.97, 0.84, "BuildingPBR", cell="plaster",
                    parent=root, location=(0, 0, 0.83), rotation=OCT_ROT)
    mb.add_cylinder("LowerBaseBand", 8, 1.03, 1.03, 0.07, "BuildingPBR", cell="pillar_red",
                    parent=root, location=(0, 0, 0.465), rotation=OCT_ROT)
    mb.add_cylinder("LowerTopBeam", 8, 1.05, 1.05, 0.09, "BuildingPBR", cell="pillar_red",
                    parent=root, location=(0, 0, 1.20), rotation=OCT_ROT)
    mb.add_cylinder("LowerTopGold", 8, 1.065, 1.065, 0.036, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 1.255), rotation=OCT_ROT)
    # Eight vermilion corner pillars with golden capitals.
    for k in range(8):
        ang = 22.5 + k * 45.0
        pos = radial(ang, 0.99, 0.83)
        mb.add_cylinder(f"LowerPillar{k}", 6, 0.078, 0.070, 0.80, "BuildingPBR", cell="pillar_red",
                        parent=root, location=pos)
        mb.add_octa(f"LowerCap{k}", 0.088, "BuildingPBR", cell="gold", parent=root,
                    location=(pos[0], pos[1], 1.232), scale_xyz=(1.0, 1.0, 0.55))
    # Warm paper-lantern windows on the four diagonal faces.
    for idx, ang in enumerate((45.0, 135.0, 225.0, 315.0)):
        pos = radial(ang, 0.955, 0.86)
        rot = (0.0, 0.0, math.radians(ang - 90.0))
        mb.add_box(f"LowerWindow{idx}", (0.34, 0.06, 0.44), "LanternGlow",
                   parent=root, location=pos, rotation=rot)
        mb.add_box(f"LowerWindowHead{idx}", (0.41, 0.085, 0.055), "BuildingPBR", cell="gold",
                   parent=root, location=(pos[0], pos[1], 1.108), rotation=rot)
        mb.add_box(f"LowerWindowMullion{idx}", (0.030, 0.072, 0.44), "BuildingPBR",
                   cell="pillar_red", parent=root, location=pos, rotation=rot)
    # Side seals on the left/right cardinal faces.
    for idx, ang in enumerate((0.0, 180.0)):
        pos = radial(ang, 0.985, 0.93)
        mb.add_octa(f"SideSealBase{idx}", 0.105, "BuildingPBR", cell="banner_gold", parent=root,
                    location=pos, rotation=(0, 0, math.radians(ang - 90)), scale_xyz=(1.0, 0.28, 1.1))
        mb.add_octa(f"SideSeal{idx}", 0.072, "OwnerAccent", parent=root,
                    location=(pos[0] * 1.025, pos[1] * 1.025, 0.93),
                    rotation=(0, 0, math.radians(ang - 90)), scale_xyz=(1.0, 0.24, 1.1))

    # Front portal: twin lacquered doors, gold frame, fanlight and seal.
    for sign, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_box(f"DoorLeaf{tag}", (0.235, 0.072, 0.64), "BuildingPBR", cell="wood_door",
                   parent=root, location=(0.122 * sign, -0.986, 0.77))
        mb.add_box(f"DoorPost{tag}", (0.085, 0.13, 0.76), "BuildingPBR", cell="gold",
                   parent=root, location=(0.328 * sign, -0.995, 0.80))
    mb.add_box("DoorSeam", (0.026, 0.082, 0.64), "BuildingPBR", cell="gold", parent=root,
               location=(0, -1.026, 0.77))
    mb.add_box("DoorLintel", (0.78, 0.14, 0.115), "BuildingPBR", cell="gold",
               parent=root, location=(0, -0.998, 1.165))
    mb.add_box("DoorThreshold", (0.84, 0.18, 0.06), "BuildingPBR", cell="jade_inlay",
               parent=root, location=(0, -1.035, 0.452))
    mb.add_octa("DoorSealBase", 0.125, "BuildingPBR", cell="banner_gold", parent=root,
                location=(0, -1.048, 0.84), scale_xyz=(1.0, 0.28, 1.05))
    mb.add_octa("DoorSeal", 0.090, "OwnerAccent", parent=root,
                location=(0, -1.066, 0.84), scale_xyz=(1.0, 0.24, 1.05))
    # Glowing fanlight under a small gilded gable above the lintel.
    mb.add_prism("DoorGable", [(-0.40, 0.0), (0.0, 0.20), (0.40, 0.0), (0.0, -0.03)],
                 0.064, "BuildingPBR", cell="roof_ridge", parent=root,
                 location=(0, -1.022, 1.225))
    mb.add_octa("DoorGableSeal", 0.052, "OwnerAccent", parent=root,
                location=(0, -1.064, 1.275), scale_xyz=(1.15, 0.28, 0.90))

    # ================================================ lower swept roof
    swept_roof(mb, "LowerRoof", [
        (1.68, 1.250, 1.54, 1.145),
        (1.39, 1.350, 1.285, 1.295),
        (0.955, 1.510, 0.882, 1.478),
        (0.625, 1.630, 0.578, 1.618),
    ], "vermilion_roof", parent=root)
    mb.add_cylinder("LowerEaveUnderside", 8, 1.49, 1.47, 0.06, "BuildingPBR", cell="roof_eave",
                    parent=root, location=(0, 0, 1.165), rotation=OCT_ROT)
    mb.add_cylinder("LowerEavePrimary", 8, 1.585, 1.570, 0.060, "OwnerPrimary",
                    parent=root, location=(0, 0, 1.185), rotation=OCT_ROT)
    mb.add_cylinder("LowerEaveSecondary", 8, 1.605, 1.600, 0.022, "OwnerSecondary",
                    parent=root, location=(0, 0, 1.222), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        ac = math.radians(ang)
        # Upturned gilded eave horn at each roof corner.
        hx, hy, _ = radial(ang, 1.705, 1.275)
        mb.add_octa(f"LowerHorn{k}", 0.060, "BuildingPBR", cell="banner_gold", parent=root,
                    location=(hx, hy, 1.275), rotation=(0.0, 0.0, ac),
                    scale_xyz=(1.65, 0.72, 0.80))
        # Golden hip ridge running from the eave corner to the roof top.
        p0 = (1.68 * math.cos(ac), 1.68 * math.sin(ac), 1.268)
        p1 = (0.625 * math.cos(ac), 0.625 * math.sin(ac), 1.642)
        add_box_between(mb, f"LowerHipRidge{k}", p0, p1, 0.040, 0.032, "BuildingPBR",
                        cell="gold", parent=root)
        # Small hanging amber lantern under each eave corner.
        lx, ly, _ = radial(ang, 1.42, 1.095)
        mb.add_octa(f"EaveLantern{k}", 0.040, "LanternGlow", parent=root,
                    location=(lx, ly, 1.075), scale_xyz=(0.85, 0.85, 1.35))

    # ==================================================== second-tier drum
    mb.add_cylinder("SecondDrum", 8, 0.72, 0.68, 0.44, "BuildingPBR", cell="plaster",
                    parent=root, location=(0, 0, 1.85), rotation=OCT_ROT)
    mb.add_cylinder("SecondBaseBand", 8, 0.75, 0.75, 0.055, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 1.655), rotation=OCT_ROT)
    mb.add_cylinder("SecondTopBeam", 8, 0.735, 0.735, 0.065, "BuildingPBR", cell="pillar_red",
                    parent=root, location=(0, 0, 2.008), rotation=OCT_ROT)
    mb.add_cylinder("SecondTopGold", 8, 0.755, 0.755, 0.032, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 2.055), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        px, py, _ = radial(ang, 0.695, 1.85)
        mb.add_box(f"SecondPost{k}", (0.062, 0.062, 0.38), "BuildingPBR", cell="pillar_red",
                   parent=root, location=(px, py, 1.85), rotation=(0, 0, math.radians(ang)))
    for idx, ang in enumerate((45.0, 135.0, 225.0, 315.0)):
        pos = radial(ang, 0.715, 1.855)
        rot = (0.0, 0.0, math.radians(ang - 90.0))
        mb.add_box(f"SecondWindow{idx}", (0.21, 0.055, 0.28), "LanternGlow",
                   parent=root, location=pos, rotation=rot)
        mb.add_box(f"SecondWindowHead{idx}", (0.27, 0.075, 0.042), "BuildingPBR", cell="gold",
                   parent=root, location=(pos[0], pos[1], 2.006), rotation=rot)
    mb.add_octa("SecondSealBase", 0.090, "BuildingPBR", cell="banner_gold", parent=root,
                location=(0, -0.738, 1.845), scale_xyz=(1.0, 0.28, 1.08))
    mb.add_octa("SecondSeal", 0.062, "OwnerAccent", parent=root,
                location=(0, -0.758, 1.845), scale_xyz=(1.0, 0.24, 1.08))

    # ================================================= upper swept roof
    swept_roof(mb, "UpperRoof", [
        (1.265, 2.100, 1.145, 1.992),
        (0.985, 2.200, 0.910, 2.155),
        (0.585, 2.380, 0.540, 2.348),
        (0.110, 2.565, 0.102, 2.556),
    ], "vermilion_roof", parent=root)
    mb.add_cylinder("UpperEaveUnderside", 8, 1.10, 1.085, 0.055, "BuildingPBR", cell="roof_eave",
                    parent=root, location=(0, 0, 2.012), rotation=OCT_ROT)
    mb.add_cylinder("UpperEavePrimary", 8, 1.170, 1.155, 0.055, "OwnerPrimary",
                    parent=root, location=(0, 0, 2.032), rotation=OCT_ROT)
    mb.add_cylinder("UpperEaveSecondary", 8, 1.190, 1.185, 0.020, "OwnerSecondary",
                    parent=root, location=(0, 0, 2.068), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        ac = math.radians(ang)
        hx, hy, _ = radial(ang, 1.285, 2.125)
        mb.add_octa(f"UpperHorn{k}", 0.052, "BuildingPBR", cell="banner_gold", parent=root,
                    location=(hx, hy, 2.125), rotation=(0.0, 0.0, ac),
                    scale_xyz=(1.65, 0.72, 0.80))
        p0 = (1.265 * math.cos(ac), 1.265 * math.sin(ac), 2.118)
        p1 = (0.110 * math.cos(ac), 0.110 * math.sin(ac), 2.576)
        add_box_between(mb, f"UpperHipRidge{k}", p0, p1, 0.034, 0.028, "BuildingPBR",
                        cell="gold", parent=root)
    mb.add_cylinder("RoofPeakCollar", 6, 0.095, 0.072, 0.075, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 2.575))
    mb.add_octa("RoofPeakLotus", 0.085, "BuildingPBR", cell="banner_gold", parent=root,
                location=(0, 0, 2.625), scale_xyz=(1.0, 1.0, 0.72))

    # ============================================ four stone lantern pagodas
    for idx, ang in enumerate((45.0, 135.0, 225.0, 315.0)):
        bx, by, _ = radial(ang, 1.39, 0.29)
        px, py, _ = radial(ang, 1.38, 0.0)
        mb.add_box(f"LanternPedestal{idx}", (0.27, 0.27, 0.30), "BuildingPBR", cell="stone_dark",
                   parent=root, location=(px, py, 0.44), rotation=(0, 0, math.radians(ang)))
        mb.add_box(f"LanternBand{idx}", (0.245, 0.245, 0.042), "BuildingPBR", cell="jade_inlay",
                   parent=root, location=(px, py, 0.607), rotation=(0, 0, math.radians(ang)))
        mb.add_box(f"LanternSill{idx}", (0.26, 0.26, 0.035), "BuildingPBR", cell="stone_dark",
                   parent=root, location=(px, py, 0.822), rotation=(0, 0, math.radians(ang)))
        mb.add_box(f"LanternGlow{idx}", (0.185, 0.185, 0.225), "LanternGlow",
                   parent=root, location=(px, py, 0.718), rotation=(0, 0, math.radians(ang)))
        # Four slim red frame posts around each lantern light.
        for ci, (ox, oy) in enumerate(((0.088, 0.088), (-0.088, 0.088), (0.088, -0.088), (-0.088, -0.088))):
            mb.add_box(f"LanternFrame{idx}_{ci}", (0.026, 0.026, 0.24), "BuildingPBR", cell="pillar_red",
                       parent=root, location=(px + ox, py + oy, 0.718))
        mb.add_cylinder(f"LanternCap{idx}", 4, 0.20, 0.026, 0.135, "BuildingPBR", cell="roof_eave",
                        parent=root, location=(px, py, 0.905), rotation=(0, 0, math.radians(45.0)))
        mb.add_octa(f"LanternFinial{idx}", 0.040, "BuildingPBR", cell="banner_gold", parent=root,
                    location=(px, py, 1.005), scale_xyz=(0.85, 0.85, 1.35))

    # ============================================ Edict Mast & Great Banner
    mb.add_cylinder("MastPole", 6, 0.036, 0.028, 0.74, "BuildingPBR", cell="gold",
                    parent=root, location=(0.0, 0.0, 2.975))
    mb.add_cylinder("MastBaseCollar", 6, 0.095, 0.060, 0.075, "BuildingPBR", cell="gold",
                    parent=root, location=(0.0, 0.0, 2.665))
    # Horizontal yardarm to +X carrying the streaming banner.
    add_cylinder_between(mb, "MastYardarm", (-0.10, 0.0, 3.17), (1.16, 0.0, 3.17), 0.024, 0.024, 6,
                         "BuildingPBR", cell="gold", parent=root)
    mb.add_octa("YardTipL", 0.040, "BuildingPBR", cell="banner_gold", parent=root,
                location=(-0.125, 0.0, 3.17), scale_xyz=(0.85, 0.85, 1.35))
    mb.add_octa("YardTipR", 0.052, "BuildingPBR", cell="banner_gold", parent=root,
                location=(1.185, 0.0, 3.17), scale_xyz=(0.85, 0.85, 1.35))
    # Mast spearhead and glowing edict orb.
    mb.add_cylinder("MastCrownCollar", 6, 0.060, 0.040, 0.055, "BuildingPBR", cell="gold",
                    parent=root, location=(0.0, 0.0, 3.345))
    mb.add_octa("MastSpear", 0.075, "BuildingPBR", cell="banner_gold", parent=root,
                location=(0.0, 0.0, 3.435), scale_xyz=(0.78, 0.78, 1.85))

    banner = mb.make_empty("Banner", parent=root, location=(0.0, -0.018, 3.15))
    banner_pts = [
        (0.045, 0.010), (0.260, 0.055), (0.500, 0.015), (0.760, 0.060), (1.040, 0.005),
        (1.070, -0.155), (1.120, -0.320), (0.985, -0.270), (0.880, -0.380),
        (0.765, -0.300), (0.650, -0.395), (0.535, -0.305), (0.420, -0.385),
        (0.305, -0.295), (0.185, -0.360), (0.045, -0.300),
    ]
    mb.add_prism("EdictBannerCloth", banner_pts, 0.028, "OwnerPrimary", parent=banner,
                 location=(0.0, 0.0, 0.0))
    mb.add_box("EdictBannerHead", (0.98, 0.034, 0.042), "BuildingPBR", cell="banner_gold",
               parent=banner, location=(0.525, -0.006, 0.012), rotation=(0.0, 0.045, 0.0))
    mb.add_box("EdictBannerHemA", (0.40, 0.030, 0.034), "BuildingPBR", cell="banner_gold",
               parent=banner, location=(0.295, -0.006, -0.322), rotation=(0.0, -0.10, 0.0))
    mb.add_box("EdictBannerHemB", (0.38, 0.030, 0.034), "BuildingPBR", cell="banner_gold",
               parent=banner, location=(0.985, -0.006, -0.300), rotation=(0.0, 0.14, 0.0))
    # Color-coded streamers: Mountain=jade, River=azure, Hearth=amber.
    mb.add_prism("StreamerJade", [(0.00, 0.02), (0.075, 0.02), (0.095, -0.180),
                                   (0.060, -0.270), (0.015, -0.200)],
                 0.018, "BuildingPBR", cell="silk_jade", parent=banner,
                 location=(0.925, 0.020, -0.305), rotation=(0.0, 0.10, 0.0))
    mb.add_prism("StreamerAzure", [(0.00, 0.02), (0.080, 0.02), (0.100, -0.165),
                                    (0.052, -0.245), (0.012, -0.175)],
                 0.018, "BuildingPBR", cell="silk_azure", parent=banner,
                 location=(1.005, -0.012, -0.300), rotation=(0.0, -0.08, 0.0))
    mb.add_prism("StreamerAmber", [(0.00, 0.016), (0.070, 0.016), (0.085, -0.145),
                                    (0.045, -0.225), (0.012, -0.165)],
                 0.018, "BuildingPBR", cell="silk_amber", parent=banner,
                 location=(0.840, 0.028, -0.300), rotation=(0.0, 0.06, 0.0))
    mb.add_octa("EdictSealBase", 0.145, "BuildingPBR", cell="banner_gold", parent=banner,
                location=(0.500, -0.036, -0.175), scale_xyz=(1.0, 0.26, 1.12))
    mb.add_octa("EdictSeal", 0.104, "OwnerAccent", parent=banner,
                location=(0.500, -0.052, -0.175), scale_xyz=(1.0, 0.24, 1.12))
    mb.add_octa("BannerTasselL", 0.028, "BuildingPBR", cell="banner_gold", parent=banner,
                location=(0.070, -0.010, -0.330), scale_xyz=(0.8, 0.8, 1.4))
    mb.add_octa("BannerTasselR", 0.028, "BuildingPBR", cell="banner_gold", parent=banner,
                location=(0.735, -0.010, -0.355), scale_xyz=(0.8, 0.8, 1.4))

    # ========================================= rotating wind-vane rings
    spin = mb.make_empty("Spin", parent=root, location=(0.0, 0.0, 2.925))
    mb.add_torus("SpinRing", 0.365, 0.022, 12, 3, "BuildingPBR", cell="gold", parent=spin)
    for idx, ang in enumerate((0.0, 90.0, 180.0, 270.0)):
        px, py, _ = radial(ang, 0.365, 0.0)
        mat = "OwnerAccent" if idx % 2 == 0 else "LanternGlow"
        mb.add_octa(f"SpinOrb{idx}", 0.055, mat, parent=spin, location=(px, py, 0.0),
                    scale_xyz=(0.88, 0.88, 1.35))
    spin_inner = mb.make_empty("SpinInner", parent=root, location=(0.0, 0.0, 3.000))
    mb.add_torus("SpinInnerRing", 0.185, 0.015, 8, 3, "BuildingPBR", cell="banner_gold",
                 parent=spin_inner)
    for idx, ang in enumerate((30.0, 150.0, 270.0)):
        px, py, _ = radial(ang, 0.185, 0.0)
        mb.add_octa(f"SpinInnerShard{idx}", 0.044, "OwnerAccent", parent=spin_inner,
                    location=(px, py, 0.0), scale_xyz=(0.85, 0.85, 1.35))

    glow = mb.make_empty("Glow", parent=root, location=(0.0, 0.0, 3.505))
    mb.add_octa("SealOrb", 0.070, "SealGlow", parent=glow, location=(0, 0, 0),
                scale_xyz=(1.0, 1.0, 1.25))
    mb.add_torus("SealHalo", 0.098, 0.012, 10, 3, "BuildingPBR", cell="banner_gold",
                 parent=glow, location=(0, 0, -0.02), rotation=(math.pi * 0.5, 0.0, 0.0))

    # ------------------------------------------------------------- clips
    def z_spin(turns, steps, start_frame, end_frame):
        keys = []
        for i in range(steps + 1):
            frame = round(start_frame + (end_frame - start_frame) * i / steps)
            keys.append((frame, (0.0, 0.0, turns * math.tau * i / steps)))
        return keys

    mb.add_clip("idle", {
        "Spin": {"rotation_euler": z_spin(1.0, 8, 1, 48)},
        "SpinInner": {"rotation_euler": z_spin(-1.5, 8, 1, 48)},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.16, 1.16, 1.16)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (16, (0.035, 0, 0.025)),
                                      (34, (-0.025, 0, -0.020)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (12, (0.11, 0, 0.05)),
                                      (24, (-0.08, 0, -0.04)), (36, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(1.0, 6, 1, 36)},
        "SpinInner": {"rotation_euler": z_spin(-1.5, 6, 1, 36)},
    })
    mb.add_clip("attack", {
        "Spin": {"rotation_euler": z_spin(2.0, 6, 1, 24)},
        "SpinInner": {"rotation_euler": z_spin(-3.0, 6, 1, 24)},
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.45, 1.45, 1.45)), (12, (1.22, 1.22, 1.22)),
                           (24, (1, 1, 1))]},
        "EdictSeal": {"scale": [(1, (1, 1, 1)), (6, (1.26, 1.26, 1.26)), (24, (1, 1, 1))]},
    })
    mb.add_clip("cast", {
        "Spin": {"rotation_euler": z_spin(2.0, 8, 1, 36)},
        "SpinInner": {"rotation_euler": z_spin(-3.0, 8, 1, 36)},
        "Glow": {"scale": [(1, (1, 1, 1)), (18, (1.5, 1.5, 1.5)), (36, (1, 1, 1))]},
        "Root": {"location": [(1, (0, 0, 0)), (18, (0, 0, 0.06)), (36, (0, 0, 0))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (18, (-0.12, 0, 0.05)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Root": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.05, 0, 0.03)), (30, (0.10, 0, 0.06))],
                 "location": [(1, (0, 0, 0)), (30, (0, 0, -0.06))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (30, (0.25, 0.25, 0.25))]},
        "Spin": {"rotation_euler": [(1, (0, 0, 0)), (30, (0, 0, 0.25))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.35, 0, 0.10))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.08, 1.72),
        "preview_ortho_scale": 4.25,
        "preview_ground_z": -0.15,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
