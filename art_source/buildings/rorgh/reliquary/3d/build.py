#!/usr/bin/env python3
"""Builds the Blender-authored rorgh.reliquary model (building, <=3000 tris).

A monumental domed white-porcelain circular sanctuary: stepped round plinth with
a gold-inlaid floor, ribbed porcelain dome with a huge smoked-obsidian oculus in
a golden bezel, four sweeping curved flying-buttress petals with gold-capped
spires, plum drapery and team-coloured hanging banners, gothic lancet windows,
and a floating golden harmonic astrolabe (Spin / SpinInner) beneath a crescent
and pearl crown (Glow).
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

WALL_ROT = (0.0, 0.0, math.radians(15.0))


def radial(angle_deg: float, radius: float, z: float = 0.0):
    a = math.radians(angle_deg)
    return (radius * math.cos(a), radius * math.sin(a), z)


def arch_pts(w, h, shoulder=0.66):
    hw = w * 0.5
    return [
        (-hw, 0.0), (-hw, h * shoulder), (-hw * 0.56, h * 0.88),
        (0.0, h), (hw * 0.56, h * 0.88), (hw, h * shoulder), (hw, 0.0),
    ]


def _between(mb, name, p0, p1, r0, r1, verts, cell=None, parent=None, mat="BuildingPBR",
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


def dome_lathe(mb, name, profile, segments, cell, parent=None):
    """Closed radial dome from a profile [(radius, z), ...] ending in the apex."""
    bm = bmesh.new()
    rows = []
    for r, z in profile:
        ring = []
        for k in range(segments):
            a = math.tau * k / segments
            ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        rows.append(ring)
    for i in range(len(rows) - 1):
        for k in range(segments):
            kn = (k + 1) % segments
            bm.faces.new((rows[i][k], rows[i][kn], rows[i + 1][kn], rows[i + 1][k]))
    # Top cap fan.
    if rows:
        try:
            bm.faces.new(list(reversed(rows[-1])))
        except ValueError:
            pass
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    if bm.faces:
        f = bm.faces[len(bm.faces) // 2]
        c = f.calc_center_median()
        if f.normal.dot(Vector((c.x, c.y, 0.45))) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return mb.add_mesh(name, bm, "BuildingPBR", cell=cell, parent=parent,
                       location=(0.0, 0.0, 0.0), smooth=True)


def dome_rib(mb, name, profile, angle_deg, half_width, cell, parent=None, radial_offset=0.012):
    """Narrow raised meridian band hugging the dome."""
    bm = bmesh.new()
    a0 = math.radians(angle_deg) - half_width
    a1 = math.radians(angle_deg) + half_width
    rows = []
    for r, z in profile:
        rr = r + radial_offset
        rows.append((bm.verts.new((rr * math.cos(a0), rr * math.sin(a0), z)),
                     bm.verts.new((rr * math.cos(a1), rr * math.sin(a1), z))))
    for i in range(len(rows) - 1):
        bm.faces.new((rows[i][0], rows[i][1], rows[i + 1][1], rows[i + 1][0]))
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    if bm.faces:
        f = bm.faces[len(bm.faces) // 2]
        c = f.calc_center_median()
        if f.normal.dot(Vector((c.x, c.y, 0.5))) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return mb.add_mesh(name, bm, "BuildingPBR", cell=cell, parent=parent,
                       location=(0.0, 0.0, 0.0), smooth=True)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BuildingPBR", "atlas.png", atlas="default", roughness=0.52, metallic=0.10)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.58)
    mb.add_solid_material("SanctumGlow", "#ffe29a", roughness=0.30,
                          emission_color="#ffe29a", emission_strength=1.30)
    mb.add_solid_material("VioletGlow", "#b698ff", roughness=0.30,
                          emission_color="#b698ff", emission_strength=1.00)

    root = mb.make_empty("Root")

    # ================================================= circular stepped plinth
    mb.add_cylinder("BaseSkirt", 10, 1.72, 1.67, 0.20, "BuildingPBR", cell="porcelain_shadow",
                    parent=root, location=(0.0, 0.0, -0.04), rotation=WALL_ROT)
    mb.add_cylinder("BaseGoldLip", 10, 1.685, 1.66, 0.035, "BuildingPBR", cell="gold_dark",
                    parent=root, location=(0.0, 0.0, 0.062), rotation=WALL_ROT)
    mb.add_cylinder("BaseStep1", 10, 1.56, 1.52, 0.125, "BuildingPBR", cell="porcelain_ribbed",
                    parent=root, location=(0.0, 0.0, 0.105), rotation=WALL_ROT)
    mb.add_cylinder("BaseStep2", 10, 1.40, 1.36, 0.125, "BuildingPBR", cell="porcelain_ribbed",
                    parent=root, location=(0.0, 0.0, 0.215), rotation=WALL_ROT)
    mb.add_cylinder("BaseStep3", 10, 1.255, 1.215, 0.110, "BuildingPBR", cell="porcelain_smooth",
                    parent=root, location=(0.0, 0.0, 0.325), rotation=WALL_ROT)
    mb.add_cylinder("FloorRimGold", 12, 1.245, 1.235, 0.036, "BuildingPBR", cell="gold_etched",
                    parent=root, location=(0.0, 0.0, 0.388), rotation=WALL_ROT)
    mb.add_cylinder("SanctuaryFloor", 12, 1.22, 1.21, 0.024, "BuildingPBR", cell="porcelain_floor",
                    parent=root, location=(0.0, 0.0, 0.392), rotation=WALL_ROT)
    # Front entrance steps descending from the circular floor.
    mb.add_box("PorchStepA", (0.94, 0.25, 0.10), "BuildingPBR", cell="porcelain_smooth",
               parent=root, location=(0.0, -1.25, 0.335))
    mb.add_box("PorchStepB", (1.08, 0.25, 0.10), "BuildingPBR", cell="porcelain_ribbed",
               parent=root, location=(0.0, -1.47, 0.225))
    mb.add_box("PorchStepC", (1.24, 0.25, 0.10), "BuildingPBR", cell="porcelain_smooth",
               parent=root, location=(0.0, -1.69, 0.115))
    mb.add_box("PorchRunner", (0.30, 0.66, 0.026), "BuildingPBR", cell="cloth_plum_dark",
               parent=root, location=(0.0, -1.47, 0.292), rotation=(0.0, 0.0, 0.0))

    # ============================================ circular sanctuary wall
    mb.add_cylinder("WallCore", 12, 1.05, 1.03, 1.16, "BuildingPBR", cell="porcelain_ribbed",
                    parent=root, location=(0.0, 0.0, 0.98), rotation=WALL_ROT)
    mb.add_cylinder("WallBaseGold", 12, 1.082, 1.082, 0.070, "BuildingPBR", cell="gold",
                    parent=root, location=(0.0, 0.0, 0.452), rotation=WALL_ROT)
    mb.add_cylinder("CornicePorcelain", 12, 1.095, 1.085, 0.085, "BuildingPBR", cell="porcelain_crackle",
                    parent=root, location=(0.0, 0.0, 1.565), rotation=WALL_ROT)
    mb.add_cylinder("CorniceGold", 12, 1.132, 1.125, 0.055, "BuildingPBR", cell="gold_etched",
                    parent=root, location=(0.0, 0.0, 1.625), rotation=WALL_ROT)
    # Slender corner piers around the wall (skipping the portal bay at -Y).
    pier_angles = (45.0, 75.0, 105.0, 135.0, 165.0, 195.0, 225.0, 315.0)
    for i, ang in enumerate(pier_angles):
        px, py, _ = radial(ang, 1.025, 0.98)
        mb.add_cylinder(f"WallPier{i}", 6, 0.064, 0.058, 1.06, "BuildingPBR", cell="porcelain_smooth",
                        parent=root, location=(px, py, 0.98))
        mb.add_octa(f"PierCapital{i}", 0.088, "BuildingPBR", cell="gold_bright", parent=root,
                    location=(px, py, 1.535), scale_xyz=(1.0, 1.0, 0.55))

    # Gothic lancet windows: four warm lit windows and two violet-glass windows.
    for idx, ang in enumerate((30.0, 330.0, 150.0, 210.0)):
        px, py, _ = radial(ang, 1.028, 0.0)
        rot = (0.0, 0.0, math.radians(ang + 90.0))
        mb.add_prism(f"WindowGlow{idx}", arch_pts(0.27, 0.68, 0.64), 0.060, "SanctumGlow",
                     parent=root, location=(px, py, 0.71), rotation=rot)
        sx, sy, _ = radial(ang, 1.052, 0.0)
        mb.add_box(f"WindowSill{idx}", (0.34, 0.085, 0.055), "BuildingPBR", cell="gold",
                   parent=root, location=(sx, sy, 0.70), rotation=rot)
        mb.add_octa(f"WindowKeystone{idx}", 0.042, "BuildingPBR", cell="gold_bright", parent=root,
                    location=(sx, sy, 1.405), rotation=rot, scale_xyz=(0.9, 0.7, 1.2))
    for idx, ang in enumerate((0.0, 180.0)):
        px, py, _ = radial(ang, 1.028, 0.0)
        rot = (0.0, 0.0, math.radians(ang + 90.0))
        mb.add_prism(f"WindowViolet{idx}", arch_pts(0.25, 0.66, 0.64), 0.060, "BuildingPBR",
                     cell="violet_glass", parent=root, location=(px, py, 0.72), rotation=rot)
        sx, sy, _ = radial(ang, 1.052, 0.0)
        mb.add_box(f"WindowVioletSill{idx}", (0.32, 0.085, 0.05), "BuildingPBR", cell="gold",
                   parent=root, location=(sx, sy, 0.705), rotation=rot)

    # Front portal: layered porcelain/gold arches over a black-glass door.
    mb.add_prism("PortalFrame", arch_pts(0.80, 1.12, 0.66), 0.15, "BuildingPBR",
                 cell="porcelain_crackle", parent=root, location=(0.0, -1.012, 0.40))
    mb.add_prism("PortalGold", arch_pts(0.66, 0.99, 0.65), 0.11, "BuildingPBR",
                 cell="gold_bright", parent=root, location=(0.0, -1.058, 0.43))
    mb.add_prism("PortalDoor", arch_pts(0.52, 0.83, 0.63), 0.10, "BuildingPBR",
                 cell="obsidian_dark", parent=root, location=(0.0, -1.088, 0.455))
    mb.add_box("PortalGlowSeam", (0.040, 0.032, 0.34), "SanctumGlow", parent=root,
               location=(0.0, -1.148, 0.725))
    mb.add_octa("DoorSealBase", 0.092, "BuildingPBR", cell="gold_bright", parent=root,
                location=(0.0, -1.148, 1.10), scale_xyz=(1.0, 0.30, 1.12))
    mb.add_octa("DoorSeal", 0.063, "OwnerAccent", parent=root,
                location=(0.0, -1.166, 1.10), scale_xyz=(1.0, 0.26, 1.12))
    mb.add_prism("PortalGable", [(-0.48, 0.0), (0.0, 0.23), (0.48, 0.0), (0.0, -0.04)],
                 0.10, "BuildingPBR", cell="porcelain_smooth", parent=root,
                 location=(0.0, -1.04, 1.50))
    mb.add_octa("PortalSealBase", 0.105, "BuildingPBR", cell="gold_bright", parent=root,
                location=(0.0, -1.095, 1.565), scale_xyz=(1.0, 0.28, 1.05))
    mb.add_octa("PortalSeal", 0.074, "OwnerAccent", parent=root,
                location=(0.0, -1.115, 1.565), scale_xyz=(1.0, 0.24, 1.05))

    # ================================================= ribbed porcelain dome
    mb.add_cylinder("DomeBaseRing", 12, 1.085, 1.065, 0.10, "BuildingPBR", cell="porcelain_smooth",
                    parent=root, location=(0.0, 0.0, 1.70), rotation=WALL_ROT)
    dome_profile = [
        (1.045, 1.60), (1.085, 1.72), (1.060, 1.90), (0.940, 2.10),
        (0.760, 2.28), (0.480, 2.46), (0.200, 2.58), (0.060, 2.62),
    ]
    dome_lathe(mb, "DomeShell", dome_profile, 10, "porcelain_smooth", parent=root)
    for k in range(8):
        ang = k * 45.0
        dome_rib(mb, f"DomeRib{k}", dome_profile, ang, 0.055, "gold_etched", parent=root,
                 radial_offset=0.013)

    # ======================================= obsidian oculus, bezel & glow
    mb.add_sphere("OculusOrb", 12, 6, 0.44, "BuildingPBR", cell="obsidian", parent=root,
                  location=(0.0, -0.865, 2.16), scale=(1.0, 0.58, 1.0), smooth=True)
    mb.add_torus("OculusRing", 0.485, 0.050, 16, 4, "BuildingPBR", cell="gold_bright", parent=root,
                 location=(0.0, -0.985, 2.16), rotation=(math.pi * 0.5, 0.0, 0.0))
    for i, ang in enumerate((45.0, 135.0, 225.0, 315.0)):
        a = math.radians(ang)
        px, pz = 0.462 * math.cos(a), 0.462 * math.sin(a)
        mb.add_octa(f"OculusClaw{i}", 0.068, "BuildingPBR", cell="gold", parent=root,
                    location=(px, -1.012, 2.16 + pz), rotation=(0.0, -a, 0.0),
                    scale_xyz=(1.10, 0.75, 1.55))
    for s, tag in ((1.0, "R"), (-1.0, "L")):
        mb.add_prism(f"OculusDrapery{tag}",
                     [(-0.10, 0.32), (0.10, 0.32), (0.13, 0.02), (0.0, -0.34), (-0.13, 0.02)],
                     0.026, "BuildingPBR", cell="cloth_plum", parent=root,
                     location=(s * 0.46, -0.955, 1.72), rotation=(0.0, 0.0, s * 0.10))
        mb.add_octa(f"DraperyTip{tag}", 0.036, "BuildingPBR", cell="gold_bright", parent=root,
                    location=(s * 0.46, -0.955, 1.34), scale_xyz=(0.8, 0.7, 1.35))

    glow = mb.make_empty("Glow", parent=root, location=(0.0, -1.105, 2.16))
    mb.add_icosphere("OculusStar", 1, 0.080, "SanctumGlow", parent=glow, location=(0.0, -0.028, 0.0),
                     scale=(1.0, 0.62, 1.0), smooth=True)
    for i in range(4):
        a = math.radians(i * 90.0 + 45.0)
        mb.add_octa(f"OculusRay{i}", 0.045, "SanctumGlow", parent=glow,
                    location=(0.128 * math.cos(a), -0.020, 0.128 * math.sin(a)),
                    rotation=(0.0, -a, 0.0), scale_xyz=(0.55, 0.55, 1.55))
    mb.add_torus("OculusHalo", 0.115, 0.012, 8, 3, "BuildingPBR", cell="gold_bright", parent=glow,
                 location=(0.0, -0.030, 0.0), rotation=(math.pi * 0.5, 0.0, 0.0))

    # ===================================== four flying-buttress petals
    petal_pts = [
        (0.48, 0.02), (0.58, 0.38), (0.49, 0.94), (0.30, 1.50), (0.02, 2.04),
        (-0.28, 2.58), (-0.15, 2.20), (-0.04, 1.66), (-0.07, 1.12), (-0.14, 0.60),
        (-0.22, 0.10),
    ]
    for i, ang in enumerate((45.0, 135.0, 225.0, 315.0)):
        a = math.radians(ang)
        px, py = 1.26 * math.cos(a), 1.26 * math.sin(a)
        mb.add_prism(f"Petal{i}", petal_pts, 0.20, "BuildingPBR", cell="porcelain_smooth", parent=root,
                     location=(px, py, 0.12), rotation=(0.0, 0.0, a))
        # Sculpted base block & gold shoe.
        bx, by = 1.54 * math.cos(a), 1.54 * math.sin(a)
        mb.add_box(f"PetalBase{i}", (0.30, 0.34, 0.20), "BuildingPBR", cell="porcelain_ribbed",
                   parent=root, location=(bx, by, 0.21), rotation=(0.0, 0.0, a))
        mb.add_box(f"PetalShoe{i}", (0.34, 0.36, 0.045), "BuildingPBR", cell="gold", parent=root,
                   location=(bx, by, 0.325), rotation=(0.0, 0.0, a))
        # Gold tip finial and a small devotional gem on the outer sweep.
        tx, ty = (1.26 - 0.275) * math.cos(a), (1.26 - 0.275) * math.sin(a)
        mb.add_octa(f"PetalTip{i}", 0.060, "BuildingPBR", cell="gold_bright", parent=root,
                    location=(tx, ty, 2.725), rotation=(0.0, 0.0, a), scale_xyz=(0.75, 0.75, 1.55))
        gx, gy = (1.26 + 0.31) * math.cos(a), (1.26 + 0.31) * math.sin(a)
        mb.add_octa(f"PetalGem{i}", 0.052, "BuildingPBR", cell="gold_bright", parent=root,
                    location=(gx, gy, 1.62), rotation=(0.0, 0.0, a), scale_xyz=(0.65, 0.95, 1.2))

    # Three slender porcelain spires between the petals (left/back/right).
    spire_pts = [(-0.10, 0.0), (0.10, 0.0), (0.055, 0.52), (0.0, 1.22), (-0.055, 0.52)]
    for i, ang in enumerate((0.0, 90.0, 180.0)):
        a = math.radians(ang)
        px, py = 1.04 * math.cos(a), 1.04 * math.sin(a)
        mb.add_prism(f"Spire{i}", spire_pts, 0.105, "BuildingPBR", cell="porcelain_smooth", parent=root,
                     location=(px, py, 1.60), rotation=(0.0, 0.0, a))
        mb.add_box(f"SpireFoot{i}", (0.22, 0.20, 0.085), "BuildingPBR", cell="gold", parent=root,
                   location=(px, py, 1.615), rotation=(0.0, 0.0, a))
        kx, ky = (1.04 - 0.05) * math.cos(a), (1.04 - 0.05) * math.sin(a)
        mb.add_octa(f"SpireTip{i}", 0.048, "BuildingPBR", cell="gold_bright", parent=root,
                    location=(kx, ky, 2.84), scale_xyz=(0.75, 0.75, 1.5))

    # ======================================= team-coloured hanging banners
    banner = mb.make_empty("Banner", parent=root, location=(0.0, 0.0, 0.0))
    ban_pts = [(-0.145, 0.42), (0.145, 0.42), (0.175, 0.12), (0.115, -0.21),
               (0.0, -0.49), (-0.115, -0.21), (-0.175, 0.12)]
    ban_border = [(x * 1.14, z * 1.075 + (0.006 if z > 0 else -0.006)) for x, z in ban_pts]
    for i, ang in enumerate((60.0, 120.0, 240.0, 300.0)):
        px, py, _ = radial(ang, 1.052, 0.0)
        rot = (0.0, 0.0, math.radians(ang + 90.0))
        zc = 1.135
        tx, ty, _ = radial(ang, 1.072, 0.0)
        mb.add_prism(f"BannerTrim{i}", ban_border, 0.018, "OwnerSecondary", parent=banner,
                     location=(px, py, zc), rotation=rot)
        mb.add_prism(f"AltarBanner{i}", ban_pts, 0.024, "OwnerPrimary", parent=banner,
                     location=(tx, ty, zc), rotation=rot)
        sx, sy, _ = radial(ang, 1.092, 0.0)
        mb.add_octa(f"BannerSealBase{i}", 0.074, "BuildingPBR", cell="gold_bright", parent=banner,
                    location=(sx, sy, zc + 0.04), rotation=rot, scale_xyz=(1.0, 0.30, 1.10))
        mb.add_octa(f"BannerSeal{i}", 0.050, "OwnerAccent", parent=banner,
                    location=(sx * 1.018, sy * 1.018, zc + 0.04), rotation=rot,
                    scale_xyz=(1.0, 0.28, 1.10))

    # ============================== golden harmonic astrolabe & crown spire
    mb.add_cylinder("CrownSpireBase", 6, 0.135, 0.085, 0.09, "BuildingPBR", cell="gold_etched",
                    parent=root, location=(0.0, 0.0, 2.635))
    mb.add_cylinder("CrownSpireShaft", 6, 0.075, 0.045, 3.35 - 2.60, "BuildingPBR", cell="gold",
                    parent=root, location=(0.0, 0.0, (3.35 + 2.60) * 0.5))

    spin = mb.make_empty("Spin", parent=root, location=(0.0, 0.0, 2.82))
    ring_a = mb.make_empty("RingTiltA", parent=spin, location=(0.0, 0.0, 0.0))
    ring_a.rotation_euler = (0.16, -0.10, 0.0)
    mb.add_torus("AstrolabeRingOuter", 1.25, 0.038, 18, 3, "BuildingPBR", cell="gold_bright",
                 parent=ring_a)
    for i in range(4):
        a = i * math.tau / 4.0
        mb.add_octa(f"AstrolabeGem{i}", 0.072, "OwnerAccent", parent=ring_a,
                    location=(1.25 * math.cos(a), 1.25 * math.sin(a), 0.0),
                    rotation=(0.0, 0.0, a + math.pi * 0.5), scale_xyz=(0.80, 1.15, 0.75))
        b = a + math.pi * 0.25
        mb.add_octa(f"AstrolabeNeedle{i}", 0.058, "BuildingPBR", cell="gold", parent=ring_a,
                    location=(1.24 * math.cos(b), 1.24 * math.sin(b), 0.0),
                    rotation=(0.0, 0.0, b + math.pi * 0.5), scale_xyz=(0.55, 1.65, 0.52))
    spin_inner = mb.make_empty("SpinInner", parent=root, location=(0.0, 0.0, 3.02))
    ring_b = mb.make_empty("RingTiltB", parent=spin_inner, location=(0.0, 0.0, 0.0))
    ring_b.rotation_euler = (-0.24, 0.18, 0.0)
    mb.add_torus("AstrolabeRingInner", 0.86, 0.030, 14, 3, "BuildingPBR", cell="gold", parent=ring_b)
    for i in range(3):
        a = i * math.tau / 3.0 + math.pi / 6.0
        mb.add_octa(f"InnerGem{i}", 0.060, "OwnerAccent", parent=ring_b,
                    location=(0.86 * math.cos(a), 0.86 * math.sin(a), 0.0),
                    rotation=(0.0, 0.0, a + math.pi * 0.5), scale_xyz=(0.82, 1.12, 0.78))
        b = a + math.pi / 3.0
        mb.add_octa(f"InnerNeedle{i}", 0.044, "BuildingPBR", cell="gold_bright", parent=ring_b,
                    location=(0.86 * math.cos(b), 0.86 * math.sin(b), 0.0),
                    rotation=(0.0, 0.0, b + math.pi * 0.5), scale_xyz=(0.55, 1.55, 0.50))

    # Crescent-and-pearl finial crowning the spire.
    crescent = []
    for i in range(6):
        ang = math.radians(60.0 + i * (240.0 / 5.0))
        crescent.append((0.235 * math.cos(ang), 0.235 * math.sin(ang)))
    for i in range(5):
        ang = math.radians(300.0 - i * (240.0 / 4.0))
        crescent.append((0.052 + 0.185 * math.cos(ang), 0.185 * math.sin(ang)))
    mb.add_prism("CrescentCrown", crescent, 0.075, "BuildingPBR", cell="gold_bright", parent=root,
                 location=(0.0, 0.0, 3.47))
    mb.add_sphere("CrownPearl", 8, 4, 1.0, "BuildingPBR", cell="pearl", parent=root,
                  location=(0.045, -0.020, 3.435), scale=(0.085, 0.075, 0.085), smooth=True)
    mb.add_octa("CrownGem", 0.042, "OwnerAccent", parent=root,
                location=(0.020, -0.092, 3.470), scale_xyz=(0.85, 0.55, 1.10))
    mb.add_octa("CrownTip", 0.050, "BuildingPBR", cell="gold_bright", parent=root,
                location=(0.0, 0.0, 3.725), scale_xyz=(0.7, 0.7, 1.35))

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
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.14, 1.14, 1.14)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (16, (0.025, 0, 0.020)),
                                      (34, (-0.018, 0, -0.015)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (12, (0.085, 0, 0.040)),
                                      (24, (-0.065, 0, -0.030)), (36, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(1.0, 6, 1, 36)},
        "SpinInner": {"rotation_euler": z_spin(-1.5, 6, 1, 36)},
    })
    mb.add_clip("attack", {
        "Spin": {"rotation_euler": z_spin(2.0, 6, 1, 24)},
        "SpinInner": {"rotation_euler": z_spin(-3.0, 6, 1, 24)},
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.45, 1.45, 1.45)), (12, (1.22, 1.22, 1.22)),
                           (24, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (6, (0.04, 0, 0.04)),
                                      (12, (-0.03, 0, -0.025)), (24, (0, 0, 0))]},
    })
    mb.add_clip("cast", {
        "Spin": {"rotation_euler": z_spin(2.0, 8, 1, 36)},
        "SpinInner": {"rotation_euler": z_spin(-3.0, 8, 1, 36)},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.45, 1.45, 1.45)), (24, (1.32, 1.32, 1.32)),
                           (36, (1, 1, 1))]},
        "Root": {"location": [(1, (0, 0, 0)), (18, (0, 0, 0.06)), (36, (0, 0, 0))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (18, (-0.10, 0, 0.045)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Root": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.04, 0, 0.03)), (30, (0.09, 0, 0.05))],
                 "location": [(1, (0, 0, 0)), (30, (0, 0, -0.06))]},
        "Glow": {"scale": [(1, (1.15, 1.15, 1.15)), (14, (0.95, 0.95, 0.95)), (30, (0.22, 0.22, 0.22))]},
        "Spin": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.0, 0.0, 0.28))]},
        "SpinInner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.0, 0.0, -0.35))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.28, 0, 0.10))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.04, 1.78),
        "preview_ortho_scale": 4.55,
        "preview_ground_z": -0.15,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
