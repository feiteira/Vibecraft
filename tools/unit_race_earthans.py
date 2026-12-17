"""Builders for Blender-authored earthans units (called by tools/unit_models.py)."""
from __future__ import annotations

import math

PI = math.pi


# --------------------------------------------------------------------------- helpers
def _sfx(side: int) -> str:
    return "L" if side > 0 else "R"


def _mp(pts, side: int):
    return [(x * side, y) for x, y in pts]


def _rod(kit, name, p0, p1, r, mat, parent=None, verts=6, r1=None):
    return kit.between(name, p0, p1, r, r if r1 is None else r1, verts, mat, parent=parent)


def _octa(kit, name, r, mat, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), shape=(1, 1, 1)):
    return kit.octa(name, r, mat, parent=parent, loc=loc, rot=rot, shape_scale=shape)


def _ring(kit, name, R, r, mat, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), seg=(16, 4), scale=(1, 1, 1)):
    return kit.torus(name, R, r, seg[0], seg[1], mat, parent=parent, loc=loc, rot=rot, scale=scale)


def _prism_xy(kit, name, pts, thickness, mat, **kw):
    """Prism in the XY plane with +Y preserved (kit.prism_xy maps (x, y) -> (x, -y))."""
    return kit.prism_xy(name, [(x, -y) for x, y in pts], thickness, mat, **kw)


# --------------------------------------------------------------------------- 1. augur
def build_augur(kit):
    # --- legs (robed scholar, boots visible under layered skirt)
    kit.make_legs(hip_x=0.125, hip_z=0.72)
    for side, leg in ((1, kit.leg_l), (-1, kit.leg_r)):
        s = _sfx(side)
        kit.box(f"AugShin{s}", (0.145, 0.16, 0.34), "cloth_dark", parent=leg, loc=(0, 0, -0.20))
        kit.box(f"AugAnkleGold{s}", (0.16, 0.17, 0.035), "gold", parent=leg, loc=(0, 0, -0.56))
        kit.box(f"AugBoot{s}", (0.155, 0.27, 0.10), "leather", parent=leg, loc=(0, -0.04, -0.665), bevel=0.012)
        kit.box(f"AugToe{s}", (0.15, 0.09, 0.075), "porcelain_trim", parent=leg, loc=(0, -0.145, -0.68))

    # --- layered robes
    kit.frustum("AugSkirt", (0.62, 0.46), (0.40, 0.30), 0.54, "cloth", loc=(0, 0, 0.70))
    kit.prism_xz(
        "AugTabard",
        [(-0.15, 0.0), (0.15, 0.0), (0.17, -0.20), (0.12, -0.52), (0.0, -0.62), (-0.12, -0.52), (-0.17, -0.20)],
        0.03, "porcelain", loc=(0, -0.225, 0.98),
    )
    kit.box("AugTabardHem", (0.20, 0.028, 0.04), "accent", loc=(0, -0.238, 0.50))
    kit.box("AugTabardTrimL", (0.018, 0.02, 0.40), "gold", loc=(0.142, -0.24, 0.74), rot=(0, 0.08, 0))
    kit.box("AugTabardTrimR", (0.018, 0.02, 0.40), "gold", loc=(-0.142, -0.24, 0.74), rot=(0, -0.08, 0))
    kit.box("AugSash", (0.44, 0.325, 0.075), "OwnerSecondary", loc=(0, 0, 0.975))
    kit.box("AugSashTail", (0.10, 0.03, 0.42), "OwnerSecondary", loc=(0.15, -0.225, 0.72), rot=(0, 0.06, 0))
    _octa(kit, "AugSashTassel", 0.045, "gold_bright", loc=(0.163, -0.235, 0.50), shape=(0.7, 0.5, 1.3))

    # --- asymmetric flowing scholar cloak + back banner
    kit.prism_xz(
        "AugCloak",
        [(-0.38, 1.46), (0.30, 1.46), (0.44, 1.00), (0.52, 0.42), (0.30, 0.30), (0.10, 0.52),
         (-0.16, 0.34), (-0.46, 0.62), (-0.44, 1.05)],
        0.045, "cloth_dark", loc=(0, 0.21, 0),
    )
    kit.prism_xz(
        "AugBanner",
        [(-0.13, 0.0), (0.13, 0.0), (0.14, -0.62), (0.0, -0.78), (-0.14, -0.62)],
        0.025, "OwnerPrimary", loc=(0, 0.255, 1.46),
    )
    kit.box("AugBannerHem", (0.21, 0.026, 0.035), "gold_bright", loc=(0, 0.258, 0.74))
    _octa(kit, "AugBannerEmblem", 0.075, "OwnerAccent", loc=(0, 0.272, 1.16), shape=(1.0, 0.3, 1.0))
    _octa(kit, "AugBannerEmblemRing", 0.105, "gold", loc=(0, 0.265, 1.16), shape=(1.0, 0.22, 1.0))

    # --- torso, mantle, collar
    kit.frustum("AugTorso", (0.40, 0.29), (0.48, 0.30), 0.52, "porcelain", loc=(0, 0, 1.24), bevel=0.018)
    kit.prism_xz(
        "AugPlastron",
        [(-0.13, 0.24), (0.13, 0.24), (0.10, 0.0), (0.0, -0.08), (-0.10, 0.0)],
        0.03, "accent", loc=(0, -0.155, 1.24),
    )
    kit.box("AugChestTrimL", (0.022, 0.022, 0.26), "gold", loc=(0.13, -0.168, 1.33), rot=(0, 0.0, 0))
    kit.box("AugChestTrimR", (0.022, 0.022, 0.26), "gold", loc=(-0.13, -0.168, 1.33), rot=(0, 0.0, 0))
    kit.box("AugStoleL", (0.045, 0.022, 0.42), "OwnerPrimary", loc=(0.185, -0.145, 1.26))
    kit.box("AugStoleR", (0.045, 0.022, 0.42), "OwnerPrimary", loc=(-0.185, -0.145, 1.26))
    kit.frustum("AugMantle", (0.62, 0.40), (0.46, 0.32), 0.16, "porcelain_trim", loc=(0, 0, 1.50), bevel=0.012)
    _octa(kit, "AugClaspL", 0.055, "gold_bright", loc=(0.24, -0.175, 1.50), shape=(1.0, 0.4, 1.0))
    _octa(kit, "AugClaspR", 0.055, "gold_bright", loc=(-0.24, -0.175, 1.50), shape=(1.0, 0.4, 1.0))
    _octa(kit, "AugClaspSeal", 0.048, "OwnerAccent", loc=(0.0, -0.205, 1.44), shape=(1.0, 0.35, 1.0))
    kit.frustum("AugCollar", (0.24, 0.21), (0.29, 0.25), 0.13, "porcelain_trim", loc=(0, 0, 1.52))
    kit.box("AugCollarAccent", (0.20, 0.02, 0.06), "accent", loc=(0, -0.115, 1.55))
    _ring(kit, "AugCollarRing", 0.145, 0.022, "gold_bright", loc=(0, 0.0, 1.585), seg=(12, 4))

    # --- arms
    kit.box_between("AugSleeveLUpper", (0.27, 0.0, 1.43), (0.38, -0.07, 1.31), 0.17, 0.18, "porcelain_trim")
    kit.box("AugSleeveLCuff", (0.15, 0.16, 0.10), "accent_dark", loc=(0.33, -0.055, 1.30), rot=(0, 0.55, 0))
    _octa(kit, "AugHandL", 0.052, "skin", loc=(0.40, -0.10, 1.30), shape=(1, 1, 1))
    kit.box_between("AugSleeveRUpper", (-0.27, 0.0, 1.43), (-0.33, -0.05, 1.20), 0.16, 0.17, "porcelain_trim")
    kit.box_between("AugSleeveRFore", (-0.33, -0.05, 1.20), (-0.18, -0.22, 1.16), 0.13, 0.14, "porcelain_trim")
    _octa(kit, "AugHandR", 0.05, "skin", loc=(-0.16, -0.24, 1.16))
    kit.cyl("AugCompass", 8, 0.085, 0.085, 0.028, "gold_bright", loc=(-0.16, -0.275, 1.18), rot=(PI / 2, 0, 0))
    kit.cyl("AugCompassGlass", 8, 0.055, 0.055, 0.02, "glass", loc=(-0.16, -0.29, 1.18), rot=(PI / 2, 0, 0))

    # --- head, hair, gold geometric lenses
    kit.cyl("AugNeck", 6, 0.05, 0.05, 0.10, "skin", loc=(0, 0, 1.575))
    kit.sphere("AugHead", 10, 8, 0.135, "skin", loc=(0, -0.01, 1.70), scale=(0.94, 1.0, 1.10))
    kit.sphere("AugHair", 10, 6, 0.14, "hair", loc=(0, 0.03, 1.755), scale=(1.0, 1.0, 0.78))
    kit.box("AugHairSideL", (0.04, 0.12, 0.16), "hair", loc=(0.118, 0.0, 1.72))
    kit.box("AugHairSideR", (0.04, 0.12, 0.16), "hair", loc=(-0.118, 0.0, 1.72))
    _octa(kit, "AugNose", 0.03, "skin_shadow", loc=(0, -0.148, 1.675), shape=(0.7, 1.0, 1.0))
    kit.box("AugMouth", (0.05, 0.012, 0.01), "face_shadow", loc=(0, -0.132, 1.625))
    kit.box("AugBrowL", (0.05, 0.014, 0.014), "hair", loc=(0.056, -0.128, 1.742))
    kit.box("AugBrowR", (0.05, 0.014, 0.014), "hair", loc=(-0.056, -0.128, 1.742))
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"AugLensFrame{s}", (0.088, 0.024, 0.058), "gold_bright", loc=(0.058 * side, -0.134, 1.705))
        kit.box(f"AugLensGlass{s}", (0.064, 0.026, 0.038), "glass", loc=(0.058 * side, -0.139, 1.705))
        kit.box(f"AugLensArm{s}", (0.10, 0.016, 0.016), "gold_bright", loc=(0.115 * side, -0.05, 1.705))
    kit.box("AugLensBridge", (0.036, 0.022, 0.016), "gold_bright", loc=(0, -0.146, 1.71))

    # --- rotating brass-and-jade armillary halo (Spin / SpinInner)
    kit.make_spin(location=(0.0, 0.62, 1.74), inner=True)
    tilt = 1.05
    c, sn = math.cos(tilt), math.sin(tilt)
    _ring(kit, "AugRingOuter", 0.42, 0.03, "gold_bright", parent=kit.spin, rot=(tilt, 0, 0), seg=(20, 4))
    outer_orbs = ((0.42, 0.0, 0.0), (-0.42, 0.0, 0.0), (0.0, 0.42 * c, 0.42 * sn), (0.0, -0.42 * c, -0.42 * sn))
    for i, p in enumerate(outer_orbs):
        _octa(kit, f"AugRingOrb{i}", 0.05, "core_bright", parent=kit.spin, loc=p, shape=(1.0, 0.7, 1.0))
    tilt2 = 1.32
    c2, s2 = math.cos(tilt2), math.sin(tilt2)
    _ring(kit, "AugRingInner", 0.31, 0.024, "core_swirl", parent=kit.spin_inner, loc=(0, 0.0, 0.02),
          rot=(tilt2, 0, 0), seg=(16, 4))
    for i, p in enumerate(((0.0, 0.31 * c2, 0.31 * s2 + 0.02), (0.0, -0.31 * c2, -0.31 * s2 + 0.02))):
        _octa(kit, f"AugRingInnerOrb{i}", 0.042, "gold_bright", parent=kit.spin_inner, loc=p, shape=(1, 0.7, 1))

    # --- chest jade astrolabe medallion (Glow)
    kit.glow.location = (0.0, -0.185, 1.27)
    _ring(kit, "AugGlowRing", 0.085, 0.018, "gold_bright", parent=kit.glow, rot=(PI / 2, 0, 0), seg=(16, 4))
    kit.sphere("AugGlowOrb", 8, 6, 0.064, "core_bright", parent=kit.glow, loc=(0, 0.0, 0), scale=(1, 0.55, 1))
    kit.sphere("AugGlowBead", 6, 4, 0.024, "EmissiveAccent", parent=kit.glow, loc=(0, -0.032, 0))

    # --- tall divination staff (Weapon / Muzzle)
    kit.weapon.location = (0.40, -0.10, 1.26)
    w = kit.weapon
    kit.cyl("AugStaffShaft", 6, 0.028, 0.028, 2.16, "wood_dark", parent=w, loc=(0, 0, -0.18))
    kit.cyl("AugStaffFerrule", 6, 0.042, 0.03, 0.09, "gold_bright", parent=w, loc=(0, 0, -1.215))
    for i, z in enumerate((-0.85, -0.30, 0.35, 0.70)):
        kit.cyl(f"AugStaffBand{i}", 6, 0.037, 0.037, 0.045, "gold", parent=w, loc=(0, 0, z))
    kit.cyl("AugStaffSocket", 6, 0.045, 0.072, 0.10, "gold_bright", parent=w, loc=(0, 0, 0.86))
    kit.sphere("AugStaffOrb", 8, 6, 0.066, "core_bright", parent=w, loc=(0, 0, 0.94), scale=(1, 0.75, 1))
    kit.sphere("AugStaffBead", 6, 4, 0.034, "EmissiveGlow", parent=w, loc=(0, -0.045, 0.94))
    _ring(kit, "AugStaffRingA", 0.145, 0.02, "gold_bright", parent=w, loc=(0, 0, 0.94), rot=(PI / 2, 0, 0), seg=(16, 4))
    _ring(kit, "AugStaffRingB", 0.098, 0.016, "gold_dark", parent=w, loc=(0, 0, 0.94), rot=(PI / 2, 0, 0), seg=(12, 4))
    kit.box("AugStaffSightH", (0.25, 0.014, 0.014), "gold_bright", parent=w, loc=(0, -0.02, 0.94))
    kit.box("AugStaffSightV", (0.014, 0.014, 0.25), "gold_bright", parent=w, loc=(0, -0.02, 0.94))
    kit.prism_xz(
        "AugStaffCrescent",
        [(-0.16, 0.94), (-0.13, 1.03), (-0.06, 1.09), (0.0, 1.12), (0.06, 1.09), (0.13, 1.03), (0.16, 0.94),
         (0.10, 1.01), (0.0, 1.055), (-0.10, 1.01)],
        0.035, "gold_bright", parent=w,
    )
    _octa(kit, "AugStaffFinial", 0.045, "gold_bright", parent=w, loc=(0, 0, 1.13), shape=(0.6, 0.6, 1.2))
    kit.muzzle.location = (0.0, -0.05, 0.96)


