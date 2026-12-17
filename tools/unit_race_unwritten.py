"""Builders for Blender-authored unwritten units (called by tools/unit_models.py)."""
from __future__ import annotations

import math


# ---------------------------------------------------------------------------
# Small authoring helpers
# ---------------------------------------------------------------------------

def _counter(prefix):
    counts = {}
    def name(tag):
        counts[tag] = counts.get(tag, 0) + 1
        return f"{prefix}_{tag}_{counts[tag]}"
    return name


def _pxy(kit, name, pts, thick, mat, **kw):
    """prism_xy with authored XY coordinates (kit mirrors Y internally)."""
    return kit.prism_xy(name, [(x, -y) for x, y in pts], thick, mat, **kw)


def _mirror_xz(pts):
    return [(-x, z) for x, z in pts]


def _mirror_xy(pts):
    return [(-x, y) for x, y in pts]


def _pyz(kit, name, pts_yz, thick_x, mat, **kw):
    """Vertical prism in the Y-Z plane (thickness along X)."""
    return kit.prism_xz(name, pts_yz, thick_x, mat, rot=(0.0, 0.0, math.pi / 2), **kw)


def _rot_y(x, z, ang):
    c, s = math.cos(ang), math.sin(ang)
    return (x * c + z * s, -x * s + z * c)


# ---------------------------------------------------------------------------
# 1. Draughtsman (worker)
# ---------------------------------------------------------------------------

