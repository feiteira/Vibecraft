#!/usr/bin/env python3
"""Builds the Blender-authored earthans.artisan model (unit, <=5000 tris)."""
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


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BodyPBR", "atlas.png", atlas="default", roughness=0.72, metallic=0.06)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.65)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.65)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.65)
    mb.add_solid_material("CarryGlow", "#e8cf77", roughness=0.35, emission_color="#d8e07a", emission_strength=1.0)

    root = mb.make_empty("Root")
    body = mb.make_empty("Body", parent=root, location=(0, 0, 0))

    # ---------------- Legs ----------------
    for sign, leg_name in ((1.0, "LegL"), (-1.0, "LegR")):
        leg = mb.make_empty(leg_name, parent=root, location=(0.145 * sign, 0.0, 0.82))
        mb.add_box(f"{leg_name}_Thigh", (0.175, 0.195, 0.34), "BodyPBR", cell="cloth_indigo",
                   parent=leg, location=(0, 0, -0.19), bevel=0.018)
        mb.add_box(f"{leg_name}_ThighGuard", (0.12, 0.062, 0.24), "BodyPBR", cell="porcelain",
                   parent=leg, location=(0.075 * sign, -0.088, -0.18), rotation=(0, 0, 0.25 * sign),
                   bevel=0.012)
        mb.add_box(f"{leg_name}_Knee", (0.152, 0.165, 0.095), "BodyPBR", cell="porcelain_trim",
                   parent=leg, location=(0, -0.02, -0.36), bevel=0.016)
        mb.add_octa(f"{leg_name}_KneeGold", 0.038, "BodyPBR", cell="gold_bright", parent=leg,
                    location=(0, -0.112, -0.36), scale=(1.0, 0.34, 1.0))
        mb.add_box(f"{leg_name}_Shin", (0.142, 0.152, 0.30), "BodyPBR", cell="cloth_indigo_dark",
                   parent=leg, location=(0, 0, -0.54), bevel=0.014)
        mb.add_box(f"{leg_name}_ShinGuard", (0.118, 0.055, 0.25), "BodyPBR", cell="porcelain",
                   parent=leg, location=(0, -0.09, -0.54), bevel=0.012)
        mb.add_box(f"{leg_name}_ShinTrim", (0.156, 0.166, 0.038), "BodyPBR", cell="gold",
                   parent=leg, location=(0, -0.004, -0.402))
        mb.add_box(f"{leg_name}_AnkleBand", (0.16, 0.17, 0.036), "BodyPBR", cell="gold_bright",
                   parent=leg, location=(0, -0.005, -0.735))
        mb.add_box(f"{leg_name}_Boot", (0.155, 0.26, 0.10), "BodyPBR", cell="leather",
                   parent=leg, location=(0, -0.045, -0.77))
        mb.add_box(f"{leg_name}_ToeCap", (0.15, 0.105, 0.075), "BodyPBR", cell="leather_brown",
                   parent=leg, location=(0, -0.14, -0.785), bevel=0.014)
        mb.add_box(f"{leg_name}_Heel", (0.145, 0.078, 0.075), "BodyPBR", cell="leather_brown",
                   parent=leg, location=(0, 0.058, -0.78))
        mb.add_box(f"{leg_name}_Sole", (0.16, 0.27, 0.035), "BodyPBR", cell="eye_dark",
                   parent=leg, location=(0, -0.045, -0.8025))

    # ---------------- Robe, waist sash, hips & belt tools ----------------
    mb.add_frustum("RobeSkirt", (0.40, 0.27), (0.44, 0.29), 0.40, "BodyPBR", cell="cloth_indigo",
                   parent=body, location=(0, 0, 0.86), bevel=0.015)
    mb.add_prism(
        "RobeFrontPanel",
        [(-0.115, 0.94), (0.115, 0.94), (0.115, 0.62), (0.07, 0.54), (0.0, 0.49), (-0.07, 0.54), (-0.115, 0.62)],
        0.026, "BodyPBR", cell="cloth_indigo_dark", parent=body, location=(0, -0.172, 0.0),
    )
    mb.add_box("RobeFrontTrim", (0.018, 0.018, 0.31), "BodyPBR", cell="gold",
               parent=body, location=(0.105, -0.188, 0.76), rotation=(0, 0.04, 0))
    for sign in (1.0, -1.0):
        tag = "L" if sign > 0 else "R"
        mb.add_box(f"HipGuard{tag}", (0.145, 0.175, 0.18), "BodyPBR", cell="porcelain_trim",
                   parent=body, location=(0.20 * sign, 0.015, 0.865),
                   rotation=(0, 0.12 * sign, 0), bevel=0.014)
        mb.add_octa(f"HipStud{tag}", 0.032, "BodyPBR", cell="gold_bright", parent=body,
                    location=(0.255 * sign, -0.075, 0.88), scale=(0.85, 0.55, 1.0))
        mb.add_box(f"SkirtSide{tag}", (0.10, 0.055, 0.25), "BodyPBR", cell="cloth_weave",
                   parent=body, location=(0.205 * sign, 0.075, 0.77), rotation=(0, -0.08 * sign, 0.25 * sign))
    mb.add_cylinder("WaistSash", 10, 0.25, 0.24, 0.095, "OwnerPrimary",
                    parent=body, location=(0, 0, 0.955), scale=(1.0, 0.72, 1.0))
    mb.add_box("SashKnot", (0.115, 0.095, 0.105), "OwnerPrimary",
               parent=body, location=(0.085, -0.185, 0.94), bevel=0.014)
    mb.add_prism(
        "SashTailA",
        [(0.055, 0.93), (0.115, 0.93), (0.14, 0.68), (0.10, 0.60), (0.045, 0.69)],
        0.026, "OwnerPrimary", parent=body, location=(0, -0.205, 0.0),
    )
    mb.add_prism(
        "SashTailB",
        [(0.12, 0.92), (0.175, 0.91), (0.20, 0.72), (0.165, 0.64), (0.125, 0.72)],
        0.026, "OwnerPrimary", parent=body, location=(0, -0.198, 0.0),
    )
    mb.add_box("BeltBuckle", (0.095, 0.035, 0.075), "BodyPBR", cell="gold_bright",
               parent=body, location=(-0.015, -0.205, 0.955), bevel=0.012)
    mb.add_octa("BeltSeal", 0.04, "OwnerAccent", parent=body,
                location=(-0.015, -0.232, 0.955), scale=(1.0, 0.22, 1.0))
    # Leather belt pouch + hanging tools
    mb.add_box("BeltPouch", (0.115, 0.10, 0.135), "BodyPBR", cell="leather",
               parent=body, location=(-0.21, -0.065, 0.84), bevel=0.014)
    mb.add_box("PouchFlap", (0.12, 0.108, 0.045), "BodyPBR", cell="leather_brown",
               parent=body, location=(-0.21, -0.065, 0.90), bevel=0.010)
    mb.add_octa("PouchClasp", 0.028, "BodyPBR", cell="gold_bright", parent=body,
                location=(-0.21, -0.125, 0.878), scale=(0.9, 0.35, 0.9))
    mb.add_cylinder("BeltHammerHandle", 6, 0.018, 0.020, 0.20, "BodyPBR", cell="wood_light",
                    parent=body, location=(0.215, -0.03, 0.78), rotation=(0.15, 0.2, 0))
    mb.add_box("BeltHammerHead", (0.08, 0.045, 0.045), "BodyPBR", cell="steel",
               parent=body, location=(0.245, -0.05, 0.69), rotation=(0, 0.2, 0.1))
    mb.add_cylinder("BeltWrench", 6, 0.014, 0.014, 0.16, "BodyPBR", cell="gold_dark",
                    parent=body, location=(0.18, 0.045, 0.80), rotation=(-0.2, 0, 0.15))

    # ---------------- Torso & porcelain chest vest ----------------
    mb.add_frustum("RobeTorso", (0.40, 0.27), (0.48, 0.31), 0.47, "BodyPBR", cell="cloth_indigo",
                   parent=body, location=(0, 0, 1.16), bevel=0.016)
    mb.add_box("ChestVestUpper", (0.39, 0.06, 0.20), "BodyPBR", cell="porcelain",
               parent=body, location=(0, -0.165, 1.32), bevel=0.016)
    mb.add_box("ChestVestLower", (0.34, 0.055, 0.17), "BodyPBR", cell="porcelain_trim",
               parent=body, location=(0, -0.16, 1.145), bevel=0.014)
    mb.add_box("ChestVestRimL", (0.02, 0.035, 0.32), "BodyPBR", cell="gold",
               parent=body, location=(0.178, -0.178, 1.24))
    mb.add_box("ChestVestRimR", (0.02, 0.035, 0.32), "BodyPBR", cell="gold",
               parent=body, location=(-0.178, -0.178, 1.24))
    mb.add_box("BackVest", (0.36, 0.05, 0.31), "BodyPBR", cell="porcelain",
               parent=body, location=(0, 0.158, 1.24), bevel=0.014)
    mb.add_cylinder("EmblemRim", 10, 0.125, 0.125, 0.022, "BodyPBR", cell="gold_bright",
                    parent=body, location=(0, -0.192, 1.26), rotation=(math.pi / 2, 0, 0))
    mb.add_cylinder("EmblemDisc", 10, 0.108, 0.108, 0.028, "BodyPBR", cell="emblem_gold",
                    parent=body, location=(0, -0.2, 1.26), rotation=(math.pi / 2, 0, 0))
    mb.add_octa("EmblemSeal", 0.038, "OwnerAccent", parent=body,
                location=(0, -0.222, 1.26), scale=(1.0, 0.22, 1.0))
    mb.add_torus("EmblemRing", 0.117, 0.012, 12, 3, "BodyPBR", cell="gold_bright", parent=body,
                 location=(0, -0.222, 1.26), rotation=(math.pi * 0.5, 0.0, 0.0))
    for sign, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_octa(f"EmblemJade{tag}", 0.034, "BodyPBR", cell="jade_bright", parent=body,
                    location=(0.108 * sign, -0.214, 1.214), scale_xyz=(1.15, 0.36, 0.72))
    for sign in (1.0, -1.0):
        tag = "L" if sign > 0 else "R"
        mb.add_box(f"VestStrap{tag}", (0.045, 0.03, 0.32), "BodyPBR", cell="leather",
                   parent=body, location=(0.13 * sign, -0.2, 1.29), rotation=(0, -0.15 * sign, 0))
        mb.add_octa(f"VestBuckle{tag}", 0.03, "BodyPBR", cell="gold_bright", parent=body,
                    location=(0.155 * sign, -0.215, 1.40), scale=(1.0, 0.35, 1.0))
        mb.add_box(f"HarnessStrap{tag}", (0.045, 0.21, 0.035), "BodyPBR", cell="leather",
                   parent=body, location=(0.125 * sign, 0.045, 1.455), rotation=(-0.3, 0, 0))
        mb.add_octa(f"HarnessRing{tag}", 0.032, "BodyPBR", cell="gold_bright", parent=body,
                    location=(0.125 * sign, 0.15, 1.43), scale=(0.85, 0.55, 1.0))
    mb.add_cylinder("Collar", 10, 0.142, 0.128, 0.11, "BodyPBR", cell="porcelain",
                    parent=body, location=(0, 0, 1.44))
    mb.add_cylinder("CollarGold", 10, 0.148, 0.145, 0.028, "BodyPBR", cell="gold",
                    parent=body, location=(0, 0, 1.398))
    mb.add_cylinder("Neck", 8, 0.060, 0.066, 0.10, "BodyPBR", cell="skin_shadow",
                    parent=body, location=(0, 0, 1.47))

    # ---------------- Jade & porcelain pauldrons ----------------
    # Rounded celadon cabochons set in layered porcelain lames rather than flat slabs.
    for sign in (1.0, -1.0):
        tag = "L" if sign > 0 else "R"
        mb.add_box(f"PauldronBase{tag}", (0.22, 0.255, 0.075), "BodyPBR", cell="porcelain_trim",
                   parent=body, location=(0.292 * sign, 0, 1.405), rotation=(0, 0.28 * sign, 0),
                   bevel=0.028)
        mb.add_icosphere(f"PauldronJade{tag}", 2, 1.0, "BodyPBR", cell="jade_swirl", parent=body,
                         location=(0.300 * sign, 0, 1.462), rotation=(0, 0.28 * sign, 0),
                         scale=(0.096, 0.116, 0.048), smooth=True)
        mb.add_box(f"PauldronTrim{tag}", (0.228, 0.263, 0.026), "BodyPBR", cell="gold",
                   parent=body, location=(0.298 * sign, 0, 1.424), rotation=(0, 0.28 * sign, 0),
                   bevel=0.010)
        mb.add_box(f"PauldronLame{tag}", (0.150, 0.235, 0.050), "BodyPBR", cell="porcelain_trim",
                   parent=body, location=(0.366 * sign, 0, 1.340), rotation=(0, 0.56 * sign, 0),
                   bevel=0.018)
        mb.add_box(f"PauldronEdge{tag}", (0.026, 0.244, 0.040), "BodyPBR", cell="gold_bright",
                   parent=body, location=(0.436 * sign, 0, 1.306), rotation=(0, 0.56 * sign, 0))
        for j, dy in enumerate((-0.086, 0.086)):
            mb.add_octa(f"PauldronStud{tag}{j}", 0.026, "BodyPBR", cell="gold_bright", parent=body,
                        location=(0.278 * sign, dy, 1.486), scale=(1.0, 0.7, 0.60))

    # ---------------- Arms & mechanical gauntlets ----------------
    # Right arm (-X) holds the jade-tipped mattock.
    add_between(mb, "UpperArmR", (-0.31, 0.0, 1.38), (-0.40, -0.06, 1.19), 0.075, 0.066, 8,
                "BodyPBR", cell="porcelain_trim", parent=body)
    mb.add_box("UpperArmPlateR", (0.11, 0.12, 0.15), "BodyPBR", cell="porcelain",
               parent=body, location=(-0.365, -0.035, 1.285), rotation=(0.2, 0.25, 0.15), bevel=0.014)
    mb.add_box("ElbowGuardR", (0.09, 0.10, 0.09), "BodyPBR", cell="bronze",
               parent=body, location=(-0.405, -0.065, 1.19), rotation=(0.15, 0.25, 0.15), bevel=0.012)
    add_between(mb, "ForearmR", (-0.40, -0.06, 1.19), (-0.435, -0.15, 1.055), 0.068, 0.06, 8,
                "BodyPBR", cell="cloth_indigo", parent=body)
    mb.add_box("BracerR", (0.085, 0.075, 0.15), "BodyPBR", cell="porcelain",
               parent=body, location=(-0.42, -0.115, 1.11), rotation=(0.55, 0.2, 0.2), bevel=0.012)
    mb.add_cylinder("CuffR", 8, 0.072, 0.068, 0.035, "BodyPBR", cell="gold",
                    parent=body, location=(-0.435, -0.15, 1.06), rotation=(0.55, 0, 0.25))
    mb.add_box("PalmR", (0.095, 0.105, 0.10), "BodyPBR", cell="gold",
               parent=body, location=(-0.445, -0.16, 1.035), bevel=0.012)
    for j in range(3):
        fz = 1.072 - j * 0.028
        mb.add_box(f"FingerR{j}", (0.032, 0.076, 0.034), "BodyPBR", cell="gold",
                   parent=body, location=(-0.482, -0.178 - j * 0.006, fz),
                   rotation=(0.15, 0.1, 0.25 + j * 0.08))
        mb.add_box(f"FingerJointR{j}", (0.028, 0.045, 0.026), "BodyPBR", cell="bronze",
                   parent=body, location=(-0.486, -0.213 - j * 0.006, fz - 0.006),
                   rotation=(0.2, 0.15, 0.25))
    mb.add_box("ThumbR", (0.034, 0.066, 0.034), "BodyPBR", cell="gold",
               parent=body, location=(-0.412, -0.205, 1.055), rotation=(0.4, 0, -0.4))
    mb.add_box("KnucklePlateR", (0.068, 0.06, 0.045), "BodyPBR", cell="gold_bright",
               parent=body, location=(-0.492, -0.15, 1.07), rotation=(0.15, 0, 0.2), bevel=0.01)

    # Left arm (+X) holds a brass caliper.
    add_between(mb, "UpperArmL", (0.31, 0.0, 1.38), (0.40, -0.05, 1.19), 0.075, 0.066, 8,
                "BodyPBR", cell="porcelain_trim", parent=body)
    mb.add_box("UpperArmPlateL", (0.11, 0.12, 0.15), "BodyPBR", cell="porcelain",
               parent=body, location=(0.365, -0.03, 1.285), rotation=(0.2, -0.25, -0.15), bevel=0.014)
    mb.add_box("ElbowGuardL", (0.09, 0.10, 0.09), "BodyPBR", cell="bronze",
               parent=body, location=(0.405, -0.055, 1.19), rotation=(0.15, -0.25, -0.15), bevel=0.012)
    add_between(mb, "ForearmL", (0.40, -0.05, 1.19), (0.39, -0.17, 1.07), 0.068, 0.06, 8,
                "BodyPBR", cell="cloth_indigo", parent=body)
    mb.add_box("BracerL", (0.085, 0.075, 0.15), "BodyPBR", cell="porcelain",
               parent=body, location=(0.395, -0.115, 1.125), rotation=(0.8, -0.15, -0.15), bevel=0.012)
    mb.add_cylinder("CuffL", 8, 0.072, 0.068, 0.035, "BodyPBR", cell="gold",
                    parent=body, location=(0.39, -0.17, 1.075), rotation=(0.85, 0, -0.2))
    mb.add_box("PalmL", (0.095, 0.105, 0.10), "BodyPBR", cell="gold",
               parent=body, location=(0.39, -0.185, 1.045), bevel=0.012)
    for j in range(3):
        fz = 1.068 - j * 0.024
        mb.add_box(f"FingerL{j}", (0.032, 0.076, 0.034), "BodyPBR", cell="gold",
                   parent=body, location=(0.362 - j * 0.012, -0.228, fz),
                   rotation=(0.25, -0.15, -0.35 - j * 0.08))
        mb.add_box(f"FingerJointL{j}", (0.028, 0.045, 0.026), "BodyPBR", cell="bronze",
                   parent=body, location=(0.352 - j * 0.008, -0.262, fz - 0.004),
                   rotation=(0.3, -0.15, -0.35))
    mb.add_box("ThumbL", (0.034, 0.066, 0.034), "BodyPBR", cell="gold",
               parent=body, location=(0.42, -0.215, 1.075), rotation=(-0.35, 0, 0.4))
    mb.add_box("KnucklePlateL", (0.068, 0.06, 0.045), "BodyPBR", cell="gold_bright",
               parent=body, location=(0.365, -0.235, 1.04), rotation=(0.25, -0.15, -0.3), bevel=0.01)
    # Oversized brass-and-steel drafting caliper held in the left hand.
    caliper_pivot = (0.372, -0.238, 1.012)
    mb.add_octa("CaliperPivot", 0.036, "BodyPBR", cell="bronze", parent=body,
                location=caliper_pivot, scale_xyz=(0.85, 0.55, 0.85))
    add_between(mb, "CaliperArmA", caliper_pivot, (0.418, -0.292, 0.862), 0.014, 0.007, 6,
                "BodyPBR", cell="steel", parent=body, smooth=True)
    add_between(mb, "CaliperArmB", caliper_pivot, (0.316, -0.294, 0.876), 0.014, 0.007, 6,
                "BodyPBR", cell="gold_bright", parent=body, smooth=True)
    mb.add_octa("CaliperTipA", 0.020, "BodyPBR", cell="steel", parent=body,
                location=(0.422, -0.294, 0.846), scale_xyz=(0.65, 0.55, 1.35))
    mb.add_octa("CaliperTipB", 0.020, "BodyPBR", cell="steel", parent=body,
                location=(0.312, -0.296, 0.860), scale_xyz=(0.65, 0.55, 1.35))

    # ---------------- Woven back pannier with glowing contents ----------------
    pannier = mb.make_empty("Pannier", parent=body, location=(0, 0.27, 1.17))
    mb.add_frustum("PannierBasket", (0.30, 0.20), (0.36, 0.24), 0.40, "BodyPBR", cell="pannier_weave",
                   parent=pannier, location=(0, 0, 0.0), bevel=0.018)
    mb.add_box("PannierWeaveBand", (0.335, 0.225, 0.04), "BodyPBR", cell="pannier_weave_dark",
               parent=pannier, location=(0, 0, -0.12))
    mb.add_box("PannierRopeBand", (0.32, 0.215, 0.035), "BodyPBR", cell="rope",
               parent=pannier, location=(0, 0, 0.06))
    mb.add_box("PannierRim", (0.395, 0.275, 0.06), "OwnerSecondary",
               parent=pannier, location=(0, 0, 0.205), bevel=0.014)
    mb.add_box("PannierStrapL", (0.045, 0.255, 0.385), "OwnerSecondary",
               parent=pannier, location=(0.115, 0, 0.005))
    mb.add_box("PannierStrapR", (0.045, 0.255, 0.385), "OwnerSecondary",
               parent=pannier, location=(-0.115, 0, 0.005))
    for sign in (1.0, -1.0):
        tag = "L" if sign > 0 else "R"
        mb.add_cylinder(f"PannierFrame{tag}", 6, 0.018, 0.016, 0.44, "BodyPBR", cell="wood_light",
                        parent=pannier, location=(0.175 * sign, 0.105, 0.01))
        mb.add_octa(f"PannierRivet{tag}", 0.03, "BodyPBR", cell="gold_bright", parent=pannier,
                    location=(0.15 * sign, -0.145, 0.20), scale=(1.0, 0.35, 1.0))
    mb.add_octa("PannierLatch", 0.036, "OwnerAccent", parent=pannier,
                location=(0, -0.205, 0.15), scale=(1.0, 0.3, 1.0))
    glow = mb.make_empty("Glow", parent=pannier, location=(0, 0.0, 0.245))
    mb.add_cylinder("GlowCanisterA", 8, 0.052, 0.048, 0.13, "CarryGlow",
                    parent=glow, location=(0.075, 0.0, -0.04))
    mb.add_cylinder("GlowCanisterB", 8, 0.045, 0.04, 0.11, "CarryGlow",
                    parent=glow, location=(-0.075, 0.01, -0.02))
    mb.add_sphere("GlowSoil", 8, 5, 0.064, "CarryGlow", parent=glow,
                  location=(0.0, -0.02, 0.03), scale=(1.15, 0.9, 0.82), smooth=True)
    mb.add_cylinder("CanisterCapA", 8, 0.042, 0.036, 0.026, "BodyPBR", cell="gold_bright",
                    parent=glow, location=(0.075, 0.0, 0.035))
    mb.add_cylinder("CanisterCapB", 8, 0.036, 0.03, 0.024, "BodyPBR", cell="gold_bright",
                    parent=glow, location=(-0.075, 0.01, 0.045))
    for i in range(3):
        ang = i * 2.0 * math.pi / 3.0 + 0.4
        mb.add_octa(f"PannierMote{i}", 0.022, "CarryGlow", parent=glow,
                    location=(0.11 * math.cos(ang), 0.10 * math.sin(ang), 0.10 + 0.02 * i),
                    scale=(0.85, 0.85, 1.25), smooth=True)

    # ---------------- Head, hair, goggles & wide conical hat ----------------
    mb.add_sphere("Face", 12, 7, 0.122, "BodyPBR", cell="skin", parent=body,
                  location=(0, -0.040, 1.580), scale=(0.92, 0.95, 1.04), smooth=True)
    add_between(mb, "NoseBridge", (0.0, -0.140, 1.632), (0.0, -0.152, 1.588), 0.011, 0.016, 6,
                "BodyPBR", cell="skin", parent=body, smooth=True)
    mb.add_icosphere("Nose", 1, 1.0, "BodyPBR", cell="skin", parent=body,
                     location=(0, -0.156, 1.574), scale=(0.022, 0.027, 0.032), smooth=True)
    mb.add_box("Mouth", (0.044, 0.016, 0.009), "BodyPBR", cell="face_shadow",
               parent=body, location=(0, -0.148, 1.538))
    for side, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_box(f"MouthCorner{tag}", (0.014, 0.016, 0.010), "BodyPBR", cell="face_shadow",
                   parent=body, location=(0.026 * side, -0.145, 1.543),
                   rotation=(0.0, 0.45 * side, 0.0))
        mb.add_icosphere(f"Eye{tag}", 1, 1.0, "BodyPBR", cell="eye_dark", parent=body,
                         location=(0.048 * side, -0.140, 1.610), scale=(0.029, 0.014, 0.019),
                         smooth=True)
        mb.add_octa(f"EyeGlint{tag}", 0.008, "BodyPBR", cell="porcelain", parent=body,
                    location=(0.054 * side, -0.152, 1.617), scale_xyz=(1.0, 0.6, 1.0))
        mb.add_box(f"Eyebrow{tag}", (0.046, 0.014, 0.010), "BodyPBR", cell="hair_dark", parent=body,
                   location=(0.048 * side, -0.139, 1.642), rotation=(0.04, 0.10 * side, 0.0))
        mb.add_octa(f"Ear{tag}", 0.035, "BodyPBR", cell="skin_shadow", parent=body,
                    location=(0.112 * side, -0.020, 1.580), scale=(0.45, 0.7, 1.1))
        mb.add_box(f"SideLock{tag}", (0.030, 0.070, 0.135), "BodyPBR", cell="hair_dark",
                   parent=body, location=(0.113 * side, 0.006, 1.558), rotation=(0.05, 0.0, 0.08 * side))
    mb.add_box("HairBack", (0.160, 0.060, 0.140), "BodyPBR", cell="hair_dark",
               parent=body, location=(0, 0.082, 1.565))
    # Brass caliper goggles pushed up onto the forehead.
    mb.add_cylinder("GoggleStrap", 12, 0.128, 0.124, 0.036, "BodyPBR", cell="leather",
                    parent=body, location=(0, -0.005, 1.692))
    for side, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_cylinder(f"GoggleRim{tag}", 10, 0.049, 0.049, 0.030, "BodyPBR", cell="gold_bright",
                        parent=body, location=(0.054 * side, -0.136, 1.702),
                        rotation=(math.pi / 2, 0, 0))
        mb.add_cylinder(f"GoggleLens{tag}", 10, 0.036, 0.036, 0.036, "BodyPBR", cell="goggle_lens",
                        parent=body, location=(0.054 * side, -0.146, 1.702),
                        rotation=(math.pi / 2, 0, 0))
        mb.add_octa(f"GoggleGlint{tag}", 0.012, "BodyPBR", cell="porcelain", parent=body,
                    location=(0.044 * side, -0.166, 1.714), scale_xyz=(1.0, 0.5, 1.0))
        mb.add_octa(f"GoggleKnob{tag}", 0.024, "BodyPBR", cell="gold", parent=body,
                    location=(0.106 * side, -0.125, 1.702), scale=(0.65, 0.65, 0.65))
    mb.add_box("GoggleBridge", (0.032, 0.028, 0.022), "BodyPBR", cell="gold",
               parent=body, location=(0, -0.162, 1.702))
    # Wide lacquered conical sun-hat, lifted slightly so the face reads in shade.
    mb.add_cylinder("HatCone", 16, 0.430, 0.065, 0.230, "BodyPBR", cell="lacquer_bright",
                    parent=body, location=(0, 0, 1.905))
    mb.add_cylinder("HatUnderside", 16, 0.410, 0.128, 0.045, "BodyPBR", cell="lacquer_dark",
                    parent=body, location=(0, 0, 1.782))
    mb.add_torus("HatGoldRim", 0.434, 0.020, 16, 4, "BodyPBR", cell="gold_bright",
                 parent=body, location=(0, 0, 1.793))
    mb.add_cylinder("HatRibbonBand", 16, 0.396, 0.366, 0.050, "OwnerPrimary",
                    parent=body, location=(0, 0, 1.832))
    for i in range(8):
        ang = math.radians(i * 45.0)
        p0 = (0.122 * math.cos(ang), 0.122 * math.sin(ang), 1.992)
        p1 = (0.374 * math.cos(ang), 0.374 * math.sin(ang), 1.836)
        add_box_between(mb, f"HatSensorStrip{i}", p0, p1, 0.020, 0.010, "BodyPBR",
                        cell="gold_bright", parent=body)
    mb.add_torus("HatCircuitRing", 0.228, 0.008, 16, 3, "BodyPBR", cell="gold",
                 parent=body, location=(0, 0, 1.922))
    mb.add_octa("HatEmblemBacking", 0.090, "BodyPBR", cell="gold_bright", parent=body,
                location=(0, -0.288, 1.888), rotation=(-0.62, 0, 0), scale=(1.0, 0.24, 1.0))
    mb.add_octa("HatEmblem", 0.060, "OwnerAccent", parent=body,
                location=(0, -0.304, 1.882), rotation=(-0.62, 0, 0), scale=(1.0, 0.22, 1.0))
    mb.add_cylinder("HatFinialBase", 8, 0.078, 0.045, 0.060, "BodyPBR", cell="gold",
                    parent=body, location=(0, 0, 2.045))
    mb.add_octa("HatFinial", 0.045, "BodyPBR", cell="gold_bright", parent=body,
                location=(0, 0, 2.095), scale=(1.0, 1.0, 0.9))
    # OwnerPrimary hat ribbon tails trailing behind the raised hat.
    mb.add_prism(
        "HatRibbonTailA",
        [(0.045, 1.790), (0.090, 1.785), (0.160, 1.610), (0.120, 1.510), (0.080, 1.620)],
        0.018, "OwnerPrimary", parent=body, location=(0, 0.30, 0.0),
    )
    mb.add_prism(
        "HatRibbonTailB",
        [(0.105, 1.780), (0.150, 1.770), (0.235, 1.590), (0.190, 1.480), (0.160, 1.600)],
        0.018, "OwnerPrimary", parent=body, location=(0, 0.27, 0.0),
    )

    # ---------------- Multi-tool jade-tipped mattock ----------------
    weapon = mb.make_empty("Weapon", parent=body, location=(-0.44, -0.16, 1.04))
    mb.add_cylinder("MattockShaft", 8, 0.022, 0.026, 0.88, "BodyPBR", cell="wood_light",
                    parent=weapon, location=(0, 0, 0.02))
    mb.add_cylinder("MattockGrip", 8, 0.030, 0.030, 0.20, "BodyPBR", cell="leather",
                    parent=weapon, location=(0, 0, -0.01))
    mb.add_cylinder("MattockBandLow", 8, 0.032, 0.032, 0.028, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, -0.13))
    mb.add_cylinder("MattockBandHigh", 8, 0.032, 0.032, 0.028, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, 0.12))
    mb.add_octa("MattockPommel", 0.036, "BodyPBR", cell="gold_bright", parent=weapon,
                location=(0, 0, -0.43), scale=(0.85, 0.85, 1.2))
    mb.add_cylinder("MattockCollar", 8, 0.054, 0.042, 0.070, "BodyPBR", cell="gold",
                    parent=weapon, location=(0, 0, 0.405))
    mb.add_prism(
        "MattockAdze",
        [(0.000, 0.372), (0.150, 0.352), (0.256, 0.424), (0.214, 0.520), (0.078, 0.490), (0.000, 0.458)],
        0.042, "BodyPBR", cell="steel", parent=weapon, location=(0, 0, 0.0),
    )
    mb.add_prism(
        "MattockPick",
        [(0.000, 0.402), (-0.175, 0.352), (-0.258, 0.390), (-0.168, 0.454), (0.000, 0.470)],
        0.042, "BodyPBR", cell="steel", parent=weapon, location=(0, 0, 0.0),
    )
    mb.add_octa("MattockJadeTip", 0.060, "BodyPBR", cell="jade_bright", parent=weapon,
                location=(-0.258, 0, 0.386), rotation=(0, 0.85, 0), scale_xyz=(1.20, 0.55, 0.78))
    mb.add_octa("MattockAdzeTip", 0.034, "BodyPBR", cell="jade_bright", parent=weapon,
                location=(0.250, 0, 0.474), rotation=(0, -0.55, 0), scale_xyz=(0.55, 0.50, 1.05))
    mb.add_octa("MattockHeadOrnament", 0.048, "BodyPBR", cell="gold_bright", parent=weapon,
                location=(0.0, 0, 0.440), scale=(1.0, 0.5, 1.0))
    muzzle = mb.make_empty("Muzzle", parent=weapon, location=(-0.268, 0.0, 0.40))

    # ---------------- Animation clips (24 fps, start/end at rest) ----------------
    mb.add_clip("idle", {
        "Body": {"location": [(1, (0, 0, 0)), (24, (0, 0, 0.016)), (48, (0, 0, 0))],
                 "rotation_euler": [(1, (0, 0, 0)), (24, (0.015, 0, 0)), (48, (0, 0, 0))]},
        "Pannier": {"rotation_euler": [(1, (0, 0, 0)), (24, (0.025, 0, 0.02)), (48, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.10, 1.10, 1.10)), (48, (1, 1, 1))]},
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (24, (0.03, 0, 0.02)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "LegL": {"rotation_euler": [(1, (0, 0, 0)), (8, (0.55, 0, 0)), (15, (0, 0, 0)),
                                     (22, (-0.55, 0, 0)), (28, (0, 0, 0))]},
        "LegR": {"rotation_euler": [(1, (0, 0, 0)), (8, (-0.55, 0, 0)), (15, (0, 0, 0)),
                                     (22, (0.55, 0, 0)), (28, (0, 0, 0))]},
        "Body": {"location": [(1, (0, 0, 0)), (8, (0, 0, 0.04)), (15, (0, 0, 0)),
                              (22, (0, 0, 0.04)), (28, (0, 0, 0))],
                 "rotation_euler": [(1, (0, 0, 0)), (8, (0.035, 0, 0.025)), (15, (0, 0, 0)),
                                    (22, (0.035, 0, -0.025)), (28, (0, 0, 0))]},
        "Pannier": {"rotation_euler": [(1, (0, 0, 0)), (8, (-0.04, 0, 0.02)), (15, (0, 0, 0)),
                                        (22, (-0.04, 0, -0.02)), (28, (0, 0, 0))]},
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (8, (0.05, 0, 0.04)), (15, (0, 0, 0)),
                                      (22, (0.05, 0, -0.04)), (28, (0, 0, 0))]},
    })
    mb.add_clip("attack", {
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.55, 0, 0.22)), (10, (0.85, 0, -0.35)),
                                      (14, (0.28, 0, -0.12)), (18, (0, 0, 0))]},
        "Body": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.14, 0, 0)), (10, (0.22, 0, 0)),
                                    (18, (0, 0, 0))],
                 "location": [(1, (0, 0, 0)), (10, (0, -0.045, 0)), (18, (0, 0, 0))]},
        "Pannier": {"rotation_euler": [(1, (0, 0, 0)), (5, (0.09, 0, 0.03)), (10, (-0.12, 0, -0.04)),
                                        (18, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (5, (1.3, 1.3, 1.3)), (10, (1.45, 1.45, 1.45)),
                           (18, (1, 1, 1))]},
    })
    mb.add_clip("cast", {
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (12, (-0.45, 0, 0.1)), (24, (-0.45, 0, 0.1)),
                                      (36, (0, 0, 0))],
                   "location": [(1, (-0.44, -0.16, 1.04)), (12, (-0.44, -0.16, 1.10)),
                                (24, (-0.44, -0.16, 1.10)), (36, (-0.44, -0.16, 1.04))]},
        "Body": {"location": [(1, (0, 0, 0)), (12, (0, 0, 0.07)), (24, (0, 0, 0.07)), (36, (0, 0, 0))],
                 "rotation_euler": [(1, (0, 0, 0)), (18, (-0.05, 0, 0)), (36, (0, 0, 0))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.5, 1.5, 1.5)), (24, (1.4, 1.4, 1.4)), (36, (1, 1, 1))]},
        "Pannier": {"rotation_euler": [(1, (0, 0, 0)), (18, (-0.06, 0, 0.03)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Body": {"rotation_euler": [(1, (0, 0, 0)), (12, (-0.35, 0, 0.08)), (30, (-1.05, 0, 0.18))],
                 "location": [(1, (0, 0, 0)), (12, (0, 0.02, -0.10)), (30, (0, 0.12, -0.46))]},
        "LegL": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.55, 0, 0)), (30, (0.95, 0, 0))]},
        "LegR": {"rotation_euler": [(1, (0, 0, 0)), (15, (-0.30, 0, 0)), (30, (-0.55, 0, 0))]},
        "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.55, 0, 0.25)), (30, (1.3, 0, 0.5))],
                   "location": [(1, (-0.44, -0.16, 1.04)), (30, (-0.56, -0.44, 0.24))]},
        "Pannier": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.2, 0, 0.12))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (30, (0.2, 0.2, 0.2))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, 0.0, 1.05),
        "preview_ortho_scale": 2.55,
        "preview_ground_z": -0.01,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