# --------------------------------------------------------------------------- 2. censor
def build_censor(kit):
    # --- legs
    kit.make_legs(hip_x=0.13, hip_z=0.86)
    for side, leg in ((1, kit.leg_l), (-1, kit.leg_r)):
        s = _sfx(side)
        kit.box(f"CenThigh{s}", (0.155, 0.18, 0.34), "cloth_dark", parent=leg, loc=(0, 0, -0.19))
        kit.box(f"CenKnee{s}", (0.165, 0.09, 0.11), "porcelain_trim", parent=leg, loc=(0, -0.09, -0.375))
        _octa(kit, f"CenKneeStud{s}", 0.032, "gold_bright", parent=leg, loc=(0, -0.145, -0.375), shape=(1, 0.5, 1))
        kit.box(f"CenShin{s}", (0.145, 0.16, 0.32), "leather_dark", parent=leg, loc=(0, 0, -0.56))
        kit.box(f"CenShinTrim{s}", (0.032, 0.028, 0.24), "gold", parent=leg, loc=(0, -0.09, -0.56))
        kit.box(f"CenAnkle{s}", (0.16, 0.17, 0.03), "accent_dark", parent=leg, loc=(0, 0, -0.72))
        kit.box(f"CenBoot{s}", (0.155, 0.27, 0.10), "leather_dark", parent=leg, loc=(0, -0.04, -0.81), bevel=0.012)
        kit.box(f"CenToe{s}", (0.15, 0.10, 0.07), "porcelain_dark", parent=leg, loc=(0, -0.15, -0.825))

    # --- torso / obsidian cloak body
    kit.prism_xz(
        "CenTabard",
        [(-0.16, 0.0), (0.16, 0.0), (0.145, -0.36), (0.0, -0.48), (-0.145, -0.36)],
        0.028, "cloth_dark", loc=(0, -0.175, 0.98),
    )
    kit.box("CenTabardTrim", (0.18, 0.022, 0.035), "gold", loc=(0, -0.192, 0.62))
    kit.box("CenTabardSeal", (0.075, 0.03, 0.075), "OwnerSecondary", loc=(0, -0.195, 0.82))
    kit.frustum("CenTorso", (0.36, 0.24), (0.46, 0.28), 0.50, "cloth_dark", loc=(0, 0, 1.25), bevel=0.016)
    kit.box("CenChestPlate", (0.34, 0.07, 0.27), "porcelain", loc=(0, -0.15, 1.34), bevel=0.012)
    kit.box("CenChestTrimT", (0.36, 0.03, 0.028), "gold", loc=(0, -0.168, 1.465))
    kit.box("CenChestTrimB", (0.30, 0.03, 0.028), "gold", loc=(0, -0.16, 1.215))
    _octa(kit, "CenChestSeal", 0.05, "OwnerAccent", loc=(0, -0.19, 1.35), shape=(1.0, 0.35, 1.0))
    kit.box("CenBelt", (0.45, 0.32, 0.085), "OwnerSecondary", loc=(0, 0, 0.995))
    kit.box("CenBuckle", (0.09, 0.035, 0.07), "gold_bright", loc=(0, -0.168, 0.995))
    kit.box("CenSashTail", (0.09, 0.03, 0.38), "OwnerSecondary", loc=(-0.16, -0.19, 0.76), rot=(0, -0.06, 0))
    _octa(kit, "CenSashTassel", 0.04, "gold_bright", loc=(-0.18, -0.2, 0.56), shape=(0.7, 0.5, 1.3))

    # --- swept asymmetric stealth cloak with lacquer scale glints
    kit.prism_xz(
        "CenCloak",
        [(-0.40, 1.50), (0.28, 1.50), (0.44, 1.10), (0.58, 0.45), (0.42, 0.20), (0.16, 0.34),
         (0.02, 0.62), (-0.20, 0.36), (-0.50, 0.72), (-0.46, 1.10)],
        0.05, "cloth_dark", loc=(0, 0.215, 0),
    )
    for i, (sx, sz) in enumerate(((-0.30, 1.15), (-0.12, 1.00), (0.06, 0.90), (0.24, 1.05), (0.34, 0.75), (0.12, 0.62))):
        _octa(kit, f"CenScale{i}", 0.048, "accent_bright", loc=(sx, 0.248, sz), shape=(1.0, 0.3, 0.85))
    kit.prism_xz(
        "CenScarfBanner",
        [(-0.24, 1.50), (-0.09, 1.50), (-0.14, 1.04), (-0.22, 0.86), (-0.31, 1.02)],
        0.02, "OwnerPrimary", loc=(0, 0.27, 0),
    )
    kit.box("CenScarfHem", (0.15, 0.024, 0.03), "gold_bright", loc=(-0.21, 0.278, 0.92), rot=(0, 0.3, 0))
    kit.box("CenBackCanister", (0.16, 0.14, 0.40), "metal", loc=(0.14, 0.25, 1.26))
    kit.cyl("CenCanisterTop", 8, 0.05, 0.06, 0.05, "gold_bright", loc=(0.14, 0.25, 1.485))
    kit.box("CenCanisterBand", (0.17, 0.15, 0.06), "core_swirl", loc=(0.14, 0.25, 1.26))

    # --- hood, high collar, porcelain mask, jade slit optic
    kit.frustum("CenCollar", (0.36, 0.28), (0.44, 0.34), 0.18, "cloth_dark", loc=(0, 0.01, 1.55), bevel=0.012)
    kit.box("CenCollarGold", (0.40, 0.03, 0.035), "gold", loc=(0, -0.165, 1.555))
    kit.box("CenCollarAccent", (0.30, 0.025, 0.04), "accent", loc=(0, -0.175, 1.50))
    kit.sphere("CenHood", 10, 6, 0.175, "cloth_dark", loc=(0, 0.03, 1.74), scale=(1.02, 1.06, 1.12))
    kit.cyl("CenHoodTail", 6, 0.09, 0.015, 0.24, "cloth_dark", loc=(0, 0.20, 1.83), rot=(-1.9, 0, 0))
    kit.sphere("CenMask", 10, 8, 0.13, "porcelain", loc=(0, -0.125, 1.715), scale=(0.86, 0.66, 1.24))
    kit.box("CenMaskBrow", (0.12, 0.022, 0.03), "gold_bright", loc=(0, -0.204, 1.825))
    kit.box("CenMaskOpticRecess", (0.125, 0.018, 0.048), "metal_dark", loc=(0, -0.205, 1.735))
    kit.box("CenMaskOptic", (0.096, 0.024, 0.026), "core_bright", loc=(0, -0.216, 1.735))
    kit.box("CenMaskOpticGlow", (0.055, 0.022, 0.014), "EmissiveGlow", loc=(0, -0.223, 1.735))
    _octa(kit, "CenMaskCheekL", 0.032, "accent_dark", loc=(0.086, -0.19, 1.635), shape=(0.5, 0.4, 1.4))
    _octa(kit, "CenMaskCheekR", 0.032, "accent_dark", loc=(-0.086, -0.19, 1.635), shape=(0.5, 0.4, 1.4))

    # --- shoulders (asymmetric porcelain pauldron + dark pad)
    kit.box("CenPauldronL", (0.22, 0.26, 0.13), "porcelain", loc=(0.31, 0.0, 1.48), bevel=0.018)
    kit.box("CenPauldronTrimL", (0.24, 0.28, 0.04), "accent", loc=(0.31, 0.0, 1.415))
    kit.box("CenPauldronEdgeL", (0.23, 0.05, 0.035), "gold_bright", loc=(0.31, -0.125, 1.52))
    _octa(kit, "CenPauldronSeal", 0.06, "OwnerAccent", loc=(0.31, -0.142, 1.50), shape=(1.0, 0.35, 1.0))
    kit.box("CenPauldronR", (0.19, 0.24, 0.11), "leather_dark", loc=(-0.30, 0.0, 1.47), bevel=0.014)
    _octa(kit, "CenPauldronStudR", 0.035, "gold_bright", loc=(-0.30, -0.128, 1.48), shape=(1, 0.5, 1))

    # --- arms gripping the longrifle
    kit.box_between("CenArmLUpper", (0.26, 0.0, 1.43), (0.25, -0.26, 1.28), 0.13, 0.14, "cloth_dark")
    kit.box_between("CenArmLFore", (0.25, -0.26, 1.28), (0.02, -0.55, 1.23), 0.11, 0.11, "cloth_dark")
    kit.box("CenCuffL", (0.11, 0.07, 0.11), "accent_dark", loc=(0.12, -0.42, 1.25), rot=(0.3, 0, 0.6))
    _octa(kit, "CenHandL", 0.052, "leather_dark", loc=(-0.02, -0.56, 1.22))
    kit.box_between("CenArmRUpper", (-0.26, 0.0, 1.43), (-0.31, -0.08, 1.20), 0.13, 0.14, "cloth_dark")
    kit.box_between("CenArmRFore", (-0.31, -0.08, 1.20), (-0.15, 0.02, 1.17), 0.11, 0.11, "cloth_dark")
    _octa(kit, "CenHandR", 0.052, "leather_dark", loc=(-0.13, 0.04, 1.17))

    # --- weapon: extra-long ceramic rail-longrifle (Weapon / Muzzle)
    kit.weapon.location = (-0.10, -0.12, 1.30)
    w = kit.weapon
    kit.box("CenRifleStock", (0.075, 0.56, 0.115), "porcelain", parent=w, loc=(0, 0.40, -0.02))
    kit.box("CenRifleCheek", (0.085, 0.26, 0.05), "porcelain_trim", parent=w, loc=(0, 0.42, 0.055))
    kit.box("CenRifleButtPlate", (0.088, 0.045, 0.17), "accent_dark", parent=w, loc=(0, 0.69, -0.035))
    kit.box("CenRifleButtPad", (0.092, 0.03, 0.15), "leather_dark", parent=w, loc=(0, 0.72, -0.04))
    kit.box("CenRifleReceiver", (0.105, 0.62, 0.13), "porcelain", parent=w, loc=(0, 0.0, 0.0))
    kit.box("CenRifleRail", (0.115, 0.30, 0.05), "metal_dark", parent=w, loc=(0, 0.0, -0.045))
    kit.box("CenRifleTopRail", (0.032, 0.52, 0.03), "metal_dark", parent=w, loc=(0, -0.05, 0.082))
    kit.cyl("CenRifleJadeCell", 8, 0.04, 0.04, 0.24, "core_swirl", parent=w, loc=(0.072, -0.02, 0.025), rot=(PI / 2, 0, 0))
    kit.cyl("CenRifleCellRingA", 8, 0.048, 0.048, 0.03, "gold_bright", parent=w, loc=(0.072, -0.12, 0.025), rot=(PI / 2, 0, 0))
    kit.cyl("CenRifleCellRingB", 8, 0.048, 0.048, 0.03, "gold_bright", parent=w, loc=(0.072, 0.08, 0.025), rot=(PI / 2, 0, 0))
    # scope
    kit.cyl("CenScope", 8, 0.045, 0.045, 0.32, "metal_dark", parent=w, loc=(0, 0.02, 0.145), rot=(PI / 2, 0, 0))
    kit.cyl("CenScopeLens", 8, 0.037, 0.037, 0.022, "glass", parent=w, loc=(0, -0.145, 0.145), rot=(PI / 2, 0, 0))
    kit.cyl("CenScopeRingF", 8, 0.053, 0.053, 0.035, "gold_bright", parent=w, loc=(0, -0.115, 0.145), rot=(PI / 2, 0, 0))
    kit.cyl("CenScopeRingR", 8, 0.053, 0.053, 0.035, "gold_bright", parent=w, loc=(0, 0.15, 0.145), rot=(PI / 2, 0, 0))
    kit.box("CenScopeLaser", (0.036, 0.10, 0.036), "gold_bright", parent=w, loc=(0, -0.24, 0.145))
    _octa(kit, "CenScopeLaserDot", 0.022, "EmissiveAccent", parent=w, loc=(0, -0.295, 0.145), shape=(1, 0.6, 1))
    # barrel & ceramic shroud
    kit.cyl("CenBarrel", 8, 0.034, 0.026, 1.04, "metal_dark", parent=w, loc=(0, -0.80, 0.02), rot=(PI / 2, 0, 0))
    kit.box("CenShroud", (0.072, 0.42, 0.078), "porcelain_trim", parent=w, loc=(0, -0.52, 0.02))
    kit.box("CenShroudRingA", (0.082, 0.035, 0.088), "gold", parent=w, loc=(0, -0.36, 0.02))
    kit.box("CenShroudRingB", (0.082, 0.035, 0.088), "gold", parent=w, loc=(0, -0.68, 0.02))
    _ring(kit, "CenCoilA", 0.05, 0.014, "gold_bright", parent=w, loc=(0, -0.92, 0.02), rot=(PI / 2, 0, 0), seg=(12, 4))
    _ring(kit, "CenCoilB", 0.048, 0.014, "gold_bright", parent=w, loc=(0, -1.08, 0.02), rot=(PI / 2, 0, 0), seg=(12, 4))
    kit.box("CenMuzzleBrake", (0.075, 0.12, 0.075), "accent_dark", parent=w, loc=(0, -1.38, 0.02))
    kit.box("CenMuzzleTip", (0.058, 0.04, 0.058), "gold_bright", parent=w, loc=(0, -1.45, 0.02))
    kit.box_between("CenBipodL", (0.0, -0.74, -0.035), (0.10, -0.56, -0.125), 0.025, 0.025, "metal", parent=w)
    kit.box_between("CenBipodR", (0.0, -0.74, -0.035), (-0.10, -0.56, -0.125), 0.025, 0.025, "metal", parent=w)
    kit.muzzle.location = (0.0, -1.47, 0.02)

    # --- waist EMP resonance bell (Glow)
    kit.glow.location = (-0.27, 0.03, 0.93)
    g = kit.glow
    kit.cyl("CenBell", 8, 0.095, 0.05, 0.14, "gold_bright", parent=g, loc=(0, 0, -0.05))
    kit.cyl("CenBellRim", 8, 0.102, 0.102, 0.025, "gold_dark", parent=g, loc=(0, 0, -0.115))
    _ring(kit, "CenBellHandle", 0.032, 0.011, "gold_dark", parent=g, loc=(0, 0, 0.055), rot=(PI / 2, 0, 0), seg=(10, 4))
    kit.sphere("CenBellClapper", 6, 4, 0.035, "EmissiveAccent", parent=g, loc=(0, 0, -0.15))
    _octa(kit, "CenBellJade", 0.038, "core_bright", parent=g, loc=(0, -0.07, -0.01), shape=(1.0, 0.5, 1.0))
    kit.box("CenBellStrap", (0.04, 0.10, 0.05), "leather_dark", loc=(-0.24, 0.02, 0.98))