def _draughtsman(kit):
    N = _counter("Dsm")
    body = kit.body

    # --- legs ---------------------------------------------------------------
    leg_l, leg_r = kit.make_legs(hip_x=0.115, hip_z=0.86)
    for side, leg in ((1, leg_l), (-1, leg_r)):
        kit.frustum(N("Thigh"), (0.105, 0.115), (0.135, 0.145), 0.40, "porcelain",
                    parent=leg, loc=(0, 0, -0.21))
        kit.box(N("ThighGrid"), (0.016, 0.012, 0.30), "metal_dark",
                parent=leg, loc=(0, -0.064, -0.21))
        kit.box(N("ThighRank"), (0.095, 0.012, 0.014), "metal_dark",
                parent=leg, loc=(0, -0.064, -0.16))
        kit.octa(N("Knee"), 0.073, "porcelain_dark", parent=leg, loc=(0, 0, -0.43),
                 shape_scale=(1.0, 1.0, 0.85))
        kit.octa(N("KneePin"), 0.028, "accent_bright", parent=leg, loc=(0, -0.066, -0.43),
                 shape_scale=(1.0, 0.45, 1.0))
        kit.frustum(N("Shin"), (0.085, 0.095), (0.11, 0.12), 0.38, "porcelain_dark",
                    parent=leg, loc=(0, 0, -0.64))
        kit.box(N("ShinGrid"), (0.014, 0.012, 0.27), "metal_bright",
                parent=leg, loc=(0, -0.058, -0.64))
        kit.box(N("Foot"), (0.13, 0.24, 0.06), "porcelain", parent=leg,
                loc=(0, -0.05, -0.83))
        kit.box(N("Toe"), (0.10, 0.08, 0.055), "metal_dark", parent=leg,
                loc=(0, -0.155, -0.825))
        # origami ankle cuff
        kit.prism_xz(N("AnkleFold"), [(-0.065, 0.06), (0.065, 0.06), (0.045, -0.04), (0.0, -0.075), (-0.045, -0.04)],
                     0.145, "porcelain_trim", parent=leg, loc=(0, -0.01, -0.56))

    # --- pelvis & torso -----------------------------------------------------
    kit.frustum(N("Pelvis"), (0.26, 0.18), (0.24, 0.17), 0.16, "porcelain_dark",
                parent=body, loc=(0, 0, 0.94))
    kit.box(N("Sash"), (0.30, 0.205, 0.06), "OwnerSecondary", parent=body, loc=(0, 0, 1.035))
    kit.box(N("Buckle"), (0.075, 0.022, 0.055), "gold", parent=body, loc=(0, -0.112, 1.035))
    kit.octa(N("Emblem"), 0.052, "OwnerAccent", parent=body, loc=(0, -0.132, 1.035),
             shape_scale=(1.0, 0.4, 1.0))

    kit.frustum(N("Torso"), (0.25, 0.16), (0.36, 0.20), 0.44, "porcelain",
                parent=body, loc=(0, 0, 1.26))
    # graphite anatomical grid across the torso
    kit.box(N("ChestGridV"), (0.016, 0.012, 0.34), "metal_dark", parent=body,
            loc=(0, -0.104, 1.26))
    kit.box(N("ChestGridH"), (0.26, 0.012, 0.014), "metal_dark", parent=body,
            loc=(0, -0.098, 1.34))
    kit.box(N("ChestGridH2"), (0.22, 0.012, 0.014), "metal_dark", parent=body,
            loc=(0, -0.09, 1.17))
    kit.box(N("ChestSchematics"), (0.008, 0.014, 0.10), "core_bright", parent=body,
            loc=(0.085, -0.102, 1.27))

    # cyan glow core
    kit.glow.location = (0.0, -0.108, 1.30)
    kit.ico(N("Core"), 1, 0.062, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("CoreRing"), 0.098, 0.014, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.octa(N("CoreFacet"), 0.034, "core_bright", parent=kit.glow, loc=(0, -0.014, 0))

    # --- origami apron, scarf & ribbons ------------------------------------
    apron_pts = [(-0.155, 0.08), (0.155, 0.08), (0.12, -0.44), (0.0, -0.56), (-0.12, -0.44)]
    kit.prism_xz(N("Apron"), apron_pts, 0.035, "weave", parent=body, loc=(0, -0.10, 0.98))
    kit.box(N("ApronPleatL"), (0.014, 0.012, 0.37), "metal_dark", parent=body,
            loc=(0.058, -0.121, 0.78))
    kit.box(N("ApronPleatR"), (0.014, 0.012, 0.37), "metal_dark", parent=body,
            loc=(-0.058, -0.121, 0.78))
    kit.box(N("ApronHem"), (0.19, 0.02, 0.03), "accent_bright", parent=body,
            loc=(0, -0.121, 0.47))
    kit.box(N("ApronGrid"), (0.010, 0.014, 0.24), "core_bright", parent=body,
            loc=(0.09, -0.123, 0.80))
    kit.prism_xz(N("Bookmark"), [(-0.05, 0.04), (0.05, 0.04), (0.055, -0.27), (0.0, -0.34), (-0.045, -0.24)],
                 0.022, "OwnerPrimary", parent=body, loc=(-0.025, -0.136, 0.98))
    # back apron panel
    kit.prism_xz(N("ApronBack"), [(-0.14, 0.07), (0.14, 0.07), (0.11, -0.36), (0.0, -0.46), (-0.11, -0.36)],
                 0.03, "weave_dark", parent=body, loc=(0, 0.10, 0.98))

    # origami scarf collar & tails
    kit.frustum(N("ScarfCollar"), (0.28, 0.22), (0.20, 0.17), 0.10, "OwnerPrimary",
                parent=body, loc=(0, 0, 1.50))
    kit.prism_xz(N("ScarfTailA"), [(-0.05, 0.05), (0.05, 0.04), (0.075, -0.20), (0.02, -0.32), (-0.045, -0.20)],
                 0.03, "OwnerPrimary", parent=body, loc=(0.16, 0.12, 1.47), rot=(0, 0, -0.35))
    kit.prism_xz(N("ScarfTailB"), [(-0.04, 0.04), (0.04, 0.03), (0.055, -0.16), (0.0, -0.25), (-0.04, -0.15)],
                 0.025, "OwnerSecondary", parent=body, loc=(0.10, 0.15, 1.43), rot=(0, 0, -0.65))
    kit.box(N("ScarfStitch"), (0.035, 0.02, 0.02), "accent_bright", parent=body,
            loc=(0.19, 0.11, 1.40), rot=(0, 0, -0.35))

    # --- arms ---------------------------------------------------------------
    # relaxed left arm (+X)
    kit.ico(N("ShoulderL"), 1, 0.078, "porcelain_dark", parent=body, loc=(0.24, 0, 1.43))
    kit.between(N("UpperArmL"), (0.24, 0, 1.42), (0.30, -0.01, 1.16), 0.048, 0.042, 6, "porcelain", parent=body)
    kit.octa(N("ElbowL"), 0.052, "metal_dark", parent=body, loc=(0.30, -0.01, 1.16))
    kit.between(N("ForearmL"), (0.30, -0.01, 1.16), (0.28, -0.10, 0.94), 0.040, 0.036, 6, "porcelain", parent=body)
    kit.prism_xz(N("CuffL"), [(-0.05, 0.05), (0.05, 0.05), (0.04, -0.04), (0.0, -0.07), (-0.04, -0.04)],
                 0.06, "porcelain_trim", parent=body, loc=(0.29, -0.06, 1.04))
    kit.octa(N("HandL"), 0.05, "porcelain_dark", parent=body, loc=(0.275, -0.115, 0.90),
             shape_scale=(0.75, 0.9, 1.35))
    kit.box(N("ArmGridL"), (0.012, 0.012, 0.14), "metal_dark", parent=body,
            loc=(0.315, -0.035, 1.29), rot=(0.05, 0, 0))
    # raised right arm (-X) reaching toward the floating stylus
    kit.ico(N("ShoulderR"), 1, 0.078, "porcelain_dark", parent=body, loc=(-0.24, 0, 1.43))
    kit.between(N("UpperArmR"), (-0.24, 0, 1.42), (-0.34, -0.06, 1.20), 0.048, 0.042, 6, "porcelain", parent=body)
    kit.octa(N("ElbowR"), 0.052, "metal_dark", parent=body, loc=(-0.34, -0.06, 1.20))
    kit.between(N("ForearmR"), (-0.34, -0.06, 1.20), (-0.34, -0.17, 1.30), 0.040, 0.036, 6, "porcelain", parent=body)
    kit.prism_xz(N("CuffR"), [(-0.05, 0.05), (0.05, 0.05), (0.04, -0.04), (0.0, -0.07), (-0.04, -0.04)],
                 0.06, "porcelain_trim", parent=body, loc=(-0.34, -0.11, 1.24), rot=(0.85, 0, 0))
    kit.octa(N("HandR"), 0.048, "porcelain_dark", parent=body, loc=(-0.34, -0.19, 1.31),
             shape_scale=(0.75, 0.9, 1.35))
    kit.box(N("ArmGridR"), (0.012, 0.012, 0.14), "metal_dark", parent=body,
            loc=(-0.315, -0.05, 1.30), rot=(0.3, 0, 0))

    # --- neck & unfinished head --------------------------------------------
    kit.cyl(N("Neck"), 6, 0.052, 0.062, 0.12, "porcelain_dark", parent=body, loc=(0, 0, 1.54))
    kit.sphere(N("Head"), 10, 8, 0.135, "porcelain", parent=body, loc=(0, -0.01, 1.70),
               scale=(0.86, 0.92, 1.12))
    kit.prism_xz(N("HairChunk"), [(-0.10, 0.06), (0.11, 0.07), (0.13, -0.03), (0.05, -0.09), (-0.08, -0.05)],
                 0.07, "porcelain_trim", parent=body, loc=(0, 0.065, 1.79), rot=(0.25, 0, 0))
    kit.octa(N("Nose"), 0.032, "porcelain_dark", parent=body, loc=(0, -0.138, 1.69),
             shape_scale=(0.55, 0.8, 1.15))
    # luminous left eye, dark right eye
    kit.octa(N("EyeGlow"), 0.024, "EmissiveGlow", parent=body, loc=(0.046, -0.128, 1.72),
             shape_scale=(1.15, 0.45, 0.95))
    kit.octa(N("EyeDark"), 0.022, "metal_dark", parent=body, loc=(-0.046, -0.128, 1.72),
             shape_scale=(1.15, 0.45, 0.95))
    # graphite cross-hatching on the unfinished right cheek
    for i, zz in enumerate((1.65, 1.68, 1.71, 1.74)):
        kit.box(N("CheekHatch"), (0.072, 0.012, 0.007), "metal_dark", parent=body,
                loc=(-0.068, -0.114, zz), rot=(0, 0.22 if i % 2 else -0.18, 0))
    kit.box(N("CheekHatchV"), (0.007, 0.012, 0.13), "metal_dark", parent=body,
            loc=(-0.068, -0.120, 1.70))
    # vermilion crop-mark '[' at the left temple
    kit.box(N("CropV"), (0.012, 0.014, 0.085), "accent_bright", parent=body,
            loc=(0.112, -0.055, 1.745))
    kit.box(N("CropTop"), (0.012, 0.05, 0.012), "accent_bright", parent=body,
            loc=(0.104, -0.075, 1.782))
    kit.box(N("CropBot"), (0.012, 0.05, 0.012), "accent_bright", parent=body,
            loc=(0.104, -0.075, 1.708))
    # small brow line
    kit.box(N("Brow"), (0.11, 0.014, 0.012), "porcelain_dark", parent=body,
            loc=(0.035, -0.126, 1.758), rot=(0, 0.12, 0))

    # --- floating drafting compass ring behind back (Spin) -----------------
    kit.make_spin(location=(0.0, 0.23, 1.34))
    spin = kit.spin
    kit.torus(N("CompassOuter"), 0.40, 0.024, 20, 4, "gold", parent=spin,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.torus(N("CompassGlow"), 0.335, 0.014, 16, 4, "EmissiveGlow", parent=spin,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    for i in range(8):
        ang = i * math.tau / 8
        px = math.sin(ang) * 0.40
        pz = math.cos(ang) * 0.40
        mat = "accent_bright" if i % 2 == 0 else "gold_bright"
        kit.box(N("CompassTick"), (0.03, 0.036, 0.085), mat, parent=spin,
                loc=(px, 0, pz), rot=(0, ang, 0))
    kit.ico(N("CompassHub"), 1, 0.06, "gold", parent=spin, loc=(0, 0, 0))
    kit.octa(N("CompassNeedleN"), 0.075, "EmissiveGlow", parent=spin, loc=(0, -0.02, 0.17),
             shape_scale=(0.45, 0.28, 2.1))
    kit.octa(N("CompassNeedleS"), 0.075, "accent_bright", parent=spin, loc=(0, -0.02, -0.17),
             shape_scale=(0.45, 0.28, 2.1))
    # small drafting degree arcs
    kit.prism_xz(N("CompassArc"), [(0.28, 0.16), (0.36, 0.05), (0.36, -0.05), (0.28, -0.16), (0.31, -0.02), (0.31, 0.02)],
                 0.02, "core_bright", parent=spin, loc=(0, -0.03, 0))

    # --- oversized floating ink-nib stylus (Weapon) ------------------------
    kit.weapon.location = (-0.36, -0.10, 1.28)
    weapon = kit.weapon
    tilt = -0.30
    sn, cs = math.sin(0.30), math.cos(0.30)

    def sp(t):
        # point along stylus axis: +t is up/back, -t is nib/forward-down
        return (0.0, sn * t, cs * t)

    kit.cyl(N("StylusShaft"), 6, 0.036, 0.058, 0.92, "metal_dark", parent=weapon,
            loc=sp(0.0), rot=(tilt, 0, 0))
    kit.octa(N("StylusFinial"), 0.085, "gold_bright", parent=weapon, loc=sp(0.50),
             rot=(tilt, 0, 0), shape_scale=(0.85, 0.85, 1.35))
    kit.torus(N("StylusRing"), 0.078, 0.017, 10, 4, "EmissiveGlow", parent=weapon,
              loc=sp(0.28), rot=(tilt, 0, 0))
    kit.cyl(N("StylusBandTop"), 6, 0.064, 0.064, 0.055, "gold", parent=weapon,
            loc=sp(0.18), rot=(tilt, 0, 0))
    kit.cyl(N("StylusBandLow"), 6, 0.052, 0.052, 0.05, "gold", parent=weapon,
            loc=sp(-0.22), rot=(tilt, 0, 0))
    kit.cyl(N("NibHolder"), 6, 0.030, 0.072, 0.20, "gold_bright", parent=weapon,
            loc=sp(-0.49), rot=(tilt, 0, 0))
    kit.octa(N("NibBlade"), 0.16, "metal_bright", parent=weapon, loc=sp(-0.66),
             rot=(tilt, 0, 0), shape_scale=(0.42, 0.30, 2.0))
    kit.box(N("NibSlit"), (0.020, 0.014, 0.23), "EmissiveGlow", parent=weapon,
            loc=(0.0, sp(-0.66)[1] - 0.050, sp(-0.66)[2]), rot=(tilt, 0, 0))
    kit.octa(N("InkDrop"), 0.034, "EmissiveGlow", parent=weapon, loc=sp(-0.88))
    kit.prism_xz(N("StylusRibbon"), [(-0.035, 0.02), (0.035, 0.02), (0.04, -0.18), (0.0, -0.26), (-0.035, -0.16)],
                 0.02, "OwnerPrimary", parent=weapon, loc=(0.055, 0.02, 0.12), rot=(tilt, 0.25, 0))
    kit.muzzle.location = sp(-0.84)


# ---------------------------------------------------------------------------
# 2. Skirmisher (ranged light marksman)
# ---------------------------------------------------------------------------

def _skirmisher(kit):
    N = _counter("Skm")
    body = kit.body

    # --- legs ---------------------------------------------------------------
    leg_l, leg_r = kit.make_legs(hip_x=0.105, hip_z=0.88)
    for side, leg in ((1, leg_l), (-1, leg_r)):
        kit.frustum(N("Thigh"), (0.09, 0.10), (0.125, 0.13), 0.42, "porcelain",
                    parent=leg, loc=(0, 0, -0.22))
        kit.box(N("ThighTick"), (0.012, 0.014, 0.24), "metal_dark", parent=leg,
                loc=(side * 0.062, 0.0, -0.22))
        kit.octa(N("Knee"), 0.062, "porcelain_dark", parent=leg, loc=(0, -0.01, -0.43),
                 shape_scale=(1.0, 1.1, 0.85))
        kit.frustum(N("Shin"), (0.08, 0.09), (0.105, 0.115), 0.40, "porcelain_dark",
                    parent=leg, loc=(0, 0, -0.62))
        kit.box(N("ShinTick"), (0.010, 0.012, 0.22), "metal_bright", parent=leg,
                loc=(0, -0.056, -0.62))
        kit.box(N("Foot"), (0.115, 0.215, 0.06), "porcelain", parent=leg,
                loc=(0, -0.04, -0.85))
        kit.octa(N("Toe"), 0.06, "porcelain_dark", parent=leg, loc=(0, -0.16, -0.84),
                 shape_scale=(0.55, 1.15, 0.42))
        # folded vellum greave
        kit.prism_xz(N("Greave"), [(-0.055, 0.12), (0.055, 0.09), (0.05, -0.10), (0.0, -0.17), (-0.06, -0.07)],
                     0.028, "porcelain_trim", parent=leg, loc=(0, -0.065, -0.62))
        kit.box(N("GreaveEdge"), (0.014, 0.016, 0.24), "core_bright", parent=leg,
                loc=(side * 0.025, -0.082, -0.62))
        kit.box(N("AnkleWrap"), (0.115, 0.125, 0.035), "leather_dark", parent=leg,
                loc=(0, 0, -0.77))
        kit.prism_xz(N("KneePlate"), [(-0.07, 0.08), (0.07, 0.08), (0.08, -0.02), (0.0, -0.10),
                                      (-0.08, -0.02)],
                     0.032, "porcelain_trim", parent=leg, loc=(0, -0.09, -0.43))
        kit.octa(N("KneePin"), 0.028, "accent_bright", parent=leg, loc=(0, -0.112, -0.43),
                 shape_scale=(1.0, 0.4, 1.0))

    # --- pelvis / torso -----------------------------------------------------
    kit.frustum(N("Pelvis"), (0.22, 0.145), (0.20, 0.135), 0.14, "porcelain_dark",
                parent=body, loc=(0, 0, 0.96))
    kit.box(N("Belt"), (0.235, 0.17, 0.055), "leather_dark", parent=body, loc=(0, 0, 1.035))
    kit.box(N("SashPanel"), (0.095, 0.022, 0.11), "OwnerSecondary", parent=body,
            loc=(0.055, -0.092, 0.995), rot=(0, 0, -0.08))
    kit.octa(N("Emblem"), 0.046, "OwnerAccent", parent=body, loc=(-0.055, -0.102, 1.035),
             shape_scale=(1.0, 0.38, 1.05))
    # hanging ribbon tabs OwnerPrimary
    kit.prism_xz(N("RibbonTabA"), [(-0.032, 0.0), (0.032, 0.0), (0.038, -0.20), (0.0, -0.29), (-0.03, -0.19)],
                 0.022, "OwnerPrimary", parent=body, loc=(0.10, -0.10, 1.01), rot=(0, 0, -0.10))
    kit.prism_xz(N("RibbonTabB"), [(-0.028, 0.0), (0.028, 0.0), (0.034, -0.17), (0.0, -0.25), (-0.028, -0.16)],
                 0.02, "OwnerPrimary", parent=body, loc=(-0.095, -0.095, 1.0), rot=(0, 0, 0.14))
    kit.prism_xz(N("RibbonTabC"), [(-0.024, 0.0), (0.024, 0.0), (0.028, -0.13), (0.0, -0.20), (-0.024, -0.12)],
                 0.018, "OwnerPrimary", parent=body, loc=(0.03, 0.10, 1.0), rot=(0, 0, -0.05))

    kit.frustum(N("Torso"), (0.22, 0.15), (0.34, 0.19), 0.42, "porcelain",
                parent=body, loc=(0, 0, 1.25))
    # layered origami chest plate
    kit.prism_xz(N("ChestPlate"), [(-0.15, 0.11), (0.13, 0.14), (0.17, 0.0), (0.06, -0.19), (-0.13, -0.12)],
                 0.045, "weave", parent=body, loc=(0, -0.088, 1.28))
    kit.prism_xz(N("ChestFold"), [(-0.10, 0.08), (0.11, 0.10), (0.08, -0.05), (-0.06, -0.10)],
                 0.025, "porcelain_trim", parent=body, loc=(0, -0.115, 1.29))
    kit.box(N("ChestTickA"), (0.055, 0.012, 0.011), "metal_dark", parent=body,
            loc=(-0.075, -0.108, 1.43))
    kit.box(N("ChestTickB"), (0.04, 0.012, 0.011), "metal_dark", parent=body,
            loc=(-0.07, -0.108, 1.39))
    kit.box(N("ChestTickC"), (0.028, 0.012, 0.011), "metal_dark", parent=body,
            loc=(-0.065, -0.108, 1.35))
    kit.octa(N("ChestCore"), 0.045, "EmissiveGlow", parent=body, loc=(0.045, -0.115, 1.31),
             shape_scale=(0.85, 0.45, 1.25))
    kit.box(N("ChestGlyph"), (0.09, 0.016, 0.014), "core_bright", parent=body,
            loc=(-0.045, -0.112, 1.21))
    kit.box(N("ChestGlyph2"), (0.014, 0.016, 0.09), "core_bright", parent=body,
            loc=(-0.08, -0.112, 1.26))
    kit.box(N("TorsoTickA"), (0.06, 0.014, 0.012), "metal_dark", parent=body,
            loc=(0.095, -0.10, 1.44), rot=(0, 0.25, 0))
    kit.box(N("TorsoTickB"), (0.04, 0.014, 0.012), "metal_dark", parent=body,
            loc=(0.10, -0.10, 1.40), rot=(0, 0.25, 0))
    # small folded back satchel
    kit.box(N("Satchel"), (0.16, 0.10, 0.18), "porcelain_dark", parent=body, loc=(0.0, 0.19, 1.20),
            rot=(0.15, 0, 0))
    kit.box(N("SatchelFlap"), (0.17, 0.03, 0.09), "weave", parent=body, loc=(0.0, 0.245, 1.24),
            rot=(0.15, 0, 0))
    kit.octa(N("SatchelClasp"), 0.03, "gold", parent=body, loc=(0.0, 0.262, 1.20),
             shape_scale=(1.0, 0.5, 1.0))

    # --- origami cloak & shoulder mantle -----------------------------------
    kit.prism_xz(N("CloakBack"), [(-0.24, 1.48), (0.24, 1.48), (0.34, 1.02), (0.20, 0.76), (0.0, 0.87),
                                  (-0.18, 0.74), (-0.34, 1.04)],
                 0.035, "porcelain", parent=body, loc=(0, 0.13, 0))
    kit.prism_xz(N("CloakInner"), [(-0.19, 1.44), (0.19, 1.44), (0.25, 1.08), (0.0, 0.83), (-0.25, 1.10)],
                 0.03, "porcelain_dark", parent=body, loc=(0, 0.155, 0))
    # trailing back ribbons
    _pyz(kit, N("BackRibbonA"), [(-0.02, 0.0), (0.035, 0.0), (0.075, -0.14), (0.03, -0.23), (-0.015, -0.13)],
         0.045, "OwnerPrimary", parent=body, loc=(0.06, 0.13, 1.12))
    _pyz(kit, N("BackRibbonB"), [(-0.02, 0.0), (0.03, 0.0), (0.065, -0.12), (0.025, -0.20), (-0.015, -0.11)],
         0.04, "OwnerPrimary", parent=body, loc=(-0.085, 0.13, 1.06))
    # third layered cloak fold, scroll case & blueprint edge lines
    kit.prism_xz(N("CloakFold"), [(-0.15, 1.40), (0.15, 1.40), (0.20, 1.10), (0.0, 0.92), (-0.20, 1.12)],
                 0.026, "porcelain_trim", parent=body, loc=(0, 0.176, 0))
    kit.box_between(N("CloakEdge"), (-0.28, 0.175, 1.08), (0.0, 0.175, 0.88), 0.018, 0.018,
                    "EmissiveGlow", parent=body)
    kit.box_between(N("CloakEdge2"), (0.28, 0.175, 1.08), (0.0, 0.175, 0.88), 0.018, 0.018,
                    "EmissiveGlow", parent=body)
    kit.cyl(N("ScrollCase"), 6, 0.038, 0.038, 0.26, "weave", parent=body,
            loc=(-0.17, 0.12, 0.96), rot=(0.28, 0.25, 0.30))
    kit.octa(N("ScrollCapA"), 0.04, "gold", parent=body, loc=(-0.205, 0.155, 1.08),
             shape_scale=(0.8, 1.0, 0.8))
    kit.octa(N("ScrollCapB"), 0.04, "gold", parent=body, loc=(-0.135, 0.085, 0.84),
             shape_scale=(0.8, 1.0, 0.8))
    kit.box(N("ScrollStrap"), (0.028, 0.028, 0.20), "OwnerPrimary", parent=body,
            loc=(-0.17, 0.095, 0.96), rot=(0.28, 0.25, 0.30))

    for side in (1, -1):
        # layered shoulder origami plates
        base_pts = [(0.07, 1.55), (0.30, 1.59), (0.48, 1.44), (0.33, 1.31), (0.12, 1.36)]
        kit.prism_xz(N("MantleBase"), [(side * x, z) for x, z in base_pts], 0.32,
                     "porcelain", parent=body, loc=(0, 0.0, 0))
        outer_pts = [(0.13, 1.55), (0.31, 1.57), (0.45, 1.44), (0.32, 1.34), (0.17, 1.38)]
        kit.prism_xz(N("MantleTop"), [(side * x, z) for x, z in outer_pts], 0.10,
                     "porcelain_trim", parent=body, loc=(0, -0.13, 0))
        # cyan blueprint edge
        kit.box_between(N("MantleEdge"), (side * 0.16, -0.175, 1.40), (side * 0.46, -0.175, 1.44),
                        0.022, 0.02, "EmissiveGlow", parent=body)
        kit.box_between(N("MantleEdgeTop"), (side * 0.16, -0.10, 1.585), (side * 0.30, -0.08, 1.585),
                        0.020, 0.018, "EmissiveGlow", parent=body)
        kit.prism_xz(N("MantleLayer"), [(side * 0.10, 1.52), (side * 0.26, 1.55),
                                        (side * 0.36, 1.43), (side * 0.28, 1.36), (side * 0.14, 1.40)],
                     0.30, "porcelain_trim", parent=body, loc=(0, 0.015, 0))
        kit.box(N("MantleTick"), (0.08, 0.03, 0.014), "accent_bright", parent=body,
                loc=(side * 0.34, -0.185, 1.46), rot=(0, side * 0.15, 0))
        # high folded collar
        kit.prism_xz(N("Collar"), [(side * 0.02, 1.48), (side * 0.16, 1.69), (side * 0.27, 1.62),
                                   (side * 0.20, 1.44)],
                     0.05, "porcelain", parent=body, loc=(0, 0.07, 0))

    # --- neck, head & half-drawn cowl --------------------------------------
    kit.cyl(N("Neck"), 6, 0.045, 0.052, 0.10, "porcelain_dark", parent=body, loc=(0, 0, 1.53))
    kit.sphere(N("Head"), 8, 6, 0.12, "porcelain", parent=body, loc=(0, -0.02, 1.67),
               scale=(0.88, 0.95, 1.12))
    # cowl arch behind head
    kit.prism_xz(N("Cowl"), [(-0.17, 1.55), (-0.20, 1.73), (-0.09, 1.86), (0.07, 1.86), (0.19, 1.74),
                             (0.17, 1.55), (0.11, 1.68), (0.0, 1.77), (-0.11, 1.69)],
                 0.12, "weave", parent=body, loc=(0, 0.055, 0))
    # angular hood visor / brow
    kit.prism_xz(N("Visor"), [(-0.135, 1.75), (0.0, 1.81), (0.145, 1.74), (0.11, 1.70), (0.0, 1.745),
                              (-0.105, 1.70)],
                 0.045, "porcelain_dark", parent=body, loc=(0, -0.118, 0))
    kit.octa(N("EyeGlow"), 0.024, "EmissiveGlow", parent=body, loc=(0.045, -0.128, 1.69),
             shape_scale=(1.2, 0.45, 0.9))
    kit.octa(N("EyeDark"), 0.021, "metal_dark", parent=body, loc=(-0.045, -0.128, 1.69),
             shape_scale=(1.2, 0.45, 0.9))
    kit.box(N("CheekTickV"), (0.012, 0.018, 0.065), "accent_bright", parent=body,
            loc=(-0.086, -0.075, 1.63))
    kit.box(N("CheekTickH"), (0.012, 0.022, 0.012), "accent_bright", parent=body,
            loc=(-0.078, -0.085, 1.665))
    kit.box(N("CowlFold"), (0.014, 0.03, 0.16), "metal_dark", parent=body,
            loc=(0.12, 0.02, 1.70), rot=(0, 0.28, 0))
    # crosshair over the glowing eye
    kit.box(N("CrossH"), (0.075, 0.012, 0.010), "core_bright", parent=body,
            loc=(0.045, -0.155, 1.69))
    kit.box(N("CrossV"), (0.010, 0.012, 0.055), "core_bright", parent=body,
            loc=(0.045, -0.155, 1.69))
    kit.prism_xz(N("CowlTip"), [(-0.04, 0.02), (0.0, 0.10), (0.05, 0.01), (0.0, -0.04)],
                 0.05, "porcelain", parent=body, loc=(0.20, 0.10, 1.78))
    kit.box(N("HoodStitch"), (0.014, 0.014, 0.20), "metal_dark", parent=body,
            loc=(-0.12, 0.02, 1.70), rot=(0, -0.28, 0))

    # --- floating cyan ghost outline behind head (Glow) --------------------
    kit.glow.location = (0.0, 0.26, 1.77)
    kit.torus(N("GhostOutline"), 0.185, 0.013, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0), scale=(0.86, 1.12, 1.0))
    kit.box(N("GhostShoulders"), (0.34, 0.015, 0.016), "EmissiveGlow", parent=kit.glow,
            loc=(0, 0, -0.235))
    kit.box(N("GhostTickL"), (0.12, 0.014, 0.014), "EmissiveGlow", parent=kit.glow,
            loc=(0.19, 0, -0.215), rot=(0, 0.55, 0))
    kit.box(N("GhostTickR"), (0.12, 0.014, 0.014), "EmissiveGlow", parent=kit.glow,
            loc=(-0.19, 0, -0.215), rot=(0, -0.55, 0))

    # --- arms ---------------------------------------------------------------
    # left (+X) arm forward to the carbine foregrip
    kit.ico(N("ShoulderL"), 1, 0.062, "porcelain_dark", parent=body, loc=(0.20, 0, 1.43))
    kit.between(N("UpperArmL"), (0.20, 0, 1.42), (0.27, -0.16, 1.26), 0.042, 0.036, 6, "porcelain", parent=body)
    kit.octa(N("ElbowL"), 0.046, "metal_dark", parent=body, loc=(0.27, -0.16, 1.26))
    kit.between(N("ForearmL"), (0.27, -0.16, 1.26), (0.12, -0.49, 1.29), 0.034, 0.030, 6, "porcelain", parent=body)
    kit.prism_xz(N("SleeveL"), [(-0.055, 0.055), (0.06, 0.04), (0.05, -0.05), (0.0, -0.085), (-0.05, -0.04)],
                 0.075, "porcelain_trim", parent=body, loc=(0.24, -0.14, 1.30), rot=(0.55, 0, 0.2))
    kit.octa(N("HandL"), 0.044, "porcelain_dark", parent=body, loc=(0.10, -0.53, 1.29),
             shape_scale=(0.75, 1.0, 0.9))
    # right (-X) arm to grip/trigger
    kit.ico(N("ShoulderR"), 1, 0.062, "porcelain_dark", parent=body, loc=(-0.20, 0, 1.43))
    kit.between(N("UpperArmR"), (-0.20, 0, 1.42), (-0.30, -0.10, 1.24), 0.042, 0.036, 6, "porcelain", parent=body)
    kit.octa(N("ElbowR"), 0.046, "metal_dark", parent=body, loc=(-0.30, -0.10, 1.24))
    kit.between(N("ForearmR"), (-0.30, -0.10, 1.24), (-0.05, -0.17, 1.21), 0.034, 0.030, 6, "porcelain", parent=body)
    kit.prism_xz(N("SleeveR"), [(-0.055, 0.055), (0.06, 0.04), (0.05, -0.05), (0.0, -0.085), (-0.05, -0.04)],
                 0.075, "porcelain_trim", parent=body, loc=(-0.28, -0.10, 1.28), rot=(0.45, 0, -0.2))
    kit.octa(N("HandR"), 0.044, "porcelain_dark", parent=body, loc=(-0.02, -0.19, 1.20),
             shape_scale=(0.75, 1.0, 0.9))

    # --- split-rail cyan drafting-rule carbine (Weapon) --------------------
    kit.weapon.location = (0.09, -0.24, 1.28)
    weapon = kit.weapon
    # twin split rails
    kit.box(N("RailL"), (0.026, 0.78, 0.028), "metal_dark", parent=weapon, loc=(0.036, -0.30, 0.02))
    kit.box(N("RailR"), (0.026, 0.78, 0.028), "metal_dark", parent=weapon, loc=(-0.036, -0.30, 0.02))
    kit.box(N("RailCore"), (0.024, 0.62, 0.016), "EmissiveGlow", parent=weapon, loc=(0, -0.34, 0.02))
    # drafting-rule top rail with ticks
    kit.box(N("RuleBar"), (0.06, 0.70, 0.018), "porcelain_trim", parent=weapon, loc=(0, -0.28, 0.060))
    for i, yy in enumerate((-0.56, -0.42, -0.28, -0.14, 0.0)):
        mat = "accent_bright" if i == 2 else "metal_dark"
        kit.box(N("RuleTick"), (0.066, 0.014, 0.014), mat, parent=weapon, loc=(0, yy, 0.073))
    # stock & grip
    kit.box(N("Stock"), (0.05, 0.21, 0.058), "porcelain_dark", parent=weapon, loc=(0, 0.17, 0.03))
    kit.box(N("Butt"), (0.062, 0.035, 0.16), "porcelain", parent=weapon, loc=(0, 0.285, 0.0))
    kit.box(N("Grip"), (0.045, 0.06, 0.145), "leather_dark", parent=weapon, loc=(0, 0.065, -0.085),
            rot=(0.25, 0, 0))
    kit.box_between(N("StockBrace"), (0.0, 0.16, -0.01), (0.0, 0.25, -0.05), 0.028, 0.028,
                    "metal_dark", parent=weapon)
    # vellum fore-end wrap + OwnerPrimary cord ribbon
    kit.box(N("ForeEnd"), (0.078, 0.17, 0.072), "porcelain", parent=weapon, loc=(0, -0.12, 0.015))
    kit.box(N("ForeCord"), (0.094, 0.045, 0.084), "OwnerPrimary", parent=weapon, loc=(0, -0.155, 0.015))
    kit.prism_xz(N("GunRibbon"), [(-0.03, 0.0), (0.03, 0.0), (0.032, -0.16), (0.0, -0.22), (-0.028, -0.14)],
                 0.02, "OwnerPrimary", parent=weapon, loc=(0.055, -0.17, -0.02))
    # scope ring / crosshair sight
    kit.torus(N("ScopeRing"), 0.055, 0.012, 10, 4, "EmissiveGlow", parent=weapon,
              loc=(0, -0.06, 0.118), rot=(math.pi / 2, 0, 0))
    kit.box(N("ScopePost"), (0.008, 0.008, 0.052), "metal_dark", parent=weapon, loc=(0, -0.06, 0.088))
    kit.octa(N("GunEmblem"), 0.036, "OwnerAccent", parent=weapon, loc=(0, 0.21, 0.062),
             shape_scale=(0.8, 0.45, 0.9))
    # muzzle prongs
    kit.box(N("ProngL"), (0.016, 0.11, 0.022), "metal_bright", parent=weapon, loc=(0.036, -0.72, 0.02))
    kit.box(N("ProngR"), (0.016, 0.11, 0.022), "metal_bright", parent=weapon, loc=(-0.036, -0.72, 0.02))
    kit.box(N("MuzzleGlow"), (0.026, 0.04, 0.026), "EmissiveGlow", parent=weapon, loc=(0, -0.72, 0.02))
    kit.muzzle.location = (0.0, -0.78, 0.02)


# ---------------------------------------------------------------------------
# 3. Eraser (close-quarters editorial executioner)
# ---------------------------------------------------------------------------

def _eraser(kit):
    N = _counter("Ers")
    body = kit.body

    # --- heavy legs ---------------------------------------------------------
    leg_l, leg_r = kit.make_legs(hip_x=0.17, hip_z=0.92)
    for side, leg in ((1, leg_l), (-1, leg_r)):
        kit.frustum(N("Thigh"), (0.15, 0.17), (0.19, 0.21), 0.40, "porcelain",
                    parent=leg, loc=(0, 0, -0.21))
        kit.prism_xz(N("ThighPlate"), [(-0.085, 0.16), (0.085, 0.16), (0.105, 0.02), (0.05, -0.17),
                                       (-0.06, -0.17), (-0.105, 0.0)],
                     0.035, "porcelain_trim", parent=leg, loc=(0, -0.115, -0.20))
        kit.box(N("ThighLine"), (0.018, 0.012, 0.30), "metal_dark", parent=leg, loc=(0, -0.14, -0.21))
        kit.octa(N("Knee"), 0.095, "metal_dark", parent=leg, loc=(0, 0, -0.43),
                 shape_scale=(1.0, 1.05, 0.85))
        kit.octa(N("KneePin"), 0.036, "accent_bright", parent=leg, loc=(0, -0.085, -0.43),
                 shape_scale=(1.0, 0.45, 1.0))
        kit.frustum(N("Shin"), (0.16, 0.19), (0.21, 0.25), 0.42, "porcelain_dark",
                    parent=leg, loc=(0, 0, -0.64))
        kit.prism_xz(N("Greave"), [(-0.10, 0.16), (0.10, 0.16), (0.08, -0.08), (0.0, -0.20), (-0.09, -0.06)],
                     0.04, "porcelain", parent=leg, loc=(0, -0.135, -0.64))
        kit.box(N("GreaveStripe"), (0.022, 0.016, 0.24), "accent_bright", parent=leg,
                loc=(0, -0.162, -0.62))
        kit.box(N("Boot"), (0.23, 0.36, 0.11), "metal_dark", parent=leg, loc=(0, -0.05, -0.865),
                bevel=0.02)
        kit.box(N("ToeCap"), (0.20, 0.12, 0.09), "porcelain_dark", parent=leg, loc=(0, -0.18, -0.87),
                bevel=0.015)
        kit.box(N("BootPin"), (0.19, 0.03, 0.03), "accent_bright", parent=leg, loc=(0, -0.18, -0.82))
        # outer vellum tasset
        kit.prism_xz(N("Tasset"), [(side * 0.14, 0.06), (side * 0.25, 0.02), (side * 0.27, -0.22),
                                   (side * 0.17, -0.28), (side * 0.13, -0.12)],
                     0.045, "porcelain_trim", parent=leg, loc=(0, 0.04, 0.94))

    # --- pelvis, tabards & torso -------------------------------------------
    kit.frustum(N("Pelvis"), (0.36, 0.25), (0.32, 0.22), 0.16, "metal_dark",
                parent=body, loc=(0, 0, 0.98))
    kit.box(N("Belt"), (0.40, 0.27, 0.07), "porcelain_dark", parent=body, loc=(0, 0, 1.08))
    # front tabard (OwnerSecondary) with OwnerPrimary banner + vermilion hem
    kit.prism_xz(N("TabardFront"), [(-0.11, 0.0), (0.11, 0.0), (0.13, -0.40), (0.0, -0.52), (-0.12, -0.38)],
                 0.035, "OwnerSecondary", parent=body, loc=(0, -0.15, 1.04))
    kit.prism_xz(N("BannerFront"), [(-0.042, 0.0), (0.042, 0.0), (0.048, -0.34), (0.0, -0.43), (-0.048, -0.32)],
                 0.02, "OwnerPrimary", parent=body, loc=(0, -0.175, 1.02))
    kit.box(N("TabardHem"), (0.14, 0.02, 0.028), "accent_bright", parent=body,
            loc=(0, -0.172, 0.54))
    # back tabard & banner
    kit.prism_xz(N("TabardBack"), [(-0.12, 0.0), (0.12, 0.0), (0.14, -0.36), (0.0, -0.46), (-0.14, -0.36)],
                 0.035, "weave_dark", parent=body, loc=(0, 0.15, 1.04))
    kit.prism_xz(N("BannerBack"), [(-0.16, 0.12), (0.16, 0.12), (0.20, -0.44), (0.0, -0.58), (-0.20, -0.44)],
                 0.025, "OwnerPrimary", parent=body, loc=(0, 0.18, 1.32))
    kit.octa(N("Emblem"), 0.06, "OwnerAccent", parent=body, loc=(0, -0.185, 1.075),
             shape_scale=(1.0, 0.4, 1.1))

    # broad torso core
    kit.frustum(N("Torso"), (0.46, 0.26), (0.62, 0.30), 0.46, "porcelain_dark",
                parent=body, loc=(0, 0, 1.35))
    # dark graphite chest void
    kit.box(N("ChestVoid"), (0.38, 0.09, 0.34), "metal_dark", parent=body, loc=(0, -0.14, 1.36))
    # glowing cyan blueprint ribs inside the void (Glow)
    kit.glow.location = (0.0, -0.195, 1.36)
    for i, zz in enumerate((-0.11, 0.0, 0.11)):
        kit.box(N("Rib"), (0.42, 0.022, 0.034), "EmissiveGlow", parent=kit.glow, loc=(0, 0, zz))
    kit.box(N("RibSpine"), (0.026, 0.022, 0.30), "EmissiveGlow", parent=kit.glow, loc=(0, 0.004, 0))
    kit.torus(N("RibRing"), 0.10, 0.016, 10, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, -0.012, 0), rot=(math.pi / 2, 0, 0))
    # ivory pectoral framing plates
    for side in (1, -1):
        pts = [(0.10, 1.58), (0.36, 1.57), (0.40, 1.36), (0.28, 1.18), (0.12, 1.22)]
        kit.prism_xz(N("Pectoral"), [(side * x, z) for x, z in pts], 0.10, "porcelain",
                     parent=body, loc=(0, -0.13, 0))
        kit.box(N("PectoralStripe"), (0.024, 0.035, 0.22), "accent_bright", parent=body,
                loc=(side * 0.30, -0.188, 1.37), rot=(0, side * 0.20, 0))
        kit.box(N("PectoralLine"), (0.12, 0.02, 0.016), "metal_dark", parent=body,
                loc=(side * 0.24, -0.185, 1.50), rot=(0, side * 0.1, 0))

    # --- massive layered faceted shoulder blocks ---------------------------
    for side in (1, -1):
        base = [(0.24, 1.72), (0.48, 1.86), (0.78, 1.76), (0.84, 1.54), (0.64, 1.40), (0.34, 1.44)]
        kit.prism_xz(N("PauldronBase"), [(side * x, z) for x, z in base], 0.42, "porcelain",
                     parent=body, loc=(0, 0, 0))
        graphite = [(0.32, 1.80), (0.58, 1.90), (0.80, 1.78), (0.78, 1.62), (0.56, 1.66)]
        kit.prism_xz(N("PauldronGraphite"), [(side * x, z) for x, z in graphite], 0.34, "metal_dark",
                     parent=body, loc=(0, -0.015, 0))
        vellum = [(0.38, 1.76), (0.68, 1.80), (0.84, 1.66), (0.72, 1.50), (0.46, 1.56)]
        kit.prism_xz(N("PauldronVellum"), [(side * x, z) for x, z in vellum], 0.07, "porcelain_trim",
                     parent=body, loc=(0, -0.21, 0))
        kit.box(N("PauldronRedline"), (0.28, 0.045, 0.032), "accent_bright", parent=body,
                loc=(side * 0.60, -0.235, 1.49), rot=(0, side * 0.22, 0))
        kit.box(N("PauldronSeam"), (0.016, 0.04, 0.24), "metal_dark", parent=body,
                loc=(side * 0.52, -0.235, 1.66), rot=(0, side * 0.30, 0))
        outer = [(0.42, 1.80), (0.66, 1.86), (0.80, 1.72), (0.70, 1.56), (0.48, 1.62)]
        kit.prism_xz(N("PauldronOuter"), [(side * x, z) for x, z in outer], 0.16, "porcelain_trim",
                     parent=body, loc=(0, -0.06, 0))
        kit.box(N("PauldronTopTick"), (0.16, 0.20, 0.03), "metal_dark", parent=body,
                loc=(side * 0.60, 0.0, 1.885), rot=(0, 0, 0))

    # --- half-sculpted helm -------------------------------------------------
    kit.box(N("HelmCore"), (0.24, 0.24, 0.28), "metal_dark", parent=body, loc=(0, 0, 1.82))
    # ivory left half helm (+X)
    kit.prism_xz(N("HelmHalf"), [(0.0, 1.98), (0.16, 1.96), (0.185, 1.80), (0.12, 1.66), (0.0, 1.64)],
                 0.30, "porcelain", parent=body, loc=(0, -0.02, 0))
    kit.box(N("HelmLine"), (0.014, 0.014, 0.20), "metal_dark", parent=body, loc=(0.075, -0.155, 1.82))
    kit.box(N("HelmNotch"), (0.08, 0.02, 0.014), "metal_dark", parent=body, loc=(0.075, -0.155, 1.88))
    # crest fin
    kit.prism_xz(N("HelmCrest"), [(-0.045, 1.96), (0.0, 2.16), (0.06, 1.97), (0.025, 1.90), (-0.035, 1.90)],
                 0.045, "porcelain_dark", parent=body, loc=(0, 0.02, 0))
    # hollow visor cavity + cyan blueprint grid
    kit.box(N("VisorVoid"), (0.22, 0.05, 0.075), "metal_dark", parent=body, loc=(0, -0.135, 1.82))
    kit.box(N("VisorGridH"), (0.17, 0.012, 0.017), "EmissiveGlow", parent=body, loc=(0, -0.165, 1.82))
    kit.box(N("VisorGridV"), (0.017, 0.012, 0.06), "EmissiveGlow", parent=body, loc=(0.02, -0.166, 1.82))
    # diagonal vermilion editorial strike-line
    kit.box(N("HelmStrike"), (0.36, 0.035, 0.042), "EmissiveAccent", parent=body,
            loc=(0, -0.168, 1.83), rot=(0, 0.72, 0))
    kit.box(N("HelmStrike2"), (0.22, 0.028, 0.022), "accent_bright", parent=body,
            loc=(-0.02, -0.174, 1.83), rot=(0, 0.72, 0))
    kit.box(N("HelmBracketA"), (0.035, 0.024, 0.018), "accent_bright", parent=body, loc=(0.165, -0.15, 1.92))
    kit.box(N("HelmBracketB"), (0.018, 0.024, 0.05), "accent_bright", parent=body, loc=(0.178, -0.15, 1.90))
    kit.box(N("HelmCrease"), (0.018, 0.03, 0.26), "metal_dark", parent=body, loc=(0.11, -0.165, 1.82))
    kit.box(N("HelmNeckGuard"), (0.30, 0.06, 0.07), "porcelain_dark", parent=body,
            loc=(0, 0.10, 1.70), rot=(-0.25, 0, 0))
    for leg in (leg_l, leg_r):
        kit.octa(N("GreaveBolt"), 0.036, "gold", parent=leg, loc=(0, -0.18, -0.52),
                 shape_scale=(1.0, 0.5, 1.0))
        kit.box(N("BootBuckle"), (0.07, 0.04, 0.05), "gold", parent=leg, loc=(0, -0.18, -0.82))

    # back spine ridges & cyan recess
    kit.box(N("BackSpine"), (0.10, 0.05, 0.42), "metal_dark", parent=body, loc=(0, 0.175, 1.36))
    kit.box(N("BackSpineGlow"), (0.03, 0.03, 0.30), "EmissiveGlow", parent=body, loc=(0, 0.205, 1.36))
    kit.box(N("BackSpineGlow2"), (0.14, 0.03, 0.028), "EmissiveGlow", parent=body, loc=(0, 0.205, 1.46))
    kit.box(N("BackSpineGlow3"), (0.14, 0.03, 0.028), "EmissiveGlow", parent=body, loc=(0, 0.205, 1.28))
    kit.box(N("TabardTrim"), (0.045, 0.022, 0.30), "porcelain_trim", parent=body,
            loc=(0, -0.188, 0.84))
    kit.box(N("BackTabardHem"), (0.16, 0.022, 0.03), "accent_bright", parent=body,
            loc=(0, 0.175, 0.63))

    # --- arms & gauntlets ---------------------------------------------------
    for side in (1, -1):
        kit.ico(N("ShoulderArm"), 1, 0.10, "porcelain_dark", parent=body,
                loc=(side * 0.42, 0, 1.54))
        kit.between(N("UpperArm"), (side * 0.42, 0, 1.52), (side * 0.48, -0.08, 1.26),
                    0.085, 0.075, 6, "porcelain_dark", parent=body)
        kit.prism_xz(N("ArmVellum"), [(-0.07, 0.10), (0.07, 0.08), (0.06, -0.08), (0.0, -0.14), (-0.06, -0.07)],
                     0.09, "porcelain_trim", parent=body, loc=(side * 0.50, -0.03, 1.40),
                     rot=(0, 0, side * -0.15))
        kit.octa(N("Elbow"), 0.10, "metal_dark", parent=body, loc=(side * 0.48, -0.08, 1.26),
                 shape_scale=(1.0, 1.0, 0.9))
        kit.box_between(N("Forearm"), (side * 0.48, -0.08, 1.24), (side * 0.35, -0.34, 0.89),
                        0.175, 0.165, "porcelain", parent=body)
        kit.box(N("Gauntlet"), (0.19, 0.19, 0.18), "porcelain_dark", parent=body,
                loc=(side * 0.40, -0.23, 1.05), rot=(0.55, 0, side * 0.26), bevel=0.02)
        kit.box(N("GauntletBand"), (0.20, 0.035, 0.20), "accent_bright", parent=body,
                loc=(side * 0.40, -0.23, 1.04), rot=(0.55, 0, side * 0.26))
        kit.ico(N("Fist"), 1, 0.10, "metal_dark", parent=body, loc=(side * 0.35, -0.35, 0.87))
        kit.octa(N("HandPin"), 0.036, "accent_bright", parent=body,
                 loc=(side * 0.35, -0.44, 0.88), shape_scale=(1, 0.4, 1))

    # --- crossed redaction blades (Weapon) ----------------------------------
    kit.weapon.location = (0.0, -0.32, 1.32)
    weapon = kit.weapon
    blade_pts = [(-0.045, -0.56), (0.045, -0.56), (0.085, -0.30), (0.135, -0.05), (0.155, 0.28),
                 (0.115, 0.56), (0.035, 0.84), (-0.03, 0.62), (-0.075, 0.34), (-0.085, 0.02),
                 (-0.06, -0.28)]
    edge_pts = [(0.09, -0.28), (0.15, 0.22), (0.045, 0.83), (0.10, 0.52), (0.115, 0.20), (0.055, -0.27)]
    for idx, (ang, yoff, edge_mat) in enumerate(((0.62, -0.045, "EmissiveAccent"),
                                                  (-0.62, 0.045, "accent_bright"))):
        kit.prism_xz(N("Blade"), blade_pts, 0.045, "metal_dark", parent=weapon,
                     loc=(0, yoff, 0), rot=(0, ang, 0))
        kit.prism_xz(N("BladeEdge"), edge_pts, 0.055, edge_mat, parent=weapon,
                     loc=(0, yoff, 0), rot=(0, ang, 0))
        kit.prism_xz(N("BladeFace"), [(-0.04, -0.30), (0.02, -0.30), (0.06, 0.22), (0.05, 0.52),
                                      (-0.015, 0.56), (-0.055, 0.24)],
                     0.05, "porcelain_dark", parent=weapon, loc=(0, yoff, 0), rot=(0, ang, 0))
        p0 = _rot_y(0, -0.42, ang)
        p1 = _rot_y(0, 0.66, ang)
        kit.box_between(N("BladeFuller"), (p0[0], yoff - 0.04, p0[1]), (p1[0], yoff - 0.04, p1[1]),
                        0.022, 0.02, "accent_bright", parent=weapon)
        g = _rot_y(0, -0.54, ang)
        kit.box(N("BladeGuard"), (0.29, 0.075, 0.06), "gold_bright", parent=weapon,
                loc=(g[0], yoff, g[1]), rot=(0, ang, 0))
        h0 = _rot_y(0, -0.56, ang)
        h1 = _rot_y(0, -0.76, ang)
        kit.box_between(N("BladeHandle"), (h0[0], yoff, h0[1]), (h1[0], yoff, h1[1]),
                        0.075, 0.075, "leather_dark", parent=weapon)
        p = _rot_y(0, -0.78, ang)
        kit.octa(N("BladePommel"), 0.06, "gold", parent=weapon, loc=(p[0], yoff, p[1]),
                 rot=(0, ang, 0), shape_scale=(0.9, 0.8, 1.2))
        # dangling vermilion seal ribbon near the guard
        rr = _rot_y(0.12, -0.52, ang)
        kit.box(N("BladeRibbon"), (0.035, 0.025, 0.17), "accent_bright", parent=weapon,
                loc=(rr[0], yoff - 0.03, rr[1] - 0.08), rot=(0, ang * 0.4, 0))
        # glowing strike runes along the blade spine
        for k, (bx, bz) in enumerate(((-0.02, -0.20), (-0.02, 0.02), (0.0, 0.24))):
            q = _rot_y(bx, bz, ang)
            kit.box(N("BladeRune"), (0.028, 0.062, 0.075), "EmissiveAccent" if k == 1 else "core_bright",
                    parent=weapon, loc=(q[0], yoff, q[1]), rot=(0, ang, 0))
    tip = _rot_y(0.035, 0.84, 0.62)
    kit.muzzle.location = (tip[0], -0.045, tip[1])


# ---------------------------------------------------------------------------
# 4. Redactor (caster / Actualize)
# ---------------------------------------------------------------------------

def _redactor(kit):
    N = _counter("Rdr")
    body = kit.body

    # --- legs & boots under the robe ---------------------------------------
    leg_l, leg_r = kit.make_legs(hip_x=0.10, hip_z=0.70)
    for side, leg in ((1, leg_l), (-1, leg_r)):
        kit.between(N("Leg"), (0, 0, 0), (0, 0, -0.52), 0.075, 0.06, 6, "metal_dark", parent=leg)
        kit.box(N("Boot"), (0.14, 0.26, 0.09), "metal_dark", parent=leg, loc=(0, -0.05, -0.655))
        kit.octa(N("BootToe"), 0.07, "porcelain_dark", parent=leg, loc=(0, -0.195, -0.650),
                 shape_scale=(0.8, 1.2, 0.6))
        kit.box(N("BootTrim"), (0.15, 0.03, 0.028), "accent_bright", parent=leg,
                loc=(0, -0.12, -0.63))

    # --- pleated parchment robe --------------------------------------------
    kit.frustum(N("RobeSkirt"), (0.56, 0.42), (0.34, 0.27), 0.98, "cloth", parent=body,
                loc=(0, 0, 0.74))
    kit.frustum(N("RobeHem"), (0.60, 0.46), (0.57, 0.43), 0.075, "porcelain_dark", parent=body,
                loc=(0, 0, 0.285))
    # layered origami pleat panels
    pl_pts = [(0.02, 0.50), (0.17, 0.47), (0.23, -0.48), (0.06, -0.52)]
    for side in (1, -1):
        kit.prism_xz(N("FrontPleat"), [(side * x, z) for x, z in pl_pts], 0.035, "cloth_weave",
                     parent=body, loc=(0, -0.205, 0.74))
        kit.prism_xz(N("BackPleat"), [(side * x, z) for x, z in pl_pts], 0.035, "cloth_weave",
                     parent=body, loc=(0, 0.205, 0.74))
    # side pleats in YZ plane
    side_pts = [(-0.15, 0.48), (0.15, 0.48), (0.21, -0.47), (-0.21, -0.47)]
    for side in (1, -1):
        kit.prism_xz(N("SidePleat"), side_pts, 0.035, "cloth_weave", parent=body,
                     loc=(side * 0.295, 0, 0.74), rot=(0, 0, math.pi / 2))
    # pleat fold lines
    for side in (1, -1):
        kit.box_between(N("PleatLineF"), (side * 0.12, -0.228, 1.16), (side * 0.18, -0.24, 0.32),
                        0.016, 0.022, "metal_dark", parent=body)
        kit.box_between(N("PleatLineS"), (side * 0.30, -0.10, 1.12), (side * 0.33, -0.16, 0.34),
                        0.016, 0.022, "metal_dark", parent=body)
    # cyan schematic glyphs on the robe
    for side, zz, ww in ((1, 0.95, 0.11), (-1, 0.80, 0.09), (1, 0.58, 0.07), (-1, 0.48, 0.055)):
        kit.box(N("GlyphH"), (ww, 0.014, 0.016), "core_bright", parent=body,
                loc=(side * 0.09, -0.233, zz))
        kit.box(N("GlyphV"), (0.014, 0.014, 0.075), "core_bright", parent=body,
                loc=(side * 0.12, -0.233, zz - 0.03))
    kit.box(N("GlyphGlow"), (0.012, 0.016, 0.30), "EmissiveGlow", parent=body,
            loc=(-0.045, -0.238, 0.78))
    # back robe schematic column & hem embroidery
    for zz in (0.96, 0.78, 0.60):
        kit.box(N("BackGlyph"), (0.10, 0.016, 0.016), "core_bright", parent=body,
                loc=(0.06, 0.235, zz))
        kit.box(N("BackGlyphV"), (0.016, 0.016, 0.11), "core_bright", parent=body,
                loc=(0.09, 0.235, zz - 0.03))
    for side in (1, -1):
        kit.box(N("HemGlyph"), (0.022, 0.02, 0.18), "accent_bright", parent=body,
                loc=(side * 0.20, -0.22, 0.48))
        kit.box(N("HemGlyphS"), (0.022, 0.02, 0.16), "core_bright", parent=body,
                loc=(side * 0.315, -0.02, 0.48))
    # extra origami front pleat layers
    pl2 = [(0.03, 0.42), (0.13, 0.39), (0.17, -0.40), (0.05, -0.44)]
    for side in (1, -1):
        kit.prism_xz(N("FrontPleat2"), [(side * x, z) for x, z in pl2], 0.028, "porcelain_trim",
                     parent=body, loc=(0, -0.225, 0.74))

    # --- bodice, stole, belt & collar --------------------------------------
    kit.frustum(N("Bodice"), (0.32, 0.25), (0.44, 0.31), 0.48, "cloth", parent=body,
                loc=(0, 0, 1.48))
    # OwnerPrimary stole down the left front
    kit.prism_xz(N("Stole"), [(-0.16, 0.25), (-0.01, 0.25), (0.015, -0.25), (-0.055, -0.33), (-0.125, -0.24)],
                 0.035, "OwnerPrimary", parent=body, loc=(0, -0.176, 1.47))
    # folded ivory lapel on the right
    kit.prism_xz(N("Lapel"), [(0.02, 0.25), (0.19, 0.22), (0.25, 0.10), (0.10, -0.22), (0.02, -0.25)],
                 0.032, "porcelain_trim", parent=body, loc=(0, -0.172, 1.47))
    kit.box(N("LapelLine"), (0.015, 0.016, 0.34), "metal_dark", parent=body,
            loc=(0.105, -0.196, 1.47), rot=(0, -0.15, 0))
    kit.box(N("LapelGlyph"), (0.07, 0.016, 0.014), "core_bright", parent=body,
            loc=(0.10, -0.20, 1.40), rot=(0, -0.15, 0))
    # OwnerSecondary sash / belt
    kit.box(N("Sash"), (0.37, 0.29, 0.065), "OwnerSecondary", parent=body, loc=(0, 0, 1.235))
    kit.octa(N("Emblem"), 0.058, "OwnerAccent", parent=body, loc=(0, -0.155, 1.235),
             shape_scale=(1.0, 0.4, 1.1))
    kit.box(N("SashTail"), (0.055, 0.03, 0.30), "OwnerPrimary", parent=body,
            loc=(0.14, -0.17, 1.09), rot=(0, 0.10, 0))
    # high folded origami collar
    for side in (1, -1):
        kit.prism_xz(N("Collar"), [(side * 0.02, 1.62), (side * 0.10, 2.15), (side * 0.29, 2.21),
                                   (side * 0.33, 1.74), (side * 0.18, 1.60)],
                     0.055, "porcelain", parent=body, loc=(0, 0.075, 0))
        kit.box_between(N("CollarEdge"), (side * 0.10, 0.11, 2.13), (side * 0.29, 0.11, 2.19),
                        0.022, 0.022, "gold", parent=body)
    # shoulder mantle plates
    for side in (1, -1):
        kit.prism_xz(N("Shoulder"), [(side * 0.19, 1.70), (side * 0.35, 1.73), (side * 0.42, 1.60),
                                     (side * 0.30, 1.50), (side * 0.20, 1.56)],
                     0.30, "porcelain_trim", parent=body, loc=(0, 0.0, 0))
        kit.box(N("ShoulderTick"), (0.09, 0.03, 0.016), "accent_bright", parent=body,
                loc=(side * 0.31, -0.155, 1.66), rot=(0, side * 0.2, 0))
        kit.box(N("CollarCyan"), (0.014, 0.03, 0.36), "EmissiveGlow", parent=body,
                loc=(side * 0.17, 0.095, 1.94), rot=(0, side * -0.16, 0))

    # --- wide sleeves & hands ----------------------------------------------
    # left (+X) conducting arm
    kit.ico(N("ShoulderL"), 1, 0.07, "porcelain_dark", parent=body, loc=(0.25, 0, 1.64))
    kit.between(N("UpperSleeveL"), (0.25, 0, 1.62), (0.39, -0.10, 1.42), 0.075, 0.10, 6, "cloth", parent=body)
    kit.octa(N("ElbowL"), 0.07, "metal_dark", parent=body, loc=(0.39, -0.10, 1.42))
    kit.between(N("ForeSleeveL"), (0.39, -0.10, 1.42), (0.36, -0.30, 1.56), 0.09, 0.13, 6, "cloth", parent=body)
    kit.cyl(N("CuffL"), 6, 0.13, 0.135, 0.045, "porcelain_trim", parent=body,
            loc=(0.36, -0.305, 1.565), rot=(0.62, 0.12, 0))
    kit.octa(N("HandL"), 0.05, "porcelain", parent=body, loc=(0.35, -0.355, 1.60),
             shape_scale=(0.75, 1.15, 0.65))
    # right (-X) arm holding the editorial pen
    kit.ico(N("ShoulderR"), 1, 0.07, "porcelain_dark", parent=body, loc=(-0.25, 0, 1.64))
    kit.between(N("UpperSleeveR"), (-0.25, 0, 1.62), (-0.39, -0.08, 1.40), 0.075, 0.10, 6, "cloth", parent=body)
    kit.octa(N("ElbowR"), 0.07, "metal_dark", parent=body, loc=(-0.39, -0.08, 1.40))
    kit.between(N("ForeSleeveR"), (-0.39, -0.08, 1.40), (-0.38, -0.26, 1.28), 0.09, 0.11, 6, "cloth", parent=body)
    kit.cyl(N("CuffR"), 6, 0.11, 0.115, 0.045, "porcelain_trim", parent=body,
            loc=(-0.38, -0.28, 1.27), rot=(0.9, -0.2, 0))
    kit.octa(N("HandR"), 0.05, "porcelain", parent=body, loc=(-0.38, -0.31, 1.24),
             shape_scale=(0.75, 1.15, 0.65))
    for side in (1, -1):
        kit.box(N("SleeveFold"), (0.016, 0.03, 0.20), "metal_dark", parent=body,
                loc=(side * 0.36, -0.14, 1.48), rot=(0.55, side * 0.28, 0))

    # --- head, half-drawn mask & crown -------------------------------------
    kit.cyl(N("Neck"), 6, 0.05, 0.058, 0.13, "metal_dark", parent=body, loc=(0, 0, 1.75))
    kit.ico(N("HeadCore"), 1, 0.135, "metal_dark", parent=body, loc=(0, -0.01, 1.98))
    # smooth left half mask (+X)
    kit.prism_xz(N("MaskHalf"), [(0.0, 2.14), (0.075, 2.13), (0.125, 2.04), (0.10, 1.90),
                                 (0.03, 1.84), (0.0, 1.85)],
                 0.14, "porcelain", parent=body, loc=(0, -0.07, 0))
    kit.prism_xz(N("MaskNose"), [(0.0, 2.13), (0.045, 2.02), (0.028, 1.90), (0.0, 1.87),
                                 (-0.022, 1.90), (-0.018, 2.04)],
                 0.055, "porcelain_trim", parent=body, loc=(0, -0.142, 0))
    kit.box(N("MaskBrow"), (0.10, 0.02, 0.018), "porcelain_dark", parent=body,
            loc=(0.055, -0.14, 2.085), rot=(0, 0.18, 0))
    kit.box(N("MaskLine"), (0.02, 0.018, 0.15), "metal_dark", parent=body,
            loc=(0.075, -0.142, 1.97))
    # dark unfinished right side: graphite grid + glowing eye
    for zz in (1.93, 1.99, 2.05):
        kit.box(N("FaceGrid"), (0.09, 0.014, 0.009), "metal_bright", parent=body,
                loc=(-0.05, -0.136, zz))
    kit.box(N("FaceGridV"), (0.009, 0.014, 0.15), "metal_bright", parent=body,
            loc=(-0.075, -0.136, 1.99))
    kit.octa(N("EyeGlow"), 0.032, "EmissiveGlow", parent=body, loc=(-0.052, -0.148, 2.035),
             shape_scale=(1.15, 0.45, 0.85))
    kit.box(N("InsightLineA"), (0.10, 0.016, 0.012), "EmissiveGlow", parent=body,
            loc=(-0.10, -0.155, 2.075), rot=(0, 0, 0.45))
    kit.box(N("InsightLineB"), (0.075, 0.016, 0.012), "EmissiveGlow", parent=body,
            loc=(-0.145, -0.15, 2.10), rot=(0, 0, -0.35))
    # glowing vermilion vertical bar splitting the mask
    kit.box(N("MaskSplit"), (0.036, 0.04, 0.36), "EmissiveAccent", parent=body,
            loc=(0, -0.148, 2.00))
    # asymmetric folded miter/horn on the left (+X)
    kit.prism_xz(N("Crown"), [(0.04, 2.16), (0.11, 2.36), (0.22, 2.30), (0.17, 2.12), (0.09, 2.08)],
                 0.08, "porcelain", parent=body, loc=(0, 0.0, 0))
    kit.box(N("CrownMark"), (0.055, 0.032, 0.026), "accent_bright", parent=body,
            loc=(0.145, -0.01, 2.315), rot=(0, 0.35, 0))
    # half-drawn scroll on the right (-X)
    kit.cyl(N("Scroll"), 6, 0.036, 0.036, 0.13, "weave", parent=body,
            loc=(-0.155, 0.01, 2.08), rot=(0, math.pi / 2, 0))
    kit.octa(N("ScrollCap"), 0.045, "gold", parent=body, loc=(-0.215, 0.01, 2.08),
             shape_scale=(0.5, 1.0, 1.0))
    # floating vermilion crop bracket beside the head
    kit.box(N("HeadBracketV"), (0.02, 0.026, 0.16), "accent_bright", parent=body,
            loc=(0.22, -0.10, 2.18))
    kit.box(N("HeadBracketA"), (0.024, 0.026, 0.055), "accent_bright", parent=body,
            loc=(0.205, -0.10, 2.255))
    kit.box(N("HeadBracketB"), (0.024, 0.026, 0.055), "accent_bright", parent=body,
            loc=(0.205, -0.10, 2.105))
    # mask cheek facet & asymmetric lower jaw
    kit.prism_xz(N("MaskCheek"), [(0.06, 2.06), (0.125, 2.04), (0.10, 1.90), (0.045, 1.87)],
                 0.05, "porcelain_trim", parent=body, loc=(0, -0.105, 0))
    kit.box(N("MaskJaw"), (0.11, 0.028, 0.024), "metal_dark", parent=body,
            loc=(-0.04, -0.14, 1.875))

    # --- huge hovering editorial brackets [ ] (Spin) -----------------------
    kit.make_spin(location=(0.0, 0.06, 1.44))
    spin = kit.spin
    for side in (1, -1):
        # outer vermilion bracket
        kit.box(N("BracketVermilion"), (0.085, 0.075, 1.18), "EmissiveAccent", parent=spin,
                loc=(side * 0.68, 0, 0))
        kit.box(N("BracketTabT"), (0.26, 0.075, 0.09), "EmissiveAccent", parent=spin,
                loc=(side * 0.55, 0, 0.545))
        kit.box(N("BracketTabB"), (0.26, 0.075, 0.09), "EmissiveAccent", parent=spin,
                loc=(side * 0.55, 0, -0.545))
        # inner cyan blueprint echo
        kit.box(N("BracketCyanV"), (0.026, 0.082, 0.98), "EmissiveGlow", parent=spin,
                loc=(side * 0.598, 0, 0))
        kit.box(N("BracketCyanT"), (0.17, 0.082, 0.026), "EmissiveGlow", parent=spin,
                loc=(side * 0.548, 0, 0.455))
        kit.box(N("BracketCyanB"), (0.17, 0.082, 0.026), "EmissiveGlow", parent=spin,
                loc=(side * 0.548, 0, -0.455))
        # brass calibration clasps
        kit.box(N("BracketClaspT"), (0.115, 0.095, 0.13), "gold", parent=spin,
                loc=(side * 0.68, 0, 0.30))
        kit.box(N("BracketClaspB"), (0.115, 0.095, 0.13), "gold", parent=spin,
                loc=(side * 0.68, 0, -0.30))
        # floating OwnerPrimary ribbon tab
        kit.box(N("BracketRibbon"), (0.045, 0.03, 0.22), "OwnerPrimary", parent=spin,
                loc=(side * 0.45, 0.02, -0.66), rot=(0, side * 0.12, 0))
        # vermilion tick marks
        kit.box(N("BracketTick"), (0.07, 0.085, 0.024), "accent_bright", parent=spin,
                loc=(side * 0.66, 0, 0.14))
        kit.box(N("BracketTick2"), (0.07, 0.085, 0.024), "accent_bright", parent=spin,
                loc=(side * 0.66, 0, -0.14))

    # floating script slips near the brackets
    kit.prism_xz(N("ScriptSlipA"), [(-0.07, 0.06), (0.07, 0.08), (0.06, -0.05), (0.0, -0.08),
                                    (-0.06, -0.03)],
                 0.02, "weave", parent=body, loc=(0.50, -0.05, 2.10), rot=(0, 0, 0.20))
    kit.prism_xz(N("ScriptSlipB"), [(-0.06, 0.05), (0.06, 0.06), (0.055, -0.05), (0.0, -0.07),
                                    (-0.05, -0.03)],
                 0.018, "porcelain_trim", parent=body, loc=(-0.50, -0.06, 0.78), rot=(0, 0, -0.28))
    kit.box(N("SlipGlyphA"), (0.08, 0.016, 0.012), "core_bright", parent=body,
            loc=(0.50, -0.07, 2.10), rot=(0, 0, 0.20))
    kit.box(N("SlipGlyphB"), (0.065, 0.016, 0.012), "accent_bright", parent=body,
            loc=(-0.50, -0.08, 0.79), rot=(0, 0, -0.28))

    # --- editorial nib-pen (Weapon) ----------------------------------------
    kit.weapon.location = (-0.36, -0.30, 1.32)
    weapon = kit.weapon
    wtilt = -0.35
    ws, wc = math.sin(0.35), math.cos(0.35)

    def wp(t):
        return (0.0, ws * t, wc * t)

    kit.cyl(N("PenShaft"), 6, 0.026, 0.038, 0.72, "metal_dark", parent=weapon,
            loc=wp(0.10), rot=(wtilt, 0, 0))
    kit.cyl(N("PenCollar"), 6, 0.052, 0.052, 0.06, "gold", parent=weapon,
            loc=wp(0.30), rot=(wtilt, 0, 0))
    kit.torus(N("PenGlowRing"), 0.048, 0.013, 8, 4, "EmissiveGlow", parent=weapon,
              loc=wp(0.20), rot=(wtilt, 0, 0))
    kit.octa(N("PenFinial"), 0.16, "EmissiveAccent", parent=weapon, loc=wp(0.50),
             rot=(wtilt, 0, 0), shape_scale=(0.36, 0.30, 1.35))
    kit.octa(N("PenNib"), 0.10, "metal_bright", parent=weapon, loc=wp(-0.42),
             rot=(wtilt, 0, 0), shape_scale=(0.35, 0.30, 1.5))
    kit.box(N("PenSlit"), (0.016, 0.012, 0.22), "EmissiveGlow", parent=weapon,
            loc=(0.0, wp(-0.38)[1] - 0.034, wp(-0.38)[2]), rot=(wtilt, 0, 0))
    kit.box(N("PenRibbon"), (0.035, 0.022, 0.18), "accent_bright", parent=weapon,
            loc=wp(0.36))
    # hanging ribbon near collar
    kit.prism_xz(N("PenBookmark"), [(-0.035, 0.02), (0.035, 0.02), (0.04, -0.14), (0.0, -0.21), (-0.035, -0.13)],
                 0.02, "OwnerPrimary", parent=weapon, loc=(0.055, 0.02, 0.04), rot=(wtilt, 0.2, 0))
    kit.muzzle.location = wp(-0.57)

    # sleeve embroidery & cuff trim
    for side in (1, -1):
        kit.box(N("SleeveGlyph"), (0.016, 0.022, 0.24), "core_bright", parent=body,
                loc=(side * 0.34, -0.13, 1.48), rot=(0.55, side * 0.28, 0))
        kit.box(N("CuffTrim"), (0.14, 0.045, 0.03), "accent_bright", parent=body,
                loc=(side * 0.38, -0.225, 1.33), rot=(0.55, 0, side * 0.2))

    # --- cyan core at the chest (Glow) -------------------------------------
    kit.glow.location = (0.0, -0.17, 1.56)
    kit.ico(N("CoreOrb"), 1, 0.072, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("CoreRing"), 0.115, 0.014, 10, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.octa(N("CoreFacet"), 0.032, "core_bright", parent=kit.glow, loc=(0, -0.02, 0))


# ---------------------------------------------------------------------------
# 5. Draft Golem (heavy architectural mannequin)
# ---------------------------------------------------------------------------

def _draft_golem(kit):
    N = _counter("Gom")
    body = kit.body

    # --- heavy blocky legs ------------------------------------------------
    leg_l, leg_r = kit.make_legs(hip_x=0.30, hip_z=1.05)
    for side, leg in ((1, leg_l), (-1, leg_r)):
        kit.box(N("Thigh"), (0.30, 0.34, 0.46), "porcelain", parent=leg, loc=(0, 0, -0.24),
                bevel=0.025)
        kit.prism_xz(N("ThighCarve"), [(-0.13, 0.20), (0.13, 0.20), (0.15, 0.02), (0.08, -0.18),
                                       (-0.09, -0.18), (-0.15, 0.0)],
                     0.05, "porcelain_trim", parent=leg, loc=(0, -0.18, -0.24))
        kit.box(N("ThighGroove"), (0.022, 0.025, 0.32), "metal_dark", parent=leg,
                loc=(0, -0.21, -0.24))
        # floating detached knee cap + glowing wireframe joint
        kit.ico(N("KneeJoint"), 1, 0.09, "EmissiveGlow", parent=leg, loc=(0, -0.02, -0.50))
        kit.octa(N("KneeCap"), 0.14, "porcelain_dark", parent=leg, loc=(0, -0.17, -0.52),
                 shape_scale=(1.0, 0.55, 1.05))
        kit.octa(N("KneePin"), 0.046, "accent_bright", parent=leg,
                 loc=(side * 0.18, -0.03, -0.50), shape_scale=(0.8, 0.8, 1.2))
        kit.box(N("Shin"), (0.32, 0.36, 0.42), "porcelain", parent=leg, loc=(0, -0.01, -0.72),
                bevel=0.022)
        kit.prism_xz(N("ShinCarve"), [(-0.12, 0.15), (0.12, 0.15), (0.14, 0.0), (0.06, -0.16),
                                      (-0.07, -0.16), (-0.14, 0.0)],
                     0.045, "porcelain_trim", parent=leg, loc=(0, -0.19, -0.72))
        kit.box(N("ShinLine"), (0.02, 0.025, 0.30), "metal_dark", parent=leg,
                loc=(0, -0.215, -0.72))
        kit.box(N("Foot"), (0.40, 0.56, 0.16), "porcelain_dark", parent=leg, loc=(0, -0.07, -0.97),
                bevel=0.02)
        kit.box(N("ToePlate"), (0.34, 0.16, 0.11), "porcelain", parent=leg, loc=(0, -0.28, -0.975),
                bevel=0.015)
        kit.box(N("FootStrap"), (0.412, 0.055, 0.042), "accent_bright", parent=leg,
                loc=(0, -0.17, -0.925))
        kit.box(N("AnkleGlow"), (0.18, 0.03, 0.03), "EmissiveGlow", parent=leg,
                loc=(0, -0.175, -0.90))
        # hanging vellum flap on outer thigh
        kit.prism_xz(N("ThighFlap"), [(side * 0.14, 0.08), (side * 0.22, 0.04),
                                      (side * 0.24, -0.16), (side * 0.18, -0.24), (side * 0.13, -0.10)],
                     0.04, "weave", parent=leg, loc=(0, 0.02, -0.22))

    # --- pelvis, banners & belt -------------------------------------------
    kit.frustum(N("Pelvis"), (0.68, 0.44), (0.58, 0.38), 0.24, "porcelain_dark",
                parent=body, loc=(0, 0, 1.18))
    kit.box(N("Belt"), (0.72, 0.46, 0.10), "metal_dark", parent=body, loc=(0, 0, 1.30))
    kit.box(N("BeltStripe"), (0.74, 0.05, 0.045), "accent_bright", parent=body, loc=(0, -0.21, 1.30))
    # layered front banner OwnerPrimary / OwnerSecondary
    kit.prism_xz(N("FrontBanner"), [(-0.18, 0.16), (0.18, 0.16), (0.21, -0.28), (0.0, -0.46),
                                    (-0.21, -0.28)],
                 0.045, "OwnerPrimary", parent=body, loc=(0, -0.25, 1.00))
    kit.prism_xz(N("FrontBannerInner"), [(-0.11, 0.10), (0.11, 0.10), (0.12, -0.25), (0.0, -0.36),
                                         (-0.12, -0.25)],
                 0.026, "OwnerSecondary", parent=body, loc=(0, -0.285, 0.98))
    kit.box(N("BannerGlow"), (0.022, 0.022, 0.30), "EmissiveGlow", parent=body, loc=(0, -0.305, 0.86))
    kit.box(N("BannerHem"), (0.16, 0.03, 0.035), "accent_bright", parent=body, loc=(0, -0.29, 0.62))
    kit.prism_xz(N("BackBanner"), [(-0.17, 0.14), (0.17, 0.14), (0.19, -0.24), (0.0, -0.40),
                                   (-0.19, -0.24)],
                 0.04, "OwnerPrimary", parent=body, loc=(0, 0.26, 1.02))
    kit.octa(N("Emblem"), 0.11, "OwnerAccent", parent=body, loc=(0, -0.26, 1.28),
             shape_scale=(1.0, 0.4, 1.15))

    # --- hollow chest frame & glowing wireframe trusses -------------------
    kit.box(N("ChestBackVoid"), (0.44, 0.12, 0.56), "metal_dark", parent=body, loc=(0, 0.14, 1.78))
    for side in (1, -1):
        kit.box(N("ChestSlab"), (0.28, 0.42, 0.60), "porcelain", parent=body,
                loc=(side * 0.40, 0, 1.78), bevel=0.03)
        kit.box(N("ChestSlabGroove"), (0.03, 0.44, 0.46), "metal_dark", parent=body,
                loc=(side * 0.46, 0, 1.78))
        kit.box(N("ChestSlabTrim"), (0.16, 0.03, 0.34), "porcelain_trim", parent=body,
                loc=(side * 0.36, -0.22, 1.84))
        kit.box(N("ChestSlabLine"), (0.022, 0.03, 0.44), "metal_dark", parent=body,
                loc=(side * 0.34, -0.235, 1.78))
        kit.box(N("ChestGlowLine"), (0.02, 0.035, 0.28), "EmissiveGlow", parent=body,
                loc=(side * 0.27, -0.10, 1.78))
    # upper yoke & lower bridge
    kit.frustum(N("Yoke"), (0.94, 0.46), (0.76, 0.40), 0.18, "porcelain", parent=body,
                loc=(0, 0, 2.18))
    kit.box(N("YokeGroove"), (0.66, 0.03, 0.03), "metal_dark", parent=body, loc=(0, -0.22, 2.16))
    kit.box(N("LowerBridge"), (0.50, 0.36, 0.14), "metal_dark", parent=body, loc=(0, 0, 1.36))
    kit.box(N("BridgeGlow"), (0.42, 0.03, 0.03), "EmissiveGlow", parent=body, loc=(0, -0.19, 1.36))

    # glowing cyan wireframe trusses across the chest gap (Glow)
    kit.glow.location = (0.0, -0.06, 1.78)
    kit.ico(N("ChestCore"), 1, 0.11, "EmissiveGlow", parent=kit.glow, loc=(0, 0.02, 0))
    kit.torus(N("ChestRing"), 0.21, 0.020, 16, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, -0.02, 0), rot=(math.pi / 2, 0, 0))
    kit.box(N("TrussSpine"), (0.04, 0.04, 0.48), "EmissiveGlow", parent=kit.glow, loc=(0, -0.04, 0))
    for zz in (-0.15, 0.0, 0.15):
        kit.box(N("TrussRib"), (0.46, 0.04, 0.035), "EmissiveGlow", parent=kit.glow,
                loc=(0, -0.045, zz))
    kit.box_between(N("TrussDiagA"), (-0.22, -0.05, -0.22), (0.22, -0.05, 0.22), 0.03, 0.03,
                    "EmissiveGlow", parent=kit.glow)
    kit.box_between(N("TrussDiagB"), (0.22, -0.05, -0.22), (-0.22, -0.05, 0.22), 0.03, 0.03,
                    "EmissiveGlow", parent=kit.glow)
    for sx in (-1, 1):
        for sz in (-1, 1):
            kit.octa(N("TrussNode"), 0.04, "EmissiveGlow", parent=kit.glow,
                     loc=(sx * 0.23, -0.045, sz * 0.17))
    # wireframe echoes on the back cavity
    for zz in (-0.16, 0.0, 0.16):
        kit.box(N("BackTruss"), (0.44, 0.03, 0.032), "EmissiveGlow", parent=body,
                loc=(0, 0.21, 1.78 + zz))
    for sx in (-1, 1):
        kit.box(N("BackTrussV"), (0.03, 0.03, 0.46), "EmissiveGlow", parent=body,
                loc=(sx * 0.20, 0.21, 1.78))

    # --- massive floating shoulder blocks ---------------------------------
    for side in (1, -1):
        kit.box(N("ShoulderBlock"), (0.46, 0.62, 0.50), "porcelain", parent=body,
                loc=(side * 0.86, 0, 2.02), bevel=0.035)
        kit.box(N("ShoulderCap"), (0.52, 0.68, 0.14), "porcelain_trim", parent=body,
                loc=(side * 0.86, 0, 2.33), bevel=0.025)
        kit.prism_xz(N("ShoulderCrest"), [(side * 0.70, 2.34), (side * 0.86, 2.52),
                                          (side * 1.02, 2.34), (side * 0.92, 2.28),
                                          (side * 0.78, 2.28)],
                     0.30, "porcelain", parent=body, loc=(0, 0, 0))
        kit.prism_xz(N("ShoulderCarve"), [(side * 0.68, 2.20), (side * 0.86, 2.31),
                                          (side * 1.06, 2.20), (side * 1.07, 1.86),
                                          (side * 0.90, 1.74), (side * 0.72, 1.84)],
                     0.06, "porcelain_dark", parent=body, loc=(0, -0.33, 0))
        kit.box(N("ShoulderNotch"), (0.30, 0.66, 0.035), "metal_dark", parent=body,
                loc=(side * 0.86, 0, 2.265))
        kit.octa(N("ShoulderPin"), 0.055, "accent_bright", parent=body,
                 loc=(side * 0.86, -0.37, 2.02), shape_scale=(1.0, 0.5, 1.15))
        # glowing floating joint in the visible gap between torso and shoulder
        kit.ico(N("ShoulderJoint"), 1, 0.085, "EmissiveGlow", parent=body,
                loc=(side * 0.585, 0, 2.02))
        kit.between(N("ShoulderTrussT"), (side * 0.52, 0.14, 2.22), (side * 0.66, 0.14, 2.22),
                    0.028, 0.028, 4, "EmissiveGlow", parent=body)
        kit.between(N("ShoulderTrussB"), (side * 0.52, -0.14, 1.84), (side * 0.66, -0.14, 1.84),
                    0.028, 0.028, 4, "EmissiveGlow", parent=body)
        kit.between(N("ShoulderPinT"), (side * 0.50, 0.17, 2.12), (side * 0.68, 0.17, 2.12),
                    0.030, 0.030, 6, "accent_bright", parent=body)
        kit.between(N("ShoulderPinB"), (side * 0.50, -0.17, 1.94), (side * 0.68, -0.17, 1.94),
                    0.030, 0.030, 6, "accent_bright", parent=body)

    # team trim on shoulders
    kit.box(N("ShoulderBanner"), (0.30, 0.045, 0.30), "OwnerPrimary", parent=body,
            loc=(0.86, -0.36, 2.10), rot=(0, 0.06, 0))
    kit.box(N("ShoulderSash"), (0.24, 0.70, 0.07), "OwnerSecondary", parent=body,
            loc=(-0.86, 0, 2.41))
    kit.octa(N("ShoulderEmblem"), 0.075, "OwnerAccent", parent=body, loc=(0.86, -0.39, 2.13),
             shape_scale=(1.0, 0.4, 1.1))

    # --- left static arm (+X) ---------------------------------------------
    kit.ico(N("ElbowJointL"), 1, 0.10, "EmissiveGlow", parent=body, loc=(0.86, 0, 1.68))
    kit.between(N("ElbowTrussL1"), (0.80, 0.10, 1.78), (0.82, 0.10, 1.58), 0.028, 0.028, 4,
                "EmissiveGlow", parent=body)
    kit.between(N("ElbowTrussL2"), (0.92, -0.10, 1.78), (0.94, -0.10, 1.58), 0.028, 0.028, 4,
                "EmissiveGlow", parent=body)
    kit.between(N("ElbowPinL"), (0.72, 0, 1.78), (0.98, 0, 1.58), 0.030, 0.030, 6,
                "accent_bright", parent=body)
    kit.box(N("ForearmL"), (0.40, 0.46, 0.64), "porcelain", parent=body, loc=(0.88, -0.07, 1.26),
            bevel=0.03)
    kit.box(N("ForearmBandL"), (0.42, 0.48, 0.10), "porcelain_trim", parent=body,
            loc=(0.88, -0.07, 1.48))
    kit.box(N("ForearmLineL"), (0.025, 0.03, 0.46), "metal_dark", parent=body,
            loc=(0.90, -0.30, 1.26))
    kit.box(N("ForearmGlowL"), (0.022, 0.035, 0.30), "EmissiveGlow", parent=body,
            loc=(0.80, -0.305, 1.26))
    kit.box(N("FistL"), (0.42, 0.44, 0.32), "porcelain_dark", parent=body, loc=(0.88, -0.11, 0.76),
            bevel=0.03)
    kit.box(N("KnuckleGlowL"), (0.26, 0.03, 0.035), "EmissiveGlow", parent=body,
            loc=(0.88, -0.335, 0.80))
    kit.octa(N("FistPinL"), 0.055, "accent_bright", parent=body, loc=(0.90, -0.36, 0.70),
             shape_scale=(1.0, 0.5, 1.0))

    # --- right weapon arm (-X) parented to Weapon --------------------------
    kit.ico(N("ElbowJointR"), 1, 0.10, "EmissiveGlow", parent=body, loc=(-0.86, 0, 1.68))
    kit.between(N("ElbowTrussR1"), (-0.80, 0.10, 1.78), (-0.82, 0.10, 1.58), 0.028, 0.028, 4,
                "EmissiveGlow", parent=body)
    kit.between(N("ElbowTrussR2"), (-0.92, -0.10, 1.78), (-0.94, -0.10, 1.58), 0.028, 0.028, 4,
                "EmissiveGlow", parent=body)
    kit.weapon.location = (-0.86, -0.02, 1.62)
    weapon = kit.weapon
    kit.box(N("ForearmR"), (0.40, 0.46, 0.64), "porcelain", parent=weapon, loc=(0, -0.05, -0.36),
            bevel=0.03)
    kit.box(N("ForearmBandR"), (0.42, 0.48, 0.10), "porcelain_trim", parent=weapon,
            loc=(0, -0.05, -0.14))
    kit.box(N("ForearmLineR"), (0.025, 0.03, 0.46), "metal_dark", parent=weapon,
            loc=(0.02, -0.28, -0.36))
    kit.box(N("ForearmGlowR"), (0.022, 0.035, 0.30), "EmissiveGlow", parent=weapon,
            loc=(-0.08, -0.285, -0.36))
    kit.prism_xz(N("ForearmCarveR"), [(-0.14, 0.18), (0.14, 0.18), (0.16, 0.0), (0.08, -0.18),
                                      (-0.09, -0.18), (-0.15, 0.0)],
                 0.045, "porcelain_dark", parent=weapon, loc=(0, -0.30, -0.36))
    kit.box(N("FistR"), (0.42, 0.44, 0.32), "porcelain_dark", parent=weapon, loc=(0, -0.09, -0.86),
            bevel=0.03)
    kit.box(N("KnuckleGlowR"), (0.26, 0.03, 0.035), "EmissiveGlow", parent=weapon,
            loc=(0, -0.315, -0.80))
    kit.box(N("FistStrikeR"), (0.30, 0.045, 0.04), "EmissiveAccent", parent=weapon,
            loc=(0, -0.325, -0.90))
    kit.octa(N("FistPinR"), 0.055, "accent_bright", parent=weapon, loc=(0.02, -0.34, -0.94),
             shape_scale=(1.0, 0.5, 1.0))
    kit.muzzle.location = (0.0, -0.32, -1.04)

    # --- half-sculpted colossal head ---------------------------------------
    kit.cyl(N("Neck"), 6, 0.11, 0.13, 0.18, "metal_dark", parent=body, loc=(0, 0, 2.26))
    kit.box(N("HeadBase"), (0.40, 0.36, 0.46), "metal_dark", parent=body, loc=(0, 0, 2.50))
    # finished classical left half (+X)
    kit.box(N("HeadSculpt"), (0.20, 0.40, 0.48), "porcelain", parent=body, loc=(0.10, -0.01, 2.52),
            bevel=0.025)
    kit.prism_xz(N("FaceNose"), [(0.055, 2.62), (0.13, 2.61), (0.12, 2.47), (0.075, 2.44)],
                 0.07, "porcelain_trim", parent=body, loc=(0, -0.225, 0))
    kit.box(N("FaceBrow"), (0.13, 0.035, 0.038), "porcelain_dark", parent=body,
            loc=(0.095, -0.225, 2.63))
    kit.box(N("FaceEyeLine"), (0.08, 0.025, 0.018), "metal_dark", parent=body,
            loc=(0.095, -0.225, 2.585))
    kit.box(N("FaceJaw"), (0.16, 0.03, 0.02), "metal_dark", parent=body, loc=(0.095, -0.225, 2.43))
    kit.box(N("HeadCrown"), (0.44, 0.40, 0.10), "porcelain", parent=body, loc=(0, 0, 2.745),
            bevel=0.02)
    kit.prism_xz(N("HeadCrest"), [(-0.11, 2.76), (0.0, 2.90), (0.11, 2.76), (0.055, 2.70),
                                  (-0.055, 2.70)],
                 0.08, "porcelain_dark", parent=body, loc=(0, 0.02, 0))
    # exposed wireframe right half (-X)
    for zz in (2.38, 2.50, 2.62):
        kit.box(N("HeadRib"), (0.18, 0.025, 0.028), "EmissiveGlow", parent=body,
                loc=(-0.10, -0.185, zz))
        kit.box(N("HeadRibBack"), (0.18, 0.025, 0.028), "EmissiveGlow", parent=body,
                loc=(-0.10, 0.185, zz))
    kit.box(N("HeadRibV"), (0.028, 0.025, 0.34), "EmissiveGlow", parent=body,
            loc=(-0.10, -0.19, 2.50))
    for sx, sz in ((-0.18, 2.34), (-0.02, 2.34), (-0.18, 2.66), (-0.02, 2.66)):
        kit.octa(N("HeadBolt"), 0.034, "accent_bright", parent=body,
                 loc=(sx, -0.19, sz), shape_scale=(1.0, 0.5, 1.0))


# ---------------------------------------------------------------------------
# 6. Marginal (hover paper-dart skimmer)
# ---------------------------------------------------------------------------

def _marginal(kit):
    N = _counter("Mrg")
    body = kit.body

    # --- two chevron wing halves on the required LegL/LegR pivots --------
    leg_l, leg_r = kit.make_legs(hip_x=0.075, hip_z=0.78)
    inner_pts = [(-0.045, -0.46), (0.40, -0.18), (0.44, 0.25), (0.02, 0.45), (-0.045, 0.12)]
    outer_pts = [(-0.02, -0.22), (0.48, -0.04), (0.64, 0.12), (0.50, 0.22), (0.02, 0.26)]
    for side, leg in ((1, leg_l), (-1, leg_r)):
        m = lambda pts: [(side * x, y) for x, y in pts]
        # inner folded panel
        _pxy(kit, N("WingInner"), m(inner_pts), 0.034, "porcelain", parent=leg, loc=(0, 0, 0))
        _pxy(kit, N("WingKeel"), m([(0.33, -0.18), (0.37, -0.18), (0.38, 0.24), (0.34, 0.24)]),
             0.04, "metal_dark", parent=leg, loc=(0, 0, 0.012))
        # outer dihedral panel
        _pxy(kit, N("WingOuter"), m(outer_pts), 0.030, "porcelain", parent=leg,
             loc=(side * 0.40, 0.0, 0.02), rot=(0, -0.15 * side, 0))
        # folded wingtip
        tip_pts = [(-0.08, -0.10), (0.16, -0.02), (0.20, 0.06), (0.0, 0.12), (-0.10, 0.02)]
        _pxy(kit, N("WingTip"), m(tip_pts), 0.024, "porcelain_trim", parent=leg,
             loc=(side * 1.00, 0.16, 0.12), rot=(0, -0.22 * side, 0.35 * side))
        # cyan glowing contour strips
        lead_in = [(-0.045, -0.46), (0.40, -0.18), (0.40, -0.145), (-0.04, -0.42)]
        _pxy(kit, N("ContourInner"), m(lead_in), 0.014, "EmissiveGlow", parent=leg, loc=(0, 0, 0.024))
        lead_out = [(0.0, -0.22), (0.48, -0.04), (0.64, 0.12), (0.60, 0.145), (0.46, 0.0),
                    (0.0, -0.19)]
        _pxy(kit, N("ContourOuter"), m(lead_out), 0.014, "EmissiveGlow", parent=leg,
             loc=(side * 0.40, 0.0, 0.045), rot=(0, -0.15 * side, 0))
        trail_in = [(0.02, 0.40), (0.44, 0.21), (0.42, 0.18), (0.02, 0.36)]
        _pxy(kit, N("ContourTrail"), m(trail_in), 0.014, "EmissiveGlow", parent=leg, loc=(0, 0, 0.022))
        # graphite fold crease & slats
        kit.box_between(N("FoldCrease"), (side * 0.40, -0.20, 0.04), (side * 0.42, 0.25, 0.04),
                        0.026, 0.022, "metal_dark", parent=leg)
        for k, yy in enumerate((-0.14, 0.02, 0.16)):
            _pxy(kit, N("WingSlat"), m([(0.10, yy), (0.33, yy - 0.035), (0.33, yy - 0.015),
                                        (0.10, yy + 0.018)]),
                 0.012, "metal_dark", parent=leg, loc=(0, 0, 0.036))
        # OwnerPrimary edge band + OwnerSecondary root panel + OwnerAccent emblem
        band_pts = [(0.46, -0.04), (0.64, 0.12), (0.50, 0.22), (0.46, 0.20), (0.58, 0.12),
                    (0.44, -0.01)]
        _pxy(kit, N("WingBand"), m(band_pts), 0.036, "OwnerPrimary", parent=leg,
             loc=(side * 0.40, 0.0, 0.02), rot=(0, -0.15 * side, 0))
        root_panel = [(0.04, -0.10), (0.20, -0.14), (0.23, 0.10), (0.06, 0.16)]
        _pxy(kit, N("WingRoot"), m(root_panel), 0.04, "OwnerSecondary", parent=leg, loc=(0, 0, 0.02))
        kit.octa(N("WingEmblem"), 0.048, "OwnerAccent", parent=leg,
                 loc=(side * 0.27, 0.03, 0.05), shape_scale=(0.8, 1.2, 0.32))
        kit.box(N("WingTick"), (0.07, 0.016, 0.02), "accent_bright", parent=leg,
                loc=(side * 0.54, -0.01, 0.052), rot=(0, -0.15 * side, -0.5 * side))
        _pxy(kit, N("WingFeather"), m([(0.06, 0.24), (0.38, 0.18), (0.40, 0.21), (0.08, 0.29)]),
             0.018, "core_bright", parent=leg, loc=(0, 0, 0.046))
        _pxy(kit, N("WingEdgeFold"), m([(0.44, 0.02), (0.74, 0.11), (0.68, 0.15), (0.43, 0.07)]),
             0.036, "porcelain_trim", parent=leg, loc=(side * 0.40, 0.0, 0.021),
             rot=(0, -0.15 * side, 0))
        # under-wing blueprint print
        _pxy(kit, N("WingGlyph"), m([(0.12, -0.03), (0.30, -0.03), (0.27, 0.05), (0.10, 0.04)]),
             0.012, "core_bright", parent=leg, loc=(0, 0, -0.023))
        # extra layered origami fold & blueprint tick marks
        _pxy(kit, N("WingFoldLayer"), m([(0.05, -0.30), (0.34, -0.10), (0.32, 0.18),
                                         (0.07, 0.30)]),
             0.024, "porcelain_trim", parent=leg, loc=(0, 0, 0.034))
        for k, yy in enumerate((-0.32, -0.12, 0.08, 0.26)):
            kit.box(N("WingDraftTick"), (0.05, 0.014, 0.014), "core_bright", parent=leg,
                    loc=(side * (0.48 + (k % 2) * 0.05), yy, 0.052), rot=(0, -0.15 * side, 0))

    # --- dart hull / graphite keel ----------------------------------------
    hull_pts = [(-0.08, 0.40), (0.08, 0.40), (0.115, -0.25), (0.0, -1.08), (-0.115, -0.25)]
    _pxy(kit, N("KeelHull"), hull_pts, 0.085, "metal_dark", parent=body, loc=(0, 0, 0.72))
    deck_pts = [(-0.065, 0.34), (0.065, 0.34), (0.085, -0.18), (0.0, -0.86), (-0.085, -0.18)]
    _pxy(kit, N("DeckFold"), deck_pts, 0.045, "porcelain", parent=body, loc=(0, 0, 0.79))
    cheek_pts = [(0.07, -0.46), (0.19, -0.22), (0.17, 0.26), (0.07, 0.36)]
    for side in (1, -1):
        _pxy(kit, N("HullCheek"), [(side * x, y) for x, y in cheek_pts], 0.045, "porcelain_trim",
             parent=body, loc=(0, 0, 0.755))
        kit.box(N("KeelRail"), (0.014, 0.95, 0.022), "metal_dark", parent=body,
                loc=(side * 0.062, -0.28, 0.69))
        kit.box(N("KeelCyan"), (0.016, 0.62, 0.018), "core_bright", parent=body,
                loc=(side * 0.075, -0.34, 0.79))
    # deck blueprint construction grid
    kit.box(N("DeckCenterLine"), (0.018, 0.98, 0.012), "metal_dark", parent=body,
            loc=(0, -0.28, 0.818))
    for i, yy in enumerate((-0.62, -0.42, -0.22, -0.02, 0.18)):
        ww = 0.12 if i < 3 else 0.10
        kit.box(N("DeckCross"), (ww, 0.016, 0.012), "metal_dark", parent=body,
                loc=(0, yy, 0.818))
    kit.box(N("DeckGlowLine"), (0.010, 0.42, 0.016), "EmissiveGlow", parent=body,
            loc=(0.035, -0.40, 0.825))
    kit.box(N("DeckGlowTick"), (0.08, 0.018, 0.016), "accent_bright", parent=body,
            loc=(-0.02, -0.70, 0.825))
    # graphite forward construction ticks pointing to the nose
    for k in range(3):
        kit.box(N("NoseTick"), (0.03 + k * 0.02, 0.014, 0.012), "metal_dark", parent=body,
                loc=(0, -0.78 - k * 0.08, 0.82))

    # folded vertical tail fin + split tail winglets
    _pyz(kit, N("TailFin"), [(0.20, 0.76), (0.72, 0.76), (1.10, 1.64), (0.96, 1.74), (0.42, 1.02)],
         0.048, "porcelain", parent=body)
    _pyz(kit, N("TailCyanEdge"), [(0.24, 0.78), (0.94, 1.68), (0.90, 1.73), (0.20, 0.83)],
         0.056, "EmissiveGlow", parent=body)
    _pyz(kit, N("TailVermilion"), [(0.90, 1.58), (1.02, 1.70), (0.86, 1.68)],
         0.058, "accent_bright", parent=body)
    _pyz(kit, N("TailFold"), [(0.48, 0.80), (0.86, 1.32), (0.82, 1.38), (0.44, 0.86)],
         0.044, "porcelain_trim", parent=body)
    tail_l = [(0.02, 0.42), (0.08, 0.80), (0.34, 0.72), (0.30, 0.52)]
    for side in (1, -1):
        _pxy(kit, N("TailWinglet"), [(side * x, y) for x, y in tail_l], 0.03, "porcelain_dark",
             parent=body, loc=(0, 0, 0.76))
        kit.box(N("TailWingletEdge"), (0.018, 0.34, 0.035), "EmissiveGlow", parent=body,
                loc=(side * 0.29, 0.62, 0.76), rot=(0, 0, side * -0.28))
    # ventral keel fin
    _pyz(kit, N("KeelFin"), [(0.05, 0.68), (0.48, 0.68), (0.60, 0.55), (0.28, 0.58), (-0.10, 0.66)],
         0.04, "metal_dark", parent=body)
    _pyz(kit, N("KeelFinCyan"), [(0.50, 0.67), (0.60, 0.56), (0.56, 0.55), (0.47, 0.64)],
         0.048, "EmissiveGlow", parent=body)
    # rear thruster block
    kit.box(N("Thruster"), (0.13, 0.12, 0.11), "metal_dark", parent=body, loc=(0, 0.44, 0.72))
    kit.box(N("ThrusterGlow"), (0.085, 0.03, 0.065), "EmissiveGlow", parent=body, loc=(0, 0.505, 0.72))
    # folded side fins / struts along hull
    for side in (1, -1):
        _pxy(kit, N("HullFin"), [(side * 0.09, -0.18), (side * 0.23, -0.04), (side * 0.20, 0.28),
                                 (side * 0.09, 0.34)],
             0.03, "porcelain", parent=body, loc=(0, 0, 0.735))
        kit.box_between(N("HullBrace"), (side * 0.11, -0.42, 0.78), (side * 0.20, -0.10, 0.78),
                        0.022, 0.018, "metal_dark", parent=body)

    # small folded front canards & blueprint hull ribs
    for side in (1, -1):
        _pxy(kit, N("CanardFold"), [(side * 0.0, -0.12), (side * 0.20, -0.04), (side * 0.16, 0.08),
                                    (side * -0.01, 0.03)],
             0.026, "porcelain", parent=body, loc=(side * 0.07, -0.56, 0.79))
        kit.box(N("CanardGlow"), (0.16, 0.014, 0.022), "EmissiveGlow", parent=body,
                loc=(side * 0.16, -0.54, 0.812), rot=(0, 0, side * 0.35))
        for k, yy in enumerate((-0.62, -0.46, 0.12)):
            kit.box(N("HullRib"), (0.015, 0.03, 0.07), "metal_dark", parent=body,
                    loc=(side * 0.085, yy, 0.73))
    kit.prism_xz(N("DeckCrest"), [(-0.05, 0.0), (0.0, 0.12), (0.05, 0.0), (0.0, -0.05)],
                 0.035, "porcelain_trim", parent=body, loc=(0, 0.22, 0.81))
    _pxy(kit, N("DorsalFold"), [(-0.035, 0.04), (0.035, 0.04), (0.03, -0.24), (0.0, -0.34),
                                (-0.03, -0.23)],
         0.028, "porcelain", parent=body, loc=(0, 0.16, 0.82), rot=(0, 0, 0.05))
    kit.box(N("DorsalGlow"), (0.016, 0.28, 0.016), "EmissiveGlow", parent=body,
            loc=(0, 0.05, 0.842))

    # --- cyan hover core + blueprint wake grid ----------------------------
    kit.glow.location = (0.0, -0.12, 0.68)
    kit.ico(N("HoverCore"), 1, 0.075, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("HoverRing"), 0.18, 0.016, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), scale=(0.9, 1.8, 1.0))
    kit.octa(N("HoverNode"), 0.035, "core_bright", parent=kit.glow, loc=(0, 0, -0.045))
    # wake grid + trailing phantom drafting ticks hovering near the ground
    for xx in (-0.30, -0.10, 0.10, 0.30):
        kit.box(N("WakeLong"), (0.016, 1.16, 0.012), "EmissiveGlow", parent=body,
                loc=(xx, -0.10, 0.25))
    for i, yy in enumerate((-0.58, -0.32, -0.06, 0.20, 0.44)):
        ww = 0.74 - i * 0.07
        kit.box(N("WakeCross"), (ww, 0.016, 0.012), "EmissiveGlow", parent=body,
                loc=(0, yy, 0.25))
    kit.box(N("WakeFrameL"), (0.018, 1.32, 0.014), "EmissiveGlow", parent=body,
            loc=(0.37, -0.08, 0.25))
    kit.box(N("WakeFrameR"), (0.018, 1.32, 0.014), "EmissiveGlow", parent=body,
            loc=(-0.37, -0.08, 0.25))
    for yy in (-0.46, -0.18, 0.10, 0.38):
        kit.box(N("WakeRib"), (0.022, 0.022, 0.03), "EmissiveGlow", parent=body,
                loc=(0.38, yy, 0.25))
        kit.box(N("WakeRib"), (0.022, 0.022, 0.03), "EmissiveGlow", parent=body,
                loc=(-0.38, yy, 0.25))
    kit.box(N("WakeTrail"), (0.016, 1.10, 0.012), "EmissiveGlow", parent=body,
            loc=(0.22, 0.76, 0.25), rot=(0, 0, 0.04))
    kit.box(N("WakeTrail2"), (0.016, 1.10, 0.012), "EmissiveGlow", parent=body,
            loc=(-0.22, 0.76, 0.25), rot=(0, 0, -0.04))
    for k, (xx, yy, zz) in enumerate(((0.10, 0.78, 0.27), (-0.18, 0.92, 0.31), (0.22, 1.04, 0.24),
                                      (-0.06, 1.16, 0.28), (0.30, 1.24, 0.33), (-0.26, 1.30, 0.25),
                                      (0.04, 1.42, 0.30), (-0.14, 1.48, 0.26))):
        mat = "EmissiveGlow" if k % 2 == 0 else "accent_bright"
        kit.box(N("DraftTick"), (0.055 + 0.02 * (k % 3), 0.016, 0.014), mat, parent=body,
                loc=(xx, yy, zz), rot=(0, 0, 0.25 * (k - 2)))

    # --- nose nib / dart tip (Weapon + Muzzle) ----------------------------
    kit.weapon.location = (0.0, -0.98, 0.72)
    weapon = kit.weapon
    kit.octa(N("NoseBeak"), 0.10, "porcelain_trim", parent=weapon, loc=(0, -0.08, 0),
             shape_scale=(0.55, 1.8, 0.52))
    kit.octa(N("NoseTip"), 0.04, "EmissiveAccent", parent=weapon, loc=(0, -0.23, 0),
             shape_scale=(0.7, 1.2, 0.8))
    kit.box(N("NoseGlow"), (0.028, 0.16, 0.012), "EmissiveGlow", parent=weapon, loc=(0, -0.05, 0.042))
    kit.prism_xz(N("NoseRibbon"), [(-0.035, 0.02), (0.035, 0.02), (0.04, -0.12), (0.0, -0.18),
                                   (-0.035, -0.11)],
                 0.02, "OwnerPrimary", parent=weapon, loc=(0.045, 0.08, 0.0), rot=(0, 0, 0))
    kit.muzzle.location = (0.0, -0.24, 0.0)


