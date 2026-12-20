#!/usr/bin/env python3
"""Builds the Blender-authored choir.forager model (worker, <=5000 tris).

A stocky badger-pangolin forager with layered ivory back scutes, clear badger
face markings, twin root-wicker seed panniers lashed to a team-coloured saddle
harness, a branching bioluminescent lichen crest (Glow) and a root-digging fork
tucked behind the shoulder (Weapon / Muzzle).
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


def _counter(prefix: str):
    counts: dict[str, int] = {}

    def name(tag: str) -> str:
        counts[tag] = counts.get(tag, 0) + 1
        return f"{prefix}_{tag}_{counts[tag]}"

    return name


def _between(mb, name, p0, p1, r0, r1, verts, cell, parent=None, cap=True, smooth=False,
             material="BodyPBR"):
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


def _leaf_pts(length=0.22, width=0.085, base=0.0):
    return [
        (-width * 0.30, base),
        (-width * 0.50, base + length * 0.36),
        (-width * 0.42, base + length * 0.70),
        (0.0, base + length),
        (width * 0.42, base + length * 0.70),
        (width * 0.50, base + length * 0.36),
        (width * 0.30, base),
    ]


def _basket_leaf(mb, name, parent, loc, rot, cell, length=0.20, width=0.08):
    return mb.add_prism(name, _leaf_pts(length, width), 0.014, "BodyPBR", cell=cell,
                        parent=parent, location=loc, rotation=rot)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BodyPBR", "atlas.png", atlas="default", roughness=0.80, metallic=0.02)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.74)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.72)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.66)
    mb.add_solid_material("EmissiveGlow", "#6ff0b4", roughness=0.32,
                          emission_color="#6ff0b4", emission_strength=1.25)
    mb.add_solid_material("EmissiveAccent", "#ffb45e", roughness=0.34,
                          emission_color="#ffb45e", emission_strength=1.05)

    N = _counter("Fg")
    root = mb.make_empty("Root")
    body = mb.make_empty("Body", parent=root, location=(0.0, 0.0, 0.0))

    # ------------------------------------------------------------------ legs
    # LegL / LegR each carry a front and hind leg (front stance is narrower).
    leg_l, leg_r = (None, None)
    hip_x = 0.245
    hip_z = 0.75
    leg_l = mb.make_empty("LegL", parent=root, location=(hip_x, 0.0, hip_z))
    leg_r = mb.make_empty("LegR", parent=root, location=(-hip_x, 0.0, hip_z))
    for s, leg, tag in ((1.0, leg_l, "L"), (-1.0, leg_r, "R")):
        # Front digging leg
        fy = -0.25
        _between(mb, N(f"foreUpper{tag}"), (0.0, fy, 0.05), (s * 0.025, fy - 0.03, -0.27),
                 0.112, 0.084, 8, "fur_mid", parent=leg, smooth=True)
        mb.add_icosphere(N(f"foreKnee{tag}"), 1, 0.084, "BodyPBR", cell="fur_roan", parent=leg,
                         location=(s * 0.025, fy - 0.03, -0.28), scale=(1.0, 1.08, 1.02), smooth=True)
        _between(mb, N(f"foreShin{tag}"), (s * 0.025, fy - 0.03, -0.28), (s * 0.02, fy - 0.065, -0.585),
                 0.080, 0.060, 7, "stripe_dark", parent=leg, smooth=True)
        # woven ankle band + coral bead
        _between(mb, N(f"foreAnkle{tag}"), (s * 0.022, fy - 0.051, -0.50), (s * 0.021, fy - 0.059, -0.55),
                 0.071, 0.068, 7, "rope", parent=leg)
        mb.add_icosphere(N(f"foreAnkleBead{tag}"), 1, 0.028, "BodyPBR", cell="bead_coral", parent=leg,
                         location=(s * 0.022 + s * 0.074, fy - 0.075, -0.525), smooth=True)
        mb.add_icosphere(N(f"forePaw{tag}"), 1, 1.0, "BodyPBR", cell="fur_dark", parent=leg,
                         location=(s * 0.02, fy - 0.095, -0.667), scale=(0.128, 0.165, 0.083),
                         smooth=True)
        # Four articulated ivory digging claws.
        for ci, dx in enumerate((-0.082, -0.028, 0.028, 0.082)):
            x = s * 0.02 + dx * 0.86
            _between(mb, N(f"foreClaw{tag}{ci}"), (x, fy - 0.175, -0.662),
                     (s * 0.02 + dx * 1.16, fy - 0.305 + abs(dx) * 0.28, -0.706),
                     0.032, 0.006, 5, "claw_bone", parent=leg)
        # Hind leg (slightly heavier haunch)
        hy = 0.31
        _between(mb, N(f"hindUpper{tag}"), (0.0, hy, 0.05), (s * 0.035, hy + 0.025, -0.27),
                 0.125, 0.088, 8, "fur_mid", parent=leg, smooth=True)
        mb.add_icosphere(N(f"hindKnee{tag}"), 1, 0.09, "BodyPBR", cell="fur_dark", parent=leg,
                         location=(s * 0.035, hy + 0.03, -0.28), scale=(1.0, 1.10, 1.0), smooth=True)
        _between(mb, N(f"hindShin{tag}"), (s * 0.035, hy + 0.03, -0.28), (s * 0.03, hy + 0.055, -0.58),
                 0.083, 0.060, 7, "fur_dark", parent=leg, smooth=True)
        mb.add_icosphere(N(f"hindPaw{tag}"), 1, 1.0, "BodyPBR", cell="fur_dark", parent=leg,
                         location=(s * 0.03, hy + 0.005, -0.667), scale=(0.118, 0.162, 0.083),
                         smooth=True)
        for ci, dx in enumerate((-0.060, 0.0, 0.060)):
            x = s * 0.03 + dx * 0.85
            _between(mb, N(f"hindClaw{tag}{ci}"), (x, hy - 0.085, -0.668),
                     (s * 0.03 + dx * 1.15, hy - 0.195, -0.704),
                     0.027, 0.005, 5, "claw_bone", parent=leg)

    # ------------------------------------------------------------------ torso
    # Overlapping hunched torso masses.
    mb.add_icosphere(N("rump"), 2, 1.0, "BodyPBR", cell="fur_dark", parent=body,
                     location=(0.0, 0.30, 1.035), scale=(0.345, 0.335, 0.305), smooth=True)
    mb.add_icosphere(N("barrel"), 2, 1.0, "BodyPBR", cell="fur_mid", parent=body,
                     location=(0.0, 0.01, 1.095), scale=(0.375, 0.405, 0.345), smooth=True)
    mb.add_icosphere(N("chest"), 2, 1.0, "BodyPBR", cell="fur_mid", parent=body,
                     location=(0.0, -0.275, 1.135), scale=(0.375, 0.345, 0.345), smooth=True)
    # Pale badger belly and chest bib.
    mb.add_icosphere(N("belly"), 1, 1.0, "BodyPBR", cell="fur_cream", parent=body,
                     location=(0.0, -0.07, 0.895), scale=(0.245, 0.385, 0.185), smooth=True)
    mb.add_icosphere(N("bib"), 2, 1.0, "BodyPBR", cell="fur_cream", parent=body,
                     location=(0.0, -0.492, 0.935), scale=(0.195, 0.130, 0.185), smooth=True)

    # Layered ivory pangolin scutes over hump and rump.
    scutes = [
        ((0.0, -0.255, 1.395), (0.290, 0.165, 0.076), (-0.32, 0.0, 0.0), "scute_bone"),
        ((0.0, -0.105, 1.445), (0.250, 0.145, 0.070), (-0.08, 0.0, 0.0), "scute_warm"),
        ((0.215, -0.215, 1.330), (0.130, 0.170, 0.064), (-0.16, 0.60, -0.15), "scute_warm"),
        ((-0.215, -0.215, 1.330), (0.130, 0.170, 0.064), (-0.16, -0.60, 0.15), "scute_warm"),
        ((0.0, 0.305, 1.365), (0.275, 0.160, 0.076), (0.34, 0.0, 0.0), "scute_warm"),
        ((0.0, 0.445, 1.265), (0.235, 0.140, 0.066), (0.62, 0.0, 0.0), "scute_bone"),
        ((0.0, 0.535, 1.135), (0.195, 0.120, 0.058), (0.92, 0.0, 0.0), "scute_dark"),
        ((0.205, 0.300, 1.295), (0.120, 0.155, 0.060), (0.28, 0.66, -0.18), "scute_bone"),
        ((-0.205, 0.300, 1.295), (0.120, 0.155, 0.060), (0.28, -0.66, 0.18), "scute_bone"),
    ]
    for i, (loc, sc, rot, cell) in enumerate(scutes):
        mb.add_icosphere(N(f"scute{i}"), 1, 1.0, "BodyPBR", cell=cell, parent=body,
                         location=loc, rotation=rot, scale=sc, smooth=True)
    # Small ivory ridge knobs on the hump plates.
    for i, (loc, sc) in enumerate((((0.0, -0.25, 1.455), (0.045, 0.075, 0.032)),
                                    ((0.0, 0.305, 1.425), (0.040, 0.070, 0.030)))):
        mb.add_icosphere(N(f"scuteKeel{i}"), 1, 1.0, "BodyPBR", cell="claw_bone", parent=body,
                         location=loc, scale=sc, smooth=True)

    # ------------------------------------------------------------------ tail
    tail = mb.make_empty("Tail", parent=body, location=(0.0, 0.555, 1.035))
    T = tail
    mb.add_icosphere(N("tailBase"), 1, 0.12, "BodyPBR", cell="fur_dark", parent=T,
                     location=(0.0, 0.0, 0.0), scale=(0.95, 1.0, 0.98), smooth=True)
    mb.add_icosphere(N("tailMid"), 1, 0.148, "BodyPBR", cell="stripe_dark", parent=T,
                     location=(0.018, 0.070, 0.038), scale=(0.98, 0.92, 0.95), smooth=True)
    mb.add_icosphere(N("tailPuff"), 1, 0.140, "BodyPBR", cell="fur_roan", parent=T,
                     location=(0.042, 0.132, 0.044), scale=(0.98, 0.90, 0.94), smooth=True)
    mb.add_icosphere(N("tailTip"), 1, 0.102, "BodyPBR", cell="fur_cream", parent=T,
                     location=(0.065, 0.186, 0.014), scale=(0.95, 0.92, 0.92), smooth=True)

    # ---------------------------------------------------------- saddle harness
    # Draped team-coloured caparison valances (front & rear) with secondary
    # borders and accent medallions.
    valance = [(-0.225, 0.100), (0.225, 0.100), (0.236, -0.015), (0.155, -0.108),
               (0.068, -0.112), (0.0, -0.170), (-0.068, -0.112), (-0.155, -0.108),
               (-0.236, -0.015)]
    valance_border = [(x * 1.075, z * 1.095 + (0.004 if z > 0 else -0.006)) for x, z in valance]
    # Front (chest) valance sits in front of the pale chest bib.
    mb.add_prism(N("frontTrim"), valance_border, 0.026, "OwnerSecondary", parent=body,
                 location=(0.0, -0.606, 1.282), rotation=(-0.08, 0.0, 0.0))
    mb.add_prism(N("frontValance"), valance, 0.036, "OwnerPrimary", parent=body,
                 location=(0.0, -0.626, 1.286), rotation=(-0.08, 0.0, 0.0))
    mb.add_octa(N("frontSealBase"), 0.088, "BodyPBR", cell="bead_gold", parent=body,
                location=(0.0, -0.674, 1.224), rotation=(-0.08, 0.0, 0.0),
                scale_xyz=(1.0, 0.34, 1.16))
    mb.add_octa(N("frontSeal"), 0.060, "OwnerAccent", parent=body,
                location=(0.0, -0.696, 1.225), rotation=(-0.08, 0.0, 0.0),
                scale_xyz=(1.0, 0.30, 1.16))
    # Rear valance follows the curve of the rump.
    mb.add_prism(N("rearTrim"), valance_border, 0.026, "OwnerSecondary", parent=body,
                 location=(0.0, 0.476, 1.270), rotation=(0.48, 0.0, 0.0))
    mb.add_prism(N("rearValance"), valance, 0.036, "OwnerPrimary", parent=body,
                 location=(0.0, 0.494, 1.280), rotation=(0.48, 0.0, 0.0))
    mb.add_octa(N("rearSealBase"), 0.086, "BodyPBR", cell="bead_gold", parent=body,
                location=(0.0, 0.516, 1.300), rotation=(0.48, 0.0, 0.0),
                scale_xyz=(1.0, 0.34, 1.16))
    mb.add_octa(N("rearSeal"), 0.058, "OwnerAccent", parent=body,
                location=(0.0, 0.536, 1.318), rotation=(0.48, 0.0, 0.0),
                scale_xyz=(1.0, 0.30, 1.16))
    # Rounded saddle cushion along the spine.
    mb.add_icosphere(N("saddlePad"), 2, 1.0, "OwnerPrimary", parent=body,
                     location=(0.0, 0.080, 1.438), rotation=(0.06, 0.0, 0.0),
                     scale=(0.250, 0.195, 0.055), smooth=True)
    mb.add_box(N("saddleBand"), (0.380, 0.056, 0.036), "OwnerSecondary", parent=body,
               location=(0.0, 0.080, 1.482), rotation=(0.06, 0.0, 0.0))
    mb.add_octa(N("saddleStud"), 0.050, "OwnerAccent", parent=body,
                location=(0.0, 0.080, 1.503), rotation=(0.06, 0.0, 0.0),
                scale_xyz=(1.0, 0.92, 0.28))

    # ------------------------------------------------------------- panniers
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        pan = mb.make_empty(f"Pannier{tag}", parent=body, location=(s * 0.492, 0.085, 0.985))
        pan.rotation_euler = (0.0, s * 0.12, 0.0)
        out = s  # outward direction in the pan's local space
        # Wicker basket body, dark bands and thick rim.
        mb.add_cylinder(N(f"basket{tag}"), 10, 0.165, 0.205, 0.34, "BodyPBR", cell="wicker",
                        parent=pan, location=(0.0, 0.0, 0.0))
        mb.add_cylinder(N(f"basketBaseBand{tag}"), 10, 0.185, 0.190, 0.052, "BodyPBR",
                        cell="wicker_dark", parent=pan, location=(0.0, 0.0, -0.118))
        mb.add_cylinder(N(f"basketTopBand{tag}"), 10, 0.204, 0.209, 0.040, "BodyPBR",
                        cell="wicker_dark", parent=pan, location=(0.0, 0.0, 0.065))
        mb.add_torus(N(f"basketRim{tag}"), 0.208, 0.027, 12, 3, "BodyPBR", cell="wicker_light",
                     parent=pan, location=(0.0, 0.0, 0.170))
        # Two bent root staves on the outer face.
        for si, yy in enumerate((-0.085, 0.085)):
            _between(mb, N(f"basketStave{tag}{si}"), (out * 0.150, yy * 0.92, -0.155),
                     (out * 0.192, yy * 1.05, 0.185), 0.015, 0.013, 5, "root_light", parent=pan)
        # Team-coloured cloth banner lashed to the outer face.
        banner = [(-0.132, 0.142), (0.132, 0.142), (0.150, 0.030), (0.108, -0.095),
                  (0.0, -0.165), (-0.108, -0.095), (-0.150, 0.030)]
        banner_border = [(x * 1.09, z * 1.075 + (0.006 if z > 0 else -0.004)) for x, z in banner]
        mb.add_prism(N(f"basketTrim{tag}"), banner_border, 0.014, "OwnerSecondary", parent=pan,
                     location=(out * 0.210, 0.0, -0.012), rotation=(0.0, 0.0, math.pi * 0.5))
        mb.add_prism(N(f"basketBanner{tag}"), banner, 0.024, "OwnerPrimary", parent=pan,
                     location=(out * 0.224, 0.0, -0.012), rotation=(0.0, 0.0, math.pi * 0.5))
        mb.add_torus(N(f"basketSealRing{tag}"), 0.070, 0.013, 10, 3, "BodyPBR", cell="bead_gold",
                     parent=pan, location=(out * 0.244, -0.002, 0.008),
                     rotation=(0.0, math.pi * 0.5, 0.0))
        mb.add_octa(N(f"basketSeal{tag}"), 0.055, "OwnerAccent", parent=pan,
                    location=(out * 0.252, -0.002, 0.008), scale_xyz=(0.26, 1.0, 1.16))
        # Bone clasp at the banner top.
        mb.add_octa(N(f"basketClasp{tag}"), 0.030, "BodyPBR", cell="claw_bone", parent=pan,
                    location=(out * 0.245, 0.0, 0.128), scale_xyz=(0.42, 1.0, 0.86))
        # Foraged contents spilling over the rim (asymmetric by side).
        if s > 0:
            gourds = [
                ((-0.045, -0.050, 0.205), (0.092, 0.088, 0.078), "gourd_orange"),
                ((0.060, 0.052, 0.198), (0.072, 0.075, 0.066), "gourd_gold"),
            ]
            leaves = [
                ((-0.060, 0.055, 0.145), (0.42, 0.35, 0.55), "leaf"),
                ((0.015, 0.080, 0.140), (-0.38, 0.20, -0.10), "leaf_light"),
                ((0.070, -0.055, 0.145), (-0.25, 0.55, -0.55), "leaf_dark"),
            ]
            stalk_bases = [((-0.110, -0.010, 0.150), (-0.135, -0.020, 0.315)),
                           ((-0.085, 0.010, 0.150), (-0.105, 0.022, 0.290))]
            for i, (loc, sc, cell) in enumerate(gourds):
                mb.add_icosphere(N(f"gourd{tag}{i}"), 1, 1.0, "BodyPBR", cell=cell, parent=pan,
                                 location=loc, scale=sc, smooth=True)
            for i, (loc, rot, cell) in enumerate(leaves):
                _basket_leaf(mb, N(f"basketLeaf{tag}{i}"), pan, loc, rot, cell,
                             0.215 if i == 0 else 0.185, 0.085)
            for i, (p0, p1) in enumerate(stalk_bases):
                _between(mb, N(f"basketStalk{tag}{i}"), p0, p1, 0.011, 0.007, 4, "root_light",
                         parent=pan)
                mb.add_octa(N(f"basketSeedHead{tag}{i}"), 0.042, "BodyPBR", cell="seed_gold",
                            parent=pan, location=p1, scale_xyz=(0.85, 0.85, 1.55))
            # small glowing lichen sprout in the basket
            _between(mb, N(f"basketSproutStem{tag}"), (0.015, -0.095, 0.155),
                     (0.020, -0.112, 0.250), 0.014, 0.010, 5, "mushroom_stem", parent=pan)
            mb.add_icosphere(N(f"basketSproutCap{tag}"), 1, 0.060, "EmissiveGlow", parent=pan,
                             location=(0.020, -0.114, 0.252), scale=(1.0, 1.0, 0.58), smooth=True)
        else:
            gourds = [
                ((0.038, -0.045, 0.205), (0.090, 0.092, 0.080), "gourd_gold"),
                ((-0.052, 0.052, 0.192), (0.074, 0.072, 0.064), "gourd_teal"),
            ]
            leaves = [
                ((0.060, 0.050, 0.145), (0.40, 0.38, -0.55), "leaf_light"),
                ((-0.020, 0.085, 0.140), (-0.32, 0.16, 0.20), "leaf"),
                ((-0.072, -0.050, 0.145), (-0.24, 0.50, 0.58), "leaf_dark"),
            ]
            stalk_bases = [((0.095, -0.010, 0.150), (0.118, -0.022, 0.315)),
                           ((0.075, 0.018, 0.150), (0.095, 0.035, 0.285))]
            for i, (loc, sc, cell) in enumerate(gourds):
                mb.add_icosphere(N(f"gourd{tag}{i}"), 1, 1.0, "BodyPBR", cell=cell, parent=pan,
                                 location=loc, scale=sc, smooth=True)
            for i, (loc, rot, cell) in enumerate(leaves):
                _basket_leaf(mb, N(f"basketLeaf{tag}{i}"), pan, loc, rot, cell,
                             0.205 if i == 0 else 0.185, 0.082)
            for i, (p0, p1) in enumerate(stalk_bases):
                _between(mb, N(f"basketStalk{tag}{i}"), p0, p1, 0.011, 0.007, 4, "root_light",
                         parent=pan)
                mb.add_octa(N(f"basketSeedHead{tag}{i}"), 0.042, "BodyPBR", cell="seed_gold",
                            parent=pan, location=p1, scale_xyz=(0.85, 0.85, 1.55))
            # coral berry cluster
            for i, (dx, dy, dz) in enumerate(((0.012, -0.092, 0.205), (0.042, -0.082, 0.192),
                                               (0.026, -0.062, 0.218))):
                mb.add_icosphere(N(f"basketBerry{tag}{i}"), 1, 0.030, "BodyPBR", cell="bead_coral",
                                 parent=pan, location=(dx, dy, dz), smooth=True)
            _between(mb, N(f"basketSproutStem{tag}"), (-0.015, -0.092, 0.155),
                     (-0.022, -0.108, 0.235), 0.014, 0.010, 5, "mushroom_stem", parent=pan)
            mb.add_icosphere(N(f"basketSproutCap{tag}"), 1, 0.055, "EmissiveGlow", parent=pan,
                             location=(-0.022, -0.110, 0.238), scale=(1.0, 1.0, 0.58), smooth=True)
        # Harness strap from the saddle over the shoulder to the basket rim.
        _between(mb, N(f"panStrapA{tag}"), (s * 0.170, 0.030, 1.425), (s * 0.430, 0.060, 1.185),
                 0.028, 0.028, 4, "leather_dark", parent=body)
        _between(mb, N(f"panStrapB{tag}"), (s * 0.420, 0.060, 1.180), (s * 0.520, 0.080, 1.000),
                 0.024, 0.024, 4, "rope", parent=body)
        mb.add_octa(N(f"panBuckle{tag}"), 0.040, "BodyPBR", cell="bead_gold", parent=body,
                    location=(s * 0.455, 0.060, 1.170), scale_xyz=(1.0, 0.55, 1.0))

    # ------------------------------------------------------------ neck & head
    _between(mb, N("neck"), (0.0, -0.420, 1.190), (0.0, -0.568, 1.380), 0.178, 0.150, 8,
             "fur_mid", parent=body, smooth=True)
    # Head core & cream cheek puffs.
    mb.add_icosphere(N("head"), 2, 1.0, "BodyPBR", cell="fur_roan", parent=body,
                     location=(0.0, -0.630, 1.400), scale=(0.245, 0.255, 0.225), smooth=True)
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_icosphere(N(f"cheek{tag}"), 2, 1.0, "BodyPBR", cell="fur_cream", parent=body,
                         location=(s * 0.150, -0.675, 1.318), scale=(0.132, 0.168, 0.132), smooth=True)
    # White crown blaze running from forehead down to the snout.
    mb.add_icosphere(N("blazeCrown"), 2, 1.0, "BodyPBR", cell="fur_cream", parent=body,
                     location=(0.0, -0.660, 1.482), scale=(0.080, 0.190, 0.090),
                     rotation=(0.30, 0.0, 0.0), smooth=True)
    # Dark badger eye-stripes flanking the blaze.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_icosphere(N(f"eyeStripe{tag}"), 2, 1.0, "BodyPBR", cell="stripe_dark", parent=body,
                         location=(s * 0.108, -0.700, 1.405), scale=(0.072, 0.195, 0.088),
                         rotation=(0.28, 0.0, -s * 0.10), smooth=True)
        # Ear: rounded outer shell, warm coral inner cup.
        mb.add_icosphere(N(f"ear{tag}"), 1, 1.0, "BodyPBR", cell="stripe_dark", parent=body,
                         location=(s * 0.178, -0.545, 1.585), rotation=(-0.10, s * 0.16, 0.0),
                         scale=(0.088, 0.048, 0.108), smooth=True)
        mb.add_icosphere(N(f"earInner{tag}"), 1, 1.0, "BodyPBR", cell="ear_pink", parent=body,
                         location=(s * 0.181, -0.580, 1.582), rotation=(-0.10, s * 0.16, 0.0),
                         scale=(0.056, 0.030, 0.074), smooth=True)
        # Alert amber eye: dark rim, iris, pupil, bone-white catchlight.
        mb.add_icosphere(N(f"eyeRim{tag}"), 1, 1.0, "BodyPBR", cell="stripe_dark", parent=body,
                         location=(s * 0.118, -0.842, 1.425), scale=(0.055, 0.034, 0.050), smooth=True)
        mb.add_icosphere(N(f"eyeIris{tag}"), 1, 1.0, "BodyPBR", cell="eye_amber", parent=body,
                         location=(s * 0.118, -0.866, 1.424), scale=(0.035, 0.021, 0.035), smooth=True)
        mb.add_icosphere(N(f"eyePupil{tag}"), 1, 1.0, "BodyPBR", cell="nose", parent=body,
                         location=(s * 0.118, -0.882, 1.424), scale=(0.017, 0.013, 0.022), smooth=True)
        mb.add_octa(N(f"eyeGlint{tag}"), 0.013, "BodyPBR", cell="claw_bone", parent=body,
                    location=(s * 0.118 - 0.012, -0.893, 1.440), scale_xyz=(1.0, 0.55, 1.0))
        # Friendly cream brow ridge.
        mb.add_box(N(f"brow{tag}"), (0.078, 0.036, 0.026), "BodyPBR", cell="fur_cream", parent=body,
                   location=(s * 0.112, -0.846, 1.474), rotation=(0.16, -s * 0.22, s * 0.18))
        # Three tapered ivory whiskers per side.
        for wi, (zz, dz, dy, spread) in enumerate(((1.365, 0.032, -0.015, 0.235),
                                                    (1.335, 0.000, 0.000, 0.255),
                                                    (1.305, -0.030, 0.012, 0.225))):
            _between(mb, N(f"whisker{tag}{wi}"), (s * 0.062, -0.862, zz),
                     (s * (0.062 + spread), -0.835 + dy, zz + dz + 0.02), 0.007, 0.0025, 4,
                     "claw_bone", parent=body)
    # Tapered cream snout & dark leathery nose.
    mb.add_icosphere(N("snout"), 2, 1.0, "BodyPBR", cell="fur_cream", parent=body,
                     location=(0.0, -0.800, 1.350), rotation=(0.14, 0.0, 0.0),
                     scale=(0.118, 0.150, 0.102), smooth=True)
    mb.add_icosphere(N("nose"), 1, 1.0, "BodyPBR", cell="nose", parent=body,
                     location=(0.0, -0.932, 1.348), scale=(0.062, 0.044, 0.047), smooth=True)
    mb.add_box(N("mouth"), (0.050, 0.022, 0.010), "BodyPBR", cell="nose", parent=body,
               location=(0.0, -0.914, 1.296), rotation=(0.16, 0.0, 0.0))
    # Small tuft of white fur at the chin.
    mb.add_icosphere(N("chinTuft"), 1, 1.0, "BodyPBR", cell="fur_cream", parent=body,
                     location=(0.0, -0.832, 1.265), scale=(0.070, 0.086, 0.058), smooth=True)

    # Ear-cuff with dangling beads on the left ear (viewer-right in the front view).
    mb.add_torus(N("earCuff"), 0.074, 0.014, 10, 3, "BodyPBR", cell="bead_gold", parent=body,
                 location=(0.208, -0.572, 1.585), rotation=(math.pi * 0.5, 0.22, 0.20),
                 scale=(0.90, 1.0, 1.10))
    for i, (dz, cell, rad) in enumerate(((1.512, "bead_coral", 0.026), (1.462, "bead_gold", 0.023),
                                         (1.422, "gourd_teal", 0.020))):
        mb.add_icosphere(N(f"earDangle{i}"), 1, rad, "BodyPBR", cell=cell, parent=body,
                         location=(0.232, -0.590, dz), smooth=True)

    # --------------------------------------------------- root-vine neck collar
    mb.add_torus(N("collarRoot"), 0.190, 0.033, 12, 3, "BodyPBR", cell="root_bark", parent=body,
                 location=(0.0, -0.512, 1.252), rotation=(0.68, 0.0, 0.0),
                 scale=(1.04, 1.0, 1.0))
    mb.add_torus(N("collarRope"), 0.196, 0.015, 10, 3, "BodyPBR", cell="rope", parent=body,
                 location=(0.0, -0.532, 1.276), rotation=(0.68, 0.0, 0.0),
                 scale=(1.04, 1.0, 1.0))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_icosphere(N(f"collarBead{tag}"), 1, 0.034, "BodyPBR", cell="bead_coral", parent=body,
                         location=(s * 0.120, -0.610, 1.212), smooth=True)
    # Wooden leaf pendant dangling below the valance hem.
    mb.add_octa(N("collarLeaf"), 0.046, "BodyPBR", cell="root_light", parent=body,
                location=(0.158, -0.612, 1.118), rotation=(-0.14, 0.0, -0.18),
                scale_xyz=(0.62, 0.28, 1.48))

    # -------------------------------------------- bioluminescent lichen crest
    glow = mb.make_empty("Glow", parent=body, location=(0.0, -0.505, 1.570))
    G = glow
    # Main parasol cap on a curving stalk.
    _between(mb, N("crestStemMain"), (0.0, 0.030, 0.000), (0.0, 0.000, 0.105), 0.032, 0.024, 6,
             "mushroom_stem", parent=G, smooth=True)
    mb.add_cylinder(N("crestGillsMain"), 10, 0.098, 0.058, 0.018, "BodyPBR", cell="mushroom_gill",
                    parent=G, location=(0.0, 0.0, 0.108))
    mb.add_icosphere(N("crestCapMain"), 2, 1.0, "EmissiveGlow", parent=G,
                     location=(0.0, 0.0, 0.140), scale=(0.134, 0.124, 0.084), smooth=True)
    mb.add_octa(N("crestCapTip"), 0.028, "BodyPBR", cell="glow_fleck", parent=G,
                location=(0.0, 0.0, 0.224), scale_xyz=(1.0, 1.0, 1.05))
    for i, (dx, dy) in enumerate(((0.066, -0.052), (-0.072, -0.040), (0.012, -0.086))):
        mb.add_octa(N(f"crestCapSpot{i}"), 0.024, "BodyPBR", cell="claw_bone", parent=G,
                    location=(dx, dy, 0.194), rotation=(0.25, 0.0, 0.0),
                    scale_xyz=(1.0, 1.0, 0.34))
    # Two flanking parasol caps on shorter stalks.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _between(mb, N(f"crestStem{tag}"), (s * 0.060, 0.028, 0.000),
                 (s * 0.142, 0.010, 0.056), 0.024, 0.018, 5, "mushroom_stem", parent=G, smooth=True)
        mb.add_cylinder(N(f"crestGills{tag}"), 8, 0.078, 0.046, 0.016, "BodyPBR", cell="mushroom_gill",
                        parent=G, location=(s * 0.142, 0.010, 0.056))
        mb.add_icosphere(N(f"crestCap{tag}"), 1, 1.0, "EmissiveGlow", parent=G,
                         location=(s * 0.146, 0.010, 0.068), scale=(0.104, 0.094, 0.060),
                         rotation=(0.0, s * 0.24, 0.0), smooth=True)
        mb.add_octa(N(f"crestCapRidge{tag}"), 0.020, "BodyPBR", cell="claw_bone", parent=G,
                    location=(s * 0.146, 0.010, 0.128), scale_xyz=(1.0, 1.0, 0.40))
    # A bracket shelf mushroom behind the main cap.
    mb.add_prism(N("crestShelf"), [(-0.092, 0.0), (0.092, 0.0), (0.068, 0.045),
                                   (0.0, 0.076), (-0.068, 0.045)],
                 0.048, "BodyPBR", cell="mushroom_dark", parent=G,
                 location=(0.0, 0.080, 0.042), rotation=(-0.35, 0.0, 0.0))
    # Curved glowing antennae with small luminous tips.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _between(mb, N(f"crestAntennaA{tag}"), (s * 0.052, 0.022, 0.150),
                 (s * 0.108, 0.018, 0.208), 0.011, 0.007, 4, "glow_fleck", parent=G)
        _between(mb, N(f"crestAntennaB{tag}"), (s * 0.108, 0.018, 0.208),
                 (s * 0.146, 0.008, 0.244), 0.007, 0.003, 4, "glow_fleck", parent=G)
        mb.add_icosphere(N(f"crestAntennaTip{tag}"), 1, 0.017, "EmissiveGlow", parent=G,
                         location=(s * 0.146, 0.008, 0.250), scale=(1.0, 1.0, 1.0), smooth=True)
    # Drifting spores and glints around the crest.
    for i, (dx, dy, dz, mat) in enumerate(((0.182, 0.012, 0.178, "EmissiveGlow"),
                                           (-0.186, -0.004, 0.150, "EmissiveAccent"),
                                           (-0.070, -0.090, 0.246, "EmissiveAccent"))):
        mb.add_octa(N(f"crestSpore{i}"), 0.017, mat, parent=G, location=(dx, dy, dz),
                    scale_xyz=(0.85, 0.85, 1.25))
    # Symbiotic mint mycelium tendrils curling from the crest to the ear cuff.
    _between(mb, N("crestTendrilA"), (0.085, -0.020, 0.095), (0.160, -0.070, 0.120),
             0.012, 0.009, 4, "glow_fleck", parent=body)
    _between(mb, N("crestTendrilB"), (0.160, -0.070, 0.120), (0.215, -0.090, 0.075),
             0.009, 0.006, 4, "glow_fleck", parent=body)
    mb.add_icosphere(N("shoulderLichenA"), 1, 1.0, "BodyPBR", cell="mushroom_dark", parent=body,
                     location=(0.245, -0.420, 1.295), scale=(0.070, 0.040, 0.028),
                     rotation=(0.2, 0.5, 0.0), smooth=True)
    mb.add_icosphere(N("shoulderLichenB"), 1, 1.0, "BodyPBR", cell="glow_fleck", parent=body,
                     location=(0.205, -0.450, 1.255), scale=(0.040, 0.025, 0.018),
                     rotation=(0.2, 0.5, 0.0), smooth=True)

    # Raise the complete head, face, ear-cuff and crest as one unit so the
    # chest caparison and its seal are readable beneath the badger's chin.
    head_lift = 0.060
    head_prefixes = (
        "Fg_head_", "Fg_cheek", "Fg_blazeCrown", "Fg_eyeStripe", "Fg_ear", "Fg_eye",
        "Fg_brow", "Fg_whisker", "Fg_snout", "Fg_nose", "Fg_mouth", "Fg_chinTuft",
        "Fg_crestTendril",
    )
    for node_name, node_obj in mb.nodes.items():
        if node_name.startswith(head_prefixes):
            node_obj.location.z += head_lift
    glow.location.z += head_lift

    # ------------------------------------------------------ root-digging fork
    weapon = mb.make_empty("Weapon", parent=body, location=(0.385, 0.275, 1.135))
    W = weapon
    p_bot = (0.000, 0.095, -0.440)
    p_top = (0.055, -0.025, 0.415)
    _between(mb, N("forkShaft"), p_bot, p_top, 0.030, 0.024, 7, "root_light", parent=W, smooth=True)
    _between(mb, N("forkGrip"), (0.014, 0.062, -0.240), (0.030, 0.019, 0.072), 0.036, 0.034, 7,
             "leather_dark", parent=W, smooth=True)
    _between(mb, N("forkBandLow"), (0.004, 0.078, -0.360), (0.008, 0.068, -0.315), 0.040, 0.040, 7,
             "bead_gold", parent=W)
    _between(mb, N("forkBandHigh"), (0.034, 0.014, 0.118), (0.038, 0.005, 0.165), 0.040, 0.040, 7,
             "bead_gold", parent=W)
    _between(mb, N("forkCollar"), (0.046, -0.006, 0.320), (0.052, -0.020, 0.425), 0.052, 0.038, 7,
             "rope", parent=W, smooth=True)
    _between(mb, N("forkCollarGold"), (0.049, -0.011, 0.368), (0.052, -0.019, 0.400), 0.047, 0.043, 7,
             "bead_gold", parent=W)
    # Three curved tines (two-segment on the outer prongs).
    base = (0.054, -0.022, 0.415)
    tines = [
        [(0.055, -0.034, 0.520), (0.060, -0.050, 0.640), (0.064, -0.058, 0.710)],
        [(0.145, -0.022, 0.500), (0.178, -0.026, 0.575), (0.196, -0.030, 0.640)],
        [(-0.032, -0.022, 0.490), (-0.070, -0.026, 0.560), (-0.094, -0.030, 0.612)],
    ]
    for ti, pts in enumerate(tines):
        prev = base
        radii = (0.032, 0.024, 0.015, 0.006) if ti == 0 else (0.028, 0.021, 0.013, 0.005)
        for pi, pt in enumerate(pts):
            _between(mb, N(f"forkTine{ti}_{pi}"), prev, pt, radii[pi], radii[pi + 1], 5,
                     "claw_bone", parent=W)
            prev = pt
    # Two hooked root-barb spurs on the outer tines.
    _between(mb, N("forkBarbL"), (0.155, -0.024, 0.540), (0.122, -0.026, 0.555), 0.015, 0.004, 4,
             "claw_bone", parent=W)
    _between(mb, N("forkBarbR"), (-0.048, -0.024, 0.525), (-0.016, -0.026, 0.542), 0.015, 0.004, 4,
             "claw_bone", parent=W)
    # Tied charms: a fresh leaf, a glow-bead and a team ribbon.
    mb.add_prism(N("forkLeaf"), _leaf_pts(0.170, 0.070, -0.11), 0.016, "BodyPBR", cell="leaf_light",
                 parent=W, location=(0.070, 0.035, 0.395), rotation=(0.22, 0.55, 0.10))
    mb.add_octa(N("forkCharm"), 0.035, "EmissiveGlow", parent=W, location=(0.078, -0.055, 0.345),
                scale_xyz=(0.85, 0.70, 1.25))
    mb.add_prism(N("forkRibbon"), [(-0.032, 0.0), (0.032, 0.0), (0.038, -0.145),
                                   (0.0, -0.205), (-0.038, -0.145)],
                 0.018, "OwnerSecondary", parent=W, location=(0.035, 0.055, 0.330),
                 rotation=(0.16, -0.35, 0.0))
    muzzle = mb.make_empty("Muzzle", parent=W, location=(0.064, -0.058, 0.710))

    # --------------------------------------------------------------- clips
    mb.add_clip("idle", {
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (24, (0.0, 0.0, 0.020)), (48, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (24, (0.020, 0.0, 0.012)), (48, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (24, (1.13, 1.13, 1.13)), (48, (1.0, 1.0, 1.0))]},
        "Tail": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (16, (0.06, 0.0, 0.14)),
                                    (34, (-0.03, 0.0, -0.12)), (48, (0.0, 0.0, 0.0))]},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (24, (0.030, 0.0, 0.018)),
                                      (48, (0.0, 0.0, 0.0))]},
        "PannierL": {"rotation_euler": [(1, (0.0, 0.12, 0.0)), (24, (0.025, 0.12, 0.0)),
                                         (48, (0.0, 0.12, 0.0))]},
        "PannierR": {"rotation_euler": [(1, (0.0, -0.12, 0.0)), (24, (0.025, -0.12, 0.0)),
                                         (48, (0.0, -0.12, 0.0))]},
    })
    mb.add_clip("move", {
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.52, 0.0, 0.0)), (15, (0.0, 0.0, 0.0)),
                                     (22, (-0.52, 0.0, 0.0)), (28, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (-0.52, 0.0, 0.0)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.52, 0.0, 0.0)), (28, (0.0, 0.0, 0.0))]},
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (8, (0.0, 0.0, 0.044)), (15, (0.0, 0.0, 0.010)),
                               (22, (0.0, 0.0, 0.044)), (28, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.045, 0.0, 0.030)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.045, 0.0, -0.030)), (28, (0.0, 0.0, 0.0))]},
        "Tail": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.08, 0.0, 0.24)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.08, 0.0, -0.24)), (28, (0.0, 0.0, 0.0))]},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.055, 0.0, 0.035)),
                                      (15, (0.0, 0.0, 0.0)), (22, (0.055, 0.0, -0.035)),
                                      (28, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (8, (1.06, 1.06, 1.06)), (15, (1.0, 1.0, 1.0)),
                            (22, (1.06, 1.06, 1.06)), (28, (1.0, 1.0, 1.0))]},
    })
    mb.add_clip("attack", {
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (-0.55, 0.0, 0.20)),
                                      (10, (0.88, 0.0, -0.38)), (14, (0.28, 0.0, -0.12)),
                                      (18, (0.0, 0.0, 0.0))]},
        "Body": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (-0.14, 0.0, 0.0)),
                                     (10, (0.24, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))],
                 "location": [(1, (0.0, 0.0, 0.0)), (10, (0.0, -0.050, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (9, (0.22, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (9, (-0.20, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (5, (1.28, 1.28, 1.28)), (10, (1.46, 1.46, 1.46)),
                            (18, (1.0, 1.0, 1.0))]},
        "Tail": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (0.14, 0.0, -0.20)),
                                     (10, (-0.10, 0.0, 0.22)), (18, (0.0, 0.0, 0.0))]},
    })
    mb.add_clip("cast", {
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (12, (-0.42, 0.0, 0.10)),
                                      (24, (-0.42, 0.0, 0.10)), (36, (0.0, 0.0, 0.0))],
                   "location": [(1, (0.385, 0.275, 1.135)), (12, (0.385, 0.275, 1.200)),
                                (24, (0.385, 0.275, 1.200)), (36, (0.385, 0.275, 1.135))]},
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (12, (0.0, 0.0, 0.065)),
                               (24, (0.0, 0.0, 0.065)), (36, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (-0.04, 0.0, 0.0)), (36, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (12, (1.48, 1.48, 1.48)), (24, (1.36, 1.36, 1.36)),
                            (36, (1.0, 1.0, 1.0))]},
        "Tail": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (0.10, 0.0, 0.18)), (36, (0.0, 0.0, 0.0))]},
    })
    mb.add_clip("death", {
        "Body": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (12, (-0.32, 0.0, 0.09)),
                                     (30, (-1.00, 0.0, 0.20))],
                 "location": [(1, (0.0, 0.0, 0.0)), (12, (0.0, 0.02, -0.09)),
                              (30, (0.0, 0.12, -0.43))]},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (0.55, 0.0, 0.0)), (30, (0.92, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (-0.28, 0.0, 0.0)), (30, (-0.50, 0.0, 0.0))]},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (0.45, 0.0, 0.22)),
                                      (30, (1.20, 0.0, 0.46))],
                   "location": [(1, (0.385, 0.275, 1.135)), (30, (0.520, 0.470, 0.260))]},
        "Tail": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (30, (-0.35, 0.0, 0.22))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (30, (0.22, 0.22, 0.22))]},
        "PannierL": {"rotation_euler": [(1, (0.0, 0.12, 0.0)), (30, (0.12, 0.26, 0.0))]},
        "PannierR": {"rotation_euler": [(1, (0.0, -0.12, 0.0)), (30, (0.12, -0.26, 0.0))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.04, 0.94),
        "preview_ortho_scale": 2.30,
        "preview_ground_z": -0.006,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
