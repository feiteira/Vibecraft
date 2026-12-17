#!/usr/bin/env python3
"""Builds the Blender-authored earthans.banner_guard model (unit, <=5000 tris)."""
from __future__ import annotations

import math
import sys
from pathlib import Path

from mathutils import Vector

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import blender_common as bc  # noqa: E402


def add_between(mb, name, p0, p1, r0, r1, vertices, material, cell=None, parent=None,
                cap=True, smooth=False):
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
                       rotation=(rot.x, rot.y, rot.z), smooth=smooth)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BodyPBR", "atlas.png", atlas="default", roughness=0.7, metallic=0.08)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.65)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.65)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.65)
    mb.add_solid_material("LotusGlow", "#ffdf8e", roughness=0.35, emission_color="#ffcf5e", emission_strength=1.0)

    root = mb.make_empty("Root")
    body = mb.make_empty("Body", parent=root, location=(0, 0, 0))

    # ---------------- Legs (articulated lamellar cuisses, greaves & boots) ----------------
    for sign, leg_name in ((1.0, "LegL"), (-1.0, "LegR")):
        leg = mb.make_empty(leg_name, parent=root, location=(0.15 * sign, 0.0, 0.86))
        mb.add_box(f"{leg_name}_Thigh", (0.155, 0.175, 0.34), "BodyPBR", cell="iron",
                   parent=leg, location=(0, 0, -0.19))
        mb.add_box(f"{leg_name}_Cuisse", (0.145, 0.065, 0.27), "BodyPBR", cell="porcelain_trim",
                   parent=leg, location=(0, -0.105, -0.175), bevel=0.014)
        mb.add_box(f"{leg_name}_Knee", (0.175, 0.195, 0.11), "BodyPBR", cell="porcelain_trim",
                   parent=leg, location=(0, -0.015, -0.375), bevel=0.020)
        mb.add_octa(f"{leg_name}_KneeGold", 0.052, "BodyPBR", cell="gold_bright",
                    parent=leg, location=(0, -0.122, -0.375), scale=(1.0, 0.32, 1.0))
        mb.add_box(f"{leg_name}_Greave", (0.145, 0.155, 0.33), "BodyPBR", cell="iron",
                   parent=leg, location=(0, 0, -0.575))
        mb.add_box(f"{leg_name}_GreavePlate", (0.125, 0.052, 0.28), "BodyPBR", cell="iron_trim",
                   parent=leg, location=(0, -0.098, -0.57), bevel=0.012)
        mb.add_box(f"{leg_name}_ShinRidge", (0.038, 0.028, 0.23), "BodyPBR", cell="gold",
                   parent=leg, location=(0, -0.132, -0.57))
        mb.add_box(f"{leg_name}_GreaveTrim", (0.166, 0.176, 0.045), "BodyPBR", cell="lacquer_bright",
                   parent=leg, location=(0, -0.005, -0.49))
        mb.add_box(f"{leg_name}_AnkleBand", (0.172, 0.182, 0.036), "BodyPBR", cell="gold_bright",
                   parent=leg, location=(0, -0.005, -0.752))
        for side in (-1.0, 1.0):
            mb.add_octa(f"{leg_name}_AnkleStud{('L' if side > 0 else 'R')}", 0.024, "BodyPBR",
                        cell="gold_bright", parent=leg, location=(0.088 * side, -0.015, -0.752),
                        scale=(0.45, 0.85, 1.0))
        mb.add_box(f"{leg_name}_Boot", (0.16, 0.27, 0.10), "BodyPBR", cell="leather",
                   parent=leg, location=(0, -0.045, -0.79))
        mb.add_box(f"{leg_name}_ToeCap", (0.155, 0.115, 0.075), "BodyPBR", cell="iron_trim",
                   parent=leg, location=(0, -0.145, -0.805), bevel=0.014)
        mb.add_box(f"{leg_name}_Heel", (0.15, 0.085, 0.085), "BodyPBR", cell="cloth_dark",
                   parent=leg, location=(0, 0.055, -0.80))
        mb.add_box(f"{leg_name}_BootStrap", (0.17, 0.03, 0.035), "BodyPBR", cell="lacquer",
                   parent=leg, location=(0, -0.035, -0.765))
        mb.add_box(f"{leg_name}_Sole", (0.166, 0.28, 0.035), "BodyPBR", cell="eye_dark",
                   parent=leg, location=(0, -0.045, -0.8425))

    # ---------------- Waist sash, tabard & lamellar tassets ----------------
    mb.add_cylinder("WaistSash", 10, 0.278, 0.268, 0.115, "OwnerSecondary",
                    parent=body, location=(0, 0, 0.95), scale=(1.0, 0.72, 1.0))
    mb.add_box("SashKnot", (0.135, 0.11, 0.125), "OwnerSecondary",
               parent=body, location=(0.075, -0.205, 0.94), bevel=0.014)
    mb.add_prism(
        "Tabard",
        [(-0.13, 0.96), (0.13, 0.96), (0.13, 0.59), (0.072, 0.50), (0.0, 0.44), (-0.072, 0.50), (-0.13, 0.59)],
        0.028, "OwnerPrimary", parent=body, location=(0, -0.188, 0.0),
    )
    mb.add_box("TabardTrimL", (0.022, 0.018, 0.34), "BodyPBR", cell="gold",
               parent=body, location=(0.116, -0.204, 0.77), rotation=(0, 0.05, 0))
    mb.add_box("TabardTrimR", (0.022, 0.018, 0.34), "BodyPBR", cell="gold",
               parent=body, location=(-0.116, -0.204, 0.77), rotation=(0, -0.05, 0))
    mb.add_octa("TabardSealBacking", 0.078, "BodyPBR", cell="gold_bright", parent=body,
                location=(0, -0.207, 0.80), scale=(1.0, 0.26, 1.0))
    mb.add_octa("TabardSeal", 0.055, "OwnerAccent", parent=body,
                location=(0, -0.218, 0.80), scale=(1.0, 0.22, 1.0))
    tasset_angles = (-58.0, -122.0, 0.0, 180.0, 58.0, 122.0)
    tasset_cells = ("porcelain_trim", "porcelain_trim", "porcelain_dark", "porcelain_dark", "iron_trim", "iron_trim")
    for i, (ang_deg, cell) in enumerate(zip(tasset_angles, tasset_cells)):
        ang = math.radians(ang_deg)
        px = 0.225 * math.cos(ang)
        py = 0.225 * math.sin(ang)
        mb.add_box(f"Tasset{i}", (0.135, 0.058, 0.27), "BodyPBR", cell=cell, parent=body,
                   location=(px, py, 0.80), rotation=(0.08, 0.0, ang + math.pi / 2), bevel=0.014)
        mb.add_octa(f"TassetStud{i}", 0.026, "BodyPBR", cell="gold_bright", parent=body,
                    location=(px * 1.06, py * 1.06, 0.925), scale=(0.55, 0.85, 1.0))

    # ---------------- Torso / cuirass ----------------
    mb.add_box("UnderRobe", (0.42, 0.27, 0.34), "BodyPBR", cell="cloth_dark",
               parent=body, location=(0, 0, 1.04))
    mb.add_frustum("Torso", (0.44, 0.28), (0.54, 0.34), 0.50, "BodyPBR", cell="porcelain",
                   parent=body, location=(0, 0, 1.20), bevel=0.024, segments=2)
    mb.add_box("WaistBand", (0.475, 0.315, 0.075), "BodyPBR", cell="lacquer",
               parent=body, location=(0, 0, 0.995), bevel=0.012)
    mb.add_box("ChestPlate", (0.40, 0.055, 0.27), "BodyPBR", cell="porcelain_edge",
               parent=body, location=(0, -0.17, 1.265), bevel=0.014)
    mb.add_cylinder("CollarRing", 10, 0.15, 0.132, 0.07, "BodyPBR", cell="gold",
                    parent=body, location=(0, 0, 1.455))
    mb.add_cylinder("ChestRim", 10, 0.122, 0.116, 0.024, "BodyPBR", cell="gold_bright",
                    parent=body, location=(0, -0.178, 1.29), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ChestSeal", 10, 0.096, 0.096, 0.036, "OwnerAccent",
                    parent=body, location=(0, -0.198, 1.29), rotation=(math.pi / 2, 0, 0))
    mb.add_octa("ChestSealCore", 0.042, "BodyPBR", cell="gold_bright", parent=body,
                location=(0, -0.222, 1.29), scale=(1.0, 0.28, 1.0))
    mb.add_box("ChestStrapL", (0.048, 0.024, 0.41), "BodyPBR", cell="leather",
               parent=body, location=(0.105, -0.176, 1.25), rotation=(0, -0.38, 0))
    mb.add_box("ChestStrapR", (0.048, 0.024, 0.41), "BodyPBR", cell="leather",
               parent=body, location=(-0.105, -0.176, 1.25), rotation=(0, 0.38, 0))
    mb.add_octa("ChestBuckleL", 0.032, "BodyPBR", cell="gold_bright", parent=body,
                location=(0.062, -0.196, 1.38), scale=(1.0, 0.35, 1.0))
    mb.add_octa("ChestBuckleR", 0.032, "BodyPBR", cell="gold_bright", parent=body,
                location=(-0.062, -0.196, 1.38), scale=(1.0, 0.35, 1.0))
    mb.add_box("BackSocket", (0.17, 0.09, 0.23), "BodyPBR", cell="gold_dark",
               parent=body, location=(0, 0.178, 1.28))
    mb.add_box("BackSocketRim", (0.205, 0.06, 0.065), "BodyPBR", cell="gold",
               parent=body, location=(0, 0.20, 1.37), bevel=0.012)
    mb.add_octa("BackSeal", 0.045, "OwnerAccent", parent=body,
                location=(0, 0.22, 1.22), scale=(1.0, 0.22, 1.0))
    mb.add_box("CollarPlateL", (0.11, 0.055, 0.085), "BodyPBR", cell="porcelain_dark",
               parent=body, location=(0.16, -0.13, 1.455), rotation=(0, 0.25, 0.3), bevel=0.01)
    mb.add_box("CollarPlateR", (0.11, 0.055, 0.085), "BodyPBR", cell="porcelain_dark",
               parent=body, location=(-0.16, -0.13, 1.455), rotation=(0, -0.25, -0.3), bevel=0.01)

    # ---------------- Layered lamellar pauldrons ----------------
    for sign in (1.0, -1.0):
        tag = "L" if sign > 0 else "R"
        mb.add_box(f"PauldronLower{tag}", (0.33, 0.40, 0.10), "BodyPBR", cell="porcelain_trim",
                   parent=body, location=(0.375 * sign, 0, 1.405), rotation=(0, 0.37 * sign, 0), bevel=0.021)
        mb.add_box(f"PauldronMid{tag}", (0.275, 0.355, 0.09), "BodyPBR", cell="porcelain_edge",
                   parent=body, location=(0.345 * sign, 0, 1.485), rotation=(0, 0.42 * sign, 0), bevel=0.018)
        mb.add_box(f"PauldronUpper{tag}", (0.225, 0.305, 0.08), "BodyPBR", cell="porcelain_trim",
                   parent=body, location=(0.305 * sign, 0, 1.555), rotation=(0, 0.46 * sign, 0), bevel=0.016)
        mb.add_box(f"PauldronTrim{tag}", (0.185, 0.285, 0.045), "OwnerPrimary",
                   parent=body, location=(0.235 * sign, 0, 1.59), rotation=(0, 0.46 * sign, 0))
        mb.add_box(f"PauldronGold{tag}", (0.335, 0.065, 0.05), "BodyPBR", cell="gold",
                   parent=body, location=(0.47 * sign, 0, 1.345), rotation=(0, 0.37 * sign, 0))
        for j, (dx, dy, dz) in enumerate(((0.30, -0.13, 1.545), (0.40, -0.16, 1.425),
                                          (0.30, 0.13, 1.545), (0.40, 0.16, 1.425))):
            mb.add_octa(f"PauldronRivet{tag}{j}", 0.027, "BodyPBR", cell="gold_bright", parent=body,
                        location=(dx * sign, dy, dz), scale=(1.0, 0.45, 1.0))

    # ---------------- Arms & articulated gauntlets ----------------
    # Right arm (-X) grips the Standard Halberd.
    add_between(mb, "UpperArmR", (-0.33, 0.0, 1.38), (-0.43, -0.06, 1.19), 0.078, 0.066, 8,
                "BodyPBR", cell="cloth_dark", parent=body)
    mb.add_box("ElbowGuardR", (0.105, 0.115, 0.10), "BodyPBR", cell="porcelain_trim",
               parent=body, location=(-0.435, -0.065, 1.19), rotation=(0.15, 0.25, 0.2), bevel=0.014)
    add_between(mb, "VambraceR", (-0.43, -0.06, 1.19), (-0.455, -0.118, 1.10), 0.078, 0.064, 8,
                "BodyPBR", cell="lacquer_bright", parent=body)
    mb.add_cylinder("VambraceGoldR0", 8, 0.082, 0.078, 0.035, "BodyPBR", cell="gold_bright",
                    parent=body, location=(-0.435, -0.068, 1.175), rotation=(0.28, 0, 0.28))
    mb.add_cylinder("VambraceGoldR1", 8, 0.074, 0.07, 0.03, "BodyPBR", cell="gold_bright",
                    parent=body, location=(-0.45, -0.10, 1.132), rotation=(0.50, 0, 0.28))
    mb.add_box("HandR", (0.088, 0.10, 0.092), "BodyPBR", cell="leather",
               parent=body, location=(-0.46, -0.12, 1.10), bevel=0.012)
    for j in range(3):
        mb.add_box(f"FingerR{j}", (0.030, 0.072, 0.033), "BodyPBR", cell="leather_dark" if False else "leather",
                   parent=body, location=(-0.482, -0.145 + j * 0.0, 1.135 + j * 0.024),
                   rotation=(0.2, 0.15, 0.2))
    mb.add_box("ThumbR", (0.032, 0.065, 0.032), "BodyPBR", cell="leather",
               parent=body, location=(-0.425, -0.165, 1.115), rotation=(0.4, 0, -0.4))
    mb.add_octa("KnuckleGoldR", 0.045, "BodyPBR", cell="gold_bright", parent=body,
                location=(-0.505, -0.145, 1.11), scale=(0.35, 0.95, 0.85))
    # Left arm (+X) braces the octagonal buckler.
    add_between(mb, "UpperArmL", (0.33, 0.0, 1.38), (0.42, -0.06, 1.19), 0.078, 0.066, 8,
                "BodyPBR", cell="cloth_dark", parent=body)
    mb.add_box("ElbowGuardL", (0.105, 0.115, 0.10), "BodyPBR", cell="porcelain_trim",
               parent=body, location=(0.425, -0.065, 1.19), rotation=(0.15, -0.25, -0.2), bevel=0.014)
    add_between(mb, "VambraceL", (0.42, -0.06, 1.19), (0.38, -0.225, 1.065), 0.078, 0.064, 8,
                "BodyPBR", cell="lacquer_bright", parent=body)
    mb.add_cylinder("VambraceGoldL0", 8, 0.082, 0.078, 0.035, "BodyPBR", cell="gold_bright",
                    parent=body, location=(0.417, -0.075, 1.175), rotation=(0.95, 0, -0.28))
    mb.add_cylinder("VambraceGoldL1", 8, 0.074, 0.07, 0.03, "BodyPBR", cell="gold_bright",
                    parent=body, location=(0.393, -0.185, 1.088), rotation=(1.0, 0, -0.28))
    mb.add_box("HandL", (0.088, 0.10, 0.092), "BodyPBR", cell="leather",
               parent=body, location=(0.37, -0.245, 1.045), bevel=0.012)
    for j in range(3):
        mb.add_box(f"FingerL{j}", (0.030, 0.072, 0.033), "BodyPBR", cell="leather",
                   parent=body, location=(0.335, -0.285, 1.015 + j * 0.024), rotation=(0.25, -0.2, -0.3))
    mb.add_box("ThumbL", (0.032, 0.065, 0.032), "BodyPBR", cell="leather",
               parent=body, location=(0.405, -0.245, 1.085), rotation=(-0.35, 0, 0.35))
    mb.add_octa("KnuckleGoldL", 0.045, "BodyPBR", cell="gold_bright", parent=body,
                location=(0.335, -0.275, 1.07), scale=(0.35, 0.95, 0.85))

    # ---------------- Octagonal jade buckler (front-left) ----------------
    sx, sy, sz = 0.31, -0.30, 1.05
    mb.add_cylinder("ShieldBacking", 8, 0.258, 0.258, 0.045, "BodyPBR", cell="lacquer_dark",
                    parent=body, location=(sx, sy + 0.024, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ShieldRimGold", 8, 0.25, 0.25, 0.055, "BodyPBR", cell="gold_bright",
                    parent=body, location=(sx, sy + 0.012, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ShieldRimOwner", 8, 0.215, 0.215, 0.062, "OwnerSecondary",
                    parent=body, location=(sx, sy - 0.006, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ShieldFaceJade", 8, 0.186, 0.186, 0.068, "BodyPBR", cell="jade_swirl",
                    parent=body, location=(sx, sy - 0.016, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ShieldInnerRing", 8, 0.125, 0.125, 0.074, "BodyPBR", cell="gold",
                    parent=body, location=(sx, sy - 0.022, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ShieldBossJade", 8, 0.092, 0.092, 0.078, "BodyPBR", cell="jade_bright",
                    parent=body, location=(sx, sy - 0.026, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("ShieldEmblem", 8, 0.056, 0.056, 0.084, "OwnerAccent",
                    parent=body, location=(sx, sy - 0.032, sz), rotation=(math.pi / 2, 0, 0))
    mb.add_octa("ShieldEmblemCore", 0.03, "BodyPBR", cell="gold_bright", parent=body,
                location=(sx, sy - 0.082, sz), scale=(1.0, 0.35, 1.0))
    for k in range(8):
        ang = k * math.pi / 4.0 + math.pi / 8.0
        mb.add_octa(f"ShieldStud{k}", 0.033, "BodyPBR", cell="gold_bright", parent=body,
                    location=(sx + 0.232 * math.cos(ang), sy - 0.012, sz + 0.232 * math.sin(ang)),
                    scale=(0.8, 0.55, 0.8))
    for k in range(4):
        ang = k * math.pi / 2.0 + math.pi / 4.0
        mb.add_octa(f"ShieldPetal{k}", 0.045, "BodyPBR", cell="jade_bright", parent=body,
                    location=(sx + 0.152 * math.cos(ang), sy - 0.044, sz + 0.152 * math.sin(ang)),
                    rotation=(0, 0, ang), scale=(1.25, 0.35, 0.55))

    # ---------------- Head, face & kabuto ----------------
    mb.add_cylinder("Neck", 8, 0.066, 0.072, 0.10, "BodyPBR", cell="cloth_dark",
                    parent=body, location=(0, 0, 1.48))
    mb.add_sphere("Face", 12, 7, 0.118, "BodyPBR", cell="skin", parent=body,
                  location=(0, -0.035, 1.575), scale=(0.90, 0.95, 1.05), smooth=True)
    mb.add_octa("Nose", 0.034, "BodyPBR", cell="skin", parent=body,
                location=(0, -0.142, 1.56), scale=(0.55, 0.8, 0.95), smooth=True)
    mb.add_box("Mouth", (0.055, 0.018, 0.013), "BodyPBR", cell="face_shadow",
               parent=body, location=(0, -0.137, 1.532))
    mb.add_box("BrowRidge", (0.175, 0.045, 0.028), "BodyPBR", cell="skin_shadow",
               parent=body, location=(0, -0.127, 1.622))
    for side in (-1.0, 1.0):
        tag = "L" if side > 0 else "R"
        mb.add_box(f"Eye{tag}", (0.036, 0.02, 0.019), "BodyPBR", cell="eye_dark",
                   parent=body, location=(0.048 * side, -0.132, 1.598))
        mb.add_box(f"Eyebrow{tag}", (0.052, 0.02, 0.015), "BodyPBR", cell="eye_dark",
                   parent=body, location=(0.048 * side, -0.13, 1.628), rotation=(0, 0, -0.12 * side))
        mb.add_octa(f"Ear{tag}", 0.035, "BodyPBR", cell="skin_shadow", parent=body,
                    location=(0.108 * side, -0.02, 1.575), scale=(0.45, 0.7, 1.1))
        mb.add_box(f"HairLock{tag}", (0.036, 0.085, 0.13), "BodyPBR", cell="eye_dark",
                   parent=body, location=(0.117 * side, -0.015, 1.56), rotation=(0.05, 0.1 * side, 0))
        mb.add_box(f"CheekGuard{tag}", (0.048, 0.10, 0.15), "BodyPBR", cell="porcelain",
                   parent=body, location=(0.116 * side, -0.045, 1.565), bevel=0.014)
        mb.add_box(f"CheekGold{tag}", (0.018, 0.085, 0.14), "BodyPBR", cell="gold",
                   parent=body, location=(0.143 * side, -0.052, 1.565))
        mb.add_box(f"Fukigaeshi{tag}", (0.045, 0.125, 0.135), "BodyPBR", cell="porcelain_trim",
                   parent=body, location=(0.187 * side, -0.01, 1.70), rotation=(0, 0.25 * side, 0.35 * side),
                   bevel=0.014)
        mb.add_box(f"FukigaeshiGold{tag}", (0.02, 0.115, 0.028), "BodyPBR", cell="gold_bright",
                   parent=body, location=(0.208 * side, -0.012, 1.735), rotation=(0, 0.25 * side, 0.35 * side))
    mb.add_box("HairBack", (0.15, 0.055, 0.13), "BodyPBR", cell="eye_dark",
               parent=body, location=(0, 0.085, 1.555))
    mb.add_cylinder("KabutoDome", 12, 0.155, 0.075, 0.17, "BodyPBR", cell="porcelain",
                    parent=body, location=(0, 0, 1.705))
    mb.add_cylinder("KabutoTopBand", 12, 0.082, 0.072, 0.035, "BodyPBR", cell="gold",
                    parent=body, location=(0, 0, 1.79))
    mb.add_cylinder("KabutoTehen", 6, 0.036, 0.03, 0.05, "BodyPBR", cell="gold_bright",
                    parent=body, location=(0, 0, 1.825))
    mb.add_octa("KabutoTehenGem", 0.03, "BodyPBR", cell="gold_bright", parent=body,
                location=(0, 0, 1.862), scale=(1.0, 1.0, 0.8))
    mb.add_cylinder("KabutoNeckLow", 12, 0.235, 0.195, 0.058, "BodyPBR", cell="porcelain_trim",
                    parent=body, location=(0, 0.015, 1.578))
    mb.add_cylinder("KabutoNeckMid", 12, 0.205, 0.17, 0.052, "BodyPBR", cell="porcelain_trim",
                    parent=body, location=(0, 0.01, 1.628))
    mb.add_cylinder("KabutoNeckHigh", 12, 0.178, 0.15, 0.046, "BodyPBR", cell="porcelain_dark",
                    parent=body, location=(0, 0.005, 1.672))
    for k in range(8):
        ang = k * math.pi / 4.0 + math.pi / 8.0
        mb.add_octa(f"NeckRivet{k}", 0.024, "BodyPBR", cell="gold_bright", parent=body,
                    location=(0.216 * math.cos(ang), 0.02 + 0.216 * math.sin(ang), 1.582),
                    scale=(0.85, 0.85, 0.7))
    mb.add_box("Visor", (0.238, 0.058, 0.062), "BodyPBR", cell="porcelain_trim",
               parent=body, location=(0, -0.125, 1.665), bevel=0.014)
    mb.add_cylinder("KabutoMedallionRim", 10, 0.058, 0.058, 0.03, "BodyPBR", cell="gold_bright",
                    parent=body, location=(0, -0.158, 1.677), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("KabutoMedallion", 10, 0.043, 0.043, 0.036, "OwnerAccent",
                    parent=body, location=(0, -0.168, 1.677), rotation=(math.pi / 2, 0, 0))
    mb.add_prism(
        "CrescentMaedate",
        [(-0.165, 1.725), (-0.155, 1.80), (-0.10, 1.865), (0.0, 1.90), (0.10, 1.865),
         (0.155, 1.80), (0.165, 1.725), (0.105, 1.79), (0.055, 1.825), (0.0, 1.835),
         (-0.055, 1.825), (-0.105, 1.79)],
        0.028, "BodyPBR", cell="gold_bright", parent=body, location=(0, -0.158, 0.0),
    )

    # ---------------- Standard Halberd ----------------
    weapon = mb.make_empty("Weapon", parent=root, location=(-0.46, -0.12, 1.10))
    mb.add_cylinder("PoleShaft", 8, 0.024, 0.029, 2.08, "BodyPBR", cell="wood",
                    parent=weapon, location=(0, 0, 0.0))
    mb.add_cylinder("PoleGrip", 8, 0.033, 0.033, 0.24, "BodyPBR", cell="leather",
                    parent=weapon, location=(0, 0, -0.01))
    mb.add_cylinder("GripRingLow", 8, 0.038, 0.038, 0.028, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, -0.135))
    mb.add_cylinder("GripRingHigh", 8, 0.038, 0.038, 0.028, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, 0.115))
    mb.add_cylinder("PoleButt", 8, 0.044, 0.026, 0.085, "BodyPBR", cell="gold_bright",
                    parent=weapon, location=(0, 0, -1.045))
    mb.add_octa("PoleButtTip", 0.034, "BodyPBR", cell="gold_bright", parent=weapon,
                location=(0, 0, -1.066), scale_xyz=(0.78, 0.78, 0.92))
    mb.add_cylinder("PoleCollarLow", 8, 0.041, 0.038, 0.065, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, -0.55))
    mb.add_cylinder("PoleCollarMid", 8, 0.042, 0.04, 0.06, "BodyPBR", cell="lacquer_bright",
                    parent=weapon, location=(0, 0, 0.20))
    mb.add_cylinder("PoleCollarHigh", 8, 0.046, 0.044, 0.075, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, 0.89))
    mb.add_prism(
        "HalberdBlade",
        [(-0.015, 0.92), (-0.15, 0.935), (-0.27, 1.03), (-0.325, 1.15), (-0.29, 1.22),
         (-0.215, 1.245), (-0.12, 1.215), (-0.035, 1.14), (0.015, 1.03)],
        0.036, "BodyPBR", cell="steel", parent=weapon, location=(0, 0, 0.0),
    )
    mb.add_prism(
        "HalberdInlay",
        [(-0.035, 0.97), (-0.145, 0.985), (-0.235, 1.06), (-0.26, 1.145), (-0.17, 1.16),
         (-0.075, 1.105), (-0.02, 1.02)],
        0.04, "BodyPBR", cell="gold_bright", parent=weapon, location=(0, 0, 0.0),
    )
    mb.add_prism(
        "HalberdBackSpike",
        [(0.02, 1.07), (0.12, 1.09), (0.075, 1.12), (0.02, 1.145)],
        0.032, "BodyPBR", cell="steel", parent=weapon, location=(0, 0, 0.0),
    )
    mb.add_octa("BladeOrnament", 0.075, "BodyPBR", cell="gold", parent=weapon,
                location=(-0.05, 0, 0.985), scale_xyz=(1.0, 0.4, 1.25))
    # Lotus finial (two petal layers + core + pulsing gem)
    mb.add_cylinder("LotusBase", 8, 0.072, 0.052, 0.045, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, 1.095))
    mb.add_cylinder("LotusNeck", 8, 0.05, 0.038, 0.04, "BodyPBR", cell="gold_bright",
                    parent=weapon, location=(0, 0, 1.145))
    for i in range(8):
        ang = i * math.pi / 4.0
        mb.add_octa(f"LotusOuterPetal{i}", 0.06, "BodyPBR", cell="gold" if i % 2 == 0 else "gold_bright",
                    parent=weapon, location=(0.074 * math.cos(ang), 0.074 * math.sin(ang), 1.205),
                    rotation=(0.6 * math.sin(ang), -0.6 * math.cos(ang), 0.0),
                    scale_xyz=(0.72, 0.4, 1.5))
    for i in range(4):
        ang = i * math.pi / 2.0 + math.pi / 4.0
        mb.add_octa(f"LotusInnerPetal{i}", 0.05, "BodyPBR", cell="gold_bright", parent=weapon,
                    location=(0.042 * math.cos(ang), 0.042 * math.sin(ang), 1.235),
                    rotation=(0.35 * math.sin(ang), -0.35 * math.cos(ang), 0.0),
                    scale_xyz=(0.68, 0.42, 1.5))
    mb.add_octa("LotusBud", 0.062, "BodyPBR", cell="gold", parent=weapon,
                location=(0, 0, 1.265), scale_xyz=(0.86, 0.86, 1.45))
    glow = mb.make_empty("Glow", parent=weapon, location=(0, 0, 1.30))
    mb.add_octa("LotusGem", 0.062, "LotusGlow", parent=glow, location=(0, 0, 0),
                scale_xyz=(0.72, 0.72, 1.2))
    muzzle = mb.make_empty("Muzzle", parent=weapon, location=(-0.305, 0, 1.16))

    # Crossbar, rings & layered notched silk pennant
    mb.add_cylinder("BannerCrossbar", 8, 0.024, 0.024, 0.53, "BodyPBR", cell="gold",
                    parent=weapon, location=(-0.085, 0, 0.96), rotation=(0, math.pi / 2, 0))
    mb.add_octa("CrossbarTipL", 0.05, "BodyPBR", cell="gold_bright", parent=weapon,
                location=(-0.355, 0, 0.96), scale_xyz=(0.85, 0.85, 1.35))
    mb.add_octa("CrossbarTipR", 0.05, "BodyPBR", cell="gold_bright", parent=weapon,
                location=(0.185, 0, 0.96), scale_xyz=(0.85, 0.85, 1.35))
    for i in range(5):
        cx = -0.295 + i * 0.105
        mb.add_cylinder(f"BannerRing{i}", 6, 0.035, 0.035, 0.028, "BodyPBR", cell="gold_bright",
                        parent=weapon, location=(cx, 0, 0.96), rotation=(0, math.pi / 2, 0))
    banner = mb.make_empty("Banner", parent=weapon, location=(-0.09, 0, 0.96))
    strip_lengths = [0.72, 0.81, 0.87, 0.79, 0.68]
    strip_width = 0.088
    start_x = -0.225
    for i, length in enumerate(strip_lengths):
        x0 = start_x + i * strip_width
        x1 = x0 + strip_width
        xm = (x0 + x1) * 0.5
        wave = 0.007 if i % 2 == 0 else -0.007
        mb.add_prism(
            f"BannerStrip{i}",
            [(x0, 0.0), (x1, 0.0), (x1 + wave, -length * 0.35), (x1, -length * 0.72),
             (x1 - 0.008, -length + 0.11), (xm, -length), (x0 + 0.008, -length + 0.11),
             (x0, -length * 0.72), (x0 - wave, -length * 0.35)],
            0.016, "OwnerPrimary", parent=banner, location=(0, -0.024 - 0.004 * (i % 2), 0),
        )
        mb.add_octa(f"BannerTassel{i}", 0.03, "BodyPBR", cell="gold_bright", parent=banner,
                    location=(xm, -0.028, -length - 0.018), scale_xyz=(0.72, 0.72, 1.4))
    mb.add_octa("BannerSealBacking", 0.082, "BodyPBR", cell="gold_bright", parent=banner,
                location=(-0.025, -0.052, -0.29), scale=(1.0, 0.24, 1.0))
    mb.add_octa("BannerSeal", 0.06, "OwnerAccent", parent=banner,
                location=(-0.025, -0.065, -0.29), scale=(1.0, 0.22, 1.0))

    # ---------------- Animation clips (24 fps, start/end at rest) ----------------
    mb.add_clip("idle", {
        "Body": {"location": [(1, (0, 0, 0)), (24, (0, 0, 0.018)), (48, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.12, 1.12, 1.12)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (24, (0.03, 0, 0.015)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "LegL": {"rotation_euler": [(1, (0, 0, 0)), (8, (0.55, 0, 0)), (15, (0, 0, 0)),
                                     (22, (-0.55, 0, 0)), (28, (0, 0, 0))]},
        "LegR": {"rotation_euler": [(1, (0, 0, 0)), (8, (-0.55, 0, 0)), (15, (0, 0, 0)),
                                     (22, (0.55, 0, 0)), (28, (0, 0, 0))]},
        "Body": {"location": [(1, (0, 0, 0)), (8, (0, 0, 0.04)), (15, (0, 0, 0)),
                              (22, (0, 0, 0.04)), (28, (0, 0, 0))],
                 "rotation_euler": [(1, (0, 0, 0)), (8, (0.03, 0, 0.03)), (15, (0, 0, 0)),
                                    (22, (0.03, 0, -0.03)), (28, (0, 0, 0))]},
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (8, (0.04, 0, 0.05)), (15, (0, 0, 0)),
                                      (22, (0.04, 0, -0.05)), (28, (0, 0, 0))]},
    })
    mb.add_clip("attack", {
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.35, 0, 0.18)), (10, (0.55, 0, -0.38)),
                                      (14, (0.20, 0, -0.16)), (18, (0, 0, 0))]},
        "Body": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.12, 0, 0)), (10, (0.20, 0, 0)),
                                    (18, (0, 0, 0))],
                 "location": [(1, (0, 0, 0)), (10, (0, -0.05, 0)), (18, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (5, (1.35, 1.35, 1.35)), (10, (1.7, 1.7, 1.7)),
                           (18, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.12, 0, 0)), (10, (0.18, 0, 0)),
                                      (18, (0, 0, 0))]},
    })
    mb.add_clip("cast", {
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (12, (-0.26, 0, 0)), (24, (-0.26, 0, 0)),
                                      (36, (0, 0, 0))],
                   "location": [(1, (-0.46, -0.12, 1.10)), (12, (-0.46, -0.12, 1.14)),
                                (24, (-0.46, -0.12, 1.14)), (36, (-0.46, -0.12, 1.10))]},
        "Body": {"location": [(1, (0, 0, 0)), (12, (0, 0, 0.08)), (24, (0, 0, 0.08)), (36, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.45, 1.45, 1.45)), (24, (1.35, 1.35, 1.35)),
                           (36, (1, 1, 1))]},
        "Banner": {"scale": [(1, (1, 1, 1)), (12, (1.12, 1.0, 1.08)), (24, (1.10, 1.0, 1.06)),
                             (36, (1, 1, 1))],
                   "rotation_euler": [(1, (0, 0, 0)), (18, (-0.10, 0, 0.04)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Body": {"rotation_euler": [(1, (0, 0, 0)), (12, (-0.35, 0, 0.08)), (30, (-1.10, 0, 0.16))],
                 "location": [(1, (0, 0, 0)), (12, (0, 0.02, -0.10)), (30, (0, 0.12, -0.48))]},
        "LegL": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.55, 0, 0)), (30, (0.95, 0, 0))]},
        "LegR": {"rotation_euler": [(1, (0, 0, 0)), (15, (-0.30, 0, 0)), (30, (-0.55, 0, 0))]},
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.55, 0, 0.25)), (30, (1.35, 0, 0.55))],
                   "location": [(1, (-0.46, -0.12, 1.10)), (30, (-0.58, -0.42, 0.22))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (30, (0.18, 0.18, 0.18))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.35, 0, 0.10))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, 0.0, 1.25),
        "preview_ortho_scale": 2.95,
        "preview_ground_z": -0.01,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
