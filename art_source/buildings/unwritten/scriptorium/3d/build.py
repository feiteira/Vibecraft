#!/usr/bin/env python3
"""Builds the Blender-authored unwritten.scriptorium model (building, <=3000 tris).

A half-solid, half-wireframe stepped ivory pavilion on an oversized luminous
cyan blueprint floorplan with vermilion registration corners: solid plaster
tower and left wing with team-coloured eaves and origami banners, a purely
wireframe right wing with floating vellum plates and hologram screens, an open
roofless atrium around a glowing blueprint projector (Glow), and a suspended
golden-cyan architectural compass with a quill-spire (Spin / SpinInner / Quill).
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


def arch_pts(w, h, shoulder=0.66):
    hw = w * 0.5
    return [
        (-hw, 0.0), (-hw, h * shoulder), (-hw * 0.56, h * 0.88),
        (0.0, h), (hw * 0.56, h * 0.88), (hw, h * shoulder), (hw, 0.0),
    ]


def add_box_between(mb, name, p0, p1, width, thickness, material="GlowCyan", cell=None,
                    parent=None):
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


def beam_rect(mb, prefix, cx, cy, sx, sy, z, t=0.036, parent=None):
    """Four glowing beams forming a wireframe rectangle at height z."""
    hx, hy = sx * 0.5, sy * 0.5
    corners = [(cx - hx, cy - hy), (cx + hx, cy - hy), (cx + hx, cy + hy), (cx - hx, cy + hy)]
    for i in range(4):
        a = corners[i]
        b = corners[(i + 1) % 4]
        add_box_between(mb, f"{prefix}_{i}", (a[0], a[1], z), (b[0], b[1], z), t, t,
                        parent=parent)


def wire_cage(mb, prefix, cx, cy, z0, z1, sx, sy, t=0.036, parent=None):
    """Four corner posts plus top rectangle (the floor/plan closes the bottom)."""
    hx, hy = sx * 0.5, sy * 0.5
    for i, (sx_i, sy_i) in enumerate(((-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy))):
        add_box_between(mb, f"{prefix}_post{i}", (cx + sx_i, cy + sy_i, z0),
                        (cx + sx_i, cy + sy_i, z1), t, t, parent=parent)
    beam_rect(mb, f"{prefix}_top", cx, cy, sx, sy, z1, t=t, parent=parent)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BuildingPBR", "atlas.png", atlas="default", roughness=0.64, metallic=0.05)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.68)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.58)
    mb.add_solid_material("GlowCyan", "#4fe3ff", roughness=0.28,
                          emission_color="#4fe3ff", emission_strength=1.25)
    mb.add_solid_material("Vermilion", "#e8402c", roughness=0.42,
                          emission_color="#e8402c", emission_strength=0.45)

    root = mb.make_empty("Root")

    # ===================================== oversized blueprint floorplan base
    mb.add_box("PlanBase", (3.38, 3.38, 0.13), "BuildingPBR", cell="ink_void", parent=root,
               location=(0.0, 0.0, -0.075))
    mb.add_box("PlanPaperEdge", (3.28, 3.28, 0.032), "BuildingPBR", cell="plaster_edge", parent=root,
               location=(0.0, 0.0, -0.002))
    mb.add_box("PlanSheet", (3.20, 3.20, 0.034), "BuildingPBR", cell="blueprint_floor", parent=root,
               location=(0.0, 0.0, 0.030))
    # Luminous cyan survey frame inlaid on the sheet.
    for i, (px, py, sx, sy) in enumerate(((0.0, -1.36, 2.72, 0.042), (0.0, 1.36, 2.72, 0.042),
                                           (-1.36, 0.0, 0.042, 2.72), (1.36, 0.0, 0.042, 2.72))):
        mb.add_box(f"PlanGlowFrame{i}", (sx, sy, 0.020), "GlowCyan", parent=root,
                   location=(px, py, 0.055))
    # Vermilion registration corners (crisp L-brackets).
    for ci, (sx, sy) in enumerate(((-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0))):
        mb.add_box(f"RegCornerX{ci}", (0.42, 0.064, 0.024), "Vermilion", parent=root,
                   location=(sx * 1.42, sy * 1.52, 0.057))
        mb.add_box(f"RegCornerY{ci}", (0.064, 0.42, 0.024), "Vermilion", parent=root,
                   location=(sx * 1.55, sy * 1.39, 0.057))
    # Thin margin registration ticks.
    for i, (px, py, sz) in enumerate(((0.0, -1.53, (0.18, 0.038, 0.018)), (0.0, 1.53, (0.18, 0.038, 0.018)),
                                       (-1.53, 0.0, (0.038, 0.18, 0.018)), (1.53, 0.0, (0.038, 0.18, 0.018)))):
        mb.add_box(f"RegTick{i}", sz, "Vermilion", parent=root, location=(px, py, 0.052))

    # =================================== solid stepped back tower (left) + cage
    mb.add_box("TowerBase", (1.08, 0.82, 1.06), "BuildingPBR", cell="plaster_grid", parent=root,
               location=(0.05, 0.62, 0.58))
    mb.add_box("TowerShoulderL", (0.28, 0.58, 0.42), "BuildingPBR", cell="plaster_solid", parent=root,
               location=(-0.65, 0.62, 0.30))
    mb.add_box("TowerShoulderR", (0.28, 0.58, 0.52), "BuildingPBR", cell="plaster_solid", parent=root,
               location=(0.75, 0.62, 0.35))
    mb.add_box("TowerMid", (0.80, 0.62, 0.74), "BuildingPBR", cell="plaster_solid", parent=root,
               location=(0.05, 0.62, 1.48))
    mb.add_box("TowerBalcony", (0.94, 0.30, 0.060), "BuildingPBR", cell="vellum", parent=root,
               location=(0.05, 0.11, 1.125))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_box(f"TowerBracket{tag}", (0.070, 0.26, 0.070), "BuildingPBR", cell="graphite",
                   parent=root, location=(0.05 + s * 0.32, 0.15, 1.075))
    mb.add_box("TowerEave", (0.97, 0.79, 0.055), "OwnerPrimary", parent=root,
               location=(0.05, 0.62, 1.862))
    mb.add_box("TowerEaveTrim", (1.00, 0.82, 0.022), "OwnerSecondary", parent=root,
               location=(0.05, 0.62, 1.832))
    mb.add_box("TowerTop", (0.54, 0.46, 0.50), "BuildingPBR", cell="plaster_hatch", parent=root,
               location=(0.05, 0.62, 2.13))
    # Glowing vertical window slit framed in brass with a redlin proof tick.
    mb.add_box("TowerSlit", (0.075, 0.045, 0.74), "GlowCyan", parent=root,
               location=(0.05, 0.195, 1.02))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_box(f"TowerSlitJamb{tag}", (0.032, 0.050, 0.82), "BuildingPBR", cell="brass",
                   parent=root, location=(0.05 + s * 0.070, 0.192, 1.03))
    mb.add_box("TowerProofTick", (0.22, 0.040, 0.034), "BuildingPBR", cell="redline", parent=root,
               location=(0.05, 0.197, 1.50))
    # Cyan seams and corner quoins.
    mb.add_box("TowerSeamH", (0.92, 0.035, 0.040), "GlowCyan", parent=root,
               location=(0.05, 0.196, 0.50))
    mb.add_box("TowerSeamH2", (0.68, 0.035, 0.036), "GlowCyan", parent=root,
               location=(0.05, 0.298, 1.42))
    for s, tag in ((1.0, "R"), (-1.0, "L")):
        mb.add_box(f"TowerQuoin{tag}", (0.045, 0.050, 0.94), "BuildingPBR", cell="brass",
                   parent=root, location=(0.05 + s * 0.505, 0.195, 0.58))
    # Wireframe crown cage above the solid tower top with floating vellum roof.
    wire_cage(mb, "TowerCage", 0.05, 0.62, 2.39, 2.84, 0.56, 0.48, t=0.042, parent=root)
    mb.add_box("TowerCageRoof", (0.66, 0.58, 0.055), "BuildingPBR", cell="vellum_blueprint",
               parent=root, location=(0.05, 0.62, 2.885))
    mb.add_octa("TowerCageFinial", 0.070, "BuildingPBR", cell="brass_bright", parent=root,
                location=(0.05, 0.62, 2.975), scale_xyz=(0.80, 0.80, 1.45))

    # ================================== solid left wing (stepped ivory pavilion)
    mb.add_box("LeftWingBase", (0.92, 0.94, 0.62), "BuildingPBR", cell="plaster_solid", parent=root,
               location=(-0.82, -0.18, 0.36))
    mb.add_box("LeftWingUpper", (0.68, 0.70, 0.46), "BuildingPBR", cell="plaster_grid", parent=root,
               location=(-0.82, -0.18, 0.90))
    mb.add_box("LeftWingCrown", (0.42, 0.44, 0.24), "BuildingPBR", cell="plaster_solid", parent=root,
               location=(-0.82, -0.18, 1.25))
    mb.add_box("LeftEave", (1.06, 1.08, 0.055), "OwnerPrimary", parent=root,
               location=(-0.82, -0.18, 1.158))
    mb.add_box("LeftEaveTrim", (1.10, 1.12, 0.022), "OwnerSecondary", parent=root,
               location=(-0.82, -0.18, 1.128))
    mb.add_box("LeftEaveCrown", (0.60, 0.62, 0.045), "OwnerPrimary", parent=root,
               location=(-0.82, -0.18, 1.385))
    mb.add_octa("LeftCrownFinial", 0.050, "BuildingPBR", cell="brass_bright", parent=root,
                location=(-0.82, -0.18, 1.455), scale_xyz=(0.8, 0.8, 1.4))
    # Left wing front doorway: dark arch framed with a cyan glow portal.
    mb.add_prism("LeftDoorFrame", arch_pts(0.48, 0.62, 0.64), 0.085, "BuildingPBR",
                 cell="graphite", parent=root, location=(-0.82, -0.662, 0.10))
    mb.add_prism("LeftDoorGlow", arch_pts(0.34, 0.48, 0.64), 0.050, "GlowCyan", parent=root,
                 location=(-0.82, -0.712, 0.155))
    mb.add_box("LeftDoorLintel", (0.62, 0.10, 0.05), "BuildingPBR", cell="brass", parent=root,
               location=(-0.82, -0.675, 0.735))
    mb.add_box("LeftDoorStep", (0.72, 0.26, 0.09), "BuildingPBR", cell="vellum", parent=root,
               location=(-0.82, -0.82, 0.105))
    # Cyan design seams on the left wing edges.
    mb.add_box("LeftSeamV", (0.040, 0.035, 0.53), "GlowCyan", parent=root,
               location=(-0.395, -0.648, 0.36))
    mb.add_box("LeftSeamH", (0.64, 0.035, 0.036), "GlowCyan", parent=root,
               location=(-0.82, -0.648, 0.625))
    mb.add_box("LeftUpperSeam", (0.035, 0.70, 0.036), "GlowCyan", parent=root,
               location=(-1.175, -0.18, 0.70))
    mb.add_box("LeftProofTick", (0.24, 0.040, 0.030), "BuildingPBR", cell="redline", parent=root,
               location=(-1.02, -0.545, 0.93))
    mb.add_box("LeftTerrace", (0.98, 0.24, 0.060), "BuildingPBR", cell="vellum_fold", parent=root,
               location=(-0.82, -0.74, 0.075))

    # ============================ half-wireframe right wing (stepped ghost pavilion)
    wire_cage(mb, "WireLower", 0.84, -0.16, 0.06, 0.80, 0.90, 0.90, t=0.038, parent=root)
    wire_cage(mb, "WireUpper", 0.84, -0.16, 0.80, 1.28, 0.62, 0.60, t=0.036, parent=root)
    # Brass corner nodes on the lower wire frame.
    for i, (ox, oy) in enumerate(((-0.45, -0.45), (0.45, -0.45), (0.45, 0.45), (-0.45, 0.45))):
        mb.add_octa(f"WireNode{i}", 0.060, "BuildingPBR", cell="brass_bright", parent=root,
                    location=(0.84 + ox, -0.16 + oy, 0.80), scale_xyz=(0.9, 0.9, 1.2))
    # Floating unfinished vellum plates suspended inside the wire volume.
    mb.add_box("WireFloorPlate", (0.72, 0.72, 0.042), "BuildingPBR", cell="vellum_blueprint",
               parent=root, location=(0.84, -0.16, 0.48))
    mb.add_box("WireInnerPlinth", (0.34, 0.34, 0.42), "BuildingPBR", cell="plaster_hatch",
               parent=root, location=(0.84, -0.16, 0.27))
    mb.add_box("WireRoofPlate", (0.74, 0.70, 0.055), "BuildingPBR", cell="vellum_blueprint",
               parent=root, location=(0.84, -0.16, 1.318))
    mb.add_box("WireEave", (0.86, 0.82, 0.042), "OwnerPrimary", parent=root,
               location=(0.84, -0.16, 1.365))
    mb.add_box("WireEaveTrim", (0.90, 0.86, 0.018), "OwnerSecondary", parent=root,
               location=(0.84, -0.16, 1.338))
    mb.add_octa("WireFinial", 0.042, "GlowCyan", parent=root,
                location=(0.84, -0.16, 1.435), scale_xyz=(0.8, 0.8, 1.25))
    # Two hovering hologram blueprint screens in front of the ghost wing.
    mb.add_box("HoloScreenA", (0.42, 0.028, 0.30), "BuildingPBR", cell="blueprint_holo", parent=root,
               location=(1.02, -0.635, 1.00), rotation=(0.0, 0.0, -0.08))
    mb.add_box("HoloScreenB", (0.34, 0.028, 0.24), "BuildingPBR", cell="blueprint_holo", parent=root,
               location=(0.62, -0.585, 1.46), rotation=(0.0, 0.0, 0.10))
    for i, (hx, hy, hz, sx) in enumerate(((1.02, -0.655, 0.86, 0.42), (0.62, -0.605, 1.35, 0.34))):
        mb.add_octa(f"HoloAnchor{i}", 0.032, "BuildingPBR", cell="brass_bright", parent=root,
                    location=(hx, hy, hz), scale_xyz=(sx * 2.0, 0.6, 0.9))
    # Small wireframe step frame leading toward the court.
    beam_rect(mb, "WireStepBase", 0.42, -0.62, 0.34, 0.34, 0.16, t=0.030, parent=root)
    mb.add_box("RightTerrace", (0.96, 0.24, 0.060), "BuildingPBR", cell="vellum_fold", parent=root,
               location=(0.84, -0.70, 0.075))

    # ====================================== open roofless atrium court & Glow
    mb.add_cylinder("CourtDais", 8, 0.52, 0.46, 0.11, "BuildingPBR", cell="stone_gray", parent=root,
                    location=(0.0, -0.42, 0.060))
    mb.add_cylinder("CourtDaisTop", 8, 0.42, 0.38, 0.045, "BuildingPBR", cell="plaster_dark",
                    parent=root, location=(0.0, -0.42, 0.137))
    # Open frame colonnade (no roof) marking the roofless atrium.
    for i, (ox, oy) in enumerate(((-0.35, -0.84), (0.35, -0.84), (-0.35, -0.10), (0.35, -0.10))):
        mb.add_box(f"CourtPost{i}", (0.090, 0.090, 0.62), "BuildingPBR", cell="plaster_solid",
                   parent=root, location=(ox, oy, 0.36))
        mb.add_octa(f"CourtCap{i}", 0.068, "BuildingPBR", cell="brass_bright", parent=root,
                    location=(ox, oy, 0.700), scale_xyz=(0.95, 0.95, 0.65))
    for i, (px, py, sx, sy) in enumerate(((0.0, -0.84, 0.80, 0.075), (0.0, -0.10, 0.80, 0.075),
                                           (-0.35, -0.47, 0.075, 0.82), (0.35, -0.47, 0.075, 0.82))):
        mb.add_box(f"CourtLintel{i}", (sx, sy, 0.080), "BuildingPBR", cell="vellum_blueprint",
                   parent=root, location=(px, py, 0.705))
    mb.add_box("CourtCyanSeam", (0.62, 0.035, 0.032), "GlowCyan", parent=root,
               location=(0.0, -0.885, 0.705))
    # Front threshold steps leading onto the plan.
    mb.add_box("CourtStepA", (0.88, 0.22, 0.070), "BuildingPBR", cell="vellum", parent=root,
               location=(0.0, -1.02, 0.080))
    mb.add_box("CourtStepB", (1.04, 0.22, 0.065), "BuildingPBR", cell="vellum_fold", parent=root,
               location=(0.0, -1.22, 0.068))
    for s, tag in ((1.0, "R"), (-1.0, "L")):
        mb.add_box(f"CourtStepTick{tag}", (0.045, 0.22, 0.070), "Vermilion", parent=root,
                   location=(s * 0.45, -1.22, 0.068))

    # Altar pedestal and luminous blueprint projector (Glow).
    mb.add_cylinder("AltarPedestal", 8, 0.30, 0.26, 0.10, "BuildingPBR", cell="brass_dark",
                    parent=root, location=(0.0, -0.42, 0.205))
    mb.add_cylinder("AltarRim", 8, 0.33, 0.31, 0.028, "BuildingPBR", cell="brass_bright",
                    parent=root, location=(0.0, -0.42, 0.152))
    glow = mb.make_empty("Glow", parent=root, location=(0.0, -0.42, 0.275))
    mb.add_cylinder("AltarCore", 8, 0.205, 0.180, 0.065, "GlowCyan", parent=glow,
                    location=(0.0, 0.0, 0.0))
    mb.add_torus("AltarProjectorRing", 0.245, 0.024, 12, 3, "GlowCyan", parent=glow,
                 location=(0.0, 0.0, 0.030))
    mb.add_icosphere("AltarOrb", 1, 0.080, "GlowCyan", parent=glow, location=(0.0, 0.0, 0.145),
                     scale=(1.0, 1.0, 1.15), smooth=True)
    for i in range(4):
        a = i * math.tau / 4.0 + math.pi / 4.0
        mb.add_octa(f"AltarShard{i}", 0.036, "GlowCyan", parent=glow,
                    location=(0.295 * math.cos(a), 0.295 * math.sin(a), 0.085),
                    rotation=(0.0, 0.0, a), scale_xyz=(0.75, 0.75, 1.4))

    # Rear tower lancet slit and outer left-wing slits (glowing cyan edges).
    mb.add_box("TowerRearSlit", (0.105, 0.040, 0.66), "GlowCyan", parent=root,
               location=(0.05, 1.036, 1.25))
    for sgn, tag in ((1.0, "R"), (-1.0, "L")):
        mb.add_box(f"TowerRearJamb{tag}", (0.036, 0.045, 0.74), "BuildingPBR", cell="brass",
                   parent=root, location=(0.05 + sgn * 0.082, 1.032, 1.26))
    mb.add_box("TowerRearTick", (0.20, 0.040, 0.032), "BuildingPBR", cell="redline", parent=root,
               location=(0.05, 1.036, 1.73))
    for i, (sx, sy, sz, zz) in enumerate(((-1.286, -0.18, 0.34, 0.36), (-1.286, -0.18, 0.30, 0.92))):
        mb.add_box(f"LeftSideSlit{i}", (0.040, 0.115, sz), "GlowCyan", parent=root,
                   location=(sx, sy, zz))
        mb.add_box(f"LeftSideSill{i}", (0.052, 0.17, 0.040), "BuildingPBR", cell="brass", parent=root,
                   location=(sx - 0.006, sy, zz - sz * 0.5 - 0.03))
    # Escaped vellum draft sheets drifting near the unfinished architecture.
    for i, (px, py, pz, rx, ry, rz, sx, sy, sz, cell) in enumerate((
            (-0.58, -0.36, 1.94, 0.16, 0.34, -0.28, 0.34, 0.022, 0.26, "vellum_blueprint"),
            (1.04, 0.30, 1.84, -0.14, -0.30, 0.42, 0.28, 0.022, 0.22, "vellum_fold"),
            (-0.18, -1.02, 1.10, 0.20, 0.18, 0.30, 0.24, 0.020, 0.18, "vellum"))):
        mb.add_box(f"DraftSheet{i}", (sx, sy, sz), "BuildingPBR", cell=cell, parent=root,
                   location=(px, py, pz), rotation=(rx, ry, rz))

    # ============================================= origami team banners
    banner = mb.make_empty("Banner", parent=root, location=(0.0, 0.0, 0.0))
    ban_pts = [(-0.115, 0.0), (0.115, 0.0), (0.145, -0.22), (0.090, -0.47),
               (0.0, -0.62), (-0.090, -0.47), (-0.145, -0.22)]
    ban_border = [(x * 1.16, z * 1.055) for x, z in ban_pts]
    ban_specs = ((-0.42, -0.695, 1.125, 0.0), (0.38, 0.258, 1.825, 0.0),
                 (0.50, -0.585, 1.325, 0.0))
    for i, (bx, by, bz, rz) in enumerate(ban_specs):
        mb.add_prism(f"BannerTrim{i}", ban_border, 0.018, "OwnerSecondary", parent=banner,
                     location=(bx, by + 0.010, bz), rotation=(0.0, 0.0, rz))
        mb.add_prism(f"OrigamiBanner{i}", ban_pts, 0.024, "OwnerPrimary", parent=banner,
                     location=(bx, by, bz), rotation=(0.0, 0.0, rz))
        mb.add_octa(f"BannerSealBase{i}", 0.070, "BuildingPBR", cell="brass_bright", parent=banner,
                    location=(bx, by - 0.020, bz - 0.21), scale_xyz=(1.0, 0.32, 1.15))
        mb.add_octa(f"BannerSeal{i}", 0.046, "OwnerAccent", parent=banner,
                    location=(bx, by - 0.036, bz - 0.21), scale_xyz=(1.0, 0.28, 1.15))
        mb.add_box(f"BannerNotch{i}", (0.055, 0.028, 0.075), "Vermilion", parent=banner,
                   location=(bx + 0.038, by - 0.006, bz - 0.47), rotation=(0.0, 0.30, 0.0))

    # ============================ suspended golden-cyan compass & quill-spire
    spin = mb.make_empty("Spin", parent=root, location=(0.0, -0.34, 2.56))
    ring_a = mb.make_empty("CompassTiltA", parent=spin, location=(0.0, 0.0, 0.0))
    ring_a.rotation_euler = (0.14, -0.09, 0.0)
    mb.add_torus("CompassOuterRing", 1.20, 0.038, 18, 3, "BuildingPBR", cell="brass", parent=ring_a)
    for i in range(8):
        a = i * math.tau / 8.0
        cell = "brass_bright" if i % 2 == 0 else "redline"
        mb.add_box(f"CompassTick{i}", (0.050, 0.050, 0.150), "BuildingPBR", cell=cell, parent=ring_a,
                   location=(1.17 * math.cos(a), 1.17 * math.sin(a), 0.0),
                   rotation=(0.0, 0.0, a + math.pi * 0.5))
    for i in range(4):
        a = i * math.tau / 4.0
        mb.add_octa(f"CompassPoint{i}", 0.075, "BuildingPBR", cell="brass_bright", parent=ring_a,
                    location=(1.21 * math.cos(a), 1.21 * math.sin(a), 0.0),
                    rotation=(0.0, 0.0, a + math.pi * 0.5), scale_xyz=(0.55, 1.85, 0.50))
        b = a + math.pi * 0.25
        mb.add_octa(f"CompassGem{i}", 0.050, "OwnerAccent", parent=ring_a,
                    location=(1.20 * math.cos(b), 1.20 * math.sin(b), 0.0),
                    rotation=(0.0, 0.0, b + math.pi * 0.5), scale_xyz=(0.8, 1.1, 0.7))
    spin_inner = mb.make_empty("SpinInner", parent=root, location=(0.0, -0.34, 2.80))
    ring_b = mb.make_empty("CompassTiltB", parent=spin_inner, location=(0.0, 0.0, 0.0))
    ring_b.rotation_euler = (-0.22, 0.16, 0.0)
    mb.add_torus("CompassCyanRing", 0.82, 0.030, 16, 3, "GlowCyan", parent=ring_b)
    for i in range(4):
        a = i * math.tau / 4.0 + math.pi / 4.0
        mb.add_octa(f"CompassInnerPoint{i}", 0.070, "BuildingPBR", cell="brass_bright", parent=ring_b,
                    location=(0.82 * math.cos(a), 0.82 * math.sin(a), 0.0),
                    rotation=(0.0, 0.0, a + math.pi * 0.5), scale_xyz=(0.60, 1.75, 0.52))
    for i in range(3):
        a = i * math.tau / 3.0 + math.pi / 6.0
        mb.add_octa(f"CompassInnerGem{i}", 0.048, "OwnerAccent", parent=ring_b,
                    location=(0.82 * math.cos(a), 0.82 * math.sin(a), 0.0),
                    rotation=(0.0, 0.0, a + math.pi * 0.5), scale_xyz=(0.8, 1.1, 0.7))

    quill = mb.make_empty("Quill", parent=root, location=(0.0, -0.34, 0.0))
    qy = 0.0
    # Downward brass nib and glowing ink bead.
    mb.add_cylinder("QuillNib", 6, 0.020, 0.088, 0.22, "BuildingPBR", cell="brass_bright",
                    parent=quill, location=(0.0, qy, 2.175))
    mb.add_icosphere("QuillInkBead", 1, 0.066, "GlowCyan", parent=quill,
                     location=(0.0, qy, 2.025), scale=(0.9, 0.9, 1.25), smooth=True)
    mb.add_torus("QuillNibRing", 0.100, 0.022, 10, 3, "BuildingPBR", cell="brass", parent=quill,
                 location=(0.0, qy, 2.285), rotation=(0.0, 0.0, 0.0))
    # Faceted vellum shaft with brass collars and a cyan glowing spine.
    mb.add_cylinder("QuillShaft", 6, 0.050, 0.030, 0.98, "BuildingPBR", cell="vellum", parent=quill,
                    location=(0.0, qy, 2.74), smooth=True)
    mb.add_cylinder("QuillCollarA", 6, 0.070, 0.058, 0.070, "BuildingPBR", cell="brass_bright",
                    parent=quill, location=(0.0, qy, 2.335))
    mb.add_cylinder("QuillCollarB", 6, 0.060, 0.044, 0.060, "BuildingPBR", cell="brass",
                    parent=quill, location=(0.0, qy, 3.195))
    mb.add_box("QuillGlowSpine", (0.030, 0.032, 0.80), "GlowCyan", parent=quill,
               location=(0.0, qy - 0.050, 2.76))
    # Arching quill vanes around the spire top (alternating brass and vellum).
    for i, ang in enumerate((0.0, 90.0, 180.0, 270.0)):
        a = math.radians(ang)
        pts = [(0.0, 0.0), (0.20, 0.16), (0.38, 0.46), (0.38, 0.76), (0.19, 0.58), (0.03, 0.34)]
        cell = "brass_bright" if i % 2 == 0 else "vellum_blueprint"
        mb.add_prism(f"QuillVane{i}", pts, 0.042, "BuildingPBR", cell=cell, parent=quill,
                     location=(0.025 * math.cos(a), 0.025 * math.sin(a), 3.15),
                     rotation=(0.0, 0.0, a))
    mb.add_octa("QuillCrown", 0.072, "BuildingPBR", cell="brass_bright", parent=quill,
                location=(0.0, qy, 3.86), scale_xyz=(0.8, 0.8, 1.65))
    mb.add_octa("QuillCrownGem", 0.044, "OwnerAccent", parent=quill,
                location=(0.0, qy - 0.02, 3.96), scale_xyz=(0.8, 0.7, 1.25))
    # Tiny orbiting drafting points around the quill.
    for i, (ang, rr, zz, mat) in enumerate(((20.0, 0.56, 2.44, "GlowCyan"), (140.0, 0.50, 3.34, "OwnerAccent"),
                                             (260.0, 0.60, 2.92, "GlowCyan"))):
        px, py, _ = radial(ang, rr, zz)
        mb.add_octa(f"QuillMote{i}", 0.034, mat, parent=quill, location=(px, qy + py, zz),
                    scale_xyz=(0.85, 0.85, 1.25))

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
        "Quill": {"rotation_euler": [(1, (0, 0, 0)), (24, (0, 0, 0.10)), (48, (0, 0, 0))],
                  "location": [(1, (0.0, -0.34, 0.0)), (24, (0.0, -0.34, 0.035)),
                               (48, (0.0, -0.34, 0.0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.14, 1.14, 1.14)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (16, (0.030, 0, 0.022)),
                                      (34, (-0.022, 0, -0.018)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (12, (0.085, 0, 0.040)),
                                      (24, (-0.065, 0, -0.030)), (36, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(1.0, 6, 1, 36)},
        "SpinInner": {"rotation_euler": z_spin(-1.5, 6, 1, 36)},
        "Quill": {"rotation_euler": [(1, (0, 0, 0)), (18, (0, 0, -0.12)), (36, (0, 0, 0))]},
    })
    mb.add_clip("attack", {
        "Spin": {"rotation_euler": z_spin(2.0, 6, 1, 24)},
        "SpinInner": {"rotation_euler": z_spin(-3.0, 6, 1, 24)},
        "Quill": {"rotation_euler": [(1, (0, 0, 0)), (6, (0, 0.10, 0.35)), (12, (0, -0.08, -0.20)),
                                      (24, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.45, 1.45, 1.45)), (12, (1.22, 1.22, 1.22)),
                           (24, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (6, (0.04, 0, 0.04)),
                                      (12, (-0.03, 0, -0.025)), (24, (0, 0, 0))]},
    })
    mb.add_clip("cast", {
        "Spin": {"rotation_euler": z_spin(2.0, 8, 1, 36)},
        "SpinInner": {"rotation_euler": z_spin(-3.0, 8, 1, 36)},
        "Quill": {"rotation_euler": [(1, (0, 0, 0)), (18, (0, 0, 0.45)), (36, (0, 0, 0))],
                  "location": [(1, (0.0, -0.34, 0.0)), (18, (0.0, -0.34, 0.12)),
                               (36, (0.0, -0.34, 0.0))]},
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
        "Quill": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.18, 0, 0.20))],
                  "location": [(1, (0.0, -0.34, 0.0)), (30, (0.0, -0.34, -0.16))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.28, 0, 0.10))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.05, 1.72),
        "preview_ortho_scale": 4.55,
        "preview_ground_z": -0.15,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