# --------------------------------------------------------------------------- 3. dragon_cannon
def build_dragon_cannon(kit):
    pitch = 0.20
    cp, sp = math.cos(pitch), math.sin(pitch)
    rot_p = (-pitch, 0, 0)
    rot_c = (PI / 2 - pitch, 0, 0)

    def bpos(s, up=0.0, side=0.0):
        return (side, -s * cp + up * sp, s * sp + up * cp)

    # --- chassis / crouched dragon battery hull
    kit.box("DcHullLower", (0.94, 1.30, 0.34), "metal_dark", loc=(0, 0.04, 0.54), bevel=0.02)
    kit.frustum("DcCasemate", (0.74, 0.88), (0.58, 0.70), 0.26, "porcelain_trim", loc=(0, 0.20, 0.86), bevel=0.015)
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"DcSideArmor{s}", (0.10, 1.02, 0.32), "porcelain", loc=(0.50 * side, 0.08, 0.68), bevel=0.014)
        kit.box(f"DcSideJade{s}", (0.03, 0.74, 0.12), "core", loc=(0.558 * side, 0.08, 0.68))
        kit.box(f"DcSideGold{s}", (0.035, 0.88, 0.04), "gold_bright", loc=(0.558 * side, 0.08, 0.86))
        kit.box(f"DcSideStripe{s}", (0.045, 1.20, 0.085), "OwnerSecondary", loc=(0.492 * side, 0.04, 0.45))
        kit.cyl(f"DcRoller{s}", 8, 0.23, 0.23, 0.22, "metal_dark", loc=(0.46 * side, 0.24, 0.31), rot=(0, PI / 2, 0))
        kit.cyl(f"DcRollerHub{s}", 8, 0.10, 0.10, 0.04, "core_swirl", loc=(0.585 * side, 0.24, 0.31), rot=(0, PI / 2, 0))
    kit.box("DcGlacis", (0.72, 0.12, 0.46), "porcelain", loc=(0, -0.52, 0.66), rot=(-0.55, 0, 0), bevel=0.015)
    kit.box("DcGlacisLacquer", (0.58, 0.05, 0.16), "accent", loc=(0, -0.605, 0.72), rot=(-0.55, 0, 0))
    _octa(kit, "DcGlacisSeal", 0.075, "OwnerAccent", loc=(0, -0.645, 0.72), rot=(-0.55, 0, 0), shape=(1.0, 0.3, 1.0))
    # rear breech cradle + ammo drum
    kit.box("DcBreechCradle", (0.58, 0.32, 0.34), "metal_dark", loc=(0, 0.72, 0.80))
    kit.cyl("DcAmmoDrum", 10, 0.19, 0.19, 0.56, "metal", loc=(0, 0.87, 0.98), rot=(0, PI / 2, 0))
    kit.cyl("DcAmmoBandA", 10, 0.20, 0.20, 0.05, "gold", loc=(0.20, 0.87, 0.98), rot=(0, PI / 2, 0))
    kit.cyl("DcAmmoBandB", 10, 0.20, 0.20, 0.05, "gold", loc=(-0.20, 0.87, 0.98), rot=(0, PI / 2, 0))
    kit.cyl("DcAmmoHubA", 8, 0.08, 0.08, 0.04, "core_bright", loc=(0.30, 0.87, 0.98), rot=(0, PI / 2, 0))
    kit.cyl("DcAmmoHubB", 8, 0.08, 0.08, 0.04, "core_bright", loc=(-0.30, 0.87, 0.98), rot=(0, PI / 2, 0))
    # exhaust stacks
    kit.cyl("DcExhaustL", 6, 0.055, 0.05, 0.34, "metal_dark", loc=(0.24, 0.56, 0.94))
    kit.cyl("DcExhaustR", 6, 0.055, 0.05, 0.34, "metal_dark", loc=(-0.24, 0.56, 0.94))
    kit.cyl("DcExhaustRimL", 6, 0.068, 0.068, 0.045, "gold", loc=(0.24, 0.56, 1.11))
    kit.cyl("DcExhaustRimR", 6, 0.068, 0.068, 0.045, "gold", loc=(-0.24, 0.56, 1.11))

    # trunnion blocks
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"DcTrunnion{s}", (0.10, 0.28, 0.26), "metal_dark", loc=(0.30 * side, 0.16, 1.10))
        _octa(kit, f"DcTrunnionHub{s}", 0.07, "gold_bright", loc=(0.365 * side, 0.16, 1.14), shape=(0.5, 1.0, 1.0))

    # --- commander cupola with visor
    kit.box("DcCupolaDeck", (0.34, 0.52, 0.14), "porcelain_trim", loc=(0.46, 0.26, 0.90), bevel=0.012)
    kit.cyl("DcCupola", 8, 0.185, 0.20, 0.24, "porcelain_trim", loc=(0.48, 0.26, 1.06))
    kit.cyl("DcCupolaInterior", 8, 0.155, 0.155, 0.03, "metal_dark", loc=(0.48, 0.26, 1.185))
    _ring(kit, "DcCupolaRim", 0.195, 0.02, "gold_bright", loc=(0.48, 0.26, 1.18), seg=(12, 4))
    kit.box("DcCommanderTorso", (0.16, 0.12, 0.18), "porcelain", loc=(0.48, 0.25, 1.29))
    kit.box("DcCommanderShoulders", (0.23, 0.16, 0.055), "accent", loc=(0.48, 0.25, 1.355))
    kit.sphere("DcCommanderHead", 8, 6, 0.062, "skin", loc=(0.48, 0.24, 1.425))
    kit.sphere("DcCommanderHelmet", 8, 6, 0.07, "porcelain_trim", loc=(0.48, 0.25, 1.465), scale=(1.06, 1.06, 0.82))
    kit.cyl("DcCommanderEarL", 6, 0.038, 0.038, 0.035, "metal_dark", loc=(0.552, 0.25, 1.425), rot=(0, PI / 2, 0))
    kit.cyl("DcCommanderEarR", 6, 0.038, 0.038, 0.035, "metal_dark", loc=(0.408, 0.25, 1.425), rot=(0, PI / 2, 0))
    kit.box("DcCommanderVisor", (0.10, 0.024, 0.028), "EmissiveGlow", loc=(0.48, 0.182, 1.425))

    # --- team banner at rear
    kit.cyl("DcBannerPole", 6, 0.022, 0.022, 0.96, "wood_dark", loc=(-0.36, 0.63, 1.44))
    _octa(kit, "DcBannerFinial", 0.04, "gold_bright", loc=(-0.36, 0.63, 1.945), shape=(0.7, 0.7, 1.3))
    kit.prism_xz(
        "DcBanner",
        [(0.0, 0.0), (0.30, 0.0), (0.30, -0.40), (0.15, -0.54), (0.0, -0.40)],
        0.022, "OwnerPrimary", loc=(-0.36, 0.61, 1.88),
    )
    kit.box("DcBannerHem", (0.28, 0.026, 0.03), "gold_bright", loc=(-0.21, 0.61, 1.51))
    _octa(kit, "DcBannerEmblem", 0.065, "OwnerAccent", loc=(-0.21, 0.593, 1.66), shape=(1.0, 0.3, 1.0))

    # --- chest hearth reactor (Glow)
    kit.glow.location = (0.0, -0.60, 0.74)
    g = kit.glow
    _ring(kit, "DcGlowRing", 0.13, 0.03, "gold_bright", parent=g, rot=(PI / 2, 0, 0), seg=(16, 4))
    kit.sphere("DcGlowCore", 8, 6, 0.105, "core_swirl", parent=g, scale=(1, 0.62, 1))
    kit.sphere("DcGlowEmber", 6, 4, 0.055, "EmissiveGlow", parent=g, loc=(0, -0.048, 0))
    for i, (gx, gz) in enumerate(((0.15, 0.0), (-0.15, 0.0), (0.0, 0.15), (0.0, -0.15))):
        _octa(kit, f"DcGlowStud{i}", 0.035, "gold_bright", parent=g, loc=(gx, 0, gz), shape=(1, 0.6, 1))

    # --- stabilizer leg banks (LegL / LegR)
    kit.make_legs(hip_x=0.56, hip_z=0.74)
    for side, leg in ((1, kit.leg_l), (-1, kit.leg_r)):
        s = _sfx(side)
        kit.cyl(f"DcLegHip{s}", 8, 0.14, 0.14, 0.18, "metal_dark", parent=leg, rot=(0, PI / 2, 0))
        _octa(kit, f"DcLegHub{s}", 0.06, "gold_bright", parent=leg, loc=(0.10 * side, 0, 0), shape=(0.5, 1, 1))
        kit.box_between(f"DcLegUpper{s}", (0, 0, 0), (0.14 * side, -0.16, -0.24), 0.14, 0.18, "metal_dark", parent=leg)
        kit.cyl(f"DcLegKnee{s}", 8, 0.11, 0.11, 0.20, "gold_dark", parent=leg, loc=(0.14 * side, -0.16, -0.24), rot=(0, PI / 2, 0))
        kit.box_between(f"DcLegLower{s}", (0.14 * side, -0.16, -0.24), (0.20 * side, -0.30, -0.60), 0.16, 0.20, "porcelain_trim", parent=leg)
        kit.box(f"DcLegShinJade{s}", (0.055, 0.15, 0.24), "core", parent=leg, loc=(0.255 * side, -0.25, -0.44), rot=(-0.25, 0, 0))
        kit.box(f"DcLegFoot{s}", (0.26, 0.40, 0.12), "metal_dark", parent=leg, loc=(0.22 * side, -0.42, -0.68), bevel=0.012)
        kit.box(f"DcLegFootJade{s}", (0.16, 0.24, 0.04), "core_bright", parent=leg, loc=(0.22 * side, -0.42, -0.61))
        _rod(kit, f"DcLegPiston{s}", (0.05 * side, -0.03, -0.08), (0.12 * side, -0.20, -0.50), 0.035, "gold_bright", parent=leg)
    # rear static spades
    for side in (1, -1):
        s = _sfx(side)
        kit.box_between(f"DcSpadeRearStrut{s}", (0.34 * side, 0.52, 0.58), (0.38 * side, 0.94, 0.16), 0.14, 0.18, "metal_dark")
        kit.box(f"DcSpadeRearFoot{s}", (0.24, 0.34, 0.12), "metal_dark", loc=(0.38 * side, 0.96, 0.06), bevel=0.012)
        kit.box(f"DcSpadeRearJade{s}", (0.15, 0.20, 0.035), "core", loc=(0.38 * side, 0.96, 0.13))

    # --- weapon: massive barrel, coils, horned dragon muzzle (Weapon / Muzzle)
    kit.weapon.location = (0.0, 0.15, 1.22)
    w = kit.weapon
    kit.box("DcBreech", (0.50, 0.52, 0.46), "metal_dark", parent=w, loc=bpos(-0.66, 0.02), rot=rot_p, bevel=0.02)
    kit.box("DcBreechPlate", (0.44, 0.06, 0.40), "gold", parent=w, loc=bpos(-0.94, 0.02), rot=rot_p)
    kit.box("DcBreechHandle", (0.30, 0.08, 0.08), "gold_bright", parent=w, loc=bpos(-1.0, 0.02), rot=rot_p)
    kit.cyl("DcBarrelJade", 10, 0.255, 0.205, 0.95, "core", parent=w, loc=bpos(0.02), rot=rot_c)
    kit.cyl("DcBarrelLacquer", 10, 0.205, 0.165, 0.62, "accent", parent=w, loc=bpos(0.80), rot=rot_c)
    kit.cyl("DcBarrelMuzzleShroud", 10, 0.21, 0.245, 0.30, "porcelain_trim", parent=w, loc=bpos(1.25), rot=rot_c)
    kit.cyl("DcBore", 10, 0.155, 0.155, 0.06, "metal_dark", parent=w, loc=bpos(1.43), rot=rot_c)
    kit.cyl("DcBoreGlow", 8, 0.075, 0.075, 0.02, "EmissiveAccent", parent=w, loc=bpos(1.465), rot=rot_c)
    coil_specs = ((-0.15, 0.295, 0.034), (0.22, 0.265, 0.032), (0.55, 0.235, 0.03), (0.88, 0.21, 0.028))
    for i, (cs, cr, tube) in enumerate(coil_specs):
        _ring(kit, f"DcCoil{i}", cr, tube, "gold_bright", parent=w, loc=bpos(cs), rot=rot_c, seg=(12, 4))
    _ring(kit, "DcCoilGlow", 0.30, 0.024, "EmissiveAccent", parent=w, loc=bpos(0.38), rot=rot_c, seg=(12, 4))
    # horned dragon muzzle
    kit.box("DcDragonSnout", (0.34, 0.34, 0.16), "porcelain", parent=w, loc=bpos(1.38, 0.21), rot=rot_p, bevel=0.015)
    kit.box("DcDragonJaw", (0.26, 0.28, 0.10), "accent", parent=w, loc=bpos(1.40, -0.20), rot=rot_p)
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"DcDragonBrow{s}", (0.10, 0.16, 0.065), "porcelain_trim", parent=w, loc=bpos(1.42, 0.295, 0.13 * side), rot=rot_p)
        _octa(kit, f"DcDragonEye{s}", 0.038, "EmissiveAccent", parent=w, loc=bpos(1.35, 0.25, 0.185 * side), rot=rot_p, shape=(0.6, 1.2, 0.8))
        _octa(kit, f"DcDragonNostril{s}", 0.032, "accent_dark", parent=w, loc=bpos(1.565, 0.245, 0.075 * side), rot=rot_p, shape=(0.8, 0.5, 0.6))
        for j, (fs, fup, fside) in enumerate(((1.55, 0.045, 0.135), (1.55, -0.035, 0.10))):
            _octa(kit, f"DcFang{s}{j}", 0.038, "porcelain_trim", parent=w, loc=bpos(fs, fup, fside * side), rot=rot_p, shape=(0.55, 0.55, 1.5))
        # curved porcelain horns sweeping back from the muzzle
        hp = [bpos(1.22, 0.34, 0.14 * side), bpos(1.05, 0.46, 0.22 * side),
              bpos(0.82, 0.54, 0.28 * side), bpos(0.58, 0.56, 0.26 * side)]
        hr = (0.075, 0.058, 0.036, 0.012)
        hm = ("gold_bright", "porcelain_trim", "porcelain")
        for j in range(3):
            kit.between(f"DcHorn{s}{j}", hp[j], hp[j + 1], hr[j], hr[j + 1], 6, hm[j], parent=w)
        # whiskers
        _rod(kit, f"DcWhisker{s}", bpos(1.46, 0.13, 0.17 * side), bpos(1.28, 0.05, 0.44 * side), 0.016, "gold_bright", parent=w, verts=4)
    kit.muzzle.location = bpos(1.50, 0.02)