# ---------------------------------------------------------------------------
# 7. Palewing (twin-blade folded vellum interceptor)
# ---------------------------------------------------------------------------

def _palewing(kit):
    N = _counter("Plw")
    body = kit.body
    H = 1.22

    # --- crescent wing-blades on WingL / WingR ----------------------------
    wing_l, wing_r = kit.make_wings(x=0.20, y=0.05, z=H)
    front_pts = [(0.02, -0.86), (0.46, -0.74), (0.90, -0.42), (1.02, -0.08), (0.68, 0.02),
                 (0.34, -0.10), (0.14, -0.42)]
    rear_pts = [(0.28, 0.02), (0.74, 0.05), (1.04, 0.16), (0.60, 0.34), (0.16, 0.48),
                (0.30, 0.18)]
    upper_pts = [(0.10, -0.42), (0.42, -0.48), (0.58, -0.20), (0.34, -0.12)]
    edge_band = [(0.46, -0.74), (0.90, -0.42), (1.02, -0.08), (0.95, -0.07), (0.84, -0.38),
                 (0.44, -0.67)]
    rear_band = [(0.60, 0.34), (0.16, 0.48), (0.20, 0.42), (0.56, 0.29)]
    inner_glow_front = [(0.02, -0.86), (0.14, -0.42), (0.34, -0.10), (0.30, -0.08),
                        (0.10, -0.40), (0.00, -0.84)]
    inner_glow_rear = [(0.27, 0.02), (0.29, 0.18), (0.16, 0.48), (0.12, 0.46), (0.24, 0.18),
                       (0.23, 0.02)]
    for side, wing in ((1, wing_l), (-1, wing_r)):
        m = lambda pts: [(side * x, y) for x, y in pts]
        _pxy(kit, N("CrescentFront"), m(front_pts), 0.065, "porcelain", parent=wing, loc=(0, 0, 0))
        _pxy(kit, N("CrescentRear"), m(rear_pts), 0.060, "porcelain_dark", parent=wing,
             loc=(0, 0, -0.015))
        _pxy(kit, N("CrescentUpper"), m(upper_pts), 0.030, "porcelain_trim", parent=wing,
             loc=(0, 0, 0.036))
        # cyan inner detached-edge glow
        _pxy(kit, N("EdgeGlowFront"), m(inner_glow_front), 0.075, "EmissiveGlow", parent=wing,
             loc=(0, 0, 0))
        _pxy(kit, N("EdgeGlowRear"), m(inner_glow_rear), 0.070, "EmissiveGlow", parent=wing,
             loc=(0, 0, -0.012))
        # outer wing edge bands (OwnerPrimary) + OwnerSecondary trailing band
        _pxy(kit, N("WingBandOuter"), m(edge_band), 0.075, "OwnerPrimary", parent=wing, loc=(0, 0, 0))
        _pxy(kit, N("WingBandRear"), m(rear_band), 0.068, "OwnerSecondary", parent=wing,
             loc=(0, 0, -0.012))
        # leading-edge cyan contour & graphite fold crease
        kit.box_between(N("LeadContour"), (side * 0.46, -0.66, 0.040), (side * 0.90, -0.36, 0.040),
                        0.020, 0.016, "EmissiveGlow", parent=wing)
        kit.box_between(N("FoldCrease"), (side * 0.34, -0.10, 0.045), (side * 0.68, 0.02, 0.045),
                        0.026, 0.024, "metal_dark", parent=wing)
        # drafting ticks & emblem
        for k, yy in enumerate((-0.50, -0.32, 0.30)):
            kit.box(N("WingTick"), (0.08 - k * 0.012, 0.014, 0.02), "metal_dark", parent=wing,
                    loc=(side * (0.42 + k * 0.06), yy, 0.046), rot=(0, 0, side * 0.15))
        kit.box(N("WingRedTick"), (0.12, 0.022, 0.022), "accent_bright", parent=wing,
                loc=(side * 0.70, -0.22, 0.048), rot=(0, 0, side * 0.45))
        kit.octa(N("WingEmblem"), 0.06, "OwnerAccent", parent=wing,
                 loc=(side * 0.58, -0.26, 0.052), shape_scale=(0.9, 1.3, 0.28))
        # extra layered feather panels & streamers
        feather1 = [(0.50, -0.02), (0.86, -0.16), (0.96, -0.10), (0.62, 0.08)]
        _pxy(kit, N("FeatherFold"), m(feather1), 0.028, "porcelain_trim", parent=wing,
             loc=(0, 0, 0.055))
        streamer = [(0.72, 0.22), (0.78, 0.20), (0.94, 0.46), (0.88, 0.54), (0.80, 0.36),
                    (0.70, 0.28)]
        _pxy(kit, N("WingStreamer"), m(streamer), 0.022, "OwnerPrimary", parent=wing,
             loc=(0, 0, 0.01))
        streamer2 = [(0.42, 0.30), (0.47, 0.29), (0.58, 0.50), (0.53, 0.56), (0.47, 0.42),
                     (0.40, 0.35)]
        _pxy(kit, N("WingStreamer2"), m(streamer2), 0.02, "OwnerPrimary", parent=wing,
             loc=(0, 0, -0.01))
        kit.box(N("WingGlyph"), (0.10, 0.03, 0.016), "core_bright", parent=wing,
                loc=(side * 0.58, 0.05, 0.04), rot=(0, 0, side * -0.35))
        # extra fold slat / spine blade contour
        _pxy(kit, N("WingSlatA"), m([(0.24, -0.54), (0.56, -0.46), (0.55, -0.43), (0.24, -0.50)]),
             0.014, "metal_dark", parent=wing, loc=(0, 0, 0.036))
        _pxy(kit, N("WingSlatB"), m([(0.18, 0.24), (0.50, 0.12), (0.50, 0.15), (0.20, 0.28)]),
             0.014, "core_bright", parent=wing, loc=(0, 0, 0.036))

    # --- hollow cyan-lit graphite spine -----------------------------------
    for sx in (-1, 1):
        kit.box(N("SpineRailX"), (0.035, 1.36, 0.035), "metal_dark", parent=body,
                loc=(sx * 0.07, 0.15, H))
        kit.box(N("SpineRailZ"), (0.035, 1.36, 0.035), "metal_dark", parent=body,
                loc=(0, 0.15, H + sx * 0.07))
    for i, yy in enumerate((-0.22, 0.14, 0.50)):
        mat = "gold" if i == 1 else "metal_dark"
        kit.torus(N("SpineRing"), 0.115, 0.016, 10, 4, mat, parent=body,
                  loc=(0, yy, H), rot=(math.pi / 2, 0, 0))
    kit.torus(N("SpineRingRear"), 0.10, 0.014, 10, 4, "gold_dark", parent=body,
              loc=(0, 0.76, H), rot=(math.pi / 2, 0, 0))
    kit.box(N("SpineGlowStrip"), (0.028, 1.18, 0.028), "EmissiveGlow", parent=body,
            loc=(0, 0.15, H))
    kit.box(N("SpineGlowTop"), (0.020, 0.42, 0.016), "EmissiveGlow", parent=body,
            loc=(0, 0.42, H + 0.095))
    # shimmering blueprint guide-lines bridging spine and floating wings
    for side in (1, -1):
        for k, yy in enumerate((-0.32, 0.06, 0.38)):
            kit.box(N("GuideLine"), (0.20, 0.014, 0.014), "EmissiveGlow", parent=body,
                    loc=(side * 0.19, yy, H), rot=(0, 0, side * (0.10 - k * 0.05)))
        kit.box(N("GuideLineDiag"), (0.22, 0.012, 0.012), "core_bright", parent=body,
                loc=(side * 0.20, 0.22, H - 0.06), rot=(0, 0, side * 0.55))

    # --- hollow sensor head & glowing core (Glow) -------------------------
    kit.glow.location = (0.0, -0.38, H)
    kit.ico(N("Core"), 1, 0.095, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("CoreRing"), 0.16, 0.018, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.octa(N("CoreFacet"), 0.05, "core_bright", parent=kit.glow, loc=(0, -0.02, 0))
    # diamond frame + ivory cheek plates framing the core
    for sx, sz in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        kit.box_between(N("HeadFrame"), (0, -0.38, H + sz * 0.24),
                        (sx * 0.18, -0.38, H), 0.026, 0.026, "metal_bright", parent=body)
    for side in (1, -1):
        _pxy(kit, N("HeadCheek"), [(side * 0.06, -0.46), (side * 0.15, -0.34), (side * 0.12, -0.22),
                                   (side * 0.05, -0.30)],
             0.045, "porcelain", parent=body, loc=(0, 0, H + 0.05))
        _pxy(kit, N("HeadCheekLow"), [(side * 0.06, -0.46), (side * 0.15, -0.34), (side * 0.12, -0.22),
                                      (side * 0.05, -0.30)],
             0.045, "porcelain_dark", parent=body, loc=(0, 0, H - 0.05))
    # forward guide whiskers
    for side in (1, -1):
        kit.box(N("HeadWhisker"), (0.012, 0.26, 0.012), "EmissiveGlow", parent=body,
                loc=(side * 0.10, -0.56, H + 0.04), rot=(0, 0, side * 0.15))

    # --- swept central tail fin, V-tailplanes & ventral keel ---------------
    _pyz(kit, N("TailFin"), [(0.28, H + 0.02), (0.68, H + 0.02), (1.24, 2.14), (1.10, 2.22),
                             (0.66, H + 0.42)],
         0.060, "porcelain", parent=body)
    _pyz(kit, N("TailEdge"), [(0.66, H + 0.42), (1.10, 2.22), (1.20, 2.16), (0.68, H + 0.08)],
         0.070, "EmissiveGlow", parent=body)
    _pyz(kit, N("TailTip"), [(1.02, 2.08), (1.22, 2.15), (1.08, 2.21)], 0.074, "accent_bright",
         parent=body)
    _pyz(kit, N("TailSpineCyan"), [(0.68, 1.28), (1.02, 1.76), (0.99, 1.80), (0.65, 1.34)],
         0.068, "core_bright", parent=body)
    tailplane_pts = [(0.0, 0.02), (0.08, -0.16), (0.48, -0.08), (0.58, 0.02), (0.34, 0.14),
                     (0.04, 0.12)]
    tailplane_edge = [(0.08, -0.16), (0.48, -0.08), (0.58, 0.02), (0.52, 0.02), (0.44, -0.12),
                      (0.10, -0.19)]
    tailplane_band = [(0.34, 0.14), (0.58, 0.02), (0.52, -0.02), (0.32, 0.09)]
    for side in (1, -1):
        m = lambda pts: [(side * x, y) for x, y in pts]
        _pxy(kit, N("VTailPlane"), m(tailplane_pts), 0.036, "porcelain_dark", parent=body,
             loc=(side * 0.10, 0.70, H + 0.03), rot=(0, -0.55 * side, 0))
        _pxy(kit, N("VTailCyan"), m(tailplane_edge), 0.044, "EmissiveGlow", parent=body,
             loc=(side * 0.10, 0.70, H + 0.03), rot=(0, -0.55 * side, 0))
        _pxy(kit, N("VTailBand"), m(tailplane_band), 0.040, "OwnerPrimary", parent=body,
             loc=(side * 0.10, 0.70, H + 0.03), rot=(0, -0.55 * side, 0))
        kit.box(N("VTailPin"), (0.07, 0.05, 0.05), "accent_bright", parent=body,
                loc=(side * 0.14, 0.74, H + 0.06))
    kit.cyl(N("TailTube"), 6, 0.075, 0.04, 0.36, "metal_dark", parent=body,
            loc=(0, 0.68, H), rot=(math.pi / 2, 0, 0))
    kit.octa(N("TailGlow"), 0.06, "EmissiveGlow", parent=body, loc=(0, 0.88, H),
             shape_scale=(0.9, 0.8, 0.9))
    _pyz(kit, N("KeelFin"), [(0.05, H - 0.02), (0.55, H - 0.02), (0.72, H - 0.24),
                             (0.40, H - 0.16), (-0.08, H - 0.06)],
         0.045, "metal_dark", parent=body)
    _pyz(kit, N("KeelEdge"), [(0.52, H - 0.07), (0.70, H - 0.23), (0.64, H - 0.24),
                              (0.48, H - 0.12)],
         0.052, "EmissiveGlow", parent=body)
    _pyz(kit, N("DorsalFin"), [(0.10, H + 0.06), (0.48, H + 0.06), (0.60, H + 0.34),
                               (0.42, H + 0.30), (0.24, H + 0.14)],
         0.040, "porcelain", parent=body)
    _pyz(kit, N("DorsalEdge"), [(0.48, H + 0.10), (0.60, H + 0.34), (0.55, H + 0.32),
                                (0.44, H + 0.12)],
         0.046, "EmissiveGlow", parent=body)
    # small folded canard wings near the sensor head
    for side in (1, -1):
        _pxy(kit, N("Canard"), [(side * 0.08, -0.44), (side * 0.27, -0.32), (side * 0.23, -0.21),
                                (side * 0.09, -0.25)],
             0.032, "porcelain_trim", parent=body, loc=(0, 0, H + 0.07))
        kit.box(N("CanardEdge"), (0.18, 0.018, 0.032), "EmissiveGlow", parent=body,
                loc=(side * 0.18, -0.32, H + 0.085), rot=(0, 0, side * 0.55))

    # --- blueprint guide halo & anti-grav beams under the craft ------------
    kit.torus(N("HaloOuter"), 0.42, 0.012, 16, 4, "EmissiveGlow", parent=body,
              loc=(0, 0.10, 0.25))
    kit.torus(N("HaloInner"), 0.26, 0.010, 12, 4, "EmissiveGlow", parent=body,
              loc=(0, 0.10, 0.25))
    kit.box(N("HaloX"), (0.70, 0.016, 0.010), "EmissiveGlow", parent=body, loc=(0, 0.10, 0.25))
    kit.box(N("HaloY"), (0.016, 0.70, 0.010), "EmissiveGlow", parent=body, loc=(0, 0.10, 0.25))
    for side in (1, -1):
        kit.box(N("HaloBeam"), (0.012, 0.012, 0.72), "EmissiveGlow", parent=body,
                loc=(side * 0.20, 0.05, 0.62))
        kit.box(N("HaloBeam2"), (0.010, 0.010, 0.72), "core_bright", parent=body,
                loc=(side * 0.56, 0.10, 0.62))
        kit.box(N("HaloBeam3"), (0.010, 0.010, 0.68), "EmissiveGlow", parent=body,
                loc=(side * 0.36, -0.18, 0.60))
        kit.box(N("HaloBeam4"), (0.010, 0.010, 0.68), "EmissiveGlow", parent=body,
                loc=(side * 0.36, 0.38, 0.60))

    # --- sharp nose lance (Weapon + Muzzle) --------------------------------
    kit.weapon.location = (0.0, -0.58, H)
    weapon = kit.weapon
    kit.octa(N("NoseNeedle"), 0.12, "metal_bright", parent=weapon, loc=(0, -0.38, 0),
             shape_scale=(0.42, 3.0, 0.55))
    kit.box(N("NoseCollar"), (0.18, 0.10, 0.07), "porcelain_dark", parent=weapon, loc=(0, 0.0, 0))
    kit.prism_xz(N("NoseCollarFold"), [(-0.12, 0.06), (0.0, 0.11), (0.12, 0.06), (0.09, -0.03),
                                       (0.0, 0.02), (-0.09, -0.03)],
                 0.08, "porcelain_trim", parent=weapon, loc=(0, 0.0, 0.0))
    kit.box(N("NoseGlow"), (0.016, 0.50, 0.012), "EmissiveGlow", parent=weapon, loc=(0, -0.34, 0.07))
    kit.octa(N("NoseTip"), 0.05, "EmissiveAccent", parent=weapon, loc=(0, -0.70, 0),
             shape_scale=(0.45, 1.5, 0.5))
    kit.box_between(N("ChevronL"), (-0.13, 0.02, 0.075), (0.0, -0.12, 0.075), 0.030, 0.025,
                    "accent_bright", parent=weapon)
    kit.box_between(N("ChevronR"), (0.13, 0.02, 0.075), (0.0, -0.12, 0.075), 0.030, 0.025,
                    "accent_bright", parent=weapon)
    kit.octa(N("NoseEmblem"), 0.045, "OwnerAccent", parent=weapon, loc=(0, 0.08, 0.08),
             shape_scale=(0.9, 1.1, 0.35))
    kit.muzzle.location = (0.0, -0.78, 0.0)


# ---------------------------------------------------------------------------
# 8. Revisionist (four-legged drafting-table / mortar-compass walker)
# ---------------------------------------------------------------------------

def _revisionist(kit):
    N = _counter("Rev")
    body = kit.body

    # --- four skeletal caliper legs on LegL / LegR pivots -----------------
    leg_l, leg_r = kit.make_legs(hip_x=0.30, hip_z=1.22)
    for side, leg in ((1, leg_l), (-1, leg_r)):
        for fy in (-0.24, 0.24):
            hip = (side * -0.04, fy, -0.02)
            knee = (side * 0.24, fy * 1.65, -0.60)
            foot = (side * 0.32, fy * 2.35, -1.18)
            kit.between(N("LegUpper"), hip, knee, 0.048, 0.058, 5, "porcelain_dark", parent=leg)
            kit.between(N("LegLower"), knee, foot, 0.044, 0.028, 5, "metal_dark", parent=leg)
            kit.octa(N("LegKnee"), 0.078, "gold", parent=leg, loc=knee,
                     shape_scale=(1.0, 1.0, 0.9))
            # caliper brace from hip area to mid shin
            shin_mid = (knee[0] * 0.45 + foot[0] * 0.55, knee[1] * 0.45 + foot[1] * 0.55,
                        knee[2] * 0.45 + foot[2] * 0.55)
            kit.box_between(N("LegBrace"), (hip[0] + side * 0.05, hip[1], hip[2] - 0.02),
                            (shin_mid[0] - side * 0.02, shin_mid[1], shin_mid[2] + 0.06),
                            0.024, 0.024, "metal_bright", parent=leg)
            # vermilion calibration band on the lower strut
            b0 = (knee[0] * 0.60 + foot[0] * 0.40, knee[1] * 0.60 + foot[1] * 0.40,
                  knee[2] * 0.60 + foot[2] * 0.40)
            b1 = (knee[0] * 0.50 + foot[0] * 0.50, knee[1] * 0.50 + foot[1] * 0.50,
                  knee[2] * 0.50 + foot[2] * 0.50)
            kit.between(N("LegBand"), b0, b1, 0.052, 0.052, 5, "accent_bright", parent=leg)
            # hinged parchment shin vane
            kit.prism_xz(N("LegVane"), [(side * 0.10, 0.08), (side * 0.25, 0.05),
                                        (side * 0.24, -0.12), (side * 0.14, -0.16),
                                        (side * 0.07, -0.04)],
                         0.028, "porcelain_trim", parent=leg,
                         loc=(side * 0.16, fy * 1.3, -0.80))
            # foot pad / needle point (bottom sits at world z=0)
            kit.octa(N("LegFoot"), 0.07, "metal_dark", parent=leg,
                     loc=(foot[0], foot[1], -1.185), shape_scale=(1.1, 1.5, 0.5))
            kit.octa(N("LegToe"), 0.036, "accent_bright", parent=leg,
                     loc=(foot[0], foot[1], -1.17), shape_scale=(0.9, 1.2, 0.6))

    # --- hub, column & elevated drafting table ----------------------------
    kit.frustum(N("Hub"), (0.56, 0.48), (0.60, 0.44), 0.20, "metal_dark", parent=body,
                loc=(0, 0, 1.20))
    for sx in (-1, 1):
        for sy in (-1, 1):
            kit.octa(N("HipJoint"), 0.085, "gold", parent=body,
                     loc=(sx * 0.30, sy * 0.24, 1.20), shape_scale=(1.0, 1.0, 0.8))
    kit.cyl(N("Column"), 8, 0.16, 0.13, 0.38, "porcelain_dark", parent=body, loc=(0, 0, 1.46))
    kit.cyl(N("ColumnBand"), 8, 0.175, 0.175, 0.055, "gold", parent=body, loc=(0, 0, 1.42))
    kit.box(N("TableBase"), (0.78, 0.62, 0.13), "wood", parent=body, loc=(0, 0, 1.55), bevel=0.02)
    for sx in (-1, 1):
        for sy in (-1, 1):
            kit.box_between(N("TableBrace"), (sx * 0.24, sy * 0.18, 1.32),
                            (sx * 0.42, sy * 0.30, 1.50), 0.045, 0.045, "metal_dark", parent=body)
    # drafting surface with grid & brass rails
    kit.box(N("TableTop"), (0.88, 0.70, 0.035), "weave", parent=body, loc=(0, 0, 1.635))
    for sy in (-1, 1):
        kit.box(N("TableRailY"), (0.94, 0.035, 0.045), "gold", parent=body,
                loc=(0, sy * 0.365, 1.64))
    for sx in (-1, 1):
        kit.box(N("TableRailX"), (0.035, 0.74, 0.045), "gold", parent=body,
                loc=(sx * 0.46, 0, 1.64))
    for i, yy in enumerate((-0.22, -0.07, 0.08, 0.23)):
        kit.box(N("TableGridY"), (0.80, 0.014, 0.012), "metal_dark", parent=body,
                loc=(0, yy, 1.658))
    for xx in (-0.26, -0.09, 0.09, 0.26):
        kit.box(N("TableGridX"), (0.014, 0.62, 0.012), "metal_dark", parent=body,
                loc=(xx, 0, 1.658))
    kit.box(N("TableSchematic"), (0.20, 0.03, 0.014), "core_bright", parent=body,
            loc=(0.18, -0.16, 1.66), rot=(0, 0, 0.2))
    kit.box(N("TableSchematic2"), (0.12, 0.025, 0.014), "accent_bright", parent=body,
            loc=(-0.22, 0.14, 1.66), rot=(0, 0, -0.3))
    # hull trim & emblem
    kit.box(N("HullSash"), (0.46, 0.035, 0.075), "OwnerSecondary", parent=body,
            loc=(0, -0.27, 1.42))
    kit.octa(N("HullEmblem"), 0.075, "OwnerAccent", parent=body, loc=(0, -0.30, 1.52),
             shape_scale=(1.0, 0.4, 1.05))

    # --- hinged parchment baffles (OwnerPrimary / Shell) ------------------
    baffle_pts = [(0.0, 0.30), (0.25, 0.35), (0.37, 0.08), (0.30, -0.25), (0.03, -0.30)]
    baffle_inner = [(0.03, 0.24), (0.20, 0.27), (0.29, 0.07), (0.24, -0.19), (0.05, -0.23)]
    baffle_edge = [(0.25, 0.35), (0.37, 0.08), (0.30, -0.25), (0.27, -0.23), (0.33, 0.08),
                   (0.23, 0.31)]
    for side in (1, -1):
        m = lambda pts: [(side * x, z) for x, z in pts]
        kit.prism_xz(N("BaffleOuter"), m(baffle_pts), 0.038, "OwnerPrimary", parent=body,
                     loc=(side * 0.56, 0.02, 1.64), rot=(0, 0, -side * 0.30))
        kit.prism_xz(N("BaffleShell"), m(baffle_inner), 0.045, "porcelain_trim", parent=body,
                     loc=(side * 0.565, -0.025, 1.64), rot=(0, 0, -side * 0.30))
        kit.prism_xz(N("BaffleCyan"), m(baffle_edge), 0.052, "EmissiveGlow", parent=body,
                     loc=(side * 0.563, -0.01, 1.64), rot=(0, 0, -side * 0.30))
        kit.box(N("BaffleRedMark"), (0.10, 0.03, 0.035), "accent_bright", parent=body,
                loc=(side * 0.66, -0.10, 1.56), rot=(0, 0, -side * 0.30))
        # hinge rod & knuckles along inner edge
        kit.cyl(N("HingeRod"), 6, 0.022, 0.022, 0.58, "gold", parent=body,
                loc=(side * 0.555, 0.035, 1.64))
        kit.box(N("HingeKnuckleT"), (0.06, 0.06, 0.075), "metal_dark", parent=body,
                loc=(side * 0.555, 0.035, 1.88))
        kit.box(N("HingeKnuckleB"), (0.06, 0.06, 0.075), "metal_dark", parent=body,
                loc=(side * 0.555, 0.035, 1.40))
        # ribbon tab hanging from the baffle
        kit.box(N("BaffleRibbon"), (0.042, 0.025, 0.22), "OwnerPrimary", parent=body,
                loc=(side * 0.80, -0.02, 1.42), rot=(0, 0, -side * 0.30))

    # --- rotating ring chassis & blueprint sphere (Spin / SpinInner / Glow) -
    kit.make_spin(location=(0.0, 0.0, 1.92), inner=True)
    spin = kit.spin
    inner = kit.spin_inner
    # outer caliper ring (Spin)
    kit.torus(N("RingOuter"), 0.58, 0.045, 20, 4, "metal_dark", parent=spin, loc=(0, 0, 0))
    kit.torus(N("RingBrass"), 0.58, 0.024, 16, 4, "gold", parent=spin, loc=(0, 0, 0.045))
    kit.torus(N("RingGlow"), 0.50, 0.018, 16, 4, "EmissiveGlow", parent=spin, loc=(0, 0, 0))
    for ang in (0.78, 2.36, 3.93, 5.50):
        cx, cy = math.cos(ang) * 0.58, math.sin(ang) * 0.58
        kit.box(N("RingClamp"), (0.12, 0.16, 0.085), "gold_bright", parent=spin,
                loc=(cx, cy, 0.02), rot=(0, 0, ang))
    for ang in (0.0, math.pi / 2, math.pi, 3 * math.pi / 2):
        cx, cy = math.cos(ang) * 0.61, math.sin(ang) * 0.61
        kit.box(N("RingTick"), (0.12, 0.05, 0.035), "accent_bright", parent=spin,
                loc=(cx, cy, 0.0), rot=(0, 0, ang))
    # vermilion calibration needle pointers extending from the ring
    for side in (1, -1):
        kit.prism_xy(N("RingNeedle"), [(side * 0.50, -0.055), (side * 0.88, 0.0), (side * 0.50, 0.055)],
                     0.05, "EmissiveAccent", parent=spin, loc=(0, 0, 0.02))
    # inner cyan wireframe cage (SpinInner)
    kit.torus(N("CageRingH"), 0.34, 0.016, 16, 4, "EmissiveGlow", parent=inner, loc=(0, 0, 0))
    kit.torus(N("CageRingV"), 0.34, 0.016, 16, 4, "EmissiveGlow", parent=inner,
              loc=(0, 0, 0), rot=(math.pi / 2, 0.55, 0.30))
    for sx in (-1, 1):
        kit.octa(N("CageNode"), 0.04, "EmissiveGlow", parent=inner, loc=(sx * 0.34, 0, 0))
    # blueprint sphere (Glow)
    kit.glow.location = (0.0, 0.0, 1.92)
    kit.sphere(N("BlueprintSphere"), 10, 8, 0.25, "core_swirl", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("SphereBandH"), 0.258, 0.012, 12, 4, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("SphereBandV"), 0.258, 0.012, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    for sx in (-1, 1):
        for sz in (-1, 1):
            kit.octa(N("SphereNode"), 0.035, "EmissiveGlow", parent=kit.glow,
                     loc=(sx * 0.21, 0, sz * 0.16))

    # --- heavy vermilion calibration needles / mortar (Weapon) ------------
    kit.weapon.location = (0.0, -0.10, 2.24)
    weapon = kit.weapon
    tilt = 0.55
    sn, cs = math.sin(tilt), math.cos(tilt)
    ucy, ucz = -sn, cs

    def bp(t):
        return (0.0, -0.06 + ucy * t, 0.12 + ucz * t)

    kit.cyl(N("MortarBarrel"), 8, 0.14, 0.17, 0.46, "metal_dark", parent=weapon,
            loc=bp(0.0), rot=(tilt, 0, 0))
    kit.cyl(N("MortarBandA"), 8, 0.18, 0.18, 0.045, "gold", parent=weapon,
            loc=bp(-0.10), rot=(tilt, 0, 0))
    kit.cyl(N("MortarBandB"), 8, 0.185, 0.185, 0.045, "gold_bright", parent=weapon,
            loc=bp(0.10), rot=(tilt, 0, 0))
    kit.torus(N("MortarCradle"), 0.20, 0.030, 12, 4, "gold_bright", parent=weapon,
              loc=bp(0.0), rot=(tilt, 0, 0))
    kit.torus(N("MortarMouthGlow"), 0.17, 0.024, 10, 4, "EmissiveGlow", parent=weapon,
              loc=bp(0.21), rot=(tilt, 0, 0))
    kit.octa(N("MortarCharge"), 0.055, "EmissiveGlow", parent=weapon, loc=bp(0.24))
    kit.cyl(N("MortarMount"), 8, 0.20, 0.16, 0.10, "porcelain_dark", parent=weapon,
            loc=(0, 0, 0.0))
    kit.box(N("MortarBase"), (0.36, 0.26, 0.08), "metal_dark", parent=weapon,
            loc=(0, 0.02, -0.04))
    for side in (1, -1):
        kit.octa(N("CalibrationNeedle"), 0.17, "accent_bright", parent=weapon,
                 loc=(side * 0.24, -0.08, 0.18), rot=(tilt, 0, 0),
                 shape_scale=(0.36, 0.36, 2.6))
        kit.octa(N("NeedleTip"), 0.045, "EmissiveAccent", parent=weapon,
                 loc=(side * 0.24, -0.08 + ucy * 0.42, 0.18 + ucz * 0.42),
                 rot=(tilt, 0, 0), shape_scale=(0.6, 0.6, 1.5))
        kit.box(N("NeedleGuard"), (0.045, 0.05, 0.22), "accent_bright", parent=weapon,
                loc=(side * 0.24, -0.02, 0.06), rot=(tilt, 0, 0))
    kit.box(N("MortarSight"), (0.06, 0.14, 0.035), "EmissiveGlow", parent=weapon,
            loc=(0, -0.02, 0.24), rot=(tilt, 0, 0))
    kit.muzzle.location = (0.0, -0.24, 0.42)


# ---------------------------------------------------------------------------
# 9. Skyfold (flying origami crane-barge)
# ---------------------------------------------------------------------------

def _skyfold(kit):
    N = _counter("Skf")
    body = kit.body

    # --- folded crane wings on WingL / WingR ------------------------------
    wing_l, wing_r = kit.make_wings(x=0.26, y=0.02, z=1.38)
    inner_pts = [(0.0, -0.30), (0.42, -0.36), (0.50, -0.06), (0.40, 0.30), (0.02, 0.34)]
    mid_pts = [(-0.03, -0.32), (0.40, -0.34), (0.48, 0.04), (0.32, 0.30), (-0.02, 0.26)]
    outer_pts = [(-0.02, -0.24), (0.30, -0.16), (0.46, 0.02), (0.26, 0.16), (-0.03, 0.20)]
    feather_pts = [(-0.01, -0.28), (0.34, -0.25), (0.40, 0.0), (0.18, 0.10), (-0.03, 0.04)]
    band_pts = [(-0.02, 0.24), (0.32, 0.27), (0.30, 0.32), (-0.02, 0.30)]
    for side, wing in ((1, wing_l), (-1, wing_r)):
        m = lambda pts: [(side * x, y) for x, y in pts]
        _pxy(kit, N("WingInner"), m(inner_pts), 0.06, "porcelain", parent=wing, loc=(0, 0, 0))
        # inner cyan leading contour
        _pxy(kit, N("ContourInner"), m([(0.0, -0.30), (0.42, -0.36), (0.42, -0.32), (0.02, -0.26)]),
             0.014, "EmissiveGlow", parent=wing, loc=(0, 0, 0.033))
        # graphite crease
        kit.box_between(N("CreaseInner"), (side * 0.42, -0.34, 0.03), (side * 0.45, 0.28, 0.03),
                        0.026, 0.022, "metal_dark", parent=wing)
        # mid panel
        _pxy(kit, N("WingMid"), m(mid_pts), 0.055, "porcelain_trim", parent=wing,
             loc=(side * 0.40, 0.0, 0.06), rot=(0, -0.24 * side, 0.08 * side))
        _pxy(kit, N("ContourMid"), m([(-0.03, -0.32), (0.40, -0.34), (0.40, -0.30), (-0.02, -0.28)]),
             0.014, "EmissiveGlow", parent=wing,
             loc=(side * 0.40, 0.0, 0.094), rot=(0, -0.24 * side, 0.08 * side))
        _pxy(kit, N("FeatherFold"), m(feather_pts), 0.03, "porcelain", parent=wing,
             loc=(side * 0.40, 0.0, 0.10), rot=(0, -0.24 * side, 0.08 * side))
        _pxy(kit, N("WingBand"), m(band_pts), 0.062, "OwnerSecondary", parent=wing,
             loc=(side * 0.40, 0.0, 0.06), rot=(0, -0.24 * side, 0.08 * side))
        # outer folded tip
        _pxy(kit, N("WingOuter"), m(outer_pts), 0.05, "porcelain", parent=wing,
             loc=(side * 0.76, 0.08, 0.14), rot=(0, -0.32 * side, 0.14 * side))
        _pxy(kit, N("ContourOuter"), m([(-0.02, -0.24), (0.30, -0.16), (0.30, -0.12), (0.0, -0.20)]),
             0.014, "EmissiveGlow", parent=wing,
             loc=(side * 0.76, 0.08, 0.172), rot=(0, -0.32 * side, 0.14 * side))
        kit.box_between(N("CreaseMid"), (side * 0.84, 0.04, 0.14), (side * 0.92, 0.12, 0.17),
                        0.024, 0.020, "metal_dark", parent=wing)
        # wingtip OwnerPrimary ribbon streamer
        streamer = [(0.96, 0.16), (1.04, 0.15), (1.22, 0.44), (1.15, 0.53), (1.04, 0.34),
                    (0.94, 0.26)]
        _pxy(kit, N("WingStreamer"), m(streamer), 0.026, "OwnerPrimary", parent=wing,
             loc=(0, 0, 0.18))
        streamer2 = [(0.74, 0.24), (0.80, 0.22), (0.96, 0.48), (0.90, 0.55), (0.80, 0.38),
                     (0.72, 0.30)]
        _pxy(kit, N("WingStreamer2"), m(streamer2), 0.022, "OwnerPrimary", parent=wing,
             loc=(0, 0, 0.08))
        # cyan grid pocket on inner panel
        for yy, xx, sx_, sy_ in ((0.0, 0.30, 0.14, 0.018), (0.0, 0.30, 0.018, 0.14)):
            if sx_ > sy_:
                kit.box(N("GridPocket"), (sx_, sy_, 0.012), "EmissiveGlow", parent=wing,
                        loc=(side * xx, 0.06, 0.04))
                kit.box(N("GridPocket"), (sx_, sy_, 0.012), "EmissiveGlow", parent=wing,
                        loc=(side * xx, -0.06, 0.04))
            else:
                kit.box(N("GridPocket"), (sx_, sy_, 0.012), "EmissiveGlow", parent=wing,
                        loc=(side * (xx - 0.06), 0.0, 0.04))
                kit.box(N("GridPocket"), (sx_, sy_, 0.012), "EmissiveGlow", parent=wing,
                        loc=(side * (xx + 0.06), 0.0, 0.04))
        kit.octa(N("WingEmblem"), 0.052, "OwnerAccent", parent=wing,
                 loc=(side * 0.16, -0.08, 0.045), shape_scale=(1.0, 1.25, 0.3))
        kit.box(N("WingRedTick"), (0.10, 0.024, 0.022), "accent_bright", parent=wing,
                loc=(side * 0.50, -0.16, 0.085), rot=(0, 0, side * 0.35))
        kit.box(N("WingTick"), (0.08, 0.018, 0.022), "metal_dark", parent=wing,
                loc=(side * 0.24, 0.14, 0.045), rot=(0, 0, side * 0.2))

    # --- origami barge hull -----------------------------------------------
    hull_pts = [(-0.26, 0.60), (0.26, 0.60), (0.34, 0.10), (0.28, -0.42), (0.0, -0.66),
                (-0.28, -0.42), (-0.34, 0.10)]
    _pxy(kit, N("Hull"), hull_pts, 0.26, "porcelain", parent=body, loc=(0, 0, 0.96))
    kit.box(N("KeelSlab"), (0.30, 0.90, 0.10), "porcelain_dark", parent=body, loc=(0, 0.02, 0.83))
    _pyz(kit, N("KeelFin"), [(-0.15, 0.86), (0.35, 0.86), (0.50, 0.72), (0.10, 0.74)],
         0.05, "metal_dark", parent=body)
    _pyz(kit, N("KeelFinCyan"), [(0.36, 0.82), (0.49, 0.73), (0.45, 0.72), (0.33, 0.79)],
         0.056, "EmissiveGlow", parent=body)
    for side in (1, -1):
        blister = [(0.20, -0.38), (0.34, 0.02), (0.28, 0.48), (0.18, 0.55), (0.14, 0.04)]
        _pxy(kit, N("HullFold"), [(side * x, y) for x, y in blister], 0.15, "porcelain_trim",
             parent=body, loc=(0, 0, 1.0))
        kit.box(N("HullLine"), (0.02, 0.86, 0.03), "metal_dark", parent=body,
                loc=(side * 0.34, 0.02, 1.0))
        kit.box(N("HullGlow"), (0.018, 0.46, 0.022), "EmissiveGlow", parent=body,
                loc=(side * 0.32, 0.04, 1.06))

    # --- open cyan wireframe cargo hold -----------------------------------
    for sx in (-1, 1):
        kit.box(N("LowerBeamX"), (0.05, 0.95, 0.05), "metal_dark", parent=body,
                loc=(sx * 0.32, 0.05, 1.10))
        kit.box(N("UpperBeamX"), (0.055, 0.95, 0.055), "porcelain", parent=body,
                loc=(sx * 0.32, 0.05, 1.54))
        for sy in (-1, 1):
            yy = 0.05 + sy * 0.475
            kit.box(N("LowerBeamY"), (0.64, 0.05, 0.05), "metal_dark", parent=body,
                    loc=(0, yy, 1.10))
            kit.box(N("UpperBeamY"), (0.64, 0.055, 0.055), "porcelain_trim", parent=body,
                    loc=(0, yy, 1.54))
            kit.box(N("CargoPost"), (0.055, 0.055, 0.44), "porcelain_dark", parent=body,
                    loc=(sx * 0.32, yy, 1.32))
    # top center spine & roof ridges
    kit.box(N("HoldSpine"), (0.05, 0.95, 0.065), "porcelain", parent=body, loc=(0, 0.05, 1.60))
    kit.box(N("HoldSpineGlow"), (0.022, 0.78, 0.016), "EmissiveGlow", parent=body,
            loc=(0, 0.05, 1.642))
    for sy in (-1, 1):
        kit.box_between(N("RoofRidge"), (0, 0.05 + sy * 0.28, 1.61),
                        (0, 0.05 + sy * 0.50, 1.54), 0.035, 0.035, "porcelain_trim", parent=body)
    # glowing blueprint cargo grid across the open faces
    for yy in (-0.435, 0.535):
        for xx in (-0.10, 0.10):
            kit.box(N("CargoGridV"), (0.018, 0.022, 0.40), "EmissiveGlow", parent=body,
                    loc=(xx, yy, 1.32))
        kit.box(N("CargoGridH"), (0.60, 0.022, 0.018), "EmissiveGlow", parent=body,
                loc=(0, yy, 1.32))
    for sx in (-1, 1):
        for zz in (1.20, 1.44):
            kit.box(N("CargoGridSideH"), (0.022, 0.90, 0.018), "EmissiveGlow", parent=body,
                    loc=(sx * 0.33, 0.05, zz))
        kit.box(N("CargoGridSideV"), (0.022, 0.018, 0.40), "EmissiveGlow", parent=body,
                loc=(sx * 0.33, 0.05, 1.32))
        # cyan grid pockets on the hull sides
        for dy, dz, sx_, sz_ in ((0.0, 1.07, 0.38, 0.016), (0.0, 0.99, 0.38, 0.016)):
            kit.box(N("HullPocketH"), (0.018, sx_, 0.016), "EmissiveGlow", parent=body,
                    loc=(sx * 0.355, dy + 0.04, dz))
        for yy in (-0.15, 0.23):
            kit.box(N("HullPocketV"), (0.018, 0.016, 0.11), "EmissiveGlow", parent=body,
                    loc=(sx * 0.355, yy, 1.03))
    # floating glow core inside the hold (Glow)
    kit.glow.location = (0.0, 0.05, 1.32)
    kit.ico(N("HoldCore"), 1, 0.15, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("HoldRingH"), 0.24, 0.014, 16, 4, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("HoldRingV"), 0.24, 0.014, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.octa(N("HoldFacet"), 0.055, "core_bright", parent=kit.glow, loc=(0, -0.03, 0))

    # --- tall folded crane neck, head & weapon beak ------------------------
    neck_pts = [(-0.22, 1.08), (-0.42, 1.50), (-0.70, 2.00), (-0.72, 2.14), (-0.56, 2.18),
                (-0.42, 1.98), (-0.30, 1.52), (-0.12, 1.14)]
    _pyz(kit, N("CraneNeck"), neck_pts, 0.12, "porcelain", parent=body)
    kit.box_between(N("NeckCrease"), (0, -0.55, 1.96), (0, -0.36, 1.42), 0.024, 0.02,
                    "metal_dark", parent=body)
    kit.box_between(N("NeckGlow"), (0, -0.68, 2.02), (0, -0.44, 1.52), 0.014, 0.014,
                    "EmissiveGlow", parent=body)
    kit.weapon.location = (0.0, -0.68, 2.12)
    weapon = kit.weapon
    _pyz(kit, N("CraneHead"), [(0.09, 0.02), (-0.04, 0.13), (-0.32, 0.05), (-0.10, 0.0),
                               (0.02, -0.08)],
         0.085, "porcelain", parent=weapon)
    _pyz(kit, N("CraneCrest"), [(-0.02, 0.11), (0.10, 0.18), (0.22, 0.30), (0.14, 0.11),
                                (0.05, 0.04)],
         0.04, "porcelain_dark", parent=weapon)
    kit.box_between(N("CrestCyan"), (0, 0.05, 0.16), (0, 0.19, 0.29), 0.016, 0.016,
                    "EmissiveGlow", parent=weapon)
    kit.octa(N("BeakTip"), 0.06, "EmissiveAccent", parent=weapon, loc=(0, -0.31, 0.045),
             shape_scale=(0.5, 1.55, 0.35))
    kit.octa(N("CraneEyeL"), 0.026, "EmissiveGlow", parent=weapon, loc=(0.046, -0.12, 0.065))
    kit.octa(N("CraneEyeR"), 0.026, "EmissiveGlow", parent=weapon, loc=(-0.046, -0.12, 0.065))
    kit.muzzle.location = (0.0, -0.40, 0.045)
    # OwnerPrimary flight ribbons streaming from the neck / head
    _pyz(kit, N("NeckRibbonA"), [(-0.56, 2.14), (-0.30, 2.24), (0.04, 2.12), (0.40, 2.20),
                                 (0.36, 2.10), (0.02, 2.03), (-0.32, 2.14), (-0.54, 2.06)],
         0.032, "OwnerPrimary", parent=body)
    _pyz(kit, N("NeckRibbonB"), [(-0.50, 2.02), (-0.22, 2.08), (0.12, 1.96), (0.48, 2.02),
                                 (0.44, 1.93), (0.10, 1.88), (-0.24, 1.98), (-0.48, 1.94)],
         0.028, "OwnerPrimary", parent=body)

    # --- folded crane tail fan ---------------------------------------------
    _pyz(kit, N("TailFinCenter"), [(0.48, 1.14), (0.98, 1.66), (1.34, 1.42), (0.90, 1.06)],
         0.06, "porcelain", parent=body)
    _pyz(kit, N("TailFinCenterCyan"), [(0.98, 1.66), (1.34, 1.42), (1.30, 1.37), (0.94, 1.60)],
         0.066, "EmissiveGlow", parent=body)
    _pyz(kit, N("TailFinTip"), [(1.15, 1.56), (1.33, 1.43), (1.26, 1.38)], 0.07, "accent_bright",
         parent=body)
    for side in (1, -1):
        _pyz(kit, N("TailFinSide"), [(0.50, 1.08), (0.92, 1.46), (1.20, 1.28), (0.82, 1.00)],
             0.045, "porcelain_trim", parent=body, loc=(side * 0.18, 0, 0))
        _pyz(kit, N("TailFinSideCyan"), [(0.92, 1.46), (1.20, 1.28), (1.16, 1.23), (0.88, 1.40)],
             0.05, "EmissiveGlow", parent=body, loc=(side * 0.18, 0, 0))
        _pyz(kit, N("TailFinSideTip"), [(1.03, 1.38), (1.19, 1.29), (1.12, 1.24)], 0.054,
             "accent_bright", parent=body, loc=(side * 0.18, 0, 0))

    # --- blueprint projection halo under the barge -------------------------
    kit.torus(N("HaloOuter"), 0.48, 0.016, 16, 4, "EmissiveGlow", parent=body,
              loc=(0, 0.05, 0.25))
    kit.torus(N("HaloInner"), 0.28, 0.012, 12, 4, "EmissiveGlow", parent=body,
              loc=(0, 0.05, 0.25))
    for sx in (-1, 1):
        for sy in (-1, 1):
            kit.box(N("HaloBeam"), (0.012, 0.012, 0.54), "EmissiveGlow", parent=body,
                    loc=(sx * 0.24, 0.05 + sy * 0.20, 0.56))
    kit.box(N("HaloCross"), (0.78, 0.014, 0.010), "EmissiveGlow", parent=body, loc=(0, 0.05, 0.25))
    kit.box(N("HaloCross2"), (0.014, 0.78, 0.010), "EmissiveGlow", parent=body, loc=(0, 0.05, 0.25))


# ---------------------------------------------------------------------------
# 10. Surveyor (floating polyhedron & drafting eye)
# ---------------------------------------------------------------------------

def _surveyor(kit):
    N = _counter("Srv")
    body = kit.body
    C = (0.0, 0.0, 1.55)
    R = 0.52

    # --- articulated icosahedral frame ------------------------------------
    phi = (1.0 + math.sqrt(5.0)) / 2.0
    raw = []
    for s1 in (-1, 1):
        for s2 in (-1, 1):
            raw.append((0.0, s1, s2 * phi))
            raw.append((s1, s2 * phi, 0.0))
            raw.append((s1 * phi, 0.0, s2))
    verts = []
    for vx, vy, vz in raw:
        ln = math.sqrt(vx * vx + vy * vy + vz * vz)
        verts.append((C[0] + vx / ln * R, C[1] + vy / ln * R, C[2] + vz / ln * R))
    edges = []
    for i in range(len(verts)):
        for j in range(i + 1, len(verts)):
            d = math.dist(verts[i], verts[j])
            if d < 1.2 * R:
                edges.append((i, j))
    for k, (i, j) in enumerate(edges):
        mat = "metal_dark" if k % 3 == 0 else "porcelain"
        kit.box_between(N("IcoEdge"), verts[i], verts[j], 0.045, 0.045, mat, parent=body)
    for k, (vx, vy, vz) in enumerate(verts):
        if k in (0, 1):
            mat = "accent_bright"
        elif k % 4 == 0:
            mat = "gold"
        elif k % 4 == 1:
            mat = "porcelain_dark"
        else:
            mat = "porcelain"
        kit.octa(N("IcoNode"), 0.06, mat, parent=body, loc=(vx, vy, vz))

    # --- glowing drafting eye (Glow) --------------------------------------
    kit.glow.location = C
    kit.sphere(N("EyeBall"), 8, 6, 0.22, "core_swirl", parent=kit.glow, loc=(0, 0, 0))
    kit.torus(N("EyeIrisGlow"), 0.16, 0.012, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, -0.185, 0), rot=(math.pi / 2, 0, 0))
    kit.torus(N("EyeIrisDark"), 0.12, 0.024, 12, 4, "metal_dark", parent=kit.glow,
              loc=(0, -0.205, 0), rot=(math.pi / 2, 0, 0))
    kit.octa(N("EyePupil"), 0.07, "metal_dark", parent=kit.glow, loc=(0, -0.225, 0),
             shape_scale=(1.0, 0.38, 1.0))
    kit.octa(N("EyeGlint"), 0.028, "EmissiveGlow", parent=kit.glow, loc=(0.025, -0.245, 0.03))
    for sx in (-1, 1):
        for sz in (-1, 1):
            kit.octa(N("EyeNode"), 0.032, "EmissiveGlow", parent=kit.glow,
                     loc=(sx * 0.15, 0, sz * 0.15))

    # --- rotating protractor ring (Spin) ----------------------------------
    kit.make_spin(location=C, inner=True)
    spin = kit.spin
    inner = kit.spin_inner
    kit.torus(N("RingMain"), 0.80, 0.035, 20, 4, "metal_dark", parent=spin,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.torus(N("RingCyan"), 0.725, 0.018, 16, 4, "EmissiveGlow", parent=spin,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    for i in range(8):
        ang = i * math.tau / 8
        px, pz = math.sin(ang) * 0.80, math.cos(ang) * 0.80
        if i % 2 == 0:
            kit.box(N("RingTickMajor"), (0.055, 0.06, 0.17), "accent_bright", parent=spin,
                    loc=(px, 0, pz), rot=(0, ang, 0))
        else:
            kit.box(N("RingTickMinor"), (0.04, 0.055, 0.10), "porcelain_trim", parent=spin,
                    loc=(px, 0, pz), rot=(0, ang, 0))
    for i, ang in enumerate((math.radians(22.5), math.radians(112.5), math.radians(202.5),
                             math.radians(292.5))):
        px, pz = math.sin(ang) * 0.80, math.cos(ang) * 0.80
        mat = "OwnerPrimary" if i % 2 == 0 else "OwnerSecondary"
        kit.box(N("RingQuadrant"), (0.085, 0.09, 0.31), mat, parent=spin,
                loc=(px, 0, pz), rot=(0, ang, 0))
    for i, ang in enumerate((math.radians(45), math.radians(135), math.radians(225),
                             math.radians(315))):
        px, pz = math.sin(ang) * 0.72, math.cos(ang) * 0.72
        kit.box(N("RingRimBlock"), (0.06, 0.085, 0.035), "OwnerSecondary", parent=spin,
                loc=(px, 0, pz), rot=(0, ang, 0))
    kit.octa(N("RingEmblem"), 0.08, "OwnerAccent", parent=spin, loc=(0, 0, 0.80),
             shape_scale=(1.0, 0.5, 1.0))
    # inner tilted armillary ring (SpinInner)
    kit.torus(N("InnerRingCyan"), 0.64, 0.020, 16, 4, "EmissiveGlow", parent=inner,
              loc=(0, 0, 0), rot=(math.pi / 2, 0.55, 0.35))
    kit.torus(N("InnerRingGold"), 0.56, 0.015, 12, 4, "gold", parent=inner, loc=(0, 0, 0))
    for i in range(4):
        ang = i * math.pi / 2 + 0.4
        kit.box(N("InnerTick"), (0.06, 0.07, 0.035), "accent_bright", parent=inner,
                loc=(math.cos(ang) * 0.56, math.sin(ang) * 0.56, 0.02), rot=(0, 0, ang))

    # --- tiny stabilizer fins on WingL / WingR -----------------------------
    wing_l, wing_r = kit.make_wings(x=0.90, y=0.0, z=1.55)
    fin_pts = [(0.02, 0.26), (0.34, 0.42), (0.48, 0.16), (0.30, -0.18), (0.06, -0.28)]
    edge_pts = [(0.34, 0.42), (0.48, 0.16), (0.42, 0.14), (0.31, 0.36)]
    band_pts = [(0.04, 0.22), (0.14, 0.28), (0.12, -0.18), (0.05, -0.24)]
    for side, wing in ((1, wing_l), (-1, wing_r)):
        m = lambda pts: [(side * x, z) for x, z in pts]
        kit.prism_xz(N("Fin"), m(fin_pts), 0.07, "porcelain", parent=wing, loc=(0, 0, 0))
        kit.prism_xz(N("FinCyan"), m(edge_pts), 0.082, "EmissiveGlow", parent=wing,
                     loc=(0, 0, 0))
        kit.prism_xz(N("FinBand"), m(band_pts), 0.08, "OwnerPrimary", parent=wing,
                     loc=(0, 0, 0))
        kit.octa(N("FinTip"), 0.05, "accent_bright", parent=wing,
                 loc=(side * 0.44, 0, 0.18), shape_scale=(0.8, 0.7, 1.1))
        kit.box(N("FinCrease"), (0.018, 0.085, 0.30), "metal_dark", parent=wing,
                loc=(side * 0.24, 0, 0.02), rot=(0, side * 0.35, 0))

    # --- downward wireframe scan cone -------------------------------------
    for sx in (-1, 1):
        for sy in (-1, 1):
            kit.between(N("ScanStrut"), (sx * 0.10, sy * 0.10, 0.98),
                        (sx * 0.36, sy * 0.36, 0.26), 0.013, 0.013, 4, "EmissiveGlow",
                        parent=body)
    kit.torus(N("ScanRingTop"), 0.28, 0.012, 12, 4, "EmissiveGlow", parent=body,
              loc=(0, 0, 0.60))
    kit.torus(N("ScanRingBottom"), 0.50, 0.014, 16, 4, "EmissiveGlow", parent=body,
              loc=(0, 0, 0.26))
    kit.torus(N("ScanRingInner"), 0.30, 0.010, 12, 4, "EmissiveGlow", parent=body,
              loc=(0, 0, 0.26))
    kit.between(N("ScanBeam"), (0, 0, 0.98), (0, 0, 0.26), 0.011, 0.011, 4, "EmissiveGlow",
                parent=body)
    for k in range(4):
        ang = k * math.pi / 2 + math.pi / 4
        kit.box(N("ScanCross"), (0.66, 0.014, 0.010), "EmissiveGlow", parent=body,
                loc=(0, 0, 0.26), rot=(0, 0, ang))

    # --- scanning lens nozzle (Weapon + Muzzle) ----------------------------
    kit.weapon.location = (0.0, 0.0, 1.04)
    weapon = kit.weapon
    kit.cyl(N("ScannerBarrel"), 6, 0.07, 0.12, 0.16, "metal_dark", parent=weapon,
            loc=(0, 0, -0.06))
    kit.torus(N("ScannerGlowRing"), 0.10, 0.018, 8, 4, "EmissiveGlow", parent=weapon,
              loc=(0, 0, -0.13))
    kit.octa(N("ScannerLens"), 0.05, "EmissiveGlow", parent=weapon, loc=(0, 0, -0.145),
             shape_scale=(1.0, 1.0, 0.4))
    kit.muzzle.location = (0.0, 0.0, -0.18)


# ---------------------------------------------------------------------------
# 11. Treatise (capital-ship cathedral-codex flagship)
# ---------------------------------------------------------------------------

def _treatise(kit):
    N = _counter("Trt")
    body = kit.body

    # --- foundation halo / keel -------------------------------------------
    kit.torus(N("BaseHalo"), 0.58, 0.014, 20, 4, "EmissiveGlow", parent=body,
              loc=(0, 0.05, 0.26))
    kit.torus(N("BaseHaloInner"), 0.36, 0.010, 12, 4, "EmissiveGlow", parent=body,
              loc=(0, 0.05, 0.26))
    for sx in (-1, 1):
        for sy in (-1, 1):
            kit.between(N("HaloStrut"), (sx * 0.26, 0.05 + sy * 0.22, 0.29),
                        (sx * 0.22, 0.05 + sy * 0.20, 0.82), 0.012, 0.012, 4, "EmissiveGlow",
                        parent=body)
    kit.frustum(N("Keel"), (0.16, 0.16), (0.46, 0.52), 0.34, "porcelain_dark", parent=body,
                loc=(0, 0, 0.91))
    kit.box(N("KeelStripe"), (0.14, 0.86, 0.08), "metal_dark", parent=body, loc=(0, 0, 0.76))
    _pyz(kit, N("BowFin"), [(-0.58, 1.08), (-0.92, 0.96), (-0.74, 0.88), (-0.36, 0.99)],
         0.08, "porcelain", parent=body)
    _pyz(kit, N("SternFin"), [(0.58, 1.08), (0.94, 0.98), (0.72, 0.88), (0.36, 0.98)],
         0.08, "porcelain_dark", parent=body)
    kit.box(N("KeelGlow"), (0.03, 0.30, 0.03), "EmissiveGlow", parent=body, loc=(0, -0.45, 1.02))

    # --- floating hull block ----------------------------------------------
    kit.frustum(N("Hull"), (0.58, 1.02), (0.78, 1.24), 0.22, "porcelain", parent=body,
                loc=(0, 0, 1.16), bevel=0.02)
    kit.box(N("HullTrim"), (0.72, 0.04, 0.06), "porcelain_dark", parent=body, loc=(0, -0.57, 1.21))
    kit.box(N("HullTrimBack"), (0.72, 0.04, 0.06), "porcelain_dark", parent=body, loc=(0, 0.57, 1.21))
    # grand front seal
    kit.cyl(N("SealDisc"), 10, 0.12, 0.12, 0.04, "emblem", parent=body, loc=(0, -0.585, 1.16),
            rot=(math.pi / 2, 0, 0))
    kit.octa(N("SealEmblem"), 0.05, "OwnerAccent", parent=body, loc=(0, -0.62, 1.16),
             shape_scale=(1.0, 0.45, 1.0))
    # front doorway / portal
    kit.prism_xz(N("Portal"), [(-0.10, 0.16), (0.10, 0.16), (0.09, -0.14), (0.0, -0.22),
                               (-0.09, -0.14)],
                 0.035, "metal_dark", parent=body, loc=(0, -0.272, 1.46))
    kit.box(N("PortalGlow"), (0.05, 0.022, 0.22), "EmissiveGlow", parent=body,
            loc=(0, -0.297, 1.44))
    for side in (1, -1):
        kit.box(N("PortalFrame"), (0.022, 0.03, 0.30), "accent_bright", parent=body,
                loc=(side * 0.105, -0.297, 1.43), rot=(0, side * 0.12, 0))
        kit.box(N("HullLine"), (0.014, 0.06, 0.12), "metal_dark", parent=body,
                loc=(side * 0.30, -0.45, 1.16))
        kit.box(N("HullLineB"), (0.014, 0.06, 0.10), "metal_dark", parent=body,
                loc=(side * 0.24, 0.45, 1.16))

    # hanging OwnerPrimary chapter banners on the hull sides
    for side in (1, -1):
        kit.prism_xz(N("HullBanner"), [(-0.10, 0.0), (0.10, 0.0), (0.12, -0.46), (0.0, -0.60),
                                       (-0.12, -0.46)],
                     0.035, "OwnerPrimary", parent=body, loc=(side * 0.47, -0.10, 1.32))
        kit.box(N("BannerBar"), (0.25, 0.05, 0.05), "gold", parent=body,
                loc=(side * 0.47, -0.10, 1.34))
        kit.box(N("BannerHem"), (0.18, 0.03, 0.03), "accent_bright", parent=body,
                loc=(side * 0.47, -0.12, 0.78))
        kit.octa(N("BannerEmblem"), 0.046, "OwnerAccent", parent=body,
                 loc=(side * 0.47, -0.135, 1.12), shape_scale=(1.0, 0.4, 1.1))

    # --- tiered cathedral tower / spine -----------------------------------
    kit.frustum(N("TowerBase"), (0.62, 0.58), (0.52, 0.48), 0.42, "porcelain", parent=body,
                loc=(0, 0, 1.47))
    kit.box(N("TowerBelt"), (0.68, 0.62, 0.06), "porcelain_dark", parent=body, loc=(0, 0, 1.30))
    kit.box(N("TowerBeltGold"), (0.66, 0.60, 0.045), "gold", parent=body, loc=(0, 0, 1.69))
    for sx in (-1, 1):
        kit.box(N("TowerLine"), (0.02, 0.02, 0.36), "metal_dark", parent=body,
                loc=(sx * 0.16, -0.25, 1.49))
        kit.box(N("TowerLineSide"), (0.02, 0.24, 0.02), "core_bright", parent=body,
                loc=(sx * 0.27, -0.12, 1.56))
    kit.frustum(N("Belfry"), (0.52, 0.46), (0.44, 0.38), 0.44, "porcelain", parent=body,
                loc=(0, 0, 1.92))
    for sx in (-1, 1):
        for sy in (-1, 1):
            kit.box(N("ButtressEdge"), (0.065, 0.065, 0.44), "porcelain_dark", parent=body,
                    loc=(sx * 0.23, sy * 0.185, 1.92))
    # glowing rose window (Glow)
    kit.glow.location = (0.0, -0.255, 1.96)
    kit.torus(N("RoseGlow"), 0.15, 0.026, 12, 4, "EmissiveGlow", parent=kit.glow,
              loc=(0, 0, 0), rot=(math.pi / 2, 0, 0))
    kit.octa(N("RoseCore"), 0.085, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0),
             shape_scale=(1.0, 0.35, 1.0))
    kit.box(N("RoseMullionV"), (0.022, 0.03, 0.24), "metal_dark", parent=kit.glow, loc=(0, -0.02, 0))
    kit.box(N("RoseMullionH"), (0.24, 0.03, 0.022), "metal_dark", parent=kit.glow, loc=(0, -0.02, 0))
    kit.torus(N("RoseFrame"), 0.20, 0.032, 12, 4, "gold", parent=kit.glow,
              loc=(0, 0.015, 0), rot=(math.pi / 2, 0, 0))
    # upper spire
    kit.frustum(N("SpireMid"), (0.38, 0.34), (0.20, 0.18), 0.32, "porcelain", parent=body,
                loc=(0, 0, 2.30))
    kit.frustum(N("SpireTop"), (0.20, 0.18), (0.035, 0.035), 0.38, "porcelain_trim", parent=body,
                loc=(0, 0, 2.65))
    kit.octa(N("Finial"), 0.05, "gold_bright", parent=body, loc=(0, 0, 2.845),
             shape_scale=(0.9, 0.9, 1.15))
    kit.octa(N("FinialGlow"), 0.032, "EmissiveGlow", parent=body, loc=(0, -0.065, 2.84))
    # half-drawn cyan wireframe scaffolding on one side of the spire
    for sy in (-1, 1):
        kit.box(N("ScaffoldV"), (0.03, 0.03, 0.62), "EmissiveGlow", parent=body,
                loc=(-0.26, sy * 0.12, 2.45))
    for zz in (2.26, 2.46, 2.66):
        kit.box(N("ScaffoldH"), (0.20, 0.03, 0.03), "EmissiveGlow", parent=body,
                loc=(-0.17, 0.12, zz))
    kit.box_between(N("ScaffoldDiagA"), (-0.26, 0.12, 2.20), (-0.14, 0.12, 2.46), 0.026, 0.026,
                    "EmissiveGlow", parent=body)
    kit.box_between(N("ScaffoldDiagB"), (-0.26, -0.12, 2.42), (-0.12, -0.12, 2.68), 0.026, 0.026,
                    "core_bright", parent=body)
    # floating half-drawn page shard
    kit.prism_xz(N("SketchShard"), [(-0.36, 2.66), (-0.27, 2.62), (-0.25, 2.76), (-0.34, 2.80)],
                 0.05, "porcelain_trim", parent=body, loc=(0, 0.08, 0), rot=(0, 0.18, 0))
    # flying buttress struts to the wing roots
    for side in (1, -1):
        kit.box_between(N("ButtressF"), (side * 0.22, -0.12, 2.06), (side * 0.58, -0.14, 1.86),
                        0.05, 0.05, "porcelain_dark", parent=body)
        kit.box_between(N("ButtressB"), (side * 0.22, 0.12, 2.02), (side * 0.58, 0.12, 1.82),
                        0.05, 0.05, "porcelain_dark", parent=body)
        kit.box(N("ButtressPin"), (0.05, 0.05, 0.05), "accent_bright", parent=body,
                loc=(side * 0.56, -0.14, 1.87))

    # --- fanned codex page banks on WingL / WingR --------------------------
    wing_l, wing_r = kit.make_wings(x=0.32, y=0.0, z=1.72)
    page_defs = [
        (0.02, -0.30, 0.055, "porcelain", 0.08,
         [(0.0, -0.32), (0.62, -0.42), (1.16, -0.15), (1.18, 0.08), (0.72, 0.26), (0.0, 0.34)]),
        (0.02, -0.12, 0.050, "weave", 0.04,
         [(0.0, -0.30), (0.56, -0.36), (1.06, -0.12), (1.08, 0.08), (0.66, 0.24), (0.0, 0.30)]),
        (0.03, 0.06, 0.048, "porcelain", -0.02,
         [(0.0, -0.26), (0.50, -0.32), (0.94, -0.10), (0.96, 0.08), (0.58, 0.22), (0.0, 0.26)]),
        (0.04, 0.23, 0.045, "cloth_weave", -0.07,
         [(0.0, -0.22), (0.44, -0.27), (0.82, -0.08), (0.84, 0.08), (0.50, 0.19), (0.0, 0.22)]),
        (0.05, 0.38, 0.040, "porcelain_trim", 0.10,
         [(0.0, -0.17), (0.36, -0.21), (0.66, -0.06), (0.68, 0.07), (0.40, 0.15), (0.0, 0.17)]),
    ]
    for side, wing in ((1, wing_l), (-1, wing_r)):
        m = lambda pts: [(side * x, y) for x, y in pts]
        for idx, (yy, zz, th, mat, rz, pts) in enumerate(page_defs):
            rot = (0, -0.12 * side, rz * side) if idx == 4 else (0, 0, rz * side)
            _pxy(kit, N("Page"), m(pts), th, mat, parent=wing, loc=(0, yy, zz), rot=rot)
        # cyan leading-edge blueprint lines (pages 1 & 3)
        for idx, (yy, zz, th, mat, rz, pts) in enumerate(page_defs):
            if idx not in (0, 2):
                continue
            x1 = pts[1][0]
            x2 = pts[2][0]
            y1, y2 = pts[1][1], pts[2][1]
            strip = [(0.04, pts[0][1] + 0.02), (x1, y1 + 0.025), (x2, y2 - 0.025),
                     (x2 - 0.02, y2 - 0.07), (x1, y1 - 0.02), (0.04, pts[0][1] - 0.03)]
            _pxy(kit, N("PageCyan"), m(strip), 0.016, "EmissiveGlow", parent=wing,
                 loc=(0, yy, zz + 0.032), rot=(0, 0, rz * side))
        # graphite page-edge lines
        for yy, zz, th, mat, rz, pts in (page_defs[0], page_defs[2], page_defs[4]):
            p0 = (side * pts[1][0] * 0.55, yy + 0.0, zz + th * 0.5 + 0.012)
            p1 = (side * pts[3][0] * 0.55, yy + 0.0, zz + th * 0.5 + 0.012)
            kit.box_between(N("PageLine"), p0, p1, 0.018, 0.012, "metal_dark", parent=wing)
        # OwnerPrimary outer-edge chapter banner on page 2
        band = [(1.08, 0.10), (0.66, 0.26), (0.62, 0.21), (1.04, 0.05)]
        _pxy(kit, N("PageBand"), m(band), 0.056, "OwnerPrimary", parent=wing,
             loc=(0, 0.02, -0.12), rot=(0, 0, 0.04 * side))
        # long OwnerPrimary streamer off upper page
        streamer = [(0.60, 0.08), (0.68, 0.07), (0.94, 0.28), (0.86, 0.38), (0.72, 0.20),
                    (0.58, 0.14)]
        _pxy(kit, N("PageStreamer"), m(streamer), 0.026, "OwnerPrimary", parent=wing,
             loc=(0, 0.05, 0.40))
        # trailing EmissiveAccent chapter ribbon
        ribbon = [(0.18, 0.32), (0.27, 0.32), (0.50, 0.64), (0.42, 0.74), (0.33, 0.50),
                  (0.16, 0.38)]
        _pxy(kit, N("PageRibbon"), m(ribbon), 0.028, "EmissiveAccent", parent=wing,
             loc=(0, 0.03, -0.08))
        # textured vermilion seal ribbon
        seal = [(0.70, 0.18), (0.76, 0.18), (0.88, 0.44), (0.82, 0.50), (0.74, 0.34),
                (0.68, 0.24)]
        _pxy(kit, N("PageRibbon2"), m(seal), 0.024, "accent_bright", parent=wing,
             loc=(0, 0.02, -0.26))
        # chapter tick marks & emblem
        for k, xx in enumerate((0.36, 0.54)):
            kit.box(N("PageTick"), (0.08, 0.018, 0.02), "accent_bright", parent=wing,
                    loc=(side * xx, -0.10 + k * 0.04, -0.105), rot=(0, 0, side * 0.06))
        kit.octa(N("PageEmblem"), 0.055, "OwnerAccent", parent=wing,
                 loc=(side * 0.28, 0.05, 0.30), shape_scale=(1.0, 1.2, 0.3))

    # --- orbiting astrolabe rings (Spin / SpinInner) -----------------------
    kit.make_spin(location=(0.0, 0.0, 2.38), inner=True)
    spin = kit.spin
    inner = kit.spin_inner
    inner.location = (0.0, 0.0, 1.32)
    # outer astrolabe ring around the spire crown
    kit.torus(N("AstroOuter"), 0.95, 0.040, 24, 4, "metal_dark", parent=spin, loc=(0, 0, 0))
    kit.torus(N("AstroOuterCyan"), 0.87, 0.022, 20, 4, "EmissiveGlow", parent=spin, loc=(0, 0, 0))
    for i in range(8):
        ang = i * math.tau / 8
        cx, cy = math.cos(ang) * 0.97, math.sin(ang) * 0.97
        mat = "EmissiveAccent" if i % 2 == 0 else "porcelain_trim"
        kit.box(N("AstroTick"), (0.12, 0.05, 0.04), mat, parent=spin, loc=(cx, cy, 0),
                rot=(0, 0, ang))
    for i, ang in enumerate((math.pi / 4, 3 * math.pi / 4, 5 * math.pi / 4, 7 * math.pi / 4)):
        cx, cy = math.cos(ang) * 0.95, math.sin(ang) * 0.95
        kit.box(N("AstroQuadrant"), (0.08, 0.24, 0.05), "OwnerPrimary", parent=spin,
                loc=(cx, cy, 0.025), rot=(0, 0, ang))
    # inner astrolabe ring orbiting below the wing banks
    kit.torus(N("AstroInnerCyan"), 0.74, 0.025, 20, 4, "EmissiveGlow", parent=inner, loc=(0, 0, 0))
    kit.torus(N("AstroInnerGold"), 0.60, 0.016, 16, 4, "gold", parent=inner, loc=(0, 0, 0))
    for i in range(4):
        ang = i * math.pi / 2 + math.pi / 4
        cx, cy = math.cos(ang) * 0.74, math.sin(ang) * 0.74
        kit.box(N("AstroInnerTick"), (0.10, 0.055, 0.04), "accent_bright", parent=inner,
                loc=(cx, cy, 0.015), rot=(0, 0, ang))

    # --- suspended drafting cannons ---------------------------------------
    # main Weapon cannon hanging under the bow
    kit.weapon.location = (0.0, -0.48, 1.12)
    weapon = kit.weapon
    ct = 2.45
    cny, cnz = -math.sin(ct), math.cos(ct)

    def cp(t):
        return (0.0, -0.06 + cny * t, -0.10 + cnz * t)

    kit.cyl(N("MainBarrel"), 8, 0.085, 0.062, 0.46, "metal_dark", parent=weapon,
            loc=cp(0.0), rot=(ct, 0, 0))
    kit.cyl(N("MainBand"), 8, 0.096, 0.096, 0.05, "gold", parent=weapon,
            loc=cp(0.0), rot=(ct, 0, 0))
    kit.torus(N("MainMuzzleRing"), 0.085, 0.020, 10, 4, "EmissiveGlow", parent=weapon,
              loc=cp(0.20), rot=(ct, 0, 0))
    kit.octa(N("MainCharge"), 0.05, "EmissiveGlow", parent=weapon, loc=cp(0.25))
    for side in (1, -1):
        kit.octa(N("MainProng"), 0.05, "accent_bright", parent=weapon,
                 loc=(side * 0.10, -0.15, -0.20), rot=(ct, 0, 0),
                 shape_scale=(0.6, 0.6, 2.4))
    kit.octa(N("MainEmblem"), 0.042, "OwnerAccent", parent=weapon, loc=(0, 0.02, 0.02),
             shape_scale=(1.0, 0.5, 1.0))
    kit.muzzle.location = (0.0, -0.25, -0.33)
    # static suspension yoke under hull
    for side in (1, -1):
        kit.box_between(N("CannonYoke"), (side * 0.14, -0.40, 1.17), (side * 0.10, -0.48, 1.09),
                        0.03, 0.03, "metal_dark", parent=body)
    # flanking suspended drafting cannons beneath the wing roots
    for side in (1, -1):
        kit.between(N("SideCannonRod"), (side * 0.40, -0.20, 1.06), (side * 0.46, -0.27, 0.92),
                    0.020, 0.020, 4, "metal_dark", parent=body)
        kit.box(N("SideCannonMount"), (0.16, 0.07, 0.05), "accent_bright", parent=body,
                loc=(side * 0.46, -0.26, 0.94))
        kit.cyl(N("SideBarrel"), 6, 0.06, 0.045, 0.32, "metal_dark", parent=body,
                loc=(side * 0.46, -0.32, 0.82), rot=(ct, 0, 0))
        kit.cyl(N("SideBand"), 6, 0.068, 0.068, 0.04, "gold", parent=body,
                loc=(side * 0.46, -0.32 - 0.038, 0.82 - 0.046), rot=(ct, 0, 0))
        kit.octa(N("SideMuzzleGlow"), 0.045, "EmissiveGlow", parent=body,
                 loc=(side * 0.46, -0.42, 0.70), shape_scale=(1.0, 0.55, 1.2))

    # --- vermilion chapter ribbons off spire & stern -----------------------
    _pyz(kit, N("SpireRibbonA"), [(0.12, 2.80), (0.40, 2.62), (0.68, 2.62), (0.94, 2.36),
                                  (0.84, 2.28), (0.58, 2.50), (0.34, 2.48), (0.12, 2.68)],
         0.04, "EmissiveAccent", parent=body, loc=(0.06, 0, 0))
    _pyz(kit, N("SpireRibbonB"), [(0.14, 2.52), (0.42, 2.36), (0.68, 2.28), (0.92, 2.04),
                                  (0.80, 1.98), (0.56, 2.16), (0.30, 2.24), (0.12, 2.40)],
         0.035, "accent_bright", parent=body, loc=(-0.08, 0, 0))
    _pyz(kit, N("SternRibbon"), [(0.62, 1.34), (0.96, 1.46), (1.30, 1.18), (1.22, 1.05),
                                 (0.90, 1.28), (0.58, 1.18)],
         0.035, "EmissiveAccent", parent=body, loc=(0.20, 0, 0))
    _pyz(kit, N("SternBanner"), [(0.60, 1.20), (0.90, 1.30), (1.18, 1.06), (1.10, 0.94),
                                 (0.84, 1.14), (0.58, 1.06)],
         0.035, "OwnerAccent", parent=body, loc=(-0.22, 0, 0))

    # --- rear folded tail pages -------------------------------------------
    for side in (1, -1):
        tail_pts = [(0.0, 0.0), (0.34, 0.10), (0.50, 0.32), (0.28, 0.38), (0.02, 0.22)]
        _pxy(kit, N("TailPage"), [(side * x, y) for x, y in tail_pts], 0.045, "porcelain",
             parent=body, loc=(side * 0.10, 0.42, 1.54))
        _pxy(kit, N("TailPageCyan"), [(side * 0.02, 0.02), (side * 0.34, 0.12),
                                      (side * 0.49, 0.32), (side * 0.46, 0.35),
                                      (side * 0.30, 0.16), (side * 0.02, 0.07)],
             0.016, "EmissiveGlow", parent=body, loc=(side * 0.10, 0.42, 1.57))
        kit.box(N("TailPageTick"), (0.07, 0.02, 0.02), "accent_bright", parent=body,
                loc=(side * 0.36, 0.66, 1.58), rot=(0, 0, side * 0.45))


# ---------------------------------------------------------------------------
# Registry
# ---------------------------------------------------------------------------

BUILDERS = {
    "draughtsman": _draughtsman,
    "skirmisher": _skirmisher,
    "eraser": _eraser,
    "redactor": _redactor,
    "draft_golem": _draft_golem,
    "marginal": _marginal,
    "palewing": _palewing,
    "revisionist": _revisionist,
    "skyfold": _skyfold,
    "surveyor": _surveyor,
    "treatise": _treatise,
}


def build(kit, slug: str):
    fn = BUILDERS.get(slug)
    if fn is None:
        raise NotImplementedError(f"No unwritten builder registered for '{slug}'")
    fn(kit)