# --------------------------------------------------------------------------- 4. dragon_junk
def build_dragon_junk(kit):
    # --- long junk hull (porcelain with lacquer stripes, gold rails, teak deck)
    profile = [(-1.38, 1.10), (-1.24, 0.86), (-0.62, 0.62), (0.35, 0.52), (1.20, 0.60), (1.54, 0.86),
               (1.56, 1.13), (1.18, 1.02), (0.30, 0.96), (-0.60, 0.97)]
    kit.prism_xz("DjHull", profile, 0.84, "porcelain", rot=(0, 0, PI / 2))
    kit.box("DjKeel", (0.20, 1.90, 0.12), "wood_dark", loc=(0, 0.15, 0.50))
    kit.box("DjDeck", (0.76, 2.50, 0.05), "wood_light", loc=(0, 0.10, 1.015))
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"DjStripe{s}", (0.035, 2.35, 0.12), "OwnerSecondary", loc=(0.435 * side, 0.08, 0.84))
        kit.box(f"DjRail{s}", (0.05, 2.55, 0.055), "gold_bright", loc=(0.42 * side, 0.12, 1.035))
        kit.box(f"DjRubRail{s}", (0.04, 2.10, 0.14), "wood_dark", loc=(0.44 * side, 0.06, 0.68))

    # --- upturned dragon prow
    kit.box_between("DjProwNeckA", (0, -1.30, 1.00), (0, -1.50, 1.24), 0.30, 0.34, "porcelain")
    kit.box_between("DjProwNeckB", (0, -1.50, 1.24), (0, -1.58, 1.52), 0.26, 0.28, "porcelain_trim")
    for i, (my, mz) in enumerate(((-1.34, 1.12), (-1.43, 1.28), (-1.50, 1.44))):
        _octa(kit, f"DjMane{i}", 0.075, "core_bright", loc=(0, my, mz), shape=(0.8, 0.9, 1.1))
    kit.box("DjDragonHead", (0.30, 0.36, 0.24), "porcelain", loc=(0, -1.66, 1.66), bevel=0.02)
    kit.box("DjDragonSnout", (0.22, 0.24, 0.14), "accent", loc=(0, -1.86, 1.60), bevel=0.012)
    kit.box("DjDragonNose", (0.16, 0.18, 0.05), "gold_bright", loc=(0, -1.82, 1.695))
    kit.box("DjDragonJaw", (0.18, 0.22, 0.06), "accent_dark", loc=(0, -1.84, 1.49))
    for side in (1, -1):
        s = _sfx(side)
        _octa(kit, f"DjDragonEye{s}", 0.042, "EmissiveAccent", loc=(0.152 * side, -1.72, 1.72), shape=(0.5, 1.1, 0.8))
        _octa(kit, f"DjDragonToothA{s}", 0.03, "porcelain", loc=(0.085 * side, -1.94, 1.57), shape=(0.6, 0.6, 1.3))
        _octa(kit, f"DjDragonToothB{s}", 0.028, "porcelain", loc=(0.06 * side, -1.962, 1.515), shape=(0.6, 0.6, 1.2))
        _octa(kit, f"DjDragonBrow{s}", 0.05, "porcelain_trim", loc=(0.115 * side, -1.74, 1.80), shape=(0.7, 1.3, 0.6))
        # swept-back gold horns
        hp = [(0.11 * side, -1.56, 1.82), (0.18 * side, -1.42, 1.98), (0.22 * side, -1.22, 2.08)]
        for j in range(2):
            kit.between(f"DjHorn{s}{j}", hp[j], hp[j + 1], 0.055 - 0.02 * j, 0.04 - 0.025 * j, 6, "gold_bright")
        # whiskers
        _rod(kit, f"DjWhiskerA{s}", (0.12 * side, -1.93, 1.62), (0.34 * side, -1.80, 1.74), 0.018, "gold_bright", verts=4)
        _rod(kit, f"DjWhiskerB{s}", (0.34 * side, -1.80, 1.74), (0.44 * side, -1.60, 1.72), 0.014, "gold_bright", verts=4)
    kit.prism_xz(
        "DjProwBanner",
        [(0.0, 0.0), (0.24, -0.02), (0.32, -0.14), (0.24, -0.27), (0.0, -0.30)],
        0.02, "OwnerPrimary", loc=(0.14, -1.42, 1.46), rot=(0, 0, 0.25),
    )
    kit.box("DjProwBannerPole", (0.20, 0.03, 0.03), "gold_bright", loc=(0.22, -1.40, 1.47), rot=(0, 0, -0.35))

    # --- foredeck cabin
    kit.box("DjForeCabin", (0.60, 0.44, 0.24), "porcelain_trim", loc=(0, -0.78, 1.14), bevel=0.015)
    kit.box("DjForeRoof", (0.74, 0.56, 0.06), "accent_dark", loc=(0, -0.78, 1.29))
    kit.box("DjForeRidge", (0.76, 0.07, 0.035), "gold_bright", loc=(0, -0.78, 1.335))
    for side in (1, -1):
        kit.box(f"DjForeWindow{_sfx(side)}", (0.13, 0.025, 0.09), "glass", loc=(0.17 * side, -1.005, 1.14))

    # --- mid pagoda
    kit.box("DjMidTier1", (0.68, 0.66, 0.24), "porcelain_trim", loc=(0, 0.34, 1.15), bevel=0.015)
    kit.box("DjMidRoof1", (0.84, 0.84, 0.07), "accent_dark", loc=(0, 0.34, 1.30))
    kit.box("DjMidTier2", (0.50, 0.50, 0.22), "porcelain", loc=(0, 0.36, 1.44))
    kit.box("DjMidRoof2", (0.68, 0.68, 0.07), "accent_dark", loc=(0, 0.36, 1.58))
    _octa(kit, "DjMidFinial", 0.065, "gold_bright", loc=(0, 0.36, 1.70), shape=(0.8, 0.8, 1.6))
    for side in (1, -1):
        s = _sfx(side)
        _octa(kit, f"DjMidEaveA{s}", 0.05, "gold_bright", loc=(0.45 * side, 0.78, 1.33), shape=(1.4, 0.8, 0.6))
        _octa(kit, f"DjMidEaveB{s}", 0.05, "gold_bright", loc=(0.45 * side, -0.10, 1.33), shape=(1.4, 0.8, 0.6))
        _octa(kit, f"DjMidEaveC{s}", 0.045, "gold_bright", loc=(0.37 * side, 0.70, 1.61), shape=(1.3, 0.8, 0.6))
        _octa(kit, f"DjMidEaveD{s}", 0.045, "gold_bright", loc=(0.37 * side, 0.02, 1.61), shape=(1.3, 0.8, 0.6))

    # --- tiered stern pagoda tower + sky bridge
    kit.box("DjSternBalcony", (0.52, 0.16, 0.06), "wood_light", loc=(0, 0.88, 1.14))
    kit.box("DjSternBalconyRail", (0.52, 0.03, 0.05), "gold_bright", loc=(0, 0.80, 1.24))
    for side in (1, -1):
        kit.box(f"DjBridgePost{_sfx(side)}", (0.04, 0.04, 0.10), "wood_dark", loc=(0.23 * side, 0.80, 1.19))
    kit.box("DjSternTier1", (0.68, 0.46, 0.28), "porcelain_trim", loc=(0, 1.16, 1.17), bevel=0.015)
    kit.box("DjSternRoof1", (0.82, 0.60, 0.07), "accent_dark", loc=(0, 1.16, 1.34))
    kit.box("DjSternTier2", (0.48, 0.34, 0.24), "porcelain", loc=(0, 1.18, 1.50))
    kit.box("DjSternRoof2", (0.62, 0.48, 0.07), "accent_dark", loc=(0, 1.18, 1.65))
    kit.box("DjSternTier3", (0.30, 0.24, 0.18), "porcelain", loc=(0, 1.20, 1.79))
    kit.box("DjSternRoof3", (0.42, 0.36, 0.06), "accent_dark", loc=(0, 1.20, 1.92))
    kit.cyl("DjSternSpire", 6, 0.05, 0.012, 0.16, "gold_bright", loc=(0, 1.20, 2.02))
    for side in (1, -1):
        s = _sfx(side)
        _octa(kit, f"DjSternEaveA{s}", 0.045, "gold_bright", loc=(0.43 * side, 1.46, 1.37), shape=(1.3, 0.8, 0.6))
        _octa(kit, f"DjSternEaveB{s}", 0.045, "gold_bright", loc=(0.43 * side, 0.86, 1.37), shape=(1.3, 0.8, 0.6))
        _octa(kit, f"DjSternEaveC{s}", 0.04, "gold_bright", loc=(0.33 * side, 1.42, 1.68), shape=(1.2, 0.8, 0.6))
        _octa(kit, f"DjSternEaveD{s}", 0.04, "gold_bright", loc=(0.33 * side, 0.94, 1.68), shape=(1.2, 0.8, 0.6))
        kit.box(f"DjSternWindow{_sfx(side)}", (0.13, 0.025, 0.10), "glass", loc=(0.15 * side, 1.39, 1.16))

    # --- masts & battened solar-silk sails (3)
    sails = [
        # name, mast_y, mast_bottom, mast_top, sail_y, yaw, polygon (x,z), battens [(z, width)]
        ("Fore", -0.62, 1.20, 2.36, -0.53, 0.20,
         [(-0.30, 1.44), (-0.38, 1.62), (-0.40, 1.92), (-0.33, 2.12), (-0.14, 2.22), (0.14, 2.22),
          (0.33, 2.12), (0.40, 1.92), (0.38, 1.62), (0.30, 1.44), (0.0, 1.38)],
         [(1.56, 0.74), (1.74, 0.82), (1.92, 0.82), (2.08, 0.72)], 1.86, 0.09),
        ("Main", -0.10, 1.00, 2.80, -0.03, 0.0,
         [(-0.44, 1.72), (-0.54, 1.98), (-0.56, 2.30), (-0.46, 2.54), (-0.20, 2.68), (0.20, 2.68),
          (0.46, 2.54), (0.56, 2.30), (0.54, 1.98), (0.44, 1.72), (0.0, 1.64)],
         [(1.84, 1.06), (2.06, 1.12), (2.28, 1.14), (2.46, 1.02), (2.60, 0.62)], 2.10, 0.14),
        ("Mizzen", 0.80, 1.00, 2.43, 0.87, -0.20,
         [(-0.28, 1.86), (-0.36, 2.00), (-0.38, 2.22), (-0.30, 2.38), (-0.12, 2.46), (0.12, 2.46),
          (0.30, 2.38), (0.38, 2.22), (0.36, 2.00), (0.28, 1.86), (0.0, 1.80)],
         [(1.94, 0.72), (2.10, 0.75), (2.26, 0.75), (2.38, 0.56)], 2.10, 0.09),
    ]
    for name, my, mb, mt, sy, yaw, poly, battens, sz, sr in sails:
        h = mt - mb
        kit.cyl(f"DjMast{name}", 8, 0.052 if name == "Main" else 0.042, 0.03, h, "wood_dark", loc=(0, my, (mb + mt) / 2))
        for j, bz in enumerate((mb + 0.35, mt - 0.16)):
            kit.cyl(f"DjMastBand{name}{j}", 8, 0.058 if name == "Main" else 0.048, 0.058 if name == "Main" else 0.048, 0.04, "gold_bright",
                    loc=(0, my, bz))
        _octa(kit, f"DjMastCap{name}", 0.05, "gold_bright", loc=(0, my, mt + 0.04), shape=(0.8, 0.8, 1.4))
        kit.prism_xz(f"DjSail{name}", poly, 0.04, "OwnerPrimary", loc=(0, sy, 0), rot=(0, 0, yaw))
        for j, (bz, bw) in enumerate(battens):
            mat = "accent_dark" if j == 0 or j == len(battens) - 1 else "wood_dark"
            kit.box(f"DjBatten{name}{j}", (bw, 0.05, 0.032), mat, loc=(0, sy + 0.015, bz), rot=(0, 0, yaw))
        # vermilion seal emblem on both faces of the sail
        kit.octa(f"DjSeal{name}F", sr, "accent", loc=(0, sy - 0.04, sz), rot=(0, 0, yaw), shape_scale=(1.0, 0.25, 1.0))
        kit.octa(f"DjSeal{name}B", sr, "accent", loc=(0, sy + 0.04, sz), rot=(0, 0, yaw), shape_scale=(1.0, 0.25, 1.0))
        _octa(kit, f"DjSealDot{name}F", sr * 0.45, "gold_bright", loc=(0, sy - 0.055, sz), rot=(0, 0, yaw), shape=(1.0, 0.25, 1.0))
        _octa(kit, f"DjSealDot{name}B", sr * 0.45, "gold_bright", loc=(0, sy + 0.055, sz), rot=(0, 0, yaw), shape=(1.0, 0.25, 1.0))
    # main mast pennant (OwnerAccent)
    kit.prism_xz("DjMainPennant", [(0.0, 0.0), (0.40, 0.05), (0.03, -0.17)], 0.02, "OwnerAccent", loc=(0, -0.10, 2.78))
    # rigging lines
    for i, (p0, p1) in enumerate((
        ((0, -0.10, 2.66), (0, -1.42, 1.34)),
        ((0, -0.10, 2.66), (0, 1.18, 1.78)),
        ((0, -0.62, 2.28), (0, -1.32, 1.14)),
        ((0, 0.80, 2.36), (0, 1.22, 1.90)),
    )):
        _rod(kit, f"DjRigging{i}", p0, p1, 0.012, "leather_dark", verts=4)

    # --- broadside dragon-cannon turrets (static)
    for side in (1, -1):
        s = _sfx(side)
        for i, ty in enumerate((-0.12, 0.54)):
            kit.box(f"DjTurretBody{s}{i}", (0.20, 0.26, 0.18), "porcelain_trim", loc=(0.50 * side, ty, 1.12), bevel=0.012)
            kit.cyl(f"DjTurretBarrel{s}{i}", 8, 0.062, 0.048, 0.30, "accent", loc=(0.68 * side, ty, 1.14), rot=(0, PI / 2, 0))
            kit.cyl(f"DjTurretMuzzle{s}{i}", 8, 0.058, 0.058, 0.045, "gold_bright", loc=(0.83 * side, ty, 1.14), rot=(0, PI / 2, 0))
            kit.box(f"DjTurretBrow{s}{i}", (0.13, 0.17, 0.055), "accent_dark", loc=(0.67 * side, ty, 1.235))
            _octa(kit, f"DjTurretCrest{s}{i}", 0.05, "core_bright", loc=(0.50 * side, ty, 1.24), shape=(1, 1, 0.8))

    # --- ventral braziers (bowls static, flames parented to Glow)
    kit.glow.location = (0.0, 0.03, 0.34)
    g = kit.glow
    for i, by in enumerate((-0.75, 0.05, 0.85)):
        kit.cyl(f"DjBrazierBowl{i}", 8, 0.07, 0.14, 0.13, "gold_dark", loc=(0, by, 0.20))
        kit.cyl(f"DjBrazierRim{i}", 8, 0.15, 0.15, 0.03, "gold_bright", loc=(0, by, 0.265))
        for side in (1, -1):
            _rod(kit, f"DjBrazierChain{i}{_sfx(side)}", (0.09 * side, by, 0.26), (0.11 * side, by, 0.56), 0.013, "gold_dark", verts=4)
        _octa(kit, f"DjFlameOuter{i}", 0.14, "EmissiveGlow", parent=g, loc=(0, by - 0.03, 0.075), shape=(1.0, 1.0, 1.65))
        _octa(kit, f"DjFlameInner{i}", 0.075, "EmissiveAccent", parent=g, loc=(0, by - 0.03, 0.10), shape=(1.0, 1.0, 1.6))

    # --- WingL / WingR: battened side wing-sails with lacquer tip fins
    kit.make_wings(x=0.44, y=0.06, z=1.04)
    for side, wing in ((1, kit.wing_l), (-1, kit.wing_r)):
        s = _sfx(side)
        panel = [(0.02, -0.42), (0.46, -0.52), (0.94, -0.22), (1.02, 0.26), (0.62, 0.54), (0.24, 0.44), (0.02, 0.36)]
        _prism_xy(kit, f"DjWingSail{s}", _mp(panel, side), 0.04, "OwnerPrimary", parent=wing)
        _rod(kit, f"DjWingSpurA{s}", (0.04 * side, -0.40, 0.035), (0.46 * side, -0.50, 0.035), 0.024, "gold_bright", parent=wing, verts=4)
        _rod(kit, f"DjWingSpurB{s}", (0.46 * side, -0.50, 0.035), (0.94 * side, -0.20, 0.035), 0.024, "gold_bright", parent=wing, verts=4)
        kit.box_between(f"DjWingRibA{s}", (0.10 * side, -0.08, 0.038), (0.86 * side, 0.10, 0.038), 0.045, 0.03, "accent", parent=wing)
        kit.box_between(f"DjWingRibB{s}", (0.10 * side, 0.24, 0.038), (0.66 * side, 0.42, 0.038), 0.045, 0.03, "accent", parent=wing)
        kit.box_between(f"DjWingRibC{s}", (0.30 * side, -0.36, 0.038), (0.46 * side, 0.44, 0.038), 0.04, 0.028, "gold_dark", parent=wing)
        fin = [(0.66, 0.0), (1.04, 0.34), (0.92, 0.40), (0.58, 0.04)]
        kit.prism_xz(f"DjWingFin{s}", _mp(fin, side), 0.04, "accent", parent=wing, loc=(0, 0.16, 0.0))
        kit.box_between(f"DjWingFinEdge{s}", (0.64 * side, 0.16, 0.02), (1.02 * side, 0.16, 0.36), 0.04, 0.04, "gold_bright", parent=wing)
        _rod(kit, f"DjWingBracket{s}", (-0.02 * side, 0.0, -0.03), (0.34 * side, 0.06, -0.02), 0.036, "gold_dark", parent=wing)
        _octa(kit, f"DjWingTipJade{s}", 0.05, "core_bright", parent=wing, loc=(0.82 * side, 0.16, 0.10), shape=(1, 1, 0.8))

    # --- bow chaser dragon cannon (Weapon / Muzzle) on the foredeck roof
    kit.weapon.location = (0.0, -0.90, 1.34)
    w = kit.weapon
    kit.cyl("DjBowCannonBase", 8, 0.11, 0.13, 0.10, "gold_dark", parent=w, loc=(0, 0, 0.04))
    kit.box("DjBowCannonBody", (0.20, 0.30, 0.17), "porcelain_trim", parent=w, loc=(0, -0.02, 0.14), bevel=0.012)
    kit.cyl("DjBowCannonBarrel", 8, 0.066, 0.05, 0.34, "accent", parent=w, loc=(0, -0.27, 0.145), rot=(PI / 2, 0, 0))
    kit.cyl("DjBowCannonMuzzle", 8, 0.062, 0.062, 0.05, "gold_bright", parent=w, loc=(0, -0.44, 0.145), rot=(PI / 2, 0, 0))
    kit.box("DjBowCannonBrow", (0.15, 0.18, 0.05), "accent_dark", parent=w, loc=(0, -0.03, 0.25))
    _octa(kit, "DjBowCannonCrest", 0.055, "core_bright", parent=w, loc=(0, -0.02, 0.26), shape=(1, 1, 0.8))
    kit.muzzle.location = (0.0, -0.47, 0.145)


# --------------------------------------------------------------------------- 5. firecart
def build_firecart(kit):
    # --- chassis (low-slung armored amphibious gun-carriage)
    kit.frustum("FcKeel", (0.56, 1.40), (0.68, 1.16), 0.22, "wood_dark", loc=(0, 0.0, 0.50))
    kit.box("FcBody", (0.72, 1.02, 0.28), "porcelain", loc=(0, 0.08, 0.72), bevel=0.015)
    kit.box("FcDeck", (0.62, 0.86, 0.05), "wood_light", loc=(0, 0.10, 0.87))
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"FcSkirt{s}", (0.04, 0.74, 0.17), "OwnerSecondary", loc=(0.37 * side, 0.10, 0.68))
        kit.box(f"FcSkirtGold{s}", (0.045, 0.78, 0.035), "gold_bright", loc=(0.375 * side, 0.10, 0.77))
        _octa(kit, f"FcSkirtSeal{s}", 0.075, "core_swirl", loc=(0.39 * side, 0.10, 0.66), shape=(0.3, 1.0, 1.0))
        kit.box(f"FcSideRail{s}", (0.04, 0.80, 0.05), "gold_bright", loc=(0.34 * side, 0.12, 0.91))
        # axles to the wheel banks (static stubs under Body)
        kit.cyl(f"FcAxleF{s}", 8, 0.05, 0.05, 0.28, "metal_dark", loc=(0.52 * side, -0.50, 0.35), rot=(0, PI / 2, 0))
        kit.cyl(f"FcAxleR{s}", 8, 0.05, 0.05, 0.28, "metal_dark", loc=(0.52 * side, 0.48, 0.35), rot=(0, PI / 2, 0))
    kit.box("FcFrontRail", (0.68, 0.04, 0.05), "gold_bright", loc=(0, -0.27, 0.91))

    # --- sloped prow shield (lacquer with gold border, jade seal, OwnerAccent emblem)
    border = [(-0.43, -0.23), (-0.47, 0.09), (-0.35, 0.41), (-0.18, 0.56), (0.18, 0.56), (0.35, 0.41),
              (0.47, 0.09), (0.43, -0.23), (0.0, -0.31)]
    shield = [(-0.40, -0.20), (-0.44, 0.08), (-0.32, 0.38), (-0.16, 0.52), (0.16, 0.52), (0.32, 0.38),
              (0.44, 0.08), (0.40, -0.20), (0.0, -0.28)]
    kit.prism_xz("FcShieldBorder", border, 0.08, "gold_bright", loc=(0, -0.60, 0.82), rot=(-0.28, 0, 0))
    kit.prism_xz("FcShield", shield, 0.06, "accent", loc=(0, -0.635, 0.82), rot=(-0.28, 0, 0))
    _octa(kit, "FcShieldSealGold", 0.14, "gold_bright", loc=(0, -0.672, 0.88), rot=(-0.28, 0, 0), shape=(1.0, 0.22, 1.0))
    _octa(kit, "FcShieldSealJade", 0.10, "core_swirl", loc=(0, -0.684, 0.88), rot=(-0.28, 0, 0), shape=(1.0, 0.22, 1.0))
    _octa(kit, "FcShieldEmblem", 0.055, "OwnerAccent", loc=(0, -0.694, 0.88), rot=(-0.28, 0, 0), shape=(1.0, 0.22, 1.0))
    for side in (1, -1):
        _octa(kit, f"FcShieldRivet{_sfx(side)}", 0.035, "gold_bright", loc=(0.32 * side, -0.672, 1.09), rot=(-0.28, 0.0, 0), shape=(1, 0.3, 1))

    # --- crew operator behind shield
    kit.box("FcOperatorTorso", (0.28, 0.19, 0.32), "porcelain_trim", loc=(0, -0.20, 1.15), bevel=0.012)
    kit.box("FcOperatorChest", (0.24, 0.05, 0.20), "porcelain", loc=(0, -0.30, 1.17), bevel=0.01)
    kit.box("FcOperatorBelt", (0.30, 0.21, 0.05), "gold_dark", loc=(0, -0.20, 1.00))
    kit.box("FcOperatorShoulders", (0.40, 0.19, 0.09), "accent", loc=(0, -0.20, 1.315))
    _octa(kit, "FcOperatorShoulderStudL", 0.032, "gold_bright", loc=(0.18, -0.295, 1.32))
    _octa(kit, "FcOperatorShoulderStudR", 0.032, "gold_bright", loc=(-0.18, -0.295, 1.32))
    kit.sphere("FcOperatorHead", 8, 6, 0.085, "skin", loc=(0, -0.21, 1.39))
    kit.sphere("FcOperatorHelmet", 8, 6, 0.10, "metal_dark", loc=(0, -0.19, 1.43), scale=(1.05, 1.05, 0.82))
    kit.cyl("FcOperatorHelmBand", 8, 0.102, 0.102, 0.03, "gold_bright", loc=(0, -0.19, 1.42))
    kit.box("FcOperatorGoggleFrame", (0.155, 0.03, 0.06), "gold_bright", loc=(0, -0.30, 1.40))
    kit.box("FcOperatorLensL", (0.055, 0.022, 0.042), "glass", loc=(0.038, -0.318, 1.40))
    kit.box("FcOperatorLensR", (0.055, 0.022, 0.042), "glass", loc=(-0.038, -0.318, 1.40))
    kit.cyl("FcOperatorEarL", 6, 0.04, 0.04, 0.035, "gold_dark", loc=(0.105, -0.19, 1.40), rot=(0, PI / 2, 0))
    kit.cyl("FcOperatorEarR", 6, 0.04, 0.04, 0.035, "gold_dark", loc=(-0.105, -0.19, 1.40), rot=(0, PI / 2, 0))
    for side in (1, -1):
        s = _sfx(side)
        kit.box_between(f"FcOperatorArm{s}", (0.22 * side, -0.20, 1.29), (0.34 * side, -0.42, 1.10), 0.10, 0.11, "cloth_dark")
        _octa(kit, f"FcOperatorGlove{s}", 0.052, "leather_dark", loc=(0.35 * side, -0.45, 1.08))

    # --- engine + spinning pressure flywheel (Spin)
    kit.box("FcEngine", (0.36, 0.28, 0.16), "metal_dark", loc=(0, 0.28, 0.94), bevel=0.012)
    kit.box("FcEnginePlate", (0.26, 0.20, 0.03), "gold_dark", loc=(0, 0.28, 1.03))
    kit.make_spin(location=(0.0, 0.28, 1.055))
    sp = kit.spin
    kit.box("FcEngineGrille", (0.28, 0.04, 0.10), "gold", loc=(0, 0.425, 0.94))
    _ring(kit, "FcFlywheel", 0.14, 0.022, "gold_bright", parent=sp, loc=(0, 0, 0.025), seg=(12, 4))
    for i in range(4):
        kit.box(f"FcFlySpoke{i}", (0.25, 0.032, 0.02), "gold_dark", parent=sp, loc=(0, 0, 0.025), rot=(0, 0, i * PI / 4))
    _octa(kit, "FcFlyHub", 0.045, "gold_bright", parent=sp, loc=(0, 0, 0.035), shape=(1, 1, 0.8))

    # --- rear pressurized fuel spheres (Glow)
    kit.glow.location = (0.0, 0.58, 0.96)
    g = kit.glow
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"FcTankCradle{s}", (0.24, 0.30, 0.12), "wood_dark", loc=(0.23 * side, 0.58, 0.88))
        kit.sphere(f"FcFuelSphere{s}", 10, 6, 0.185, "EmissiveGlow", parent=g, loc=(0.23 * side, 0, 0))
        _ring(kit, f"FcFuelBand{s}", 0.188, 0.018, "gold_bright", parent=g, loc=(0.23 * side, 0, 0), seg=(12, 4))
        kit.cyl(f"FcFuelCap{s}", 6, 0.055, 0.04, 0.06, "porcelain_trim", parent=g, loc=(0.23 * side, 0, 0.19))
        _octa(kit, f"FcFuelValve{s}", 0.035, "gold_bright", parent=g, loc=(0.23 * side, 0, 0.235), shape=(0.8, 0.8, 1.0))
        _rod(kit, f"FcFeedPipe{s}", (0.23 * side, 0.40, 0.94), (0.34 * side, 0.05, 0.86), 0.028, "metal")
    kit.box("FcRearRail", (0.56, 0.05, 0.05), "gold_bright", loc=(0, 0.74, 0.80))

    # --- banner pole & flag (OwnerPrimary)
    kit.cyl("FcFlagPole", 6, 0.018, 0.018, 1.05, "wood_dark", loc=(-0.33, 0.48, 1.40))
    _octa(kit, "FcFlagFinial", 0.038, "gold_bright", loc=(-0.33, 0.48, 1.945), shape=(0.7, 0.7, 1.3))
    kit.prism_xz("FcFlag", [(0.0, 0.0), (0.30, 0.02), (0.30, -0.34), (0.15, -0.46), (0.0, -0.34)], 0.018, "OwnerPrimary", loc=(-0.33, 0.46, 1.90))
    kit.box("FcFlagHem", (0.28, 0.022, 0.028), "gold_bright", loc=(-0.18, 0.46, 1.56))
    _octa(kit, "FcFlagEmblem", 0.055, "OwnerAccent", loc=(-0.18, 0.442, 1.74), shape=(1.0, 0.3, 1.0))

    # --- twin flared dragon-mouth hearthfire nozzles (Weapon / Muzzle)
    kit.weapon.location = (0.0, -0.25, 1.02)
    w = kit.weapon
    kit.box("FcNozzleManifold", (0.92, 0.09, 0.09), "metal_dark", parent=w, loc=(0, 0.02, 0.0))
    for side in (1, -1):
        s = _sfx(side)
        x = 0.44 * side
        kit.cyl(f"FcNozzleTube{s}", 8, 0.075, 0.10, 0.52, "accent", parent=w, loc=(x, -0.30, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"FcNozzleRingA{s}", 8, 0.115, 0.115, 0.045, "gold_bright", parent=w, loc=(x, -0.18, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"FcNozzleRingB{s}", 8, 0.115, 0.115, 0.045, "gold_bright", parent=w, loc=(x, -0.40, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"FcNozzleMouth{s}", 8, 0.10, 0.165, 0.20, "porcelain_trim", parent=w, loc=(x, -0.64, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"FcNozzleBore{s}", 8, 0.11, 0.11, 0.03, "metal_dark", parent=w, loc=(x, -0.755, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"FcNozzleGlow{s}", 6, 0.075, 0.075, 0.02, "EmissiveGlow", parent=w, loc=(x, -0.77, 0.0), rot=(PI / 2, 0, 0))
        _octa(kit, f"FcNozzleFangA{s}", 0.036, "gold_bright", parent=w, loc=(x + 0.125, -0.72, 0.025), shape=(0.8, 0.8, 1.0))
        _octa(kit, f"FcNozzleFangB{s}", 0.036, "gold_bright", parent=w, loc=(x - 0.125, -0.72, 0.025), shape=(0.8, 0.8, 1.0))
        kit.box(f"FcNozzleBrow{s}", (0.17, 0.15, 0.055), "accent_dark", parent=w, loc=(x, -0.68, 0.145))
        _octa(kit, f"FcNozzleCrest{s}", 0.048, "core_bright", parent=w, loc=(x, -0.62, 0.155), shape=(1, 1, 0.8))
        _rod(kit, f"FcNozzleElbow{s}", (x * 0.72, 0.01, 0.05), (x, -0.05, 0.05), 0.032, "metal", parent=w)
    kit.muzzle.location = (0.44, -0.80, 0.0)

    # --- four oversized spoked paddle wheels on LegL/LegR wheel banks
    kit.make_legs(hip_x=0.68, hip_z=0.35)
    for side, leg in ((1, kit.leg_l), (-1, kit.leg_r)):
        s = _sfx(side)
        for wy, tag in ((-0.50, "F"), (0.48, "R")):
            n = f"FcWheel{tag}{s}"
            _ring(kit, f"{n}Rim", 0.27, 0.04, "gold_bright", parent=leg, loc=(0, wy, 0), rot=(0, PI / 2, 0), seg=(12, 4))
            kit.cyl(f"{n}Disc", 10, 0.13, 0.13, 0.10, "wood_dark", parent=leg, loc=(0, wy, 0), rot=(0, PI / 2, 0))
            for k in range(3):
                ang = k * PI / 3
                kit.box(f"{n}Spoke{k}", (0.045, 0.05, 0.50), "wood_light", parent=leg, loc=(0, wy, 0), rot=(ang, 0, 0))
            kit.cyl(f"{n}Hub", 8, 0.075, 0.075, 0.18, "gold_bright", parent=leg, loc=(0, wy, 0), rot=(0, PI / 2, 0))
            _octa(kit, f"{n}HubCap", 0.05, "gold_bright", parent=leg, loc=(0.10 * side, wy, 0), shape=(0.6, 1, 1))
            for k in range(6):
                ang = k * PI / 3 + 0.26
                pr = 0.315
                kit.box(f"{n}Paddle{k}", (0.17, 0.115, 0.05), "wood_light", parent=leg,
                        loc=(0, wy + pr * math.sin(ang), pr * math.cos(ang)), rot=(-ang, 0, 0))


# --------------------------------------------------------------------------- 6. jade_ox
def build_jade_ox(kit):
    # --- pillar legs (LegL / LegR)
    kit.make_legs(hip_x=0.38, hip_z=1.02)
    for side, leg in ((1, kit.leg_l), (-1, kit.leg_r)):
        s = _sfx(side)
        kit.cyl(f"JoLegHip{s}", 8, 0.15, 0.15, 0.30, "metal_dark", parent=leg, rot=(0, PI / 2, 0))
        kit.box(f"JoThigh{s}", (0.30, 0.34, 0.34), "metal_dark", parent=leg, loc=(0, 0, -0.17))
        kit.box(f"JoThighPlate{s}", (0.06, 0.28, 0.26), "core", parent=leg, loc=(0.17 * side, 0, -0.17))
        kit.box(f"JoKnee{s}", (0.36, 0.42, 0.24), "core", parent=leg, loc=(0, -0.02, -0.40), bevel=0.015)
        kit.box(f"JoKneeGold{s}", (0.22, 0.06, 0.14), "gold_bright", parent=leg, loc=(0, -0.255, -0.40))
        _octa(kit, f"JoKneeJade{s}", 0.055, "core_bright", parent=leg, loc=(0, -0.295, -0.40), shape=(1, 0.5, 1))
        kit.frustum(f"JoShin{s}", (0.36, 0.40), (0.30, 0.34), 0.28, "porcelain_trim", parent=leg, loc=(0, 0, -0.66))
        kit.box(f"JoShinBand{s}", (0.375, 0.415, 0.045), "gold", parent=leg, loc=(0, 0, -0.555))
        kit.frustum(f"JoFoot{s}", (0.46, 0.58), (0.38, 0.46), 0.20, "metal_dark", parent=leg, loc=(0, -0.04, -0.92))
        kit.box(f"JoFootGold{s}", (0.44, 0.52, 0.05), "gold_bright", parent=leg, loc=(0, -0.04, -0.83))
        kit.box(f"JoToePlate{s}", (0.34, 0.10, 0.10), "core", parent=leg, loc=(0, -0.28, -0.955))
        _octa(kit, f"JoToeStudA{s}", 0.04, "gold_bright", parent=leg, loc=(0.12, -0.335, -0.94), shape=(1, 0.6, 1))
        _octa(kit, f"JoToeStudB{s}", 0.04, "gold_bright", parent=leg, loc=(-0.12, -0.335, -0.94), shape=(1, 0.6, 1))
        _rod(kit, f"JoCalfPiston{s}", (0.08 * side, 0.17, -0.22), (0.08 * side, 0.21, -0.62), 0.04, "metal_bright", parent=leg)
        kit.cyl(f"JoCalfCollar{s}", 6, 0.055, 0.055, 0.05, "gold_bright", parent=leg, loc=(0.08 * side, 0.19, -0.42))

    # --- pelvis, belt, fauld
    kit.box("JoPelvis", (0.66, 0.46, 0.30), "metal_dark", loc=(0, 0.02, 1.10), bevel=0.015)
    kit.box("JoWaist", (0.56, 0.40, 0.12), "metal_dark", loc=(0, 0.03, 1.24))
    for side in (1, -1):
        kit.box(f"JoHipPlate{_sfx(side)}", (0.24, 0.10, 0.22), "core", loc=(0.20 * side, -0.24, 1.08), bevel=0.012)
        kit.box(f"JoHipGold{_sfx(side)}", (0.27, 0.05, 0.25), "gold", loc=(0.20 * side, -0.205, 1.08))
    kit.box("JoBelt", (0.72, 0.50, 0.07), "gold_dark", loc=(0, 0.02, 1.24))
    kit.prism_xz(
        "JoFauld", [(-0.18, 0.0), (0.18, 0.0), (0.15, -0.34), (0.0, -0.46), (-0.15, -0.34)],
        0.035, "accent", loc=(0, -0.27, 1.20),
    )
    kit.box("JoFauldHem", (0.26, 0.03, 0.04), "gold_bright", loc=(0, -0.285, 0.81))
    _octa(kit, "JoFauldSeal", 0.06, "OwnerAccent", loc=(0, -0.30, 1.04), shape=(1.0, 0.3, 1.0))

    # --- hunched torso, jade armor, shoulder hump, back furnace
    kit.frustum("JoTorso", (0.72, 0.50), (0.98, 0.62), 0.72, "porcelain", loc=(0, 0.04, 1.62), bevel=0.02)
    kit.box("JoBellyPlate", (0.36, 0.08, 0.16), "porcelain_trim", loc=(0, -0.255, 1.46), bevel=0.012)
    kit.box("JoBellyGold", (0.38, 0.03, 0.04), "gold_bright", loc=(0, -0.30, 1.55))
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"JoChestJadeBack{s}", (0.24, 0.06, 0.28), "gold", loc=(0.30 * side, -0.265, 1.86))
        kit.box(f"JoChestJade{s}", (0.20, 0.08, 0.24), "core", loc=(0.30 * side, -0.295, 1.86), bevel=0.012)
        _octa(kit, f"JoChestStudA{s}", 0.028, "gold_bright", loc=(0.36 * side, -0.338, 1.94), shape=(1, 0.4, 1))
        _octa(kit, f"JoChestStudB{s}", 0.028, "gold_bright", loc=(0.24 * side, -0.338, 1.78), shape=(1, 0.4, 1))
        kit.cyl(f"JoExhaust{s}", 6, 0.065, 0.06, 0.28, "metal_dark", loc=(0.26 * side, 0.37, 2.22))
        kit.cyl(f"JoExhaustRim{s}", 6, 0.078, 0.078, 0.04, "gold", loc=(0.26 * side, 0.37, 2.35))
    kit.box("JoHump", (1.00, 0.62, 0.34), "porcelain_trim", loc=(0, 0.10, 2.04), bevel=0.025)
    kit.box("JoSpineJade", (0.26, 0.46, 0.10), "core", loc=(0, 0.10, 2.24), bevel=0.012)
    kit.box("JoSpineGold", (0.56, 0.09, 0.06), "gold_bright", loc=(0, 0.10, 2.30))
    kit.box("JoBackFurnace", (0.46, 0.16, 0.32), "accent_dark", loc=(0, 0.43, 1.88))
    for i, gz in enumerate((1.78, 1.88, 1.98)):
        kit.box(f"JoBackGrill{i}", (0.36, 0.035, 0.04), "gold_dark", loc=(0, 0.515, gz))
    # shoulder pauldrons
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"JoPauldron{s}", (0.36, 0.60, 0.36), "core", loc=(0.70 * side, 0.02, 1.98), bevel=0.02)
        kit.box(f"JoPauldronTop{s}", (0.38, 0.62, 0.05), "gold_bright", loc=(0.70 * side, 0.02, 2.145))
        kit.box(f"JoPauldronFront{s}", (0.38, 0.05, 0.38), "gold", loc=(0.70 * side, -0.29, 1.98))
        kit.box(f"JoPauldronLacquer{s}", (0.06, 0.42, 0.20), "OwnerSecondary", loc=(0.88 * side, 0.02, 1.98))
        _octa(kit, f"JoPauldronStud{s}", 0.055, "core_bright", loc=(0.70 * side, -0.325, 1.98), shape=(1, 0.4, 1))

    # --- head: armored bull head, cockpit visor, gold horns
    kit.box("JoHead", (0.46, 0.42, 0.36), "porcelain_trim", loc=(0, -0.38, 1.92), bevel=0.02)
    kit.box("JoBrowJade", (0.48, 0.14, 0.12), "core", loc=(0, -0.56, 2.065), bevel=0.012)
    kit.box("JoVisorFrame", (0.32, 0.045, 0.17), "gold_bright", loc=(0, -0.595, 1.965))
    kit.box("JoVisorGlass", (0.26, 0.05, 0.115), "core_bright", loc=(0, -0.605, 1.965))
    kit.box("JoVisorTrim", (0.18, 0.02, 0.03), "glass", loc=(0, -0.632, 1.965))
    kit.box("JoSnout", (0.32, 0.24, 0.20), "porcelain", loc=(0, -0.66, 1.81), bevel=0.015)
    _ring(kit, "JoNoseRing", 0.075, 0.018, "gold_bright", loc=(0, -0.79, 1.80), rot=(PI / 2, 0, 0), seg=(12, 4))
    kit.box("JoJaw", (0.28, 0.20, 0.08), "accent_dark", loc=(0, -0.62, 1.70))
    for side in (1, -1):
        s = _sfx(side)
        _octa(kit, f"JoNostril{s}", 0.032, "accent_dark", loc=(0.07 * side, -0.785, 1.865), shape=(0.9, 0.5, 0.7))
        _octa(kit, f"JoEye{s}", 0.036, "EmissiveAccent", loc=(0.232 * side, -0.50, 2.00), shape=(0.5, 1.0, 0.8))
        _octa(kit, f"JoFang{s}", 0.042, "gold_bright", loc=(0.13 * side, -0.745, 1.725), shape=(0.6, 0.8, 1.3))
        # curved gilded ox-horns
        hp = [(0.22 * side, -0.42, 2.11), (0.40 * side, -0.50, 2.19), (0.55 * side, -0.56, 2.32),
              (0.54 * side, -0.62, 2.45), (0.44 * side, -0.66, 2.54)]
        hr = [0.095, 0.085, 0.066, 0.042, 0.012]
        hm = ("gold_dark", "gold_bright", "gold_bright", "gold")
        for j in range(4):
            kit.between(f"JoHorn{s}{j}", hp[j], hp[j + 1], hr[j], hr[j + 1], 6, hm[j])
        # horn-base lacquer collar (OwnerPrimary)
        kit.between(f"JoHornCollar{s}", (0.20 * side, -0.405, 2.095), (0.27 * side, -0.435, 2.125), 0.115, 0.105, 6, "OwnerPrimary")
        # shoulder heraldic banner (OwnerPrimary) on a rear pole
        kit.cyl(f"JoBannerPole{s}", 6, 0.02, 0.02, 0.66, "wood_dark", loc=(0.56 * side, 0.46, 2.26))
        _octa(kit, f"JoBannerFinial{s}", 0.04, "gold_bright", loc=(0.56 * side, 0.46, 2.62), shape=(0.7, 0.7, 1.3))
        kit.box(f"JoBannerArm{s}", (0.06, 0.20, 0.05), "gold_dark", loc=(0.56 * side, 0.36, 2.08))
        kit.prism_xz(
            f"JoBanner{s}",
            _mp([(0.0, 0.0), (0.26, 0.0), (0.26, -0.40), (0.13, -0.52), (0.0, -0.40)], side),
            0.022, "OwnerPrimary", loc=(0.56 * side, 0.445, 2.50),
        )
        kit.box(f"JoBannerTrim{s}", (0.25, 0.026, 0.03), "gold_bright", loc=(0.69 * side, 0.445, 2.15))
        _octa(kit, f"JoBannerEmblem{s}", 0.065, "OwnerAccent", loc=(0.69 * side, 0.428, 2.33), shape=(1.0, 0.3, 1.0))

    # --- chest jade hearth core (Glow)
    kit.glow.location = (0.0, -0.38, 1.70)
    g = kit.glow
    _ring(kit, "JoGlowRing", 0.18, 0.04, "gold_bright", parent=g, rot=(PI / 2, 0, 0), seg=(16, 4))
    kit.sphere("JoGlowCore", 10, 6, 0.145, "core_swirl", parent=g, loc=(0, 0.02, 0), scale=(1, 0.62, 1))
    kit.sphere("JoGlowEmber", 8, 6, 0.078, "EmissiveGlow", parent=g, loc=(0, -0.045, 0))
    for i, (gx, gz) in enumerate(((0.127, 0.127), (-0.127, 0.127), (0.127, -0.127), (-0.127, -0.127))):
        _octa(kit, f"JoGlowStud{i}", 0.038, "gold_bright", parent=g, loc=(gx, 0, gz), shape=(1, 0.6, 1))

    # --- arms & twin seismic ram-fists (Weapon / Muzzle)
    kit.weapon.location = (0.0, 0.06, 1.62)
    w = kit.weapon
    for side in (1, -1):
        s = _sfx(side)
        kit.cyl(f"JoShoulder{s}", 8, 0.15, 0.15, 0.20, "metal_dark", parent=w, loc=(0.60 * side, 0.0, 0.32), rot=(0, PI / 2, 0))
        kit.box_between(f"JoUpperArm{s}", (0.60 * side, -0.02, 0.30), (0.68 * side, -0.24, -0.12), 0.24, 0.26, "metal_dark", parent=w)
        kit.cyl(f"JoElbow{s}", 8, 0.13, 0.13, 0.28, "metal_dark", parent=w, loc=(0.68 * side, -0.24, -0.14), rot=(0, PI / 2, 0))
        _octa(kit, f"JoElbowCap{s}", 0.065, "gold_bright", parent=w, loc=(0.84 * side, -0.24, -0.14), shape=(0.5, 1, 1))
        kit.box_between(f"JoForearm{s}", (0.68 * side, -0.24, -0.16), (0.64 * side, -0.44, -0.72), 0.30, 0.34, "core", parent=w)
        kit.box(f"JoForearmGoldA{s}", (0.34, 0.38, 0.07), "gold_bright", parent=w, loc=(0.67 * side, -0.29, -0.27), rot=(-0.27, 0, 0))
        kit.box(f"JoForearmGoldB{s}", (0.35, 0.40, 0.08), "gold_bright", parent=w, loc=(0.645 * side, -0.41, -0.64), rot=(-0.27, 0, 0))
        kit.box(f"JoFist{s}", (0.42, 0.48, 0.40), "core", parent=w, loc=(0.64 * side, -0.50, -0.94), bevel=0.02)
        kit.box(f"JoKnucklePlate{s}", (0.36, 0.12, 0.32), "porcelain", parent=w, loc=(0.64 * side, -0.77, -0.92), bevel=0.012)
        kit.box(f"JoWristBand{s}", (0.46, 0.40, 0.08), "gold_bright", parent=w, loc=(0.64 * side, -0.46, -0.745))
        for k, dx in enumerate((-0.11, 0.0, 0.11)):
            _octa(kit, f"JoKnuckleHorn{s}{k}", 0.075, "gold_bright", parent=w, loc=(0.64 * side + dx, -0.835, -0.92), shape=(0.7, 1.0, 1.2))
        _rod(kit, f"JoArmPiston{s}", (0.62 * side, 0.05, 0.20), (0.62 * side, -0.14, -0.50), 0.045, "metal_bright", parent=w)
        kit.cyl(f"JoPistonSleeve{s}", 6, 0.062, 0.062, 0.06, "gold_bright", parent=w, loc=(0.62 * side, -0.04, -0.14))
    kit.muzzle.location = (-0.64, -0.84, -0.92)


# --------------------------------------------------------------------------- 7. repeater_crossbow
def build_repeater_crossbow(kit):
    # --- legs
    kit.make_legs(hip_x=0.13, hip_z=0.86)
    for side, leg in ((1, kit.leg_l), (-1, kit.leg_r)):
        s = _sfx(side)
        kit.box(f"RcThigh{s}", (0.15, 0.18, 0.34), "cloth_weave", parent=leg, loc=(0, 0, -0.19))
        kit.box(f"RcKnee{s}", (0.155, 0.10, 0.10), "porcelain_trim", parent=leg, loc=(0, -0.085, -0.375))
        _octa(kit, f"RcKneeStud{s}", 0.028, "gold_bright", parent=leg, loc=(0, -0.14, -0.375), shape=(1, 0.5, 1))
        kit.box(f"RcShin{s}", (0.14, 0.155, 0.32), "cloth_dark", parent=leg, loc=(0, 0, -0.56))
        kit.box(f"RcGreave{s}", (0.11, 0.05, 0.26), "porcelain_trim", parent=leg, loc=(0, -0.095, -0.57))
        kit.box(f"RcGreaveTrim{s}", (0.025, 0.025, 0.22), "gold", parent=leg, loc=(0, -0.125, -0.57))
        kit.box(f"RcAnkle{s}", (0.158, 0.17, 0.03), "accent", parent=leg, loc=(0, 0, -0.71))
        kit.box(f"RcBoot{s}", (0.15, 0.26, 0.10), "leather", parent=leg, loc=(0, -0.04, -0.81), bevel=0.012)
        kit.box(f"RcToe{s}", (0.145, 0.10, 0.07), "porcelain_trim", parent=leg, loc=(0, -0.145, -0.82))

    # --- gambeson torso, ceramic chest-plate, belt, tassets
    kit.box("RcPelvis", (0.34, 0.24, 0.20), "cloth_dark", loc=(0, 0, 0.94))
    kit.frustum("RcTorso", (0.38, 0.25), (0.46, 0.28), 0.46, "cloth_weave", loc=(0, -0.02, 1.22), bevel=0.015)
    for side in (1, -1):
        kit.box(f"RcTorsoSide{_sfx(side)}", (0.06, 0.21, 0.32), "cloth_dark", loc=(0.19 * side, -0.01, 1.20))
        kit.box(f"RcTasset{_sfx(side)}", (0.05, 0.20, 0.26), "OwnerSecondary", loc=(0.205 * side, 0.0, 0.80))
        kit.box(f"RcTassetHem{_sfx(side)}", (0.055, 0.21, 0.03), "gold", loc=(0.208 * side, 0.0, 0.675))
    kit.box("RcChestPlate", (0.34, 0.07, 0.26), "porcelain", loc=(0, -0.15, 1.32), bevel=0.012)
    kit.box("RcCollarPlate", (0.26, 0.06, 0.10), "porcelain_trim", loc=(0, -0.14, 1.45))
    kit.box("RcChestTrim", (0.36, 0.03, 0.025), "gold", loc=(0, -0.16, 1.19))
    kit.box("RcChestTrimTop", (0.28, 0.03, 0.025), "accent", loc=(0, -0.155, 1.435))
    _octa(kit, "RcChestSeal", 0.05, "OwnerAccent", loc=(0, -0.19, 1.34), shape=(1.0, 0.35, 1.0))
    kit.box("RcAbdomenA", (0.28, 0.05, 0.075), "porcelain_trim", loc=(0, -0.135, 1.10))
    kit.box("RcAbdomenB", (0.25, 0.05, 0.065), "porcelain_trim", loc=(0, -0.13, 1.02))
    kit.box("RcBelt", (0.42, 0.30, 0.085), "leather_dark", loc=(0, 0, 0.955))
    _octa(kit, "RcBuckle", 0.05, "gold_bright", loc=(0, -0.16, 0.955), shape=(1.0, 0.4, 1.0))
    kit.prism_xz("RcFrontFlap", [(-0.12, 0.0), (0.12, 0.0), (0.11, -0.28), (0.0, -0.36), (-0.11, -0.28)], 0.026, "cloth_dark", loc=(0, -0.15, 0.93))
    kit.box("RcFrontFlapTrim", (0.14, 0.03, 0.03), "accent", loc=(0, -0.165, 0.67))
    kit.box("RcBackFlap", (0.26, 0.03, 0.28), "cloth_dark", loc=(0, 0.145, 0.80))

    # --- shoulder scarf (OwnerPrimary), pauldrons, recoil pad
    _ring(kit, "RcScarf", 0.15, 0.05, "OwnerPrimary", loc=(0, 0.0, 1.50), scale=(1.32, 1.05, 0.72), seg=(12, 4))
    kit.box("RcScarfTailA", (0.11, 0.026, 0.38), "OwnerPrimary", loc=(0.16, 0.155, 1.26), rot=(0.15, 0, 0.15))
    kit.box("RcScarfTailB", (0.08, 0.026, 0.24), "accent", loc=(0.20, 0.18, 1.10), rot=(0.20, 0, 0.20))
    kit.box("RcPauldronL", (0.19, 0.22, 0.10), "porcelain_trim", loc=(0.30, 0.0, 1.46), bevel=0.012)
    _octa(kit, "RcPauldronStudL", 0.032, "core_bright", loc=(0.30, -0.115, 1.46), shape=(1, 0.5, 1))
    kit.box("RcRecoilPad", (0.25, 0.27, 0.15), "accent", loc=(-0.33, 0.02, 1.45), bevel=0.018)
    kit.box("RcRecoilStrap", (0.26, 0.29, 0.035), "leather_dark", loc=(-0.33, 0.02, 1.37))
    _octa(kit, "RcRecoilStudA", 0.03, "gold_bright", loc=(-0.33, -0.12, 1.48), shape=(1, 0.5, 1))
    _octa(kit, "RcRecoilStudB", 0.03, "gold_bright", loc=(-0.33, -0.12, 1.42), shape=(1, 0.5, 1))

    # --- back quiver across lower back with spare jade bolts
    kit.cyl("RcQuiver", 6, 0.055, 0.05, 0.38, "leather_dark", loc=(0.02, 0.18, 1.02), rot=(0, 1.15, 0.3))
    kit.cyl("RcQuiverRim", 6, 0.062, 0.062, 0.045, "gold_dark", loc=(0.16, 0.215, 1.09), rot=(0, 1.15, 0.3))
    kit.cyl("RcQuiverCap", 6, 0.06, 0.06, 0.04, "gold_dark", loc=(-0.12, 0.145, 0.95), rot=(0, 1.15, 0.3))
    for i, (bx, by, bz) in enumerate(((0.185, 0.19, 1.125), (0.215, 0.225, 1.10), (0.205, 0.165, 1.085))):
        _octa(kit, f"RcSpareBolt{i}", 0.035, "core_bright", loc=(bx, by, bz), shape=(0.6, 0.8, 1.5))

    # --- head, plumed brimmed helm, brass rangefinder monocle
    kit.cyl("RcNeck", 6, 0.048, 0.048, 0.10, "skin", loc=(0, -0.01, 1.55))
    kit.sphere("RcHead", 10, 8, 0.125, "skin", loc=(0, -0.02, 1.66), scale=(0.95, 1.0, 1.08))
    kit.sphere("RcHair", 8, 6, 0.115, "hair", loc=(0, 0.025, 1.70), scale=(0.95, 0.9, 0.8))
    _octa(kit, "RcNose", 0.026, "skin_shadow", loc=(0, -0.145, 1.655), shape=(0.7, 1.0, 1.0))
    kit.box("RcMouth", (0.045, 0.012, 0.01), "face_shadow", loc=(0, -0.135, 1.605))
    _octa(kit, "RcEyeR", 0.022, "eye", loc=(-0.055, -0.128, 1.685), shape=(1.0, 0.4, 0.8))
    kit.box("RcBrowL", (0.05, 0.016, 0.014), "hair", loc=(0.055, -0.128, 1.715), rot=(0, 0.12, 0))
    kit.box("RcBrowR", (0.05, 0.016, 0.014), "hair", loc=(-0.055, -0.128, 1.715), rot=(0, -0.12, 0))
    kit.box("RcCheekGuard", (0.035, 0.10, 0.11), "porcelain_trim", loc=(0.115, -0.05, 1.63), bevel=0.008)
    _octa(kit, "RcCheekStud", 0.02, "gold_bright", loc=(0.137, -0.05, 1.64), shape=(0.5, 1, 1))
    # helm
    kit.sphere("RcHelmDome", 10, 6, 0.145, "metal_dark", loc=(0, 0.0, 1.74), scale=(1.04, 1.04, 0.78))
    kit.cyl("RcHelmBrim", 10, 0.24, 0.21, 0.04, "porcelain_trim", loc=(0, 0.0, 1.70))
    kit.cyl("RcHelmBand", 8, 0.152, 0.152, 0.04, "gold_bright", loc=(0, 0.0, 1.735))
    _octa(kit, "RcHelmFinial", 0.04, "gold_bright", loc=(0, 0, 1.86), shape=(0.7, 0.7, 1.2))
    # plume (vermilion crest)
    for i, (py, pz) in enumerate(((-0.03, 1.86), (0.07, 1.885), (0.17, 1.835), (0.25, 1.745))):
        kit.sphere(f"RcPlume{i}", 6, 4, 0.075, "accent_bright", loc=(0, py, pz), scale=(0.42, 1.0, 0.85))
    # brass rangefinder monocle on left eye
    kit.cyl("RcMonocleRing", 8, 0.052, 0.052, 0.04, "gold_bright", loc=(0.055, -0.14, 1.685), rot=(PI / 2, 0, 0))
    kit.cyl("RcMonocleLens", 8, 0.036, 0.036, 0.02, "glass", loc=(0.055, -0.16, 1.685), rot=(PI / 2, 0, 0))
    kit.cyl("RcMonocleKnob", 6, 0.02, 0.02, 0.035, "gold_bright", loc=(0.115, -0.105, 1.685), rot=(0, PI / 2, 0))

    # --- arms
    kit.box_between("RcArmLUpper", (0.27, 0.0, 1.43), (0.28, -0.18, 1.27), 0.115, 0.12, "cloth_weave")
    kit.box_between("RcArmLFore", (0.28, -0.18, 1.27), (0.12, -0.40, 1.21), 0.10, 0.105, "cloth_weave")
    kit.box("RcBracerL", (0.10, 0.16, 0.10), "porcelain_trim", loc=(0.17, -0.33, 1.225), rot=(0.3, 0, 0.65))
    _octa(kit, "RcGloveL", 0.052, "leather_dark", loc=(0.10, -0.43, 1.20))
    kit.box_between("RcArmRUpper", (-0.27, 0.0, 1.43), (-0.31, -0.08, 1.22), 0.115, 0.12, "cloth_weave")
    kit.box_between("RcArmRFore", (-0.31, -0.08, 1.22), (-0.04, 0.03, 1.17), 0.10, 0.105, "cloth_weave")
    kit.box("RcBracerR", (0.095, 0.09, 0.16), "porcelain_trim", loc=(-0.16, -0.01, 1.185), rot=(0.0, 1.1, 0.3))
    _octa(kit, "RcGloveR", 0.052, "leather_dark", loc=(0.01, 0.05, 1.17))

    # --- big T-shaped horizontal repeating crossbow (Weapon / Muzzle)
    kit.weapon.location = (0.04, -0.05, 1.24)
    w = kit.weapon
    kit.box("RcStock", (0.07, 0.78, 0.085), "wood_dark", parent=w, loc=(0, -0.12, 0.0))
    kit.box("RcButt", (0.075, 0.20, 0.15), "wood", parent=w, loc=(0, 0.28, -0.045))
    kit.box("RcButtPlate", (0.08, 0.03, 0.16), "accent_dark", parent=w, loc=(0, 0.39, -0.05))
    kit.box("RcGrip", (0.065, 0.07, 0.13), "leather_dark", parent=w, loc=(0, 0.10, -0.10), rot=(-0.3, 0, 0))
    kit.box("RcReceiver", (0.115, 0.36, 0.10), "metal_dark", parent=w, loc=(0, -0.16, 0.015))
    kit.box("RcTopHousing", (0.12, 0.26, 0.075), "porcelain_trim", parent=w, loc=(0, -0.20, 0.07))
    kit.box("RcHousingTrimA", (0.125, 0.04, 0.08), "gold_bright", parent=w, loc=(0, -0.34, 0.07))
    kit.box("RcHousingTrimB", (0.125, 0.04, 0.08), "gold_bright", parent=w, loc=(0, -0.08, 0.07))
    kit.box("RcGlowRail", (0.032, 0.44, 0.016), "EmissiveGlow", parent=w, loc=(0, -0.26, 0.098))
    kit.box("RcStringRailL", (0.014, 0.60, 0.014), "gold_bright", parent=w, loc=(0.052, -0.18, 0.088))
    kit.box("RcStringRailR", (0.014, 0.60, 0.014), "gold_bright", parent=w, loc=(-0.052, -0.18, 0.088))
    kit.box("RcRiser", (0.14, 0.10, 0.11), "gold_dark", parent=w, loc=(0, -0.42, 0.04))
    limb = [(0.05, -0.40), (0.20, -0.36), (0.42, -0.44), (0.55, -0.60), (0.52, -0.66), (0.36, -0.52),
            (0.18, -0.45), (0.05, -0.50)]
    for side in (1, -1):
        s = _sfx(side)
        _prism_xy(kit, f"RcProd{s}", _mp(limb, side), 0.045, "porcelain_trim", parent=w, loc=(0, 0, 0.03))
        kit.box(f"RcProdWrap{s}", (0.09, 0.075, 0.06), "accent", parent=w, loc=(0.135 * side, -0.415, 0.03))
        kit.box(f"RcProdTip{s}", (0.05, 0.06, 0.055), "gold_bright", parent=w, loc=(0.535 * side, -0.63, 0.03))
    _rod(kit, "RcStringL", (0.53, -0.62, 0.058), (0.0, 0.02, 0.062), 0.007, "gold_bright", parent=w, verts=4)
    _rod(kit, "RcStringR", (-0.53, -0.62, 0.058), (0.0, 0.02, 0.062), 0.007, "gold_bright", parent=w, verts=4)
    # jade bolt cassette magazine on top
    kit.box("RcMagBase", (0.15, 0.30, 0.04), "gold_dark", parent=w, loc=(0, -0.10, 0.115))
    for i, by in enumerate((-0.16, -0.10, -0.04)):
        kit.box(f"RcJadeBolt{i}", (0.12, 0.032, 0.13), "core_bright", parent=w, loc=(0, by, 0.195))
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"RcMagRailLow{s}", (0.015, 0.28, 0.03), "OwnerSecondary", parent=w, loc=(0.072 * side, -0.10, 0.125))
        kit.box(f"RcMagRailHigh{s}", (0.015, 0.28, 0.03), "OwnerSecondary", parent=w, loc=(0.072 * side, -0.10, 0.255))
        kit.box(f"RcMagPost{s}", (0.018, 0.035, 0.15), "porcelain_trim", parent=w, loc=(0.076 * side, -0.10, 0.195))
    kit.box("RcMagEndFront", (0.15, 0.02, 0.15), "porcelain", parent=w, loc=(0, -0.25, 0.195))
    kit.box("RcMagEndBack", (0.15, 0.02, 0.15), "porcelain", parent=w, loc=(0, 0.05, 0.195))
    kit.box("RcMagStripe", (0.158, 0.29, 0.03), "OwnerPrimary", parent=w, loc=(0, -0.10, 0.275))
    _octa(kit, "RcMagSeal", 0.04, "gold_bright", parent=w, loc=(0, -0.10, 0.295), shape=(1.0, 1.0, 0.4))
    kit.muzzle.location = (0.0, -0.66, 0.05)


# --------------------------------------------------------------------------- 8. sky_kite
def build_sky_kite(kit):
    z0 = 0.38
    # --- streamlined needle-nose fuselage
    kit.cyl("SkNose", 8, 0.095, 0.018, 0.58, "porcelain", loc=(0, -0.79, z0), rot=(PI / 2, 0, 0))
    _octa(kit, "SkNoseTip", 0.035, "gold_bright", loc=(0, -1.10, z0), shape=(0.7, 1.6, 0.7))
    kit.sphere("SkFuselage", 10, 8, 0.20, "porcelain", loc=(0, -0.10, z0), scale=(0.82, 2.35, 0.66))
    kit.box("SkSpine", (0.10, 0.72, 0.08), "accent", loc=(0, 0.05, z0 + 0.155))
    kit.box("SkSpineGold", (0.04, 0.80, 0.03), "gold_bright", loc=(0, 0.05, z0 + 0.20))
    kit.box("SkKeel", (0.08, 0.58, 0.06), "metal_dark", loc=(0, -0.05, z0 - 0.135))
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"SkStripe{s}", (0.02, 0.58, 0.05), "OwnerSecondary", loc=(0.165 * side, 0.0, z0 + 0.02))
        kit.box(f"SkIntake{s}", (0.07, 0.34, 0.09), "porcelain_trim", loc=(0.19 * side, -0.04, z0 - 0.03), bevel=0.01)
        kit.box(f"SkIntakeMouth{s}", (0.05, 0.03, 0.06), "metal_dark", loc=(0.19 * side, -0.215, z0 - 0.03))
        _octa(kit, f"SkIntakeStud{s}", 0.03, "gold_bright", loc=(0.232 * side, 0.02, z0 - 0.02), shape=(0.5, 1.2, 0.8))
        _rod(kit, f"SkUnderStrake{s}", (0.06 * side, -0.40, z0 - 0.10), (0.06 * side, 0.28, z0 - 0.115), 0.018, "gold_dark", verts=4)
        _rod(kit, f"SkNoseWhisker{s}", (0.10 * side, -0.56, z0 + 0.01), (0.19 * side, -0.42, z0 + 0.075), 0.016, "gold_bright", verts=4)
    # open cockpit with prone pilot
    kit.box("SkCockpitRecess", (0.15, 0.28, 0.04), "metal_dark", loc=(0, -0.26, z0 + 0.145))
    kit.box("SkCockpitCoaming", (0.17, 0.05, 0.035), "gold_bright", loc=(0, -0.40, z0 + 0.155))
    kit.sphere("SkPilotHelmet", 8, 6, 0.068, "accent", loc=(0, -0.28, z0 + 0.195))
    kit.box("SkPilotTorso", (0.13, 0.22, 0.06), "porcelain_trim", loc=(0, -0.16, z0 + 0.17))
    kit.box("SkPilotSeat", (0.12, 0.05, 0.10), "metal_dark", loc=(0, -0.02, z0 + 0.19))
    kit.box("SkPilotVisor", (0.08, 0.03, 0.036), "glass", loc=(0, -0.345, z0 + 0.19))
    kit.box("SkPilotScarf", (0.05, 0.22, 0.02), "OwnerPrimary", loc=(0.075, -0.15, z0 + 0.20), rot=(0, 0, -0.12))
    kit.box("SkDashPanel", (0.10, 0.03, 0.05), "gold_dark", loc=(0, -0.40, z0 + 0.185))
    _octa(kit, "SkDashLight", 0.022, "EmissiveGlow", loc=(0, -0.418, z0 + 0.19), shape=(1.6, 0.5, 0.7))
    # rear engine + exhaust nozzle
    kit.cyl("SkEngine", 8, 0.13, 0.10, 0.26, "metal_dark", loc=(0, 0.46, z0), rot=(PI / 2, 0, 0))
    _ring(kit, "SkEngineRing", 0.125, 0.022, "gold_bright", loc=(0, 0.57, z0), rot=(PI / 2, 0, 0), seg=(12, 4))
    _ring(kit, "SkEngineRingBack", 0.105, 0.018, "gold_dark", loc=(0, 0.36, z0), rot=(PI / 2, 0, 0), seg=(12, 4))
    # twin swept tail fins (swallow-tail)
    fin = [(0.0, 0.0), (0.36, 0.0), (0.60, 0.48), (0.46, 0.52), (0.26, 0.30), (0.05, 0.12)]
    for side in (1, -1):
        s = _sfx(side)
        kit.prism_xz(f"SkTailFin{s}", fin, 0.045, "accent", loc=(0.13 * side, 0.34, z0 + 0.05), rot=(0, 0, PI / 2))
        kit.box_between(f"SkTailFinEdge{s}", (0.13 * side, 0.36, z0 + 0.09), (0.13 * side, 0.92, z0 + 0.55), 0.03, 0.07, "gold_bright")
        kit.box(f"SkTailFinBase{s}", (0.06, 0.30, 0.06), "metal_dark", loc=(0.13 * side, 0.44, z0 + 0.02))
        kit.box_between(f"SkTailFinTrail{s}", (0.13 * side, 0.70, z0 + 0.06), (0.13 * side, 0.94, z0 + 0.50), 0.03, 0.06, "gold_dark")
        _octa(kit, f"SkTailFinJade{s}", 0.045, "core_swirl", loc=(0.165 * side, 0.62, z0 + 0.28), shape=(0.35, 1.2, 1.2))
        kit.cyl(f"SkTailBoom{s}", 6, 0.035, 0.022, 0.34, "metal_dark", loc=(0.13 * side, 0.52, z0 + 0.04), rot=(PI / 2, 0, 0))
        # wavy OwnerPrimary tail streamers streaming aft
        streamer = [(0.11, 0.86), (0.15, 1.00), (0.09, 1.13), (0.18, 1.27), (0.28, 1.27), (0.19, 1.13), (0.25, 1.00), (0.21, 0.86)]
        _prism_xy(kit, f"SkTailStreamer{s}", _mp(streamer, side), 0.022, "OwnerPrimary", loc=(0, 0, z0 + 0.47))
        _octa(kit, f"SkTailJade{s}", 0.04, "core_bright", loc=(0.13 * side, 0.50, z0 + 0.20), shape=(0.7, 0.7, 1.0))
    # --- rear amber jet (Glow)
    kit.glow.location = (0.0, 0.62, z0)
    g = kit.glow
    kit.cyl("SkJetOuter", 8, 0.095, 0.02, 0.36, "EmissiveGlow", parent=g, loc=(0, 0.20, 0), rot=(-PI / 2, 0, 0))
    kit.cyl("SkJetInner", 8, 0.055, 0.012, 0.22, "EmissiveAccent", parent=g, loc=(0, 0.14, 0), rot=(-PI / 2, 0, 0))
    kit.sphere("SkJetCore", 8, 6, 0.075, "EmissiveGlow", parent=g, loc=(0, 0.03, 0))

    # --- WingL / WingR: swallow-tail crescent delta wings with struts and tip pods
    kit.make_wings(x=0.15, y=0.0, z=z0)
    wing_pts = [(0.0, -0.50), (0.30, -0.44), (0.74, -0.10), (1.16, 0.36), (1.02, 0.52), (0.78, 0.36),
                (0.50, 0.18), (0.38, 0.40), (0.0, 0.46)]
    root_pts = [(0.0, -0.48), (0.28, -0.42), (0.50, -0.16), (0.42, 0.34), (0.0, 0.44)]
    for side, wing in ((1, kit.wing_l), (-1, kit.wing_r)):
        s = _sfx(side)
        _prism_xy(kit, f"SkWingSail{s}", _mp(wing_pts, side), 0.05, "OwnerPrimary", parent=wing)
        _prism_xy(kit, f"SkWingRoot{s}", _mp(root_pts, side), 0.066, "accent", parent=wing)
        _octa(kit, f"SkWingEmblemTop{s}", 0.07, "OwnerAccent", parent=wing, loc=(0.24 * side, -0.06, 0.045), shape=(1.0, 1.0, 0.3))
        _octa(kit, f"SkWingEmblemBot{s}", 0.06, "OwnerAccent", parent=wing, loc=(0.24 * side, -0.06, -0.045), shape=(1.0, 1.0, 0.3))
        kit.box_between(f"SkWingSparA{s}", (0.02 * side, -0.48, 0.045), (0.30 * side, -0.42, 0.045), 0.045, 0.04, "gold_bright", parent=wing)
        kit.box_between(f"SkWingSparB{s}", (0.30 * side, -0.42, 0.045), (0.74 * side, -0.08, 0.045), 0.045, 0.04, "gold_bright", parent=wing)
        kit.box_between(f"SkWingSparC{s}", (0.74 * side, -0.08, 0.045), (1.14 * side, 0.37, 0.045), 0.04, 0.035, "gold_bright", parent=wing)
        kit.box_between(f"SkWingRibA{s}", (0.22 * side, 0.28, 0.042), (0.96 * side, 0.40, 0.042), 0.038, 0.03, "accent", parent=wing)
        kit.box_between(f"SkWingRibB{s}", (0.42 * side, -0.14, 0.038), (0.72 * side, 0.26, 0.038), 0.035, 0.03, "accent_dark", parent=wing)
        kit.box_between(f"SkWingRibC{s}", (0.56 * side, -0.04, 0.038), (1.02 * side, 0.38, 0.038), 0.032, 0.028, "accent_dark", parent=wing)
        kit.box_between(f"SkWingUnderSparA{s}", (0.20 * side, -0.36, -0.04), (0.72 * side, -0.04, -0.04), 0.04, 0.035, "gold_dark", parent=wing)
        kit.box_between(f"SkWingUnderSparB{s}", (0.72 * side, -0.04, -0.04), (1.12 * side, 0.36, -0.04), 0.035, 0.03, "gold_dark", parent=wing)
        _octa(kit, f"SkWingJade{s}", 0.05, "core_bright", parent=wing, loc=(0.52 * side, 0.20, 0.04), shape=(1.0, 1.0, 0.5))
        # wingtip repeater-bolt pod
        kit.cyl(f"SkPod{s}", 8, 0.062, 0.045, 0.46, "metal_dark", parent=wing, loc=(0.92 * side, 0.18, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"SkPodNose{s}", 6, 0.06, 0.015, 0.14, "porcelain", parent=wing, loc=(0.92 * side, -0.12, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"SkPodRing{s}", 8, 0.068, 0.068, 0.035, "gold_bright", parent=wing, loc=(0.92 * side, 0.02, 0.0), rot=(PI / 2, 0, 0))
        kit.cyl(f"SkPodRingB{s}", 8, 0.062, 0.062, 0.03, "gold_dark", parent=wing, loc=(0.92 * side, 0.32, 0.0), rot=(PI / 2, 0, 0))
        _octa(kit, f"SkPodJade{s}", 0.042, "core_swirl", parent=wing, loc=(0.92 * side, 0.22, 0.062), shape=(0.8, 1.6, 0.5))
        kit.box_between(f"SkPodRail{s}", (0.86 * side, -0.06, -0.075), (0.86 * side, 0.36, -0.075), 0.035, 0.03, "metal_dark", parent=wing)
        for k, dx in enumerate((-0.026, 0.026)):
            _octa(kit, f"SkPodBolt{s}{k}", 0.035, "core_bright", parent=wing, loc=(0.92 * side + dx, -0.215, 0.0), shape=(0.6, 1.8, 0.6))
        # swept lacquer winglet
        kit.box(f"SkWinglet{s}", (0.035, 0.26, 0.18), "accent", parent=wing, loc=(1.04 * side, 0.42, 0.10), rot=(0, 0.35 * side, 0))
        kit.box_between(f"SkWingletEdge{s}", (1.00 * side, 0.30, 0.16), (1.08 * side, 0.54, 0.16), 0.025, 0.05, "gold_bright", parent=wing)
        _octa(kit, f"SkWingletTip{s}", 0.032, "gold_bright", parent=wing, loc=(1.08 * side, 0.42, 0.20), shape=(0.7, 1.2, 0.8))

    # --- chin cannon (Weapon / Muzzle)
    kit.weapon.location = (0.0, -0.44, z0 - 0.095)
    w = kit.weapon
    kit.box("SkChinGunHousing", (0.11, 0.26, 0.08), "metal_dark", parent=w, loc=(0, -0.02, 0.03))
    for side in (1, -1):
        s = _sfx(side)
        kit.cyl(f"SkChinGunBarrel{s}", 8, 0.026, 0.02, 0.40, "metal_dark", parent=w, loc=(0.032 * side, -0.32, 0.02), rot=(PI / 2, 0, 0))
        kit.cyl(f"SkChinGunMuzzle{s}", 8, 0.034, 0.034, 0.045, "gold_bright", parent=w, loc=(0.032 * side, -0.48, 0.02), rot=(PI / 2, 0, 0))
    kit.box("SkChinGunClamp", (0.11, 0.06, 0.07), "gold_dark", parent=w, loc=(0, -0.20, 0.02))
    kit.muzzle.location = (0.0, -0.55, 0.02)


# --------------------------------------------------------------------------- 9. sky_lantern
def build_sky_lantern(kit):
    # --- slung porcelain-and-teak passenger gondola (bottom at z=0.11)
    kit.box("SlKeel", (0.26, 0.46, 0.10), "wood_dark", loc=(0, 0, 0.16))
    kit.frustum("SlGondolaHull", (0.34, 0.54), (0.58, 0.82), 0.30, "wood", loc=(0, 0, 0.35))
    kit.frustum("SlGunwale", (0.58, 0.82), (0.62, 0.86), 0.10, "porcelain_trim", loc=(0, 0, 0.55), bevel=0.012)
    kit.box("SlGunwaleStripeL", (0.03, 0.66, 0.06), "accent", loc=(0.305, 0.0, 0.535))
    kit.box("SlGunwaleStripeR", (0.03, 0.66, 0.06), "accent", loc=(-0.305, 0.0, 0.535))
    for side in (1, -1):
        for j, ty in enumerate((-0.34, 0.34)):
            s = _sfx(side)
            kit.box(f"SlPost{s}{j}", (0.055, 0.055, 0.42), "porcelain_trim", loc=(0.26 * side, ty, 0.81))
            _octa(kit, f"SlPostCap{s}{j}", 0.035, "gold_bright", loc=(0.26 * side, ty, 1.03), shape=(1, 1, 0.7))
        kit.box(f"SlRailLow{s}", (0.03, 0.64, 0.04), "wood_dark", loc=(0.265 * side, 0, 0.68))
        kit.box(f"SlRailHigh{s}", (0.03, 0.64, 0.04), "wood_dark", loc=(0.265 * side, 0, 0.86))
    kit.box("SlRailBackLow", (0.48, 0.03, 0.04), "wood_dark", loc=(0, 0.34, 0.68))
    kit.box("SlRailBackHigh", (0.48, 0.03, 0.04), "wood_dark", loc=(0, 0.34, 0.86))
    kit.box("SlRailFrontLow", (0.48, 0.03, 0.04), "wood_dark", loc=(0, -0.34, 0.68))
    kit.box("SlRoof", (0.62, 0.82, 0.055), "porcelain_trim", loc=(0, 0, 1.045), bevel=0.012)
    kit.box("SlGondolaEave", (0.68, 0.88, 0.035), "accent", loc=(0, 0, 1.018))
    kit.box("SlRoofPanel", (0.44, 0.62, 0.026), "OwnerSecondary", loc=(0, 0, 1.085))
    _octa(kit, "SlRoofSeal", 0.065, "OwnerAccent", loc=(0, -0.22, 1.10), shape=(1.0, 1.0, 0.3))
    kit.box("SlFloor", (0.42, 0.62, 0.04), "wood_light", loc=(0, 0, 0.585))
    # pilot in white porcelain flight cap + amber goggles
    kit.box("SlPilotTorso", (0.17, 0.13, 0.24), "porcelain_trim", loc=(0, -0.19, 0.73))
    kit.box("SlPilotScarf", (0.19, 0.15, 0.05), "accent", loc=(0, -0.19, 0.83))
    kit.sphere("SlPilotHead", 8, 6, 0.065, "skin", loc=(0, -0.20, 0.885))
    kit.sphere("SlPilotCap", 8, 6, 0.072, "porcelain", loc=(0, -0.195, 0.925), scale=(1.04, 1.04, 0.86))
    kit.box("SlPilotGoggleFrame", (0.112, 0.018, 0.046), "gold_bright", loc=(0, -0.256, 0.89))
    kit.box("SlPilotGoggles", (0.10, 0.025, 0.032), "glass", loc=(0, -0.268, 0.89))
    kit.box("SlPilotEarL", (0.02, 0.05, 0.08), "porcelain", loc=(0.072, -0.20, 0.868))
    kit.box("SlPilotEarR", (0.02, 0.05, 0.08), "porcelain", loc=(-0.072, -0.20, 0.868))
    # two seated passengers visible through the slats
    for side in (1, -1):
        s = _sfx(side)
        kit.box(f"SlBench{s}", (0.20, 0.12, 0.06), "wood_light", loc=(0.09 * side, 0.16, 0.63))
        kit.box(f"SlPassengerTorso{s}", (0.15, 0.12, 0.20), "cloth", loc=(0.11 * side, 0.14, 0.71))
        kit.sphere(f"SlPassengerHead{s}", 6, 4, 0.055, "skin", loc=(0.11 * side, 0.14, 0.855))
        kit.sphere(f"SlPassengerHair{s}", 6, 4, 0.058, "hair", loc=(0.11 * side, 0.15, 0.88), scale=(1, 1, 0.65))
    # --- suspension rods
    for side in (1, -1):
        for j, ty in enumerate((-0.30, 0.30)):
            _rod(kit, f"SlSuspension{_sfx(side)}{j}", (0.25 * side, ty, 1.05), (0.36 * side, ty * 1.15, 1.38), 0.018, "gold_dark", verts=6)

    # --- ventral lotus emitter (Weapon / Muzzle)
    kit.weapon.location = (0.0, 0.0, 1.28)
    w = kit.weapon
    kit.cyl("SlLotusStem", 8, 0.06, 0.075, 0.12, "gold_dark", parent=w, loc=(0, 0, 0.08))
    kit.cyl("SlLotusBowl", 8, 0.17, 0.075, 0.10, "gold_bright", parent=w, loc=(0, 0, -0.02))
    for k in range(8):
        ang = k * PI / 4 + PI / 8
        _octa(kit, f"SlLotusPetal{k}", 0.055, "gold_bright", parent=w,
              loc=(0.19 * math.cos(ang), 0.19 * math.sin(ang), -0.06), rot=(0, 0, ang), shape=(0.55, 1.0, 1.35))
    kit.sphere("SlLotusGlow", 8, 6, 0.075, "EmissiveGlow", parent=w, loc=(0, 0, -0.085))
    kit.sphere("SlLotusCore", 6, 4, 0.045, "EmissiveAccent", parent=w, loc=(0, 0, -0.115))
    kit.muzzle.location = (0.0, 0.0, -0.17)

    # --- tall glowing octagonal lantern balloon on ribbed frame
    kit.cyl("SlLanternSkirt", 8, 0.28, 0.50, 0.14, "porcelain_trim", loc=(0, 0, 1.35))
    kit.cyl("SlBandBottom", 8, 0.56, 0.56, 0.05, "accent", loc=(0, 0, 1.435))
    kit.cyl("SlBandMiddle", 8, 0.575, 0.575, 0.045, "gold_bright", loc=(0, 0, 1.84))
    kit.cyl("SlBandTop", 8, 0.56, 0.56, 0.05, "accent", loc=(0, 0, 2.235))
    for k in range(8):
        ang = k * PI / 4
        kit.cyl(f"SlRib{k}", 6, 0.028, 0.028, 0.86, "porcelain_trim", loc=(0.545 * math.cos(ang), 0.545 * math.sin(ang), 1.84))
        _octa(kit, f"SlRibKnob{k}", 0.035, "gold_bright", loc=(0.575 * math.cos(ang), 0.575 * math.sin(ang), 2.235), shape=(1, 1, 0.8))
    # lantern core drum (Glow)
    kit.glow.location = (0.0, 0.0, 1.84)
    kit.cyl("SlGlowDrum", 8, 0.47, 0.47, 0.76, "EmissiveGlow", parent=kit.glow)
    kit.cyl("SlGlowBandLow", 8, 0.50, 0.50, 0.035, "EmissiveAccent", parent=kit.glow, loc=(0, 0, -0.28))
    kit.cyl("SlGlowBandHigh", 8, 0.50, 0.50, 0.035, "EmissiveAccent", parent=kit.glow, loc=(0, 0, 0.28))
    # jade medallions on the middle band (cardinal faces)
    for k, (mx, my, rz) in enumerate(((0, -0.598, 0), (0, 0.598, 0), (0.598, 0, PI / 2), (-0.598, 0, PI / 2))):
        _octa(kit, f"SlMedallionGold{k}", 0.085, "gold", loc=(mx, my, 1.84), rot=(0, 0, rz), shape=(1.0, 0.25, 1.0))
        _octa(kit, f"SlMedallionJade{k}", 0.06, "core_bright", loc=(mx * 1.03, my * 1.03, 1.84), rot=(0, 0, rz), shape=(1.0, 0.25, 1.0))
    # pagoda roof + Spin hearth turbine finial
    kit.cyl("SlRoofEave", 8, 0.62, 0.40, 0.10, "porcelain_trim", loc=(0, 0, 2.27))
    kit.cyl("SlRoofBand", 8, 0.43, 0.43, 0.03, "gold_bright", loc=(0, 0, 2.335))
    kit.cyl("SlRoofTier", 8, 0.42, 0.16, 0.18, "accent", loc=(0, 0, 2.40))
    kit.cyl("SlFinialMast", 6, 0.035, 0.035, 0.14, "gold_bright", loc=(0, 0, 2.535))
    kit.make_spin(location=(0.0, 0.0, 2.61))
    sp = kit.spin
    _ring(kit, "SlTurbineRing", 0.13, 0.02, "gold_bright", parent=sp, loc=(0, 0, 0.02), seg=(12, 4))
    for k in range(4):
        kit.box(f"SlTurbineBlade{k}", (0.27, 0.042, 0.018), "gold_dark", parent=sp, loc=(0, 0, 0.02), rot=(0, 0, k * PI / 4))
    _octa(kit, "SlTurbineHub", 0.045, "gold_bright", parent=sp, loc=(0, 0, 0.035), shape=(1, 1, 0.9))

    # --- upper lantern rib banners (OwnerPrimary) + OwnerAccent emblems
    for k in range(4):
        ang = math.radians(k * 90.0 - 67.5)
        bx, by = 0.565 * math.cos(ang), 0.565 * math.sin(ang)
        rz = ang + PI / 2
        kit.prism_xz(
            f"SlRibBanner{k}",
            [(-0.065, 0.0), (0.065, 0.0), (0.065, -0.22), (0.0, -0.30), (-0.065, -0.22)],
            0.02, "OwnerPrimary", loc=(bx, by, 2.24), rot=(0, 0, rz),
        )
        kit.box(f"SlRibBannerTrim{k}", (0.11, 0.026, 0.026), "gold_bright", loc=(bx * 1.03, by * 1.03, 2.0), rot=(0, 0, rz))
        ex, ey = 0.592 * math.cos(ang), 0.592 * math.sin(ang)
        _octa(kit, f"SlRibBannerEmblem{k}", 0.05, "OwnerAccent", loc=(ex, ey, 2.12), rot=(0, 0, rz), shape=(1.0, 0.3, 1.0))
    # lower valance pennants (accent lacquer)
    for k in range(4):
        ang = math.radians(k * 90.0 - 45.0)
        vx, vy = 0.51 * math.cos(ang), 0.51 * math.sin(ang)
        rz = ang + PI / 2
        kit.prism_xz(
            f"SlValance{k}",
            [(-0.075, 0.0), (0.075, 0.0), (0.075, -0.10), (0.0, -0.20), (-0.075, -0.10)],
            0.02, "accent_dark", loc=(vx, vy, 1.405), rot=(0, 0, rz),
        )
        kit.box(f"SlValanceBand{k}", (0.12, 0.026, 0.025), "gold_dark", loc=(vx * 1.01, vy * 1.01, 1.39), rot=(0, 0, rz))

    # --- trailing silk ribbons from the lantern rear
    rib = [(0.0, 0.0), (0.05, 0.30), (0.0, 0.58), (0.07, 0.88), (0.15, 0.88), (0.08, 0.58), (0.13, 0.30), (0.08, 0.0)]
    _prism_xy(kit, "SlRearRibbonL", rib, 0.02, "OwnerPrimary", loc=(0.17, 0.48, 1.62))
    _prism_xy(kit, "SlRearRibbonR", _mp(rib, -1), 0.02, "OwnerPrimary", loc=(-0.17, 0.48, 1.62))
    rib2 = [(0.0, 0.0), (0.04, 0.24), (0.0, 0.46), (0.06, 0.68), (0.12, 0.68), (0.07, 0.46), (0.10, 0.24), (0.06, 0.0)]
    _prism_xy(kit, "SlRearRibbonAccentL", rib2, 0.02, "accent", loc=(0.06, 0.52, 1.42))
    _prism_xy(kit, "SlRearRibbonAccentR", _mp(rib2, -1), 0.02, "accent", loc=(-0.06, 0.52, 1.42))

    # --- WingL / WingR: side stabilizer sponsors, lacquer fin frames, ribbons
    kit.make_wings(x=0.52, y=0.0, z=1.50)
    fin = [(0.16, 0.02), (0.50, 0.06), (0.74, 0.34), (0.64, 0.42), (0.38, 0.22), (0.14, 0.18)]
    fin_inner = [(0.20, 0.08), (0.46, 0.11), (0.64, 0.30), (0.58, 0.34), (0.38, 0.17), (0.18, 0.14)]
    wing_rib = [(0.52, 0.20), (0.58, 0.48), (0.52, 0.78), (0.60, 1.08), (0.68, 1.08), (0.60, 0.78), (0.66, 0.48), (0.60, 0.20)]
    for side, wing in ((1, kit.wing_l), (-1, kit.wing_r)):
        s = _sfx(side)
        kit.box_between(f"SlWingArm{s}", (0.0, 0.0, 0.0), (0.30 * side, 0.03, -0.02), 0.075, 0.085, "gold_dark", parent=wing)
        _octa(kit, f"SlWingJoint{s}", 0.075, "core_swirl", parent=wing, loc=(0.03 * side, 0.0, 0.0), shape=(0.8, 1, 1))
        kit.box(f"SlWingSponson{s}", (0.10, 0.28, 0.10), "wood_dark", parent=wing, loc=(0.28 * side, 0.02, -0.11))
        _octa(kit, f"SlWingSponsonCap{s}", 0.045, "gold_bright", parent=wing, loc=(0.28 * side, -0.13, -0.11), shape=(1, 0.6, 1))
        kit.prism_xz(f"SlWingFin{s}", _mp(fin, side), 0.04, "porcelain_trim", parent=wing, loc=(0, 0.03, 0.0))
        kit.prism_xz(f"SlWingFinAccent{s}", _mp(fin_inner, side), 0.052, "accent", parent=wing, loc=(0, 0.03, 0.0))
        kit.box_between(f"SlWingFinEdge{s}", (0.18 * side, 0.03, 0.05), (0.73 * side, 0.03, 0.36), 0.035, 0.045, "gold_bright", parent=wing)
        _prism_xy(kit, f"SlWingRibbon{s}", _mp(wing_rib, side), 0.02, "OwnerPrimary", parent=wing, loc=(0, 0.03, 0.22))


BUILDERS = {
    "augur": build_augur,
    "censor": build_censor,
    "dragon_cannon": build_dragon_cannon,
    "dragon_junk": build_dragon_junk,
    "firecart": build_firecart,
    "jade_ox": build_jade_ox,
    "repeater_crossbow": build_repeater_crossbow,
    "sky_kite": build_sky_kite,
    "sky_lantern": build_sky_lantern,
}


def build(kit, slug: str):
    fn = BUILDERS.get(slug)
    if fn is None:
        raise NotImplementedError(f"No earthans builder registered for '{slug}'")
    fn(kit)
