"""Builders for Blender-authored rorgh units (called by tools/unit_models.py)."""
from __future__ import annotations

import math

BUILDERS = {}

# ---------------------------------------------------------------------------
# Shared helpers
# ---------------------------------------------------------------------------


def _euler_point(p, rx=0.0, ry=0.0, rz=0.0):
    """Transform a point by a Blender XYZ euler (Rx, then Ry, then Rz)."""
    x, y, z = p
    cx, sx = math.cos(rx), math.sin(rx)
    y, z = y * cx - z * sx, y * sx + z * cx
    cy, sy = math.cos(ry), math.sin(ry)
    x, z = x * cy + z * sy, -x * sy + z * cy
    cz, sz = math.cos(rz), math.sin(rz)
    x, y = x * cz - y * sz, x * sz + y * cz
    return (x, y, z)


def _tilted_ring_pose(r, a, tilt, z=0.0, tangent=True):
    """Loc + XYZ euler for a box lying in an X-tilted ring at angle a (XY plane before tilt)."""
    p = _euler_point((r * math.cos(a), r * math.sin(a), 0.0), rx=tilt)
    st, ct = math.sin(tilt), math.cos(tilt)
    phi = a + (math.pi * 0.5 if tangent else 0.0)
    cp, sp = math.cos(phi), math.sin(phi)
    sb = -st * sp
    cb = math.sqrt(max(0.0, 1.0 - sb * sb))
    rx = math.atan2(st * cp, ct)
    ry = math.atan2(sb, cb)
    rz = math.atan2(ct * sp, cp)
    return (p[0], p[1], p[2] + z), (rx, ry, rz)


def _lancet_pts(w, h, shoulder=0.66):
    """Simple gothic lancet outline (x, z) anchored at bottom z=0."""
    hw = w * 0.5
    return [(-hw, 0.0), (-hw, h * shoulder), (0.0, h), (hw, h * shoulder), (hw, 0.0)]


def _arch_pts(w, h, shoulder=0.60):
    """Rounded gothic pointed arch outline (x, z) anchored at bottom z=0."""
    hw = w * 0.5
    return [
        (-hw, 0.0), (-hw, h * shoulder), (-hw * 0.72, h * 0.80),
        (-hw * 0.30, h * 0.95), (0.0, h), (hw * 0.30, h * 0.95),
        (hw * 0.72, h * 0.80), (hw, h * shoulder), (hw, 0.0),
    ]


def _window(kit, name, w, h, parent, loc, rot=(0, 0, 0), depth=0.04,
            frame_mat="BodyPBR", frame_cell="gold", glass_mat="BodyPBR",
            glass_cell="glass", frame_scale=1.25, shoulder=0.66):
    """Lancet window: gold/ceramic frame plus slightly protruding glass pane."""
    fc = frame_cell if frame_mat == "BodyPBR" else None
    gc = glass_cell if glass_mat == "BodyPBR" else None
    kit.prism_xz(name + "Frame", _lancet_pts(w * frame_scale, h * frame_scale, shoulder),
                 depth, frame_mat, cell=fc, parent=parent, loc=loc, rot=rot)
    gz = loc[2] + h * (frame_scale - 0.78) * 0.5
    kit.prism_xz(name + "Glass", _lancet_pts(w * 0.72, h * 0.78, shoulder),
                 depth + 0.012, glass_mat, cell=gc, parent=parent,
                 loc=(loc[0], loc[1], gz), rot=rot)


def _ring(kit, name, radius, tube, mat, parent, loc=(0, 0, 0), rot=(0, 0, 0),
          cell=None, scale=(1, 1, 1), seg=16, minor=4):
    return kit.torus(name, radius, tube, seg, minor, mat, cell=cell, parent=parent,
                     loc=loc, rot=rot, scale=scale)


def _sunburst(kit, prefix, count, r0, r1, w, t, mat, cell, parent,
              center=(0, 0, 0), y=0.0, offset=0.0, alternate=None, cell2=None):
    """Radiating spokes in the XZ plane around center."""
    for i in range(count):
        a = offset + 2.0 * math.pi * i / count
        rr = r0 if (alternate is None or i % 2 == 0) else alternate
        mid = (rr + r1) * 0.5
        length = r1 - rr
        x = center[0] + math.sin(a) * mid
        z = center[2] + math.cos(a) * mid
        c = cell if (cell2 is None or i % 2 == 0) else cell2
        kit.box(f"{prefix}{i}", (w, t, length), mat, cell=c, parent=parent,
                loc=(x, center[1] + y, z), rot=(0, a, 0))


def _thurible(kit, name, parent, loc, scale=1.0, core_mat="EmissiveGlow"):
    """Small golden censer orb with a glowing pearl core."""
    x, y, z = loc
    kit.ico(name + "Core", 1, 0.075 * scale, core_mat, parent=parent, loc=(x, y, z))
    kit.cyl(name + "Cap", 6, 0.086 * scale, 0.032 * scale, 0.065 * scale, "BodyPBR",
            cell="gold", parent=parent, loc=(x, y, z + 0.088 * scale))
    kit.cyl(name + "Base", 6, 0.032 * scale, 0.080 * scale, 0.055 * scale, "BodyPBR",
            cell="gold", parent=parent, loc=(x, y, z - 0.086 * scale))
    kit.octa(name + "Finial", 0.028 * scale, "BodyPBR", cell="gold_bright",
             parent=parent, loc=(x, y, z + 0.136 * scale))
    kit.octa(name + "Drop", 0.024 * scale, "BodyPBR", cell="gold_bright",
             parent=parent, loc=(x, y, z - 0.126 * scale))


def _chain(kit, name, p0, p1, parent, mat="BodyPBR", cell="gold", r=0.014, verts=5):
    return kit.between(name, p0, p1, r, r, verts, mat, cell=cell, parent=parent, cap=False)


def _censer_pennant(kit, name, parent, loc, rot=(0, 0, 0), w=0.22, h=0.30,
                    mat="OwnerPrimary", cell=None, depth=0.035):
    pts = [(-w * 0.5, h * 0.45), (w * 0.5, h * 0.45), (w * 0.40, -h * 0.25),
           (0.0, -h * 0.55), (-w * 0.40, -h * 0.25)]
    return kit.prism_xz(name, pts, depth, mat, cell=cell, parent=parent, loc=loc, rot=rot)


# ---------------------------------------------------------------------------
# rorgh.pilgrim - Worker (hovering-ankled ceramic acolyte-automaton)
# ---------------------------------------------------------------------------


def build_pilgrim(kit):
    B = kit.body

    # Hovering ceramic ankle pods (required LegL / LegR hooks).
    leg_l, leg_r = kit.make_legs(hip_x=0.11, hip_z=0.40)
    for leg, tag in ((leg_l, "L"), (leg_r, "R")):
        kit.cyl(f"AnklePod{tag}", 6, 0.060, 0.024, 0.15, "BodyPBR", cell="porcelain",
                parent=leg, loc=(0, -0.01, -0.24))
        kit.octa(f"AnkleTip{tag}", 0.045, "BodyPBR", cell="gold_bright", parent=leg,
                 loc=(0, -0.01, -0.325), shape_scale=(0.85, 0.85, 0.7))

    # Flared plum robe skirt.
    kit.cyl("RobeSkirt", 12, 0.36, 0.20, 0.82, "BodyPBR", cell="cloth",
            parent=B, loc=(0, 0, 0.66), smooth=True)
    _ring(kit, "HemBand", 0.35, 0.022, "BodyPBR", B, loc=(0, 0, 0.27),
          cell="gold_bright", seg=16)
    kit.cyl("HemInner", 12, 0.33, 0.33, 0.025, "BodyPBR", cell="cloth_dark",
            parent=B, loc=(0, 0, 0.27), cap=True)

    # White porcelain over-skirt panels around sides/back.
    panel_pts = [(-0.095, 0.40), (0.095, 0.40), (0.13, 0.10), (0.0, -0.42), (-0.13, 0.10)]
    for i, deg in enumerate((-55.0, 55.0, -125.0, 125.0, 180.0)):
        a = math.radians(deg)
        r = 0.295
        kit.prism_xz(f"SkirtPanel{i}", panel_pts, 0.04, "BodyPBR", cell="porcelain",
                     parent=B, loc=(r * math.sin(a), -r * math.cos(a), 0.74),
                     rot=(-0.215, 0, a))
        # small gold tip bead
        tx = (r + 0.19) * math.sin(a)
        ty = -(r + 0.19) * math.cos(a)
        kit.octa(f"SkirtTip{i}", 0.035, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(tx, ty, 0.34), shape_scale=(0.8, 0.4, 1.1))

    # Team-primary front stole with team-secondary trim.
    kit.prism_xz("Stole", [(-0.09, 0.42), (0.09, 0.42), (0.115, 0.06), (0.0, -0.46),
                           (-0.115, 0.06)], 0.038, "OwnerPrimary", parent=B,
                 loc=(0, -0.305, 0.74), rot=(-0.215, 0, 0))
    kit.box("StoleTrimA", (0.185, 0.03, 0.045), "OwnerSecondary", parent=B,
            loc=(0, -0.298, 0.94), rot=(-0.215, 0, 0))
    kit.box("StoleTrimB", (0.170, 0.03, 0.040), "OwnerSecondary", parent=B,
            loc=(0, -0.325, 0.66), rot=(-0.215, 0, 0))
    kit.box("StoleChord", (0.022, 0.028, 0.62), "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.348, 0.71), rot=(-0.215, 0, 0))

    # Bodice and shoulder mantle.
    kit.cyl("Bodice", 10, 0.21, 0.185, 0.38, "BodyPBR", cell="porcelain",
            parent=B, loc=(0, 0, 1.25), smooth=True)
    kit.cyl("Mantle", 10, 0.30, 0.16, 0.20, "BodyPBR", cell="porcelain",
            parent=B, loc=(0, 0, 1.39), smooth=True)
    _ring(kit, "Scarf", 0.185, 0.055, "BodyPBR", B, loc=(0, 0, 1.44),
          cell="cloth_dark", seg=12)
    _ring(kit, "CollarGold", 0.135, 0.022, "BodyPBR", B, loc=(0, 0, 1.48),
          cell="gold", seg=12)
    kit.octa("ChestSealBase", 0.075, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, -0.195, 1.27), shape_scale=(1.0, 0.35, 1.25))
    kit.octa("ChestSeal", 0.048, "OwnerAccent", parent=B,
             loc=(0, -0.222, 1.27), shape_scale=(1.0, 0.35, 1.2))

    # Sleeve arms reaching forward to present the censer bowl.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.between(f"UpperSleeve{tag}", (s * 0.20, 0.0, 1.34), (s * 0.23, -0.16, 1.20),
                    0.068, 0.058, 6, "BodyPBR", cell="porcelain", parent=B)
        kit.between(f"ForeSleeve{tag}", (s * 0.23, -0.16, 1.20), (s * 0.12, -0.31, 1.12),
                    0.058, 0.046, 6, "BodyPBR", cell="porcelain", parent=B)
        kit.cyl(f"Cuff{tag}", 6, 0.060, 0.052, 0.045, "BodyPBR", cell="gold",
                parent=B, loc=(s * 0.145, -0.275, 1.15), rot=(1.15, 0, s * 0.5))
        kit.ico(f"Hand{tag}", 1, 0.048, "BodyPBR", cell="porcelain", parent=B,
                loc=(s * 0.095, -0.335, 1.11))

    # Offering bowl under the gathering censer ring (Weapon + Muzzle).
    kit.weapon.location = (0, -0.34, 1.09)
    kit.cyl("OfferingBowl", 8, 0.070, 0.125, 0.10, "BodyPBR", cell="gold",
            parent=kit.weapon, loc=(0, 0, 0.0))
    kit.cyl("OfferingBowlInner", 8, 0.105, 0.108, 0.022, "BodyPBR", cell="metal_dark",
            parent=kit.weapon, loc=(0, 0, 0.052))
    kit.octa("OfferingStem", 0.040, "BodyPBR", cell="gold_bright", parent=kit.weapon,
             loc=(0, 0, -0.070), shape_scale=(0.8, 0.8, 1.1))
    kit.muzzle.location = (0, -0.05, 0.26)

    # Gathering censer-ring (Spin) with orbiting filigree beads.
    sp = kit.make_spin((0, -0.34, 1.32))
    _ring(kit, "GatherRing", 0.17, 0.018, "BodyPBR", sp, loc=(0, 0, 0),
          cell="gold_bright", seg=16)
    _ring(kit, "GatherRingInner", 0.115, 0.012, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0.40, 0, 0), cell="gold", seg=12)
    for i in range(4):
        a = i * math.pi * 0.5
        bead_pts = ((0.17 * math.cos(a), 0.17 * math.sin(a), 0.012),
                    (0.115 * math.cos(a + 0.7), 0.115 * math.sin(a + 0.7), -0.030))
        for j, (bx, by, bz) in enumerate(bead_pts):
            mat = "OwnerAccent" if j == 0 else "BodyPBR"
            cell = None if j == 0 else "gold"
            kit.octa(f"GatherBead{i}{j}", 0.030, mat, cell=cell, parent=sp,
                     loc=(bx, by, bz), shape_scale=(1.0, 1.0, 1.25))

    # Pulsing censer core + motes (Glow).
    kit.glow.location = (0, -0.34, 1.32)
    kit.ico("CenserOrb", 1, 0.065, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.octa("CenserMoteA", 0.028, "EmissiveGlow", parent=kit.glow, loc=(0.11, 0.0, 0.06))
    kit.octa("CenserMoteB", 0.024, "EmissiveGlow", parent=kit.glow, loc=(-0.10, 0.02, -0.05))

    # Hooded porcelain cowl.
    kit.sphere("HoodDome", 12, 6, 0.21, "BodyPBR", cell="porcelain", parent=B,
               loc=(0, 0.035, 1.63), scale=(0.95, 1.0, 1.15), smooth=True)
    kit.prism_xz("HoodPeak", [(-0.14, 1.72), (-0.15, 1.84), (-0.09, 1.94), (0.0, 2.01),
                              (0.09, 1.94), (0.15, 1.84), (0.14, 1.72), (0.0, 1.66)],
                 0.26, "BodyPBR", cell="porcelain", parent=B, loc=(0, 0.04, 0))
    kit.box("HoodCrest", (0.03, 0.035, 0.30), "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.118, 1.88), rot=(0.32, 0, 0.78))
    kit.box("HoodCrestGold", (0.085, 0.03, 0.03), "OwnerSecondary", parent=B,
            loc=(0, -0.145, 1.84))

    # Gold lancet face bezel + obsidian oval faceplate + choir-eye.
    kit.prism_xz("FaceBezel", _lancet_pts(0.30, 0.36, 0.66), 0.05, "BodyPBR",
                 cell="gold", parent=B, loc=(0, -0.125, 1.48))
    kit.prism_xz("FaceGlassBack", _lancet_pts(0.24, 0.30, 0.66), 0.055, "BodyPBR",
                 cell="metal_dark", parent=B, loc=(0, -0.130, 1.50))
    kit.sphere("Faceplate", 10, 5, 0.105, "BodyPBR", cell="metal_dark", parent=B,
               loc=(0, -0.165, 1.65), scale=(0.82, 0.45, 1.22), smooth=True)
    _ring(kit, "EyeIris", 0.052, 0.011, "OwnerPrimary", B, loc=(0, -0.208, 1.675),
          rot=(math.pi / 2, 0, 0), seg=12)
    kit.ico("ChoirEye", 1, 0.038, "EmissiveGlow", parent=B, loc=(0, -0.218, 1.675))

    # Hood lappets framing the face.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"HoodLappet{tag}", (0.055, 0.10, 0.28), "BodyPBR", cell="porcelain_trim",
                parent=B, loc=(s * 0.175, -0.045, 1.48), rot=(0, s * 0.14, 0), bevel=0.012)
        kit.octa(f"LappetStud{tag}", 0.025, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.19, -0.10, 1.52), shape_scale=(0.7, 0.5, 1.1))

    # Thin double halo behind the cowl.
    _ring(kit, "HaloOuter", 0.30, 0.016, "BodyPBR", B, loc=(0, 0.17, 1.72),
          rot=(math.pi / 2, 0.08, 0), cell="gold_bright", seg=16)
    _ring(kit, "HaloInner", 0.22, 0.012, "BodyPBR", B, loc=(0, 0.155, 1.72),
          rot=(math.pi / 2, 0.08, 0), cell="gold", seg=12)

    # Plum back veil.
    _censer_pennant(kit, "BackVeil", B, (0, 0.195, 1.18), w=0.50, h=0.62,
                    mat="BodyPBR", cell="cloth_dark", depth=0.045)
    kit.octa("VeilSeal", 0.045, "OwnerAccent", parent=B, loc=(0, 0.225, 1.06),
             shape_scale=(1.0, 0.35, 1.2))


# ---------------------------------------------------------------------------
# rorgh.willbearer - Melee Shield-Bearer (paladin-shell)
# ---------------------------------------------------------------------------


def build_willbearer(kit):
    B = kit.body

    # Articulated legs (grounded at z=0).
    leg_l, leg_r = kit.make_legs(hip_x=0.155, hip_z=0.88)
    for leg, s, tag in ((leg_l, 1.0, "L"), (leg_r, -1.0, "R")):
        kit.box(f"Cuisse{tag}", (0.165, 0.185, 0.32), "BodyPBR", cell="porcelain",
                parent=leg, loc=(0, 0, -0.17), bevel=0.02)
        kit.box(f"KneePlate{tag}", (0.15, 0.12, 0.14), "BodyPBR", cell="porcelain_trim",
                parent=leg, loc=(0, -0.05, -0.365), bevel=0.015)
        kit.octa(f"KneeCop{tag}", 0.085, "BodyPBR", cell="gold_bright", parent=leg,
                 loc=(0, -0.10, -0.365), shape_scale=(1.0, 0.55, 1.0))
        kit.box(f"Greave{tag}", (0.145, 0.155, 0.34), "BodyPBR", cell="porcelain",
                parent=leg, loc=(0, 0, -0.56), bevel=0.018)
        kit.box(f"ShinRidge{tag}", (0.034, 0.035, 0.28), "BodyPBR", cell="gold",
                parent=leg, loc=(0, -0.085, -0.56))
        kit.box(f"GreaveBand{tag}", (0.168, 0.178, 0.05), "OwnerSecondary",
                parent=leg, loc=(0, 0, -0.47))
        kit.box(f"Boot{tag}", (0.17, 0.28, 0.10), "BodyPBR", cell="porcelain_trim",
                parent=leg, loc=(0, -0.045, -0.83), bevel=0.018)
        kit.box(f"Toe{tag}", (0.155, 0.10, 0.075), "BodyPBR", cell="gold_bright",
                parent=leg, loc=(0, -0.16, -0.8425), bevel=0.012)
        kit.box(f"Sole{tag}", (0.172, 0.29, 0.028), "BodyPBR", cell="porcelain_dark",
                parent=leg, loc=(0, -0.045, -0.8655))

    # Pelvis, sash and tassets.
    kit.frustum("Pelvis", (0.42, 0.28), (0.38, 0.26), 0.22, "BodyPBR", cell="porcelain",
                parent=B, loc=(0, 0, 0.97), bevel=0.02)
    kit.cyl("WaistSash", 8, 0.235, 0.235, 0.11, "OwnerPrimary", parent=B,
            loc=(0, 0, 1.05), scale=(1.0, 0.80, 1.0))
    kit.octa("BeltBuckleBase", 0.075, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, -0.205, 1.05), shape_scale=(1.1, 0.35, 0.9))
    kit.octa("BeltBuckle", 0.045, "OwnerAccent", parent=B,
             loc=(0, -0.225, 1.05), shape_scale=(1.0, 0.30, 0.9))
    # Front tabard (team primary cloth + gold trim + accent seal).
    kit.prism_xz("Tabard", [(-0.105, 1.02), (0.105, 1.02), (0.095, 0.52), (0.0, 0.40),
                            (-0.095, 0.52)], 0.035, "OwnerPrimary", parent=B,
                 loc=(0, -0.172, 0))
    kit.box("TabardEdgeL", (0.022, 0.03, 0.50), "BodyPBR", cell="gold", parent=B,
            loc=(0.088, -0.192, 0.74))
    kit.box("TabardEdgeR", (0.022, 0.03, 0.50), "BodyPBR", cell="gold", parent=B,
            loc=(-0.088, -0.192, 0.74))
    kit.octa("TabardSealBase", 0.072, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, -0.198, 0.72), shape_scale=(1.0, 0.3, 1.2))
    kit.octa("TabardSeal", 0.050, "OwnerAccent", parent=B,
             loc=(0, -0.214, 0.72), shape_scale=(1.0, 0.3, 1.2))
    kit.prism_xz("BackTabard", [(-0.13, 0.98), (0.13, 0.98), (0.10, 0.54), (0.0, 0.44),
                                (-0.10, 0.54)], 0.035, "BodyPBR", cell="cloth_dark",
                 parent=B, loc=(0, 0.17, 0))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"Tasset{tag}", (0.105, 0.25, 0.36), "BodyPBR", cell="porcelain_trim",
                parent=B, loc=(s * 0.255, 0.0, 0.89), rot=(0, -s * 0.16, 0), bevel=0.016)
        kit.box(f"TassetGold{tag}", (0.11, 0.26, 0.045), "BodyPBR", cell="gold", parent=B,
                loc=(s * 0.282, 0.0, 0.72), rot=(0, -s * 0.16, 0))
        kit.box(f"HipCloth{tag}", (0.04, 0.30, 0.38), "OwnerPrimary", parent=B,
                loc=(s * 0.185, 0.0, 0.79), rot=(0, -s * 0.10, 0))

    # Cuirass, chest plate, glazed medallion and gold spine.
    kit.frustum("Cuirass", (0.42, 0.28), (0.52, 0.33), 0.48, "BodyPBR", cell="porcelain",
                parent=B, loc=(0, 0, 1.32), bevel=0.024)
    kit.box("ChestPlate", (0.36, 0.06, 0.28), "BodyPBR", cell="porcelain_trim",
            parent=B, loc=(0, -0.165, 1.37), bevel=0.015)
    kit.box("ChestVGoldL", (0.028, 0.028, 0.23), "BodyPBR", cell="gold", parent=B,
            loc=(0.075, -0.202, 1.38), rot=(0, -0.34, 0))
    kit.box("ChestVGoldR", (0.028, 0.028, 0.23), "BodyPBR", cell="gold", parent=B,
            loc=(-0.075, -0.202, 1.38), rot=(0, 0.34, 0))
    _ring(kit, "ChestMedallionRim", 0.080, 0.020, "BodyPBR", B, loc=(0, -0.205, 1.34),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=12)
    kit.cyl("ChestMedallionPlate", 8, 0.060, 0.060, 0.03, "OwnerAccent", parent=B,
            loc=(0, -0.220, 1.34), rot=(math.pi / 2, 0, 0))
    kit.glow.location = (0, -0.242, 1.34)
    kit.ico("ChestCore", 1, 0.046, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.octa("ChestCoreSpark", 0.022, "EmissiveGlow", parent=kit.glow, loc=(0, -0.03, 0),
             shape_scale=(0.7, 1.3, 0.7))

    # Back spine connector (gold lattice).
    kit.box("BackSpine", (0.075, 0.055, 0.46), "BodyPBR", cell="gold_dark", parent=B,
            loc=(0, 0.185, 1.35))
    for i, z in enumerate((1.16, 1.31, 1.46, 1.58)):
        kit.octa(f"SpineNode{i}", 0.055, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(0, 0.218, z), shape_scale=(0.9, 0.5, 1.0))

    # Plum shoulder mantle (OwnerPrimary) with team trim.
    kit.cyl("Mantle", 10, 0.365, 0.25, 0.15, "OwnerPrimary", parent=B,
            loc=(0, 0.0, 1.57), scale=(1.0, 0.76, 1.0), smooth=True)
    _ring(kit, "MantleTrim", 0.352, 0.020, "OwnerSecondary", B, loc=(0, 0, 1.505),
          scale=(1.0, 0.76, 1.0), seg=12)
    kit.box("MantlePinL", (0.05, 0.045, 0.05), "BodyPBR", cell="gold_bright", parent=B,
            loc=(0.16, -0.225, 1.55))
    kit.box("MantlePinR", (0.05, 0.045, 0.05), "BodyPBR", cell="gold_bright", parent=B,
            loc=(-0.16, -0.225, 1.55))
    kit.octa("MantleBroochL", 0.045, "OwnerAccent", parent=B,
             loc=(0.16, -0.255, 1.55), shape_scale=(1.0, 0.35, 1.0))
    kit.octa("MantleBroochR", 0.045, "OwnerAccent", parent=B,
             loc=(-0.16, -0.255, 1.55), shape_scale=(1.0, 0.35, 1.0))

    # Layered pauldrons.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"PauldronLower{tag}", (0.30, 0.36, 0.10), "BodyPBR", cell="porcelain_trim",
                parent=B, loc=(s * 0.36, 0, 1.50), rot=(0, s * 0.35, 0), bevel=0.02)
        kit.box(f"PauldronUpper{tag}", (0.24, 0.30, 0.09), "BodyPBR", cell="porcelain",
                parent=B, loc=(s * 0.32, 0, 1.60), rot=(0, s * 0.42, 0), bevel=0.018)
        kit.box(f"PauldronTrim{tag}", (0.085, 0.31, 0.05), "OwnerSecondary", parent=B,
                loc=(s * 0.305, 0, 1.645), rot=(0, s * 0.42, 0))
        kit.box(f"PauldronGold{tag}", (0.05, 0.365, 0.05), "BodyPBR", cell="gold",
                parent=B, loc=(s * 0.485, 0, 1.44), rot=(0, s * 0.35, 0))
        kit.octa(f"PauldronRivet{tag}", 0.035, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.40, -0.165, 1.57), shape_scale=(0.7, 1.0, 0.7))

    # Right arm (-X) wields the tuning-fork blade; left (+X) braces the tower shield.
    kit.between("UpperArmR", (-0.33, 0.0, 1.46), (-0.45, -0.07, 1.22), 0.076, 0.060, 6,
                "BodyPBR", cell="cloth_dark", parent=B)
    kit.octa("ElbowGuardR", 0.082, "BodyPBR", cell="gold_bright", parent=B,
             loc=(-0.45, -0.08, 1.21), shape_scale=(0.9, 0.9, 0.85))
    kit.box("VambraceR", (0.115, 0.125, 0.28), "BodyPBR", cell="porcelain", parent=B,
            loc=(-0.47, -0.12, 1.10), rot=(0.36, 0, 0.10), bevel=0.015)
    kit.box("VambraceBandR", (0.13, 0.14, 0.045), "OwnerSecondary", parent=B,
            loc=(-0.478, -0.16, 1.01), rot=(0.36, 0, 0.10))
    kit.box("HandR", (0.088, 0.10, 0.095), "BodyPBR", cell="porcelain_dark", parent=B,
            loc=(-0.485, -0.175, 0.96), bevel=0.012)
    kit.octa("KnuckleR", 0.042, "BodyPBR", cell="gold_bright", parent=B,
             loc=(-0.515, -0.22, 0.96), shape_scale=(0.7, 0.7, 1.0))

    kit.between("UpperArmL", (0.33, 0.0, 1.46), (0.45, -0.02, 1.22), 0.076, 0.060, 6,
                "BodyPBR", cell="cloth_dark", parent=B)
    kit.octa("ElbowGuardL", 0.082, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0.455, -0.02, 1.21), shape_scale=(0.9, 0.9, 0.85))
    kit.between("ForearmL", (0.45, -0.03, 1.20), (0.40, -0.24, 1.13), 0.065, 0.055, 6,
                "BodyPBR", cell="porcelain", parent=B)
    kit.octa("CuffL", 0.060, "OwnerSecondary", parent=B, loc=(0.418, -0.19, 1.15),
             shape_scale=(0.8, 0.8, 0.9))
    kit.box("HandL", (0.09, 0.10, 0.09), "BodyPBR", cell="porcelain_dark", parent=B,
            loc=(0.38, -0.27, 1.12), bevel=0.012)

    # Tall porcelain mitre helm + obsidian lancet visor.
    kit.cyl("Gorget", 8, 0.125, 0.10, 0.12, "BodyPBR", cell="porcelain_trim",
            parent=B, loc=(0, 0, 1.63))
    kit.cyl("GorgetRing", 8, 0.145, 0.145, 0.04, "BodyPBR", cell="gold",
            parent=B, loc=(0, 0, 1.67))
    kit.prism_xz("HelmCowl", [(-0.17, 1.66), (-0.19, 1.84), (-0.12, 2.04), (-0.04, 2.14),
                              (0.0, 2.22), (0.04, 2.14), (0.12, 2.04), (0.19, 1.84),
                              (0.17, 1.66)], 0.30, "BodyPBR", cell="porcelain", parent=B,
                 loc=(0, 0.02, 0))
    kit.sphere("HelmBack", 8, 4, 0.155, "BodyPBR", cell="porcelain", parent=B,
               loc=(0, 0.055, 1.80), scale=(1.0, 0.9, 1.15), smooth=True)
    kit.prism_xz("VisorBezel", _arch_pts(0.225, 0.45, 0.66), 0.075, "BodyPBR",
                 cell="gold_bright", parent=B, loc=(0, -0.145, 1.65))
    kit.prism_xz("VisorObsidian", _arch_pts(0.165, 0.405, 0.66), 0.095, "BodyPBR",
                 cell="metal_dark", parent=B, loc=(0, -0.150, 1.66))
    kit.box("VisorRune", (0.020, 0.03, 0.25), "EmissiveGlow", parent=B,
            loc=(0, -0.206, 1.90))
    kit.box("VisorRuneCross", (0.070, 0.03, 0.018), "EmissiveGlow", parent=B,
            loc=(0, -0.206, 1.98))
    kit.box("VisorRuneBar", (0.052, 0.03, 0.016), "EmissiveGlow", parent=B,
            loc=(0, -0.206, 1.85))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"CheekGuard{tag}", (0.055, 0.14, 0.24), "BodyPBR", cell="porcelain_trim",
                parent=B, loc=(s * 0.155, -0.055, 1.79), rot=(0, 0, -s * 0.12), bevel=0.012)
        kit.octa(f"CheekGold{tag}", 0.030, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.19, -0.105, 1.72), shape_scale=(0.6, 0.7, 1.1))

    # Floating crescent halo (static) + spinning horizontal double halo (Spin).
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        horn = [(s * 0.10, 2.14), (s * 0.30, 2.00), (s * 0.38, 1.78), (s * 0.33, 1.56),
                (s * 0.27, 1.76), (s * 0.21, 1.94), (s * 0.05, 2.08)]
        kit.prism_xz(f"CrescentHorn{tag}", horn, 0.035, "BodyPBR", cell="gold_bright",
                     parent=B, loc=(0, 0.17, 0))
    sp = kit.make_spin((0, 0.14, 2.06))
    _ring(kit, "HaloRingOuter", 0.34, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0.22, 0, 0), cell="gold_bright", seg=20)
    _ring(kit, "HaloRingInner", 0.25, 0.016, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0.22, 0, 0), cell="gold", seg=16)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        bead_loc = _euler_point((0.34 * math.sin(a), 0.34 * math.cos(a), 0.0), rx=0.22)
        kit.octa(f"HaloBead{i}", 0.032, "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=sp,
                 loc=bead_loc, rot=(0.22, 0, 0), shape_scale=(0.9, 0.9, 0.9))

    # Wide curved stained-glass tower shield on the left arm (+X).
    ang = 0.24
    ca, sa = math.cos(ang), math.sin(ang)
    S = (0.60, -0.30, 1.10)

    def shield_loc(lx, ly):
        return (S[0] + lx * ca - ly * sa, S[1] + lx * sa + ly * ca, S[2])

    outline = [(0.0, 0.56), (-0.22, 0.48), (-0.36, 0.22), (-0.34, -0.20), (-0.20, -0.44),
               (0.0, -0.56), (0.20, -0.44), (0.34, -0.20), (0.36, 0.22), (0.22, 0.48)]

    def scaled(pts, f):
        return [(x * f, z * f) for x, z in pts]

    kit.prism_xz("ShieldRim", outline, 0.060, "BodyPBR", cell="gold_bright", parent=B,
                 loc=shield_loc(0, 0), rot=(0, 0, ang))
    kit.prism_xz("ShieldGlassBand", scaled(outline, 0.88), 0.072, "BodyPBR", cell="glass",
                 parent=B, loc=shield_loc(0, -0.006), rot=(0, 0, ang))
    kit.prism_xz("ShieldTeamPanel", scaled(outline, 0.74), 0.084, "OwnerPrimary", parent=B,
                 loc=shield_loc(0, -0.012), rot=(0, 0, ang))
    kit.prism_xz("ShieldCoreGlass", scaled(outline, 0.55), 0.096, "BodyPBR", cell="glass",
                 parent=B, loc=shield_loc(0, -0.018), rot=(0, 0, ang))
    # Sunburst core on the shield face.
    _ring(kit, "ShieldSunRing", 0.135, 0.018, "BodyPBR", B, loc=shield_loc(0, -0.078),
          rot=(math.pi / 2, 0, ang), cell="gold_bright", seg=12)
    _sunburst(kit, "ShieldRay", 8, 0.15, 0.27, 0.032, 0.03, "BodyPBR", "gold", B,
              center=shield_loc(0, -0.072), y=0.0, offset=ang)
    kit.octa("ShieldCoreGlow", 0.075, "EmissiveGlow", parent=B,
             loc=shield_loc(0, -0.090), rot=(0, 0, ang), shape_scale=(1.0, 0.4, 1.0))
    kit.octa("ShieldCoreTeam", 0.046, "OwnerAccent", parent=B,
             loc=shield_loc(0, -0.105), rot=(0, 0, ang), shape_scale=(1.0, 0.4, 1.0))
    # Curved porcelain edge wings + gold rivets.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        wing_pts = [(s * 0.34, 0.30), (s * 0.44, 0.40), (s * 0.42, -0.06), (s * 0.36, -0.36),
                    (s * 0.28, -0.30), (s * 0.31, 0.14)]
        kit.prism_xz(f"ShieldRimWing{tag}", wing_pts, 0.055, "BodyPBR", cell="porcelain_trim",
                     parent=B, loc=shield_loc(s * 0.02, 0.055), rot=(0, 0, ang + s * 0.35))
        kit.octa(f"ShieldStud{tag}", 0.04, "BodyPBR", cell="gold_bright", parent=B,
                 loc=shield_loc(s * 0.30, -0.07), rot=(0, 0, ang),
                 shape_scale=(0.8, 0.5, 1.3))

    # Golden tuning-fork resonant blade (Weapon + Muzzle).
    kit.weapon.location = (-0.487, -0.18, 0.96)
    kit.cyl("ForkGrip", 6, 0.032, 0.030, 0.22, "BodyPBR", cell="gold_dark",
            parent=kit.weapon, loc=(0, 0, -0.02))
    kit.octa("ForkPommel", 0.050, "OwnerAccent", parent=kit.weapon, loc=(0, 0, -0.16),
             shape_scale=(0.9, 0.9, 1.1))
    kit.box("ForkCrossbar", (0.22, 0.06, 0.055), "BodyPBR", cell="gold", parent=kit.weapon,
            loc=(0, 0, 0.14), bevel=0.01)
    kit.octa("ForkGuardGem", 0.036, "OwnerAccent", parent=kit.weapon, loc=(0, -0.045, 0.14),
             shape_scale=(1.0, 0.4, 1.0))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"ForkTine{tag}", (0.045, 0.052, 0.66), "BodyPBR", cell="gold_bright",
                parent=kit.weapon, loc=(s * 0.085, 0, 0.49), bevel=0.010)
        kit.octa(f"ForkTip{tag}", 0.052, "BodyPBR", cell="gold_bright", parent=kit.weapon,
                 loc=(s * 0.085, 0, 0.86), shape_scale=(0.62, 0.60, 1.15))
    kit.prism_xz("ForkBladeOuter", _lancet_pts(0.15, 0.68, 0.72), 0.040, "BodyPBR",
                 cell="gold_bright", parent=kit.weapon, loc=(0, 0, 0.18))
    kit.prism_xz("ForkBladeGlow", _lancet_pts(0.082, 0.54, 0.72), 0.056, "EmissiveGlow",
                 parent=kit.weapon, loc=(0, 0, 0.24))
    kit.muzzle.location = (0, 0, 0.92)


# ---------------------------------------------------------------------------
# rorgh.cantor - Caster / Welcome
# ---------------------------------------------------------------------------


def build_cantor(kit):
    B = kit.body
    kit.make_legs(hip_x=0.14, hip_z=1.0)

    # Flared plum vestment skirt (hovers slightly).
    kit.cyl("VestmentSkirt", 12, 0.42, 0.19, 1.04, "BodyPBR", cell="cloth",
            parent=B, loc=(0, 0, 0.70), smooth=True)
    kit.cyl("SkirtUnderglow", 12, 0.30, 0.30, 0.03, "EmissiveGlow", parent=B,
            loc=(0, 0, 0.17))
    _ring(kit, "HemGold", 0.412, 0.028, "BodyPBR", B, loc=(0, 0, 0.22),
          cell="gold_bright", seg=16)

    panel_pts = [(-0.11, 0.42), (0.11, 0.42), (0.145, 0.05), (0.0, -0.46), (-0.145, 0.05)]
    for i, deg in enumerate((-52.0, 52.0, -122.0, 122.0, 180.0)):
        a = math.radians(deg)
        r = 0.325
        kit.prism_xz(f"VestmentPanel{i}", panel_pts, 0.042, "BodyPBR", cell="porcelain",
                     parent=B, loc=(r * math.sin(a), -r * math.cos(a), 0.74),
                     rot=(-0.218, 0, a))
        tx = (r + 0.21) * math.sin(a)
        ty = -(r + 0.21) * math.cos(a)
        kit.octa(f"VestmentTip{i}", 0.038, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(tx, ty, 0.32), shape_scale=(0.8, 0.4, 1.2))

    # Team-primary stole and secondary trim down the front.
    kit.prism_xz("Stole", [(-0.105, 0.44), (0.105, 0.44), (0.14, 0.08), (0.0, -0.52),
                           (-0.14, 0.08)], 0.040, "OwnerPrimary", parent=B,
                 loc=(0, -0.345, 0.75), rot=(-0.218, 0, 0))
    kit.box("StoleTrimL", (0.024, 0.032, 0.72), "OwnerSecondary", parent=B,
            loc=(0.078, -0.362, 0.74), rot=(-0.218, 0, 0))
    kit.box("StoleTrimR", (0.024, 0.032, 0.72), "OwnerSecondary", parent=B,
            loc=(-0.078, -0.362, 0.74), rot=(-0.218, 0, 0))
    kit.octa("StoleSealBase", 0.078, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, -0.405, 0.60), rot=(-0.218, 0, 0), shape_scale=(1.0, 0.35, 1.2))
    kit.octa("StoleSeal", 0.050, "OwnerAccent", parent=B,
             loc=(0, -0.425, 0.60), rot=(-0.218, 0, 0), shape_scale=(1.0, 0.35, 1.2))

    # Torso and gold waist cincher.
    kit.frustum("Torso", (0.32, 0.24), (0.46, 0.30), 0.52, "BodyPBR", cell="porcelain",
                parent=B, loc=(0, 0, 1.46), bevel=0.02)
    kit.cyl("WaistGold", 10, 0.215, 0.205, 0.085, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 1.24), scale=(1.0, 0.82, 1.0))
    kit.octa("WaistBuckle", 0.060, "OwnerAccent", parent=B, loc=(0, -0.198, 1.24),
             shape_scale=(1.1, 0.4, 0.9))
    kit.octa("WaistBuckleRim", 0.082, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, -0.183, 1.24), shape_scale=(1.1, 0.35, 0.9))

    # Glowing chest sunburst jewel (Glow).
    kit.octa("ChestBezel", 0.082, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, -0.172, 1.58), shape_scale=(1.0, 0.35, 1.35))
    kit.glow.location = (0, -0.205, 1.58)
    kit.ico("ChestLight", 1, 0.052, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    kit.octa("ChestLightA", 0.024, "EmissiveGlow", parent=kit.glow, loc=(0, -0.01, 0.075))
    kit.octa("ChestLightB", 0.024, "EmissiveGlow", parent=kit.glow, loc=(0, -0.01, -0.075))

    # Team-primary shoulder mantle with secondary gold/team trim.
    kit.cyl("Mantle", 10, 0.36, 0.20, 0.16, "OwnerPrimary", parent=B,
            loc=(0, 0, 1.80), scale=(1.0, 0.72, 1.0), smooth=True)
    _ring(kit, "MantleTrim", 0.35, 0.022, "OwnerSecondary", B, loc=(0, 0, 1.735),
          scale=(1.0, 0.72, 1.0), seg=12)
    kit.octa("MantleBrooch", 0.055, "OwnerAccent", parent=B, loc=(0, -0.255, 1.80),
             shape_scale=(1.0, 0.4, 1.15))

    # Outstretched welcoming arms.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.between(f"UpperArm{tag}", (s * 0.25, 0.0, 1.76), (s * 0.50, -0.04, 1.78),
                    0.085, 0.070, 6, "BodyPBR", cell="porcelain", parent=B, smooth=True)
        kit.between(f"ForeArm{tag}", (s * 0.50, -0.04, 1.78), (s * 0.76, -0.12, 1.82),
                    0.070, 0.050, 6, "BodyPBR", cell="porcelain", parent=B, smooth=True)
        kit.octa(f"WristCuff{tag}", 0.068, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.74, -0.112, 1.815), shape_scale=(1.0, 1.0, 0.7))
        kit.ico(f"Hand{tag}", 1, 0.060, "BodyPBR", cell="porcelain", parent=B,
                loc=(s * 0.81, -0.14, 1.83))
        for j in range(3):
            kit.octa(f"HandTip{tag}{j}", 0.028, "BodyPBR", cell="gold_bright", parent=B,
                     loc=(s * (0.865 + 0.01 * j), -0.165 - 0.02 * j, 1.845 + 0.03 * (j - 1)),
                     shape_scale=(1.2, 0.5, 0.6))
        # Wide plum bell sleeve hanging from the forearm.
        kit.prism_xz(f"BellSleeve{tag}", [(-0.13, 0.16), (0.13, 0.16), (0.20, -0.16),
                                          (0.02, -0.26), (-0.17, -0.14)], 0.055,
                     "BodyPBR", cell="cloth", parent=B,
                     loc=(s * 0.58, -0.035, 1.56), rot=(0.10, 0, s * 0.28))
        kit.box(f"SleeveTrim{tag}", (0.30, 0.06, 0.035), "BodyPBR", cell="gold", parent=B,
                loc=(s * 0.615, -0.06, 1.42), rot=(0.10, 0, s * 0.28))

    # Neck and seraphic ceramic mask.
    kit.cyl("Neck", 8, 0.068, 0.062, 0.16, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 1.84))
    kit.cyl("Gorget", 8, 0.135, 0.115, 0.05, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 1.76))
    kit.sphere("Head", 12, 6, 0.16, "BodyPBR", cell="porcelain", parent=B,
               loc=(0, -0.01, 2.04), scale=(0.88, 0.92, 1.16), smooth=True)
    kit.sphere("FaceMask", 10, 5, 0.115, "BodyPBR", cell="metal_dark", parent=B,
               loc=(0, -0.125, 2.03), scale=(0.80, 0.40, 1.22), smooth=True)
    # Gold filigree chords/tears on the mask.
    kit.box("MaskChordCenter", (0.020, 0.026, 0.12), "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.172, 2.12))
    kit.box("MaskBrow", (0.17, 0.026, 0.022), "BodyPBR", cell="gold_bright", parent=B,
            loc=(0, -0.165, 2.11))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"MaskTear{tag}", (0.020, 0.026, 0.21), "BodyPBR", cell="gold", parent=B,
                loc=(s * 0.052, -0.168, 1.98), rot=(0, s * 0.20, 0))
        kit.octa(f"MaskEye{tag}", 0.036, "EmissiveAccent", parent=B,
                 loc=(s * 0.055, -0.172, 2.055), shape_scale=(1.3, 0.40, 0.55))
        kit.octa(f"MaskEyeBrow{tag}", 0.045, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.058, -0.166, 2.115), shape_scale=(1.1, 0.35, 0.35))
    _ring(kit, "BrowCirclet", 0.148, 0.018, "BodyPBR", B, loc=(0, 0.0, 2.17),
          cell="gold_bright", seg=12)

    # Radiant multi-spoked golden sunburst halo behind the head.
    halo_c = (0.0, 0.22, 2.00)
    kit.cyl("SunburstBack", 12, 0.345, 0.345, 0.025, "BodyPBR", cell="metal_dark",
            parent=B, loc=(0, 0.235, halo_c[2]), rot=(math.pi / 2, 0, 0))
    _ring(kit, "SunburstRim", 0.40, 0.028, "BodyPBR", B, loc=halo_c,
          rot=(math.pi / 2, 0, 0), cell="gold", seg=20)
    _ring(kit, "SunburstInner", 0.30, 0.017, "BodyPBR", B, loc=(0, 0.19, halo_c[2]),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=16)
    _sunburst(kit, "SunRayLong", 8, 0.41, 0.60, 0.044, 0.028, "BodyPBR", "gold_bright", B,
              center=halo_c, y=0.0, offset=0.0)
    _sunburst(kit, "SunRayShort", 8, 0.41, 0.52, 0.036, 0.026, "BodyPBR", "gold", B,
              center=halo_c, y=0.0, offset=math.pi / 8.0)
    for i in range(6):
        a = i * math.pi / 3.0 + math.pi / 6.0
        kit.octa(f"SunSpark{i}", 0.028, "EmissiveGlow", parent=B,
                 loc=(0.40 * math.sin(a), 0.195, halo_c[2] + 0.40 * math.cos(a)),
                 shape_scale=(1.0, 0.6, 1.0))

    # Spinning halo crown + three orbiting shoulder thuribles (Spin / Glow).
    sp = kit.make_spin((0, 0.0, 1.62))
    crown_tilt = 0.24
    _ring(kit, "SpinHaloCrown", 0.27, 0.020, "BodyPBR", sp, loc=(0, 0, 0.60),
          rot=(crown_tilt, 0, 0), cell="gold_bright", seg=16)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        star_loc = _euler_point((0.27 * math.sin(a), 0.27 * math.cos(a), 0.0), rx=crown_tilt)
        kit.octa(f"SpinHaloStar{i}", 0.035,
                 "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold", parent=sp,
                 loc=(star_loc[0], star_loc[1], 0.60 + star_loc[2]),
                 rot=(crown_tilt, 0, 0), shape_scale=(0.8, 1.2, 0.6))
    orb_angles = (0.0, 2.0 * math.pi / 3.0, 4.0 * math.pi / 3.0)
    orb_z = (0.36, 0.32, 0.40)
    for i, (a, oz) in enumerate(zip(orb_angles, orb_z)):
        _thurible(kit, f"Thurible{i}", sp,
                  (0.68 * math.cos(a), 0.68 * math.sin(a), oz), scale=1.0)

    # Floating golden Welcome sigil (Weapon + Muzzle).
    kit.weapon.location = (0, -0.46, 1.38)
    _ring(kit, "WelcomeRing", 0.17, 0.022, "BodyPBR", kit.weapon, loc=(0, 0, 0),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=16)
    kit.octa("WelcomeGem", 0.062, "OwnerAccent", parent=kit.weapon, loc=(0, 0, 0),
             shape_scale=(1.0, 0.40, 1.0))
    kit.octa("WelcomeGemSpark", 0.032, "EmissiveGlow", parent=kit.weapon, loc=(0, -0.04, 0),
             shape_scale=(1.0, 0.7, 1.0))
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.box(f"WelcomeRay{i}", (0.036, 0.026, 0.11), "BodyPBR", cell="gold", parent=kit.weapon,
                loc=(0.22 * math.sin(a), 0, 0.22 * math.cos(a)), rot=(0, a, 0))
        kit.octa(f"WelcomeBead{i}", 0.024, "EmissiveAccent", parent=kit.weapon,
                 loc=(0.17 * math.sin(a), -0.01, 0.17 * math.cos(a)),
                 shape_scale=(0.9, 0.6, 0.9))
    kit.muzzle.location = (0, -0.10, 0)


# ---------------------------------------------------------------------------
# rorgh.chanter - Ranged Hover-Platform
# ---------------------------------------------------------------------------


def build_chanter(kit):
    B = kit.body

    # Hover ring + glowing under-hull halo (Spin / Glow).
    sp = kit.make_spin((0, 0.02, 0.30))
    _ring(kit, "SpinHoverRing", 0.56, 0.032, "BodyPBR", sp, loc=(0, 0, 0),
          cell="gold_bright", seg=20)
    for i in range(8):
        a = i * math.pi / 4.0
        kit.box(f"SpinHoverBlade{i}", (0.14, 0.036, 0.028), "BodyPBR", cell="gold", parent=sp,
                loc=(0.63 * math.cos(a), 0.63 * math.sin(a), 0), rot=(0, 0, a + math.pi / 2))
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.octa(f"SpinHoverGem{i}", 0.045, "OwnerAccent", parent=sp,
                 loc=(0.56 * math.cos(a), 0.56 * math.sin(a), 0), shape_scale=(1.0, 1.0, 0.7))

    kit.glow.location = (0, 0.0, 0.44)
    _ring(kit, "GlowHaloRing", 0.42, 0.022, "EmissiveGlow", kit.glow, loc=(0, 0, 0), seg=16)
    kit.ico("GlowHaloCore", 1, 0.10, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))
    for i in range(4):
        a = i * math.pi * 0.5
        kit.octa(f"GlowHaloMote{i}", 0.034, "EmissiveGlow", parent=kit.glow,
                 loc=(0.24 * math.cos(a), 0.24 * math.sin(a), 0.03))

    # Under-hull ceramic bowl and obsidian basin.
    kit.cyl("HullBowl", 12, 0.26, 0.50, 0.22, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 0.56), smooth=True)
    kit.cyl("HullTeamBand", 12, 0.505, 0.505, 0.06, "OwnerPrimary", parent=B,
            loc=(0, 0, 0.69))
    kit.cyl("HullBandTrim", 12, 0.50, 0.50, 0.025, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 0.7275))
    kit.cyl("BasinOuter", 12, 0.40, 0.58, 0.18, "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, 0, 0.79))
    kit.cyl("BasinFloor", 12, 0.46, 0.46, 0.02, "BodyPBR", cell="metal", parent=B,
            loc=(0, 0, 0.80))
    _ring(kit, "BasinRim", 0.58, 0.035, "BodyPBR", B, loc=(0, 0, 0.88),
          cell="gold", seg=20)

    # Fluted white ceramic petals around the crescent dais.
    petal_outer = [(0.0, -0.075), (0.20, -0.15), (0.44, -0.11), (0.58, 0.02),
                   (0.46, 0.14), (0.20, 0.13), (0.0, 0.075)]
    petal_inner = [(0.0, -0.05), (0.14, -0.09), (0.30, -0.06), (0.40, 0.02),
                   (0.30, 0.09), (0.12, 0.08), (0.0, 0.05)]
    for i, deg in enumerate((-215.0, -175.0, -135.0, -95.0, -55.0, -15.0, 25.0)):
        a = math.radians(deg)
        px, py = 0.50 * math.cos(a), 0.50 * math.sin(a)
        kit.prism_xy(f"DaisPetal{i}", petal_outer, 0.075, "BodyPBR", cell="porcelain",
                     parent=B, loc=(px, py, 0.80), rot=(0, -0.32, a))
        tr = 0.50 + 0.50 * math.cos(0.32)
        tz = 0.80 + 0.50 * math.sin(0.32)
        kit.octa(f"DaisPetalTip{i}", 0.050, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(tr * math.cos(a), tr * math.sin(a), tz), rot=(0, -0.32, a),
                 shape_scale=(0.75, 1.25, 0.55))
    for i, deg in enumerate((-165.0, -125.0, -85.0, -45.0, -5.0)):
        a = math.radians(deg)
        px, py = 0.52 * math.cos(a), 0.52 * math.sin(a)
        kit.prism_xy(f"DaisFlute{i}", petal_inner, 0.06, "BodyPBR", cell="porcelain_trim",
                     parent=B, loc=(px, py, 0.86), rot=(0, -0.66, a))
    # Team-colour drapes hanging from the crescent rim.
    for i, deg in enumerate((-140.0, -40.0)):
        a = math.radians(deg)
        _censer_pennant(kit, f"FrontDrape{i}", B,
                        (0.60 * math.cos(a), 0.60 * math.sin(a), 0.70),
                        rot=(0, 0, a + math.pi / 2.0), w=0.26, h=0.38,
                        mat="OwnerPrimary", depth=0.038)
        kit.box(f"FrontDrapeTrim{i}", (0.27, 0.042, 0.04), "OwnerSecondary", parent=B,
                loc=(0.595 * math.cos(a), 0.595 * math.sin(a), 0.865),
                rot=(0, 0, a + math.pi / 2.0))
        kit.octa(f"FrontDrapeGem{i}", 0.038, "OwnerAccent", parent=B,
                 loc=(0.63 * math.cos(a), 0.63 * math.sin(a), 0.72),
                 rot=(0, 0, a + math.pi / 2.0), shape_scale=(0.8, 0.4, 1.1))
    _censer_pennant(kit, "BackDrape", B, (0.0, 0.60, 0.72), rot=(0, 0, math.pi),
                    w=0.28, h=0.36, mat="BodyPBR", cell="cloth", depth=0.038)
    kit.octa("DaisCrestGem", 0.055, "OwnerAccent", parent=B, loc=(0, -0.60, 0.88),
             shape_scale=(1.0, 0.5, 1.1))

    # Dangling censer tassels on LegL / LegR (required leg hooks).
    leg_l, leg_r = kit.make_legs(hip_x=0.46, hip_z=0.86)
    for leg, tag in ((leg_l, "L"), (leg_r, "R")):
        _chain(kit, f"DaisChain{tag}", (0, 0, 0), (0, 0, -0.30), leg, r=0.012)
        kit.ico(f"DaisDrop{tag}", 1, 0.055, "BodyPBR", cell="gold", parent=leg,
                loc=(0, 0, -0.35))
        kit.octa(f"DaisDropGlow{tag}", 0.038, "EmissiveGlow", parent=leg,
                 loc=(0, 0, -0.415))

    # Central floating choir-turret / bell-cannon (Weapon + Muzzle).
    kit.weapon.location = (0, 0.0, 0.94)
    W = kit.weapon
    kit.cyl("TurretPedestal", 8, 0.20, 0.14, 0.12, "BodyPBR", cell="gold", parent=W,
            loc=(0, 0, 0.06))
    kit.cyl("TurretWaist", 8, 0.17, 0.22, 0.30, "BodyPBR", cell="metal_dark", parent=W,
            loc=(0, 0, 0.26))
    kit.cyl("TurretShell", 10, 0.27, 0.21, 0.44, "BodyPBR", cell="porcelain", parent=W,
            loc=(0, 0, 0.34), smooth=True)
    kit.cyl("TurretBand", 10, 0.285, 0.285, 0.05, "BodyPBR", cell="gold", parent=W,
            loc=(0, 0, 0.16))
    kit.cyl("TurretMantle", 10, 0.245, 0.175, 0.085, "OwnerPrimary", parent=W,
            loc=(0, 0, 0.52), smooth=True)
    kit.cyl("TurretMantleTrim", 10, 0.248, 0.248, 0.026, "OwnerSecondary", parent=W,
            loc=(0, 0, 0.482))
    _window(kit, "TurretWindow", 0.15, 0.28, W, (0, -0.25, 0.22), depth=0.05,
            frame_cell="gold", glass_mat="EmissiveAccent", glass_cell=None)
    # Cowled helm with stained-glass optics.
    kit.sphere("TurretHelm", 10, 6, 0.16, "BodyPBR", cell="porcelain", parent=W,
               loc=(0, 0.0, 0.66), scale=(0.90, 0.95, 1.15), smooth=True)
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        fin = [(s * 0.02, 0.0), (s * 0.16, 0.14), (s * 0.22, 0.46), (s * 0.10, 0.56),
               (s * 0.04, 0.28), (-s * 0.02, 0.08)]
        kit.prism_xz(f"TurretCrest{tag}", fin, 0.05, "BodyPBR", cell="porcelain",
                     parent=W, loc=(s * 0.13, 0.02, 0.52))
        kit.octa(f"TurretCrestTip{tag}", 0.038, "BodyPBR", cell="gold_bright", parent=W,
                 loc=(s * 0.20, 0.02, 0.99), shape_scale=(0.7, 0.6, 1.1))
    _window(kit, "TurretBrowGlass", 0.11, 0.20, W, (0, -0.145, 0.58), depth=0.045,
            frame_cell="gold", glass_mat="BodyPBR", glass_cell="glass")
    kit.octa("TurretBrowCore", 0.040, "EmissiveAccent", parent=W, loc=(0, -0.185, 0.69),
             shape_scale=(0.8, 0.4, 1.2))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"TurretEye{tag}", (0.065, 0.03, 0.024), "EmissiveGlow", parent=W,
                loc=(s * 0.066, -0.158, 0.64), rot=(0, 0, -s * 0.25))
    kit.box("TurretBrowGold", (0.20, 0.035, 0.028), "BodyPBR", cell="gold", parent=W,
            loc=(0, -0.15, 0.70))
    # Twin golden harmonic bells aimed forward (-Y).
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        bx = s * 0.30
        kit.cyl(f"BellBody{tag}", 10, 0.075, 0.185, 0.42, "BodyPBR", cell="gold",
                parent=W, loc=(bx, -0.08, 0.42), rot=(math.pi / 2, 0, 0))
        kit.cyl(f"BellRim{tag}", 10, 0.20, 0.20, 0.06, "BodyPBR", cell="gold_bright",
                parent=W, loc=(bx, -0.30, 0.42), rot=(math.pi / 2, 0, 0))
        kit.cyl(f"BellBore{tag}", 10, 0.155, 0.155, 0.03, "BodyPBR", cell="metal_dark",
                parent=W, loc=(bx, -0.335, 0.42), rot=(math.pi / 2, 0, 0))
        kit.ico(f"BellGlow{tag}", 1, 0.058, "EmissiveGlow", parent=W, loc=(bx, -0.335, 0.42))
        kit.cyl(f"BellTeamBand{tag}", 10, 0.146, 0.146, 0.055, "OwnerPrimary", parent=W,
                loc=(bx, -0.15, 0.42), rot=(math.pi / 2, 0, 0))
        kit.cyl(f"BellMount{tag}", 8, 0.085, 0.085, 0.12, "BodyPBR", cell="gold_dark", parent=W,
                loc=(bx, 0.15, 0.42), rot=(math.pi / 2, 0, 0))
        kit.between(f"BellStrut{tag}", (s * 0.15, 0.04, 0.48), (bx, 0.15, 0.44),
                    0.040, 0.036, 5, "BodyPBR", cell="gold_dark", parent=W)
    # Static gold halo ring behind turret helm.
    _ring(kit, "TurretHalo", 0.24, 0.020, "BodyPBR", W, loc=(0, 0.14, 0.62),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=12)
    kit.octa("TurretHaloGem", 0.040, "OwnerAccent", parent=W, loc=(0, 0.14, 0.87),
             shape_scale=(1.0, 0.5, 1.1))
    kit.muzzle.location = (0, -0.40, 0.42)


# ---------------------------------------------------------------------------
# rorgh.censer - Tall Beam Walker
# ---------------------------------------------------------------------------


def _censer_leg(kit, parent, s, tag, local=True):
    """Build one slender jointed porcelain leg; coords relative to hip if local else world."""
    if local:
        p_hip = (0.0, 0.0, 0.0)
        p_knee = (s * 0.20, -0.10, -0.70)
        p_ankle = (s * 0.28, -0.28, -1.48)
        p_foot = (s * 0.29, -0.33, -1.5825)
        p_toe = (s * 0.29, -0.50, -1.575)
        p_heel = (s * 0.29, -0.16, -1.56)
    else:
        p_hip = (0.0, 0.42, 1.62)
        p_knee = (0.0, 0.58, 0.90)
        p_ankle = (0.0, 0.72, 0.14)
        p_foot = (0.0, 0.77, 0.0375)
        p_toe = (0.0, 0.94, 0.045)
        p_heel = (0.0, 0.60, 0.05)
    kit.ico(f"HipBall{tag}", 1, 0.095, "BodyPBR", cell="porcelain", parent=parent, loc=p_hip)
    kit.between(f"UpperLeg{tag}", p_hip, p_knee, 0.055, 0.042, 6, "BodyPBR",
                cell="porcelain", parent=parent, smooth=True)
    if local:
        kit.between(f"ThighBand{tag}", (s * 0.07, -0.035, -0.25), (s * 0.095, -0.048, -0.34),
                    0.060, 0.058, 6, "BodyPBR", cell="gold", parent=parent)
    else:
        kit.between(f"ThighBand{tag}", (0.0, 0.477, 1.36), (0.0, 0.505, 1.24),
                    0.060, 0.058, 6, "BodyPBR", cell="gold", parent=parent)
    kit.octa(f"KneeGold{tag}", 0.090, "BodyPBR", cell="gold_bright", parent=parent,
             loc=p_knee, shape_scale=(1.0, 0.9, 1.0))
    kit.octa(f"KneeCap{tag}", 0.062, "BodyPBR", cell="porcelain_trim", parent=parent,
             loc=(p_knee[0], p_knee[1] - 0.055, p_knee[2]), shape_scale=(1.0, 0.6, 1.15))
    kit.between(f"LowerLeg{tag}", p_knee, p_ankle, 0.042, 0.030, 6, "BodyPBR",
                cell="porcelain", parent=parent, smooth=True)
    kit.octa(f"AnkleBand{tag}", 0.062, "BodyPBR", cell="gold_bright", parent=parent,
             loc=p_ankle, shape_scale=(1.0, 1.0, 0.7))
    kit.box(f"Foot{tag}", (0.13, 0.30, 0.075), "BodyPBR", cell="porcelain_trim",
            parent=parent, loc=p_foot)
    kit.octa(f"ToeGold{tag}", 0.058, "BodyPBR", cell="gold_bright", parent=parent,
             loc=p_toe, shape_scale=(0.9, 1.4, 0.55))
    kit.octa(f"HeelSpur{tag}", 0.045, "BodyPBR", cell="gold", parent=parent,
             loc=p_heel, shape_scale=(0.8, 1.1, 0.6))


def build_censer(kit):
    B = kit.body

    # Two articulated front stilt legs (LegL / LegR) + one static rear leg.
    leg_l, leg_r = kit.make_legs(hip_x=0.38, hip_z=1.62)
    _censer_leg(kit, leg_l, 1.0, "L", local=True)
    _censer_leg(kit, leg_r, -1.0, "R", local=True)
    _censer_leg(kit, kit.root, 1.0, "Back", local=False)

    # Hip hub and radial yoke arms.
    kit.cyl("HipHub", 8, 0.22, 0.22, 0.13, "BodyPBR", cell="gold_dark", parent=B,
            loc=(0, 0, 1.62))
    kit.cyl("HipHubCap", 8, 0.17, 0.13, 0.10, "BodyPBR", cell="porcelain_trim", parent=B,
            loc=(0, 0, 1.70))
    for name, p in (("HipArmL", (0.38, 0, 1.62)), ("HipArmR", (-0.38, 0, 1.62)),
                    ("HipArmBack", (0, 0.42, 1.62))):
        kit.between(name, (0, 0, 1.62), p, 0.055, 0.042, 6, "BodyPBR", cell="porcelain",
                    parent=B)
        kit.octa(name + "Joint", 0.080, "BodyPBR", cell="gold_bright", parent=B, loc=p)
    kit.octa("HubBuckle", 0.065, "OwnerAccent", parent=B, loc=(0, -0.225, 1.62),
             shape_scale=(1.0, 0.4, 1.0))

    # Tower base / lower lantern tier.
    kit.cyl("TowerNeck", 8, 0.16, 0.20, 0.24, "BodyPBR", cell="porcelain_dark", parent=B,
            loc=(0, 0, 1.84))
    kit.cyl("TowerCollar", 8, 0.285, 0.285, 0.05, "OwnerSecondary", parent=B,
            loc=(0, 0, 1.76))
    kit.cyl("LanternTier", 8, 0.27, 0.25, 0.62, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 2.02), smooth=True)
    for i in range(4):
        a = math.pi * 0.25 + i * math.pi * 0.5
        kit.box(f"LanternRib{i}", (0.055, 0.055, 0.60), "BodyPBR", cell="porcelain_trim",
                parent=B, loc=(0.245 * math.cos(a), 0.245 * math.sin(a), 2.02),
                rot=(0, 0, a))
    kit.cyl("LanternBandLow", 8, 0.295, 0.295, 0.055, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 1.735))
    kit.cyl("LanternBandHigh", 8, 0.278, 0.278, 0.055, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 2.295))
    _window(kit, "LanternFront", 0.16, 0.38, B, (0, -0.252, 1.83), depth=0.05,
            frame_cell="gold", glass_mat="EmissiveAccent", glass_cell=None)
    for i, z in enumerate((1.98, 2.09)):
        kit.box(f"LanternLouver{i}", (0.165, 0.032, 0.02), "BodyPBR", cell="gold_bright",
                parent=B, loc=(0, -0.282, z))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _window(kit, f"LanternSide{tag}", 0.11, 0.30, B, (s * 0.248, 0, 1.86),
                rot=(0, 0, s * math.pi / 2), depth=0.05, frame_cell="gold",
                glass_mat="BodyPBR", glass_cell="glass")

    # Plum cloth mantle and team-primary pennants.
    kit.cyl("ClothMantle", 8, 0.30, 0.27, 0.14, "BodyPBR", cell="cloth", parent=B,
            loc=(0, 0, 2.315))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _censer_pennant(kit, f"TowerPennant{tag}", B, (s * 0.30, 0.0, 2.13),
                        rot=(0, 0, s * math.pi / 2), w=0.22, h=0.30,
                        mat="OwnerPrimary", depth=0.035)
        kit.octa(f"TowerPennantGem{tag}", 0.035, "OwnerAccent", parent=B,
                 loc=(s * 0.33, 0.0, 2.22), shape_scale=(0.5, 0.9, 1.0))

    # Flared cathedral roof, upper lantern and spire.
    kit.cyl("RoofLower", 8, 0.37, 0.22, 0.16, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 2.40))
    kit.cyl("RoofLowerGold", 8, 0.365, 0.365, 0.035, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 2.33))
    kit.cyl("UpperLantern", 8, 0.17, 0.13, 0.30, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 2.62), smooth=True)
    _window(kit, "UpperWindow", 0.085, 0.19, B, (0, -0.158, 2.52), depth=0.04,
            frame_cell="gold", glass_mat="EmissiveAccent", glass_cell=None)
    kit.cyl("SpireBase", 8, 0.19, 0.10, 0.07, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 2.45))
    kit.cyl("Spire", 8, 0.18, 0.012, 0.15, "BodyPBR", cell="porcelain_dark", parent=B,
            loc=(0, 0, 2.845))
    kit.octa("SpireFinial", 0.045, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, 0, 2.945), shape_scale=(0.8, 0.8, 1.2))
    _ring(kit, "SpireHalo", 0.17, 0.018, "BodyPBR", B, loc=(0, 0, 2.76),
          cell="gold_bright", seg=12)

    # Side hanging censers on chains.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _chain(kit, f"SideCenserChain{tag}", (s * 0.34, 0, 2.32), (s * 0.42, 0, 1.94),
               B, r=0.012)
        kit.ico(f"SideCenserUrn{tag}", 1, 0.070, "BodyPBR", cell="porcelain", parent=B,
                loc=(s * 0.42, 0, 1.88))
        kit.cyl(f"SideCenserCap{tag}", 6, 0.086, 0.036, 0.05, "BodyPBR", cell="gold",
                parent=B, loc=(s * 0.42, 0, 1.955))
        kit.octa(f"SideCenserGlow{tag}", 0.034, "EmissiveGlow", parent=B,
                 loc=(s * 0.42, 0, 1.80))

    # Spinning prism ring orbiting the lantern (Spin).
    sp = kit.make_spin((0, 0, 2.04))
    _ring(kit, "PrismOrbitRing", 0.35, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          cell="gold_bright", seg=16)
    _ring(kit, "PrismOrbitTilt", 0.32, 0.014, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0.35, 0, 0), cell="gold", seg=12)
    for i in range(6):
        a = i * math.pi / 3.0
        kit.octa(f"PrismOrbitGem{i}", 0.038,
                 "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=sp,
                 loc=(0.35 * math.cos(a), 0.35 * math.sin(a), 0.0),
                 shape_scale=(1.0, 1.0, 0.85))

    # Hanging bell-censer weapon with central obsidian prism and downward beam muzzle.
    kit.weapon.location = (0, 0, 1.62)
    W = kit.weapon
    kit.between("BellSuspension", (0, 0, 0), (0, 0, -0.26), 0.022, 0.022, 6, "BodyPBR",
                cell="gold", parent=W)
    kit.octa("BellSuspensionKnob", 0.055, "BodyPBR", cell="gold_bright", parent=W,
             loc=(0, 0, -0.20), shape_scale=(0.9, 0.9, 0.7))
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        _chain(kit, f"BellChain{i}", (0.19 * math.cos(a), 0.19 * math.sin(a), -0.14),
               (0.275 * math.cos(a), 0.275 * math.sin(a), -0.62), W, r=0.010)
    kit.cyl("BellCanopy", 8, 0.14, 0.06, 0.10, "BodyPBR", cell="gold", parent=W,
            loc=(0, 0, -0.28))
    kit.cyl("BellBody", 10, 0.30, 0.11, 0.34, "BodyPBR", cell="porcelain", parent=W,
            loc=(0, 0, -0.46), smooth=True)
    _ring(kit, "BellRim", 0.30, 0.028, "BodyPBR", W, loc=(0, 0, -0.63),
          cell="gold_bright", seg=16)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.box(f"BellRib{i}", (0.035, 0.035, 0.30), "BodyPBR", cell="gold", parent=W,
                loc=(0.20 * math.cos(a), 0.20 * math.sin(a), -0.46),
                rot=(0.38 * math.sin(a), -0.38 * math.cos(a), 0))
    kit.cyl("BellLens", 10, 0.20, 0.20, 0.03, "EmissiveGlow", parent=W, loc=(0, 0, -0.605))
    # Central obsidian focusing prism hanging below the bell.
    kit.octa("FocusPrism", 0.125, "BodyPBR", cell="metal_dark", parent=W,
             loc=(0, 0, -0.75), shape_scale=(1.0, 1.0, 1.55))
    kit.ico("FocusCore", 1, 0.062, "EmissiveGlow", parent=W, loc=(0, 0, -0.75))
    _ring(kit, "PrismRing", 0.165, 0.015, "BodyPBR", W, loc=(0, 0, -0.75),
          cell="gold_bright", seg=12)
    kit.octa("FocusBeamTip", 0.045, "OwnerAccent", parent=W, loc=(0, 0, -0.86),
             shape_scale=(0.8, 0.8, 1.2))
    kit.muzzle.location = (0, 0, -0.88)


# ---------------------------------------------------------------------------
# rorgh.herald - Area-Denial Orb
# ---------------------------------------------------------------------------


def build_herald(kit):
    B = kit.body

    # Bottom finial, stem and flared lotus-cup cradle.
    kit.octa("CradleFinial", 0.12, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, 0, 0.30), shape_scale=(0.9, 0.9, 1.1))
    kit.cyl("CradleStem", 8, 0.07, 0.15, 0.32, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 0.46), smooth=True)
    kit.cyl("CradleKnop", 8, 0.16, 0.16, 0.05, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0, 0.63))
    kit.cyl("CradleBowl", 12, 0.18, 0.60, 0.48, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 0.98), smooth=True)
    kit.cyl("BowlTeamBand", 12, 0.555, 0.585, 0.06, "OwnerSecondary", parent=B,
            loc=(0, 0, 1.16))
    _ring(kit, "BowlRimGold", 0.59, 0.032, "BodyPBR", B, loc=(0, 0, 1.225),
          cell="gold", seg=16)
    kit.cyl("BowlBasin", 12, 0.50, 0.50, 0.05, "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, 0, 1.215))

    # Inverted lotus petals cradling the orb.
    for i in range(8):
        a = i * math.pi / 4.0
        kit.octa(f"LotusPetalOuter{i}", 0.34, "BodyPBR",
                 cell="porcelain" if i % 2 == 0 else "porcelain_trim",
                 parent=B, loc=(0.68 * math.cos(a), 0.68 * math.sin(a), 1.40),
                 rot=(0, 0.55, a), shape_scale=(0.50, 0.12, 1.0))
    for i in range(8):
        a = i * math.pi / 4.0 + math.pi / 8.0
        kit.octa(f"LotusPetalInner{i}", 0.27, "BodyPBR",
                 cell="gold_bright" if i % 2 == 0 else "gold",
                 parent=B, loc=(0.56 * math.cos(a), 0.56 * math.sin(a), 1.28),
                 rot=(0, 0.20, a), shape_scale=(0.42, 0.11, 1.0))
    # Hanging glowing censer droplets under the rim.
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        cx, cy = 0.62 * math.cos(a), 0.62 * math.sin(a)
        _chain(kit, f"DropChain{i}", (cx * 0.95, cy * 0.95, 1.18),
               (cx, cy, 0.99), B, r=0.010)
        kit.octa(f"DropCap{i}", 0.048, "BodyPBR", cell="gold", parent=B,
                 loc=(cx, cy, 0.975), shape_scale=(1.0, 1.0, 0.8))
        kit.octa(f"DropGlow{i}", 0.045, "EmissiveGlow", parent=B,
                 loc=(cx, cy, 0.92), shape_scale=(0.85, 0.85, 1.25))

    # Team-primary streamers hanging on the cradle front/back.
    _censer_pennant(kit, "CradleStreamerF", B, (0, -0.555, 1.04), w=0.28, h=0.42,
                    mat="OwnerPrimary", depth=0.035)
    kit.box("CradleStreamerFTrim", (0.25, 0.04, 0.035), "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.585, 1.19))
    kit.octa("CradleStreamerFGem", 0.045, "OwnerAccent", parent=B,
             loc=(0, -0.595, 1.10), shape_scale=(1.0, 0.4, 1.2))
    _censer_pennant(kit, "CradleStreamerB", B, (0, 0.555, 1.04), rot=(0, 0, math.pi),
                    w=0.28, h=0.42, mat="OwnerPrimary", depth=0.035)
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _censer_pennant(kit, f"CradleSideCloth{tag}", B, (s * 0.565, 0.0, 1.05),
                        rot=(0, 0, s * math.pi / 2), w=0.26, h=0.38,
                        mat="BodyPBR", cell="cloth", depth=0.035)

    # Large pulsing stained-glass resonance sphere (Glow).
    kit.glow.location = (0, 0, 1.60)
    G = kit.glow
    kit.sphere("ResonanceOrb", 12, 8, 0.40, "EmissiveAccent", parent=G, loc=(0, 0, 0),
               smooth=True)
    _ring(kit, "OrbBandA", 0.405, 0.018, "BodyPBR", G, loc=(0, 0, 0), rot=(0.45, 0.20, 0),
          cell="gold_bright", seg=12)
    _ring(kit, "OrbBandB", 0.405, 0.014, "BodyPBR", G, loc=(0, 0, 0), rot=(-0.30, 0.90, 0.40),
          cell="gold", seg=12)
    gem_dirs = ((0.48, -0.72, 0.50), (-0.48, -0.72, 0.50), (0.0, -0.78, -0.62),
                (0.62, -0.60, -0.50), (-0.62, -0.60, -0.50), (0.05, -0.99, 0.02))
    for i, (dx, dy, dz) in enumerate(gem_dirs):
        kit.octa(f"OrbFacet{i}", 0.055, "BodyPBR",
                 cell="glass" if i < 5 else "gold_bright", parent=G,
                 loc=(dx * 0.405, dy * 0.405, dz * 0.405),
                 rot=(0.4 * i, 0.3 * i, 0.2 * i), shape_scale=(1.0, 0.55, 1.0))

    # Orbiting gold rings and floating crown halo (Spin).
    sp = kit.make_spin((0, 0, 1.60))
    _ring(kit, "OrbitRingEquator", 0.60, 0.024, "BodyPBR", sp, loc=(0, 0, 0),
          cell="gold", seg=16)
    _ring(kit, "OrbitRingTilt", 0.50, 0.016, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0.95, 0, 0.20), cell="gold_bright", seg=12)
    for i in range(6):
        a = i * math.pi / 3.0
        kit.octa(f"OrbitBead{i}", 0.045,
                 "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "glass", parent=sp,
                 loc=(0.60 * math.cos(a), 0.60 * math.sin(a), 0.0),
                 shape_scale=(1.0, 1.0, 0.8))
    crown_tilt = 0.26
    _ring(kit, "CrownHalo", 0.26, 0.020, "BodyPBR", sp, loc=(0, 0, 0.56),
          rot=(crown_tilt, 0, 0), cell="gold_bright", seg=12)
    for i in range(4):
        a = i * math.pi * 0.5
        ray_loc, ray_rot = _tilted_ring_pose(0.34, a, crown_tilt, z=0.56, tangent=False)
        kit.box(f"CrownRay{i}", (0.13, 0.028, 0.030), "BodyPBR", cell="gold", parent=sp,
                loc=ray_loc, rot=ray_rot)
    gem_loc = _euler_point((0.0, 0.26, 0.0), rx=crown_tilt)
    kit.octa("CrownGem", 0.045, "OwnerAccent", parent=sp,
             loc=(gem_loc[0], gem_loc[1], 0.56 + gem_loc[2]), rot=(crown_tilt, 0, 0),
             shape_scale=(0.9, 0.9, 1.2))

    # Front focusing launch ring (Weapon + Muzzle).
    kit.weapon.location = (0, -0.14, 1.60)
    _ring(kit, "FocusRing", 0.30, 0.020, "BodyPBR", kit.weapon, loc=(0, -0.46, 0),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=12)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.octa(f"FocusProng{i}", 0.052, "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold", parent=kit.weapon,
                 loc=(0.30 * math.sin(a), -0.46, 0.30 * math.cos(a)),
                 shape_scale=(0.55, 0.55, 1.0))
    kit.muzzle.location = (0, -0.54, 0)

    # Pendulum censer drops on LegL / LegR (required leg hooks).
    leg_l, leg_r = kit.make_legs(hip_x=0.62, hip_z=1.16)
    for leg, tag in ((leg_l, "L"), (leg_r, "R")):
        _chain(kit, f"PendulumChain{tag}", (0, 0, 0), (0, 0, -0.26), leg, r=0.012)
        kit.ico(f"PendulumBob{tag}", 1, 0.050, "BodyPBR", cell="gold", parent=leg,
                loc=(0, 0, -0.31))
        kit.octa(f"PendulumGlow{tag}", 0.040, "EmissiveGlow", parent=leg,
                 loc=(0, 0, -0.38))


# ---------------------------------------------------------------------------
# rorgh.hymn - Long-Range Artillery (pipe-organ catamaran)
# ---------------------------------------------------------------------------


def build_hymn(kit):
    B = kit.body

    # Twin elongated porcelain hull-pontoons.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        hx = s * 0.82
        kit.sphere(f"Pontoon{tag}", 10, 6, 0.24, "BodyPBR", cell="porcelain", parent=B,
                   loc=(hx, 0.05, 0.96), scale=(0.95, 4.2, 0.82), smooth=True)
        kit.box(f"PontoonKeel{tag}", (0.16, 1.25, 0.08), "BodyPBR", cell="metal_dark",
                parent=B, loc=(hx, 0.05, 0.79))
        kit.box(f"PontoonSpine{tag}", (0.06, 1.55, 0.05), "BodyPBR", cell="gold", parent=B,
                loc=(hx, 0.05, 1.15))
        kit.box(f"PontoonSideTrim{tag}", (0.03, 1.45, 0.045), "BodyPBR", cell="gold",
                parent=B, loc=(hx + s * 0.215, 0.05, 0.99))
        kit.cyl(f"PontoonProw{tag}", 6, 0.085, 0.012, 0.34, "BodyPBR", cell="gold_bright",
                parent=B, loc=(hx, -1.05, 0.98), rot=(math.pi / 2, 0, 0))
        kit.prism_xz(f"ProwCrest{tag}", _lancet_pts(0.20, 0.42, 0.62), 0.06, "BodyPBR",
                     cell="porcelain", parent=B, loc=(hx, -0.74, 1.06))
        kit.octa(f"ProwCrestTip{tag}", 0.050, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(hx, -0.74, 1.50), shape_scale=(0.8, 0.5, 1.2))
        # Wide team-primary banner band on the outer hull side.
        kit.box(f"HullBanner{tag}", (0.028, 0.80, 0.22), "OwnerPrimary", parent=B,
                loc=(hx + s * 0.232, 0.05, 0.96))
        kit.box(f"HullBannerTrimT{tag}", (0.035, 0.84, 0.032), "OwnerSecondary", parent=B,
                loc=(hx + s * 0.238, 0.05, 1.085))
        kit.box(f"HullBannerTrimB{tag}", (0.035, 0.84, 0.032), "OwnerSecondary", parent=B,
                loc=(hx + s * 0.238, 0.05, 0.835))
        kit.octa(f"HullBannerSeal{tag}", 0.050, "OwnerAccent", parent=B,
                 loc=(hx + s * 0.255, 0.05, 0.96), shape_scale=(0.4, 1.0, 1.2))
        # Stern fin ornament.
        kit.prism_xz(f"SternFin{tag}", _lancet_pts(0.16, 0.26, 0.60), 0.06, "BodyPBR",
                     cell="porcelain_trim", parent=B, loc=(hx, 0.88, 1.10))

    # Central deck/bridge and cathedral connecting arches.
    kit.box("Deck", (1.34, 1.30, 0.10), "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0.15, 0.99), bevel=0.015)
    kit.box("DeckBelly", (0.80, 0.95, 0.16), "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, 0.15, 0.86), bevel=0.02)
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"DeckRail{tag}", (0.045, 1.22, 0.045), "OwnerSecondary", parent=B,
                loc=(s * 0.63, 0.15, 1.055))
        for j, y in enumerate((-0.34, 0.20, 0.74)):
            kit.cyl(f"DeckPost{tag}{j}", 6, 0.032, 0.026, 0.14, "BodyPBR", cell="gold",
                    parent=B, loc=(s * 0.63, y, 1.12))
            kit.octa(f"DeckPostTip{tag}{j}", 0.032, "BodyPBR", cell="gold_bright", parent=B,
                     loc=(s * 0.63, y, 1.20), shape_scale=(0.8, 0.8, 1.0))
    arch_pts = [(-0.74, 0.96), (-0.60, 1.18), (-0.32, 1.32), (0.0, 1.36), (0.32, 1.32),
                (0.60, 1.18), (0.74, 0.96), (0.58, 1.02), (0.30, 1.18), (0.0, 1.23),
                (-0.30, 1.18), (-0.58, 1.02)]
    for i, y in enumerate((-0.28, 0.58)):
        kit.prism_xz(f"BridgeArch{i}", arch_pts, 0.14, "BodyPBR", cell="porcelain", parent=B,
                     loc=(0, y, 0))
        kit.octa(f"ArchKeystone{i}", 0.060, "OwnerAccent", parent=B, loc=(0, y - 0.09, 1.345),
                 shape_scale=(0.9, 0.5, 1.1))

    # Organ loft base, porcelain cheeks and cloth valance.
    kit.box("OrganCase", (1.34, 0.36, 0.18), "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0.30, 1.09), bevel=0.012)
    kit.box("OrganCaseGold", (1.38, 0.40, 0.035), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.30, 1.185))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.prism_xz(f"OrganCheek{tag}", _lancet_pts(0.20, 0.40, 0.62), 0.22, "BodyPBR",
                     cell="porcelain_trim", parent=B, loc=(s * 0.66, 0.30, 1.04))
        kit.octa(f"OrganCheekTip{tag}", 0.050, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.66, 0.30, 1.46), shape_scale=(0.8, 0.7, 1.2))
    kit.box("OrganValance", (1.02, 0.04, 0.20), "BodyPBR", cell="cloth", parent=B,
            loc=(0, 0.085, 1.07))
    kit.box("OrganValanceTrim", (1.04, 0.045, 0.03), "BodyPBR", cell="gold_bright", parent=B,
            loc=(0, 0.082, 0.965))
    kit.octa("OrganValanceSeal", 0.045, "OwnerAccent", parent=B, loc=(0, 0.062, 1.07),
             shape_scale=(1.0, 0.35, 1.3))

    # Suspended ventral emitter keel + spinning stabilizer ring + glow halo.
    kit.cyl("VentralSpire", 8, 0.06, 0.22, 0.24, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0.15, 0.68), smooth=True)
    kit.cyl("VentralSpireCollar", 8, 0.24, 0.24, 0.045, "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.15, 0.79))
    kit.cyl("GlowStem", 6, 0.034, 0.034, 0.28, "EmissiveGlow", parent=B, loc=(0, 0.15, 0.43))

    sp = kit.make_spin((0, 0.15, 0.30))
    _ring(kit, "StabilizerRing", 0.50, 0.028, "BodyPBR", sp, loc=(0, 0, 0),
          cell="gold_bright", seg=16)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.box(f"StabilizerFin{i}", (0.22, 0.04, 0.026), "BodyPBR", cell="gold", parent=sp,
                loc=(0.60 * math.cos(a), 0.60 * math.sin(a), 0), rot=(0, 0, a))
    for i in range(2):
        a = i * math.pi
        kit.octa(f"StabilizerGem{i}", 0.050, "OwnerAccent", parent=sp,
                 loc=(0.50 * math.cos(a), 0.50 * math.sin(a), 0), shape_scale=(1.0, 1.0, 0.7))

    kit.glow.location = (0, 0.15, 0.30)
    _ring(kit, "UnderGlowRing", 0.34, 0.020, "EmissiveGlow", kit.glow, loc=(0, 0, 0), seg=16)
    kit.ico("UnderGlowCore", 1, 0.075, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))

    # Stabilizer fins on LegL / LegR (required leg hooks).
    leg_l, leg_r = kit.make_legs(hip_x=0.56, hip_z=0.84)
    fin_pts = [(-0.16, 0.02), (0.16, 0.02), (0.20, -0.10), (0.02, -0.36), (-0.10, -0.28),
               (-0.22, -0.12)]
    for leg, s, tag in ((leg_l, 1.0, "L"), (leg_r, -1.0, "R")):
        kit.prism_xz(f"StabilizerFin{tag}", fin_pts, 0.06, "BodyPBR", cell="porcelain",
                     parent=leg, loc=(0, 0, 0.0))
        kit.octa(f"StabilizerFinTip{tag}", 0.048, "BodyPBR", cell="gold_bright", parent=leg,
                 loc=(0.02, 0, -0.375), shape_scale=(0.8, 0.6, 1.2))
        kit.box(f"StabilizerFinBand{tag}", (0.20, 0.075, 0.04), "OwnerSecondary", parent=leg,
                loc=(0, 0, 0.005))

    # Seven ascending golden acoustic organ-barrels angled skyward (Weapon + Muzzle).
    kit.weapon.location = (0, 0.30, 1.16)
    W = kit.weapon
    tilt = 0.40
    d = (0.0, -math.sin(tilt), math.cos(tilt))
    xs = [-0.63 + i * 0.21 for i in range(7)]
    lengths = [0.58, 0.70, 0.82, 0.94, 1.06, 1.18, 1.30]
    for i, (x, L) in enumerate(zip(xs, lengths)):
        cz = L * 0.5 * d[2]
        cy = L * 0.5 * d[1]
        kit.cyl(f"OrganPipe{i}", 8, 0.060, 0.085, L, "BodyPBR",
                cell="gold" if i % 2 == 0 else "gold_bright", parent=W,
                loc=(x, cy, cz), rot=(tilt, 0, 0))
        kit.cyl(f"OrganPipeBell{i}", 8, 0.088, 0.105, 0.07, "BodyPBR", cell="gold_bright",
                parent=W, loc=(x, (L - 0.01) * d[1], (L - 0.01) * d[2]), rot=(tilt, 0, 0))
        kit.octa(f"OrganPipeBore{i}", 0.070, "BodyPBR", cell="metal_dark", parent=W,
                 loc=(x, (L + 0.02) * d[1], (L + 0.02) * d[2]), rot=(tilt, 0, 0),
                 shape_scale=(1.0, 1.0, 0.25))
        kit.box(f"OrganPipeMouth{i}", (0.075, 0.03, 0.10), "BodyPBR", cell="gold_dark",
                parent=W, loc=(x, 0.055 * L * d[1] - 0.083, 0.10 * L * d[2] + 0.06),
                rot=(tilt, 0, 0))
    # Team accent collar on the centre pipe.
    kit.octa("OrganPipeSeal", 0.050, "OwnerAccent", parent=W,
             loc=(0.0, 0.92 * d[1] - 0.090, 0.92 * d[2]), shape_scale=(1.0, 0.5, 1.0))
    kit.muzzle.location = (0.0, -0.42, 0.90)


# ---------------------------------------------------------------------------
# rorgh.seraph - Air Superiority (six-winged starfighter)
# ---------------------------------------------------------------------------


def _mirror_pts(pts, s):
    return [(x * s, y) for x, y in pts]


def build_seraph(kit):
    B = kit.body

    # Sleek spear-like porcelain fuselage.
    kit.sphere("Fuselage", 12, 8, 0.20, "BodyPBR", cell="porcelain", parent=B,
               loc=(0, 0.05, 1.04), scale=(0.95, 3.9, 0.95), smooth=True)
    kit.box("BellyPlate", (0.18, 1.15, 0.07), "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, 0.06, 0.88))
    kit.box("SpineFiligree", (0.045, 1.15, 0.035), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.08, 1.235))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"SideTrim{tag}", (0.030, 0.40, 0.050), "OwnerSecondary", parent=B,
                loc=(s * 0.185, 0.22, 1.06))
        kit.box(f"Intake{tag}", (0.050, 0.30, 0.085), "BodyPBR", cell="metal_dark", parent=B,
                loc=(s * 0.172, 0.05, 1.03))
        kit.octa(f"WingRootGem{tag}", 0.045, "OwnerAccent", parent=B,
                 loc=(s * 0.215, 0.18, 1.19), shape_scale=(0.7, 1.0, 0.8))
        kit.box(f"WingRootCuff{tag}", (0.09, 0.28, 0.045), "OwnerSecondary", parent=B,
                loc=(s * 0.215, 0.20, 1.16), rot=(0, s * 0.25, 0))

    # Cockpit head with glowing golden visor slits.
    kit.sphere("Cockpit", 10, 6, 0.155, "BodyPBR", cell="porcelain", parent=B,
               loc=(0, -0.27, 1.25), scale=(0.82, 1.32, 0.86), smooth=True)
    kit.box("VisorBand", (0.245, 0.075, 0.075), "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, -0.455, 1.255))
    kit.box("VisorBrow", (0.265, 0.05, 0.034), "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.425, 1.315))
    kit.octa("BrowCrest", 0.042, "OwnerAccent", parent=B, loc=(0, -0.435, 1.36),
             shape_scale=(0.8, 0.8, 1.2))
    kit.box("CockpitCrest", (0.030, 0.24, 0.040), "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.10, 1.385))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"VisorSlit{tag}", (0.088, 0.030, 0.030), "EmissiveGlow", parent=B,
                loc=(s * 0.070, -0.495, 1.255), rot=(0, s * 0.16, 0))

    # Prow socket.
    kit.cyl("ProwSocketCollar", 8, 0.17, 0.17, 0.08, "BodyPBR", cell="porcelain_trim",
            parent=B, loc=(0, -0.62, 1.03), rot=(math.pi / 2, 0, 0))
    kit.cyl("ProwSocketGold", 8, 0.155, 0.13, 0.14, "BodyPBR", cell="gold", parent=B,
            loc=(0, -0.68, 1.03), rot=(math.pi / 2, 0, 0))

    # Sharp golden lance prow (Weapon + Muzzle).
    kit.weapon.location = (0, -0.72, 1.04)
    W = kit.weapon
    kit.cyl("LanceBlade", 8, 0.135, 0.012, 0.78, "BodyPBR", cell="gold_bright", parent=W,
            loc=(0, -0.39, 0), rot=(math.pi / 2, 0, 0))
    _ring(kit, "LanceCollar", 0.145, 0.022, "BodyPBR", W, loc=(0, -0.06, 0),
          rot=(math.pi / 2, 0, 0), cell="gold", seg=12)
    kit.box("LanceGlow", (0.024, 0.36, 0.024), "EmissiveGlow", parent=W,
            loc=(0, -0.26, 0.095))
    kit.box("LanceGlowSide", (0.024, 0.30, 0.022), "EmissiveGlow", parent=W,
            loc=(0, -0.26, -0.085))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        barb = _mirror_pts([(0.05, -0.10), (0.24, 0.06), (0.21, 0.18), (0.04, 0.04)], s)
        kit.prism_xy(f"LanceBarb{tag}", barb, 0.045, "BodyPBR", cell="gold", parent=W,
                     loc=(0, -0.06, 0), rot=(0, 0, 0))
    kit.muzzle.location = (0, -0.82, 0)

    # Tail fin, tailplanes and engine glow.
    kit.prism_xz("TailFin", [(0.0, 0.0), (0.36, 0.02), (0.58, 0.36), (0.50, 0.52),
                             (0.34, 0.30), (0.06, 0.14)], 0.055, "BodyPBR", cell="porcelain",
                 parent=B, loc=(0, 0.48, 1.14), rot=(0, 0, math.pi / 2))
    kit.octa("TailFinTip", 0.055, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, 0.99, 1.60), shape_scale=(0.6, 0.6, 1.2))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        tp = _mirror_pts([(0.0, 0.08), (0.40, 0.16), (0.46, 0.28), (0.08, 0.22)], s)
        kit.prism_xy(f"TailPlane{tag}", tp, 0.045, "BodyPBR", cell="glass", parent=B,
                     loc=(0, 0.68, 1.02))
    kit.cyl("EngineRing", 8, 0.09, 0.09, 0.05, "BodyPBR", cell="gold_dark", parent=B,
            loc=(0, 0.84, 1.04), rot=(math.pi / 2, 0, 0))
    kit.octa("EngineGlow", 0.070, "EmissiveGlow", parent=B, loc=(0, 0.88, 1.04),
             shape_scale=(1.0, 1.5, 1.0))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.octa(f"ThrusterGlow{tag}", 0.040, "EmissiveGlow", parent=B,
                 loc=(s * 0.12, 0.81, 1.07), shape_scale=(0.9, 1.4, 0.9))

    # Ventral keel skid (sets grounded-hover lift line).
    kit.prism_xz("VentralKeel", [(0.0, 0.0), (0.62, 0.02), (0.98, -0.40), (0.74, -0.28),
                                 (0.46, -0.64), (0.22, -0.40)], 0.055, "BodyPBR",
                 cell="porcelain", parent=B, loc=(0, -0.05, 0.86), rot=(0, 0, math.pi / 2))
    kit.octa("KeelTipGold", 0.045, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, 0.37, 0.25), shape_scale=(0.6, 0.9, 1.2))

    # Halo: crossed golden halo rings + pulsing inner ring (Spin / Glow).
    sp = kit.make_spin((0, 0.08, 1.66))
    _ring(kit, "HaloRingXZ", 0.40, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(math.pi / 2, 0, 0), cell="gold", seg=16)
    _ring(kit, "HaloRingYZ", 0.40, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0, math.pi / 2, 0), cell="gold", seg=16)
    _ring(kit, "HaloRingFlat", 0.28, 0.016, "BodyPBR", sp, loc=(0, 0, 0),
          cell="gold_bright", seg=12)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.box(f"HaloRay{i}", (0.03, 0.026, 0.13), "BodyPBR", cell="gold_bright", parent=sp,
                loc=(0.34 * math.cos(a), 0.34 * math.sin(a), 0), rot=(0, 0, a + math.pi / 2))
    kit.glow.location = (0, 0.08, 1.66)
    _ring(kit, "HaloGlowRing", 0.26, 0.016, "EmissiveGlow", kit.glow, loc=(0, 0, 0), seg=12)
    kit.ico("HaloGlowOrb", 1, 0.058, "EmissiveGlow", parent=kit.glow, loc=(0, 0, 0))

    # Six wings: outer pair on WingL / WingR + two static pairs.
    wing_l, wing_r = kit.make_wings(x=0.21, y=0.20, z=1.08)
    outer_main = [(0.0, -0.30), (0.34, -0.36), (0.86, -0.12), (1.16, 0.34), (1.06, 0.44),
                  (0.70, 0.22), (0.32, 0.20), (0.0, 0.16)]
    outer_lead = [(0.0, -0.30), (0.34, -0.36), (0.86, -0.12), (1.16, 0.34), (1.10, 0.38),
                  (0.80, -0.06), (0.30, -0.28), (0.0, -0.24)]
    outer_feath1 = [(0.28, 0.15), (0.82, 0.20), (1.20, 0.58), (1.06, 0.66), (0.62, 0.38),
                    (0.22, 0.26)]
    outer_feath2 = [(0.18, 0.08), (0.64, 0.10), (1.02, 0.42), (0.92, 0.48), (0.50, 0.26),
                    (0.12, 0.17)]
    outer_feath3 = [(0.05, 0.04), (0.42, 0.02), (0.72, 0.24), (0.64, 0.30), (0.34, 0.16),
                    (0.02, 0.12)]
    for wing, s, tag in ((wing_l, 1.0, "L"), (wing_r, -1.0, "R")):
        ry = -s * 0.20
        kit.prism_xy(f"WingMain{tag}", _mirror_pts(outer_main, s), 0.050, "BodyPBR",
                     cell="porcelain", parent=wing, loc=(0, 0, 0), rot=(0, ry, 0))
        kit.prism_xy(f"WingLead{tag}", _mirror_pts(outer_lead, s), 0.058, "BodyPBR",
                     cell="gold_bright", parent=wing, loc=(0, 0, 0), rot=(0, ry, 0))
        kit.prism_xy(f"WingFeatherA{tag}", _mirror_pts(outer_feath1, s), 0.040,
                     "OwnerPrimary", parent=wing, loc=(0, 0.02, 0.015), rot=(0, ry - s * 0.04, 0))
        kit.prism_xy(f"WingFeatherB{tag}", _mirror_pts(outer_feath2, s), 0.044, "BodyPBR",
                     cell="glass", parent=wing, loc=(0, 0.0, -0.012), rot=(0, ry - s * 0.02, 0))
        kit.prism_xy(f"WingFeatherC{tag}", _mirror_pts(outer_feath3, s), 0.048, "BodyPBR",
                     cell="gold", parent=wing, loc=(0, -0.01, 0.02), rot=(0, ry + s * 0.02, 0))

    mid_main = [(0.0, -0.24), (0.26, -0.28), (0.66, -0.08), (0.90, 0.30), (0.82, 0.38),
                (0.54, 0.16), (0.24, 0.16), (0.0, 0.12)]
    mid_lead = [(0.0, -0.24), (0.26, -0.28), (0.66, -0.08), (0.90, 0.30), (0.84, 0.33),
                (0.62, -0.02), (0.24, -0.21), (0.0, -0.19)]
    mid_feath = [(0.20, 0.12), (0.60, 0.14), (0.92, 0.46), (0.82, 0.52), (0.44, 0.30),
                 (0.16, 0.22)]
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        ry = -s * 0.30
        kit.prism_xy(f"MidWingMain{tag}", _mirror_pts(mid_main, s), 0.045, "BodyPBR",
                     cell="porcelain", parent=B, loc=(s * 0.19, 0.48, 1.15), rot=(0, ry, 0))
        kit.prism_xy(f"MidWingLead{tag}", _mirror_pts(mid_lead, s), 0.052, "BodyPBR",
                     cell="gold_bright", parent=B, loc=(s * 0.19, 0.48, 1.15), rot=(0, ry, 0))
        kit.prism_xy(f"MidWingFeather{tag}", _mirror_pts(mid_feath, s), 0.040, "BodyPBR",
                     cell="glass", parent=B, loc=(s * 0.19, 0.49, 1.16), rot=(0, ry - s * 0.03, 0))

    top_main = [(0.0, -0.18), (0.20, -0.22), (0.48, -0.04), (0.66, 0.26), (0.58, 0.32),
                (0.38, 0.12), (0.16, 0.12), (0.0, 0.08)]
    top_lead = [(0.0, -0.18), (0.20, -0.22), (0.48, -0.04), (0.66, 0.26), (0.61, 0.29),
                (0.44, 0.01), (0.18, -0.15), (0.0, -0.13)]
    top_feath = [(0.14, 0.08), (0.44, 0.10), (0.66, 0.38), (0.58, 0.42), (0.30, 0.22),
                 (0.10, 0.18)]
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        ry = -s * 0.52
        kit.prism_xy(f"TopWingMain{tag}", _mirror_pts(top_main, s), 0.040, "BodyPBR",
                     cell="porcelain_trim", parent=B, loc=(s * 0.16, 0.66, 1.28), rot=(0, ry, 0))
        kit.prism_xy(f"TopWingLead{tag}", _mirror_pts(top_lead, s), 0.047, "BodyPBR",
                     cell="gold_bright", parent=B, loc=(s * 0.16, 0.66, 1.28), rot=(0, ry, 0))
        kit.prism_xy(f"TopWingFeather{tag}", _mirror_pts(top_feath, s), 0.036, "BodyPBR",
                     cell="glass", parent=B, loc=(s * 0.16, 0.67, 1.29), rot=(0, ry - s * 0.03, 0))


# ---------------------------------------------------------------------------
# rorgh.shepherd - Transport / Forward Relay (sanctuary-barge)
# ---------------------------------------------------------------------------


def build_shepherd(kit):
    B = kit.body

    # Open luminescent underside cradle + porcelain sanctuary bowl.
    kit.sphere("UnderGlowOrb", 10, 5, 0.12, "EmissiveGlow", parent=B,
               loc=(0, 0, 0.29), scale=(2.1, 2.1, 0.75), smooth=True)
    _ring(kit, "UnderGlowRing", 0.30, 0.022, "BodyPBR", B, loc=(0, 0, 0.36),
          cell="gold_bright", seg=12)
    kit.cyl("UnderKeel", 8, 0.05, 0.20, 0.22, "BodyPBR", cell="gold_dark", parent=B,
            loc=(0, 0, 0.52))
    kit.cyl("CradleBowl", 12, 0.26, 0.72, 0.34, "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0, 0.82), smooth=True)
    kit.cyl("CradleTeamBand", 12, 0.68, 0.72, 0.055, "OwnerSecondary", parent=B,
            loc=(0, 0, 0.945))
    _ring(kit, "CradleRim", 0.70, 0.030, "BodyPBR", B, loc=(0, 0, 0.99),
          cell="gold", seg=16)
    kit.cyl("CradleBasin", 12, 0.62, 0.62, 0.05, "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, 0, 1.005))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.octa(f"CradleFinial{tag}", 0.085, "BodyPBR", cell="gold_bright", parent=B,
                 loc=(s * 0.70, 0.05, 0.90), shape_scale=(0.8, 0.8, 1.1))
        kit.octa(f"CradleFinialF{tag}", 0.065, "BodyPBR", cell="gold", parent=B,
                 loc=(s * 0.28, -0.68, 0.86), shape_scale=(0.9, 0.8, 1.0))

    # Team-primary pennants hanging from the cradle rim.
    for i, deg in enumerate((-120.0, -60.0, 120.0, 60.0)):
        a = math.radians(deg)
        loc = (0.725 * math.cos(a), 0.725 * math.sin(a), 0.88)
        _censer_pennant(kit, f"CradlePennant{i}", B, loc, rot=(0, 0, a + math.pi / 2.0),
                        w=0.26, h=0.36, mat="OwnerPrimary", depth=0.035)
        kit.box(f"CradlePennantTrim{i}", (0.27, 0.04, 0.036), "BodyPBR", cell="gold",
                parent=B, loc=(loc[0] * 0.985, loc[1] * 0.985, 1.02),
                rot=(0, 0, a + math.pi / 2.0))
    kit.octa("CradlePennantGem", 0.045, "OwnerAccent", parent=B, loc=(0, -0.745, 0.92),
             shape_scale=(1.0, 0.4, 1.2))

    # Central vertical golden portal ring (Weapon + Muzzle) with glass veil.
    kit.weapon.location = (0, 0, 1.44)
    W = kit.weapon
    _ring(kit, "PortalRing", 0.48, 0.055, "BodyPBR", W, loc=(0, 0, 0),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=20)
    _ring(kit, "PortalInnerRing", 0.37, 0.018, "BodyPBR", W, loc=(0, -0.01, 0),
          rot=(math.pi / 2, 0, 0), cell="gold", seg=16)
    kit.cyl("PortalVeil", 16, 0.34, 0.34, 0.02, "BodyPBR", cell="glass", parent=W,
            loc=(0, 0.02, 0), rot=(math.pi / 2, 0, 0))
    for i in range(6):
        a = i * math.pi / 3.0
        kit.octa(f"PortalStud{i}", 0.048,
                 "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=W,
                 loc=(0.48 * math.sin(a), 0, 0.48 * math.cos(a)),
                 shape_scale=(0.9, 0.6, 0.9))
    kit.octa("PortalCrest", 0.060, "BodyPBR", cell="gold_bright", parent=W,
             loc=(0, 0, 0.56), shape_scale=(0.85, 0.5, 1.25))
    kit.muzzle.location = (0, -0.24, 0)

    # Pulsing portal heart (Glow).
    kit.glow.location = (0, 0, 1.44)
    G = kit.glow
    _ring(kit, "PortalGlowRing", 0.24, 0.028, "EmissiveGlow", G, loc=(0, -0.06, 0),
          rot=(math.pi / 2, 0, 0), seg=16)
    kit.ico("PortalGlowOrb", 1, 0.10, "EmissiveGlow", parent=G, loc=(0, -0.10, 0))
    for i in range(6):
        a = i * math.pi / 3.0
        kit.octa(f"PortalGlowSpark{i}", 0.045, "EmissiveGlow", parent=G,
                 loc=(0.31 * math.sin(a), -0.06, 0.31 * math.cos(a)))

    # Spinning astrolabe orbits around the portal (Spin).
    sp = kit.make_spin((0, 0, 1.44))
    ring_a_rot = (0.52, 0.0, 0.28)
    ring_b_rot = (-0.44, 0.0, -0.22)
    _ring(kit, "OrbitRingOuter", 0.74, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          rot=ring_a_rot, cell="gold", seg=16)
    _ring(kit, "OrbitRingTilt", 0.62, 0.017, "BodyPBR", sp, loc=(0, 0, 0),
          rot=ring_b_rot, cell="gold_bright", seg=16)
    for i in range(6):
        a = i * math.pi / 3.0
        bead = _euler_point((0.74 * math.cos(a), 0.74 * math.sin(a), 0.0),
                            rx=ring_a_rot[0], rz=ring_a_rot[2])
        kit.octa(f"OrbitRingBead{i}", 0.045,
                 "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=sp,
                 loc=bead, rot=ring_a_rot, shape_scale=(1.0, 1.0, 0.8))
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        bead = _euler_point((0.62 * math.cos(a), 0.62 * math.sin(a), 0.0),
                            rx=ring_b_rot[0], rz=ring_b_rot[2])
        kit.octa(f"OrbitRingBeadB{i}", 0.038, "BodyPBR", cell="gold_bright", parent=sp,
                 loc=bead, rot=ring_b_rot, shape_scale=(1.0, 1.0, 0.8))
    _ring(kit, "OrbitUnderRing", 0.34, 0.018, "BodyPBR", sp, loc=(0, 0, -0.95),
          cell="gold_bright", seg=12)

    # Twin curved white porcelain cathedral wings (WingL / WingR).
    wing_l, wing_r = kit.make_wings(x=0.78, y=0.06, z=1.22)
    wing_outline = [(-0.20, -0.30), (0.30, -0.04), (0.50, 0.30), (0.42, 0.66), (0.20, 0.98),
                    (0.08, 0.90), (0.12, 0.63), (0.14, 0.33), (-0.03, 0.08), (-0.20, -0.14)]
    wing_trim = [(0.22, -0.10), (0.36, 0.02), (0.50, 0.30), (0.42, 0.66), (0.20, 0.98),
                 (0.14, 0.92), (0.34, 0.64), (0.42, 0.30), (0.30, 0.02), (0.14, -0.12)]
    for wing, s, tag in ((wing_l, 1.0, "L"), (wing_r, -1.0, "R")):
        kit.prism_xz(f"CathedralWing{tag}", _mirror_pts(wing_outline, s), 0.12, "BodyPBR",
                     cell="porcelain", parent=wing, loc=(0, 0, 0))
        kit.prism_xz(f"CathedralWingTrim{tag}", _mirror_pts(wing_trim, s), 0.128, "BodyPBR",
                     cell="gold_bright", parent=wing, loc=(0, 0, 0))
        _window(kit, f"WingWindowMain{tag}", 0.13, 0.38, wing,
                (s * 0.24, 0.0, 0.22), depth=0.132, frame_cell="gold",
                glass_mat="BodyPBR", glass_cell="glass")
        _window(kit, f"WingWindowLow{tag}", 0.09, 0.20, wing,
                (s * 0.11, 0.0, -0.06), depth=0.132, frame_cell="gold",
                glass_mat="BodyPBR", glass_cell="glass")
        for face in (-1.0, 1.0):
            kit.octa(f"WingRootGem{tag}{'F' if face < 0 else 'B'}", 0.060, "OwnerAccent",
                     parent=wing, loc=(s * 0.0, face * 0.072, -0.10),
                     shape_scale=(1.0, 0.45, 1.2))


# ---------------------------------------------------------------------------
# rorgh.visitor - Detector / Scout (reliquary gimbal orb)
# ---------------------------------------------------------------------------


def build_visitor(kit):
    B = kit.body
    C = (0.0, 0.0, 1.42)

    # Faceted obsidian sensor orb + gold armillary ring.
    kit.ico("ObsidianOrb", 2, 0.40, "BodyPBR", cell="metal_dark", parent=B, loc=C,
            smooth=False)
    _ring(kit, "OrbArmillary", 0.408, 0.020, "BodyPBR", B, loc=C,
          rot=(0.25, math.pi / 2, 0), cell="gold", seg=16)

    # Constellation lines and gold stars draped over the orb surface.
    node_azel = [(-0.50, 0.46), (-0.14, 0.82), (0.36, 0.58), (0.68, 0.20),
                 (-0.78, 0.14), (0.20, -0.42), (-0.42, -0.34), (0.92, 0.46)]
    nodes = []
    for az, el in node_azel:
        ux = math.sin(az) * math.cos(el)
        uy = -math.cos(az) * math.cos(el)
        uz = math.sin(el)
        nodes.append((C[0] + ux * 0.414, C[1] + uy * 0.414, C[2] + uz * 0.414))
    for i, p in enumerate(nodes):
        kit.octa(f"ConstellationStar{i}", 0.042, "BodyPBR", cell="gold_bright", parent=B,
                 loc=p, shape_scale=(1.0, 0.7, 1.0))
    for i, (a, b) in enumerate(((0, 1), (1, 2), (2, 3), (0, 4), (0, 5), (4, 6), (3, 7))):
        _chain(kit, f"ConstellationLine{i}", nodes[a], nodes[b], B, cell="gold", r=0.010,
               verts=4)

    # Eye bezel + glass lens on the front of the orb.
    kit.cyl("EyeLens", 12, 0.20, 0.20, 0.035, "BodyPBR", cell="glass", parent=B,
            loc=(0, -0.365, 1.42), rot=(math.pi / 2, 0, 0))
    _ring(kit, "EyeBezel", 0.215, 0.022, "BodyPBR", B, loc=(0, -0.378, 1.42),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=16)

    # Pulsing iris (Glow): pupil, accent ring, team-primary ring.
    kit.glow.location = (0, -0.40, 1.42)
    G = kit.glow
    kit.ico("IrisPupil", 1, 0.085, "EmissiveGlow", parent=G, loc=(0, 0, 0))
    _ring(kit, "IrisAccentRing", 0.135, 0.018, "EmissiveAccent", G, loc=(0, 0.008, 0),
          rot=(math.pi / 2, 0, 0), seg=12)
    _ring(kit, "IrisTeamRing", 0.185, 0.020, "OwnerPrimary", G, loc=(0, 0.018, 0),
          rot=(math.pi / 2, 0, 0), seg=12)

    # Two counter-rotating gimbal systems (Spin / SpinInner).
    sp = kit.make_spin(C, inner=True)
    outer_tilt = 0.30
    gold_ring_rot = (0.95, 0.0, 0.25)
    _ring(kit, "OuterGimbalRing", 0.78, 0.030, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(outer_tilt, 0, 0), cell="porcelain", seg=20)
    _ring(kit, "OuterGimbalTilt", 0.68, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          rot=gold_ring_rot, cell="gold_bright", seg=16)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        arc_loc, arc_rot = _tilted_ring_pose(0.78, a, outer_tilt, tangent=True)
        kit.box(f"GimbalTeamArc{i}", (0.16, 0.042, 0.036), "OwnerPrimary", parent=sp,
                loc=arc_loc, rot=arc_rot)
    for i in range(4):
        a = i * math.pi * 0.5
        bead_loc, bead_rot = _tilted_ring_pose(0.78, a, outer_tilt, tangent=True)
        kit.octa(f"GimbalBead{i}", 0.048, "OwnerSecondary" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=sp,
                 loc=bead_loc, rot=bead_rot, shape_scale=(1.0, 1.0, 0.85))
    for i, a in enumerate((0.0, math.pi)):
        gem_loc = _euler_point((0.68 * math.cos(a), 0.68 * math.sin(a), 0.0),
                               rx=gold_ring_rot[0], rz=gold_ring_rot[2])
        kit.octa(f"GimbalAccentGem{i}", 0.050, "OwnerAccent", parent=sp,
                 loc=gem_loc, shape_scale=(1.0, 1.0, 0.8))

    spi = kit.spin_inner
    _ring(kit, "InnerGimbalXZ", 0.54, 0.020, "BodyPBR", spi, loc=(0, 0, 0),
          rot=(math.pi / 2, 0, 0), cell="gold", seg=16)
    _ring(kit, "InnerGimbalYZ", 0.54, 0.020, "BodyPBR", spi, loc=(0, 0, 0),
          rot=(0, math.pi / 2, 0.60), cell="porcelain", seg=16)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.octa(f"InnerGimbalGem{i}", 0.040, "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=spi,
                 loc=(0.54 * math.sin(a), 0.0, 0.54 * math.cos(a)),
                 shape_scale=(0.9, 0.7, 0.9))

    # WingL / WingR: small swept razor vane fins on the outer gimbal.
    wing_l, wing_r = kit.make_wings(x=0.80, y=0.0, z=1.42)
    vane_main = [(0.0, -0.14), (0.12, -0.22), (0.42, -0.02), (0.46, 0.14), (0.10, 0.12),
                 (0.0, 0.08)]
    vane_gold = [(0.0, -0.14), (0.12, -0.22), (0.42, -0.02), (0.46, 0.10), (0.38, 0.02),
                 (0.10, -0.16), (0.0, -0.09)]
    vane_team = [(0.06, 0.02), (0.14, -0.02), (0.36, 0.10), (0.32, 0.16), (0.10, 0.08)]
    for wing, s, tag in ((wing_l, 1.0, "L"), (wing_r, -1.0, "R")):
        ry = -s * 0.14
        kit.prism_xy(f"VaneMain{tag}", _mirror_pts(vane_main, s), 0.040, "BodyPBR",
                     cell="porcelain", parent=wing, loc=(0, 0, 0), rot=(0, ry, 0))
        kit.prism_xy(f"VaneGold{tag}", _mirror_pts(vane_gold, s), 0.048, "BodyPBR",
                     cell="gold_bright", parent=wing, loc=(0, 0, 0), rot=(0, ry, 0))
        kit.prism_xy(f"VaneTeam{tag}", _mirror_pts(vane_team, s), 0.054, "OwnerPrimary",
                     parent=wing, loc=(0, 0, 0), rot=(0, ry, 0))

    # Front golden sight ring (Weapon + Muzzle).
    kit.weapon.location = C
    _ring(kit, "SightRing", 0.16, 0.016, "BodyPBR", kit.weapon, loc=(0, -0.50, 0),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=12)
    for i, (px, pz) in enumerate(((0.16, 0.0), (-0.16, 0.0), (0.0, 0.16), (0.0, -0.16))):
        kit.octa(f"SightGem{i}", 0.040, "OwnerAccent" if i < 2 else "BodyPBR",
                 cell=None if i < 2 else "gold", parent=kit.weapon,
                 loc=(px, -0.50, pz), shape_scale=(0.8, 0.8, 0.8))
    kit.muzzle.location = (0, -0.56, 0)

    # Trailing golden dust motes.
    motes = [
        (0.10, 0.48, 1.25, 0.050), (-0.14, 0.56, 1.12, 0.042), (0.18, 0.62, 0.98, 0.055),
        (-0.06, 0.70, 0.84, 0.038), (0.12, 0.76, 0.70, 0.048), (-0.10, 0.82, 0.56, 0.040),
        (0.06, 0.88, 0.43, 0.050), (0.02, 0.94, 0.285, 0.045), (0.44, 0.15, 1.92, 0.045),
        (-0.40, 0.05, 1.86, 0.035), (0.30, -0.12, 0.98, 0.036), (-0.34, 0.30, 1.02, 0.032),
        (0.52, 0.40, 1.30, 0.030), (-0.24, 0.66, 1.58, 0.034), (0.0, 0.06, 2.12, 0.050),
    ]
    for i, (mx, my, mz, mr) in enumerate(motes):
        kit.octa(f"DustMote{i}", mr, "EmissiveGlow", parent=B, loc=(mx, my, mz),
                 shape_scale=(1.0, 1.0, 1.0) if i % 3 else (1.0, 0.7, 1.0))


# ---------------------------------------------------------------------------
# rorgh.weaver - Heavy Walker (four-legged cathedral-strider)
# ---------------------------------------------------------------------------


def _weaver_leg(kit, parent, s, y_sign, tag):
    """Build one articulated obsidian/gold leg in leg-empty local coords (pivot 0.58s, 0, 1.42)."""
    if y_sign < 0:
        hip = (s * 0.12, -0.42, 0.14)
        knee = (s * 0.52, -0.54, 0.44)
        ankle = (s * 0.46, -0.62, -1.30)
        foot = (s * 0.46, -0.65, -1.34)
        toe = (s * 0.46, -0.76, -1.388)
    else:
        hip = (s * 0.12, 0.44, 0.14)
        knee = (s * 0.50, 0.58, 0.42)
        ankle = (s * 0.42, 0.68, -1.30)
        foot = (s * 0.42, 0.71, -1.34)
        toe = (s * 0.42, 0.82, -1.388)
    # Porcelain hip guard + gold ball joint
    kit.ico(f"HipGuard{tag}", 1, 0.115, "BodyPBR", cell="porcelain", parent=parent, loc=hip)
    kit.octa(f"HipJoint{tag}", 0.085, "BodyPBR", cell="gold_bright", parent=parent,
             loc=(hip[0] + s * 0.07, hip[1], hip[2] - 0.04), shape_scale=(1.0, 1.0, 0.9))
    # Upper obsidian leg segment
    kit.between(f"UpperLeg{tag}", hip, knee, 0.085, 0.065, 6, "BodyPBR", cell="metal_dark",
                parent=parent, smooth=True)
    # Arched knee joint: gold ball + porcelain cap
    kit.octa(f"KneeJoint{tag}", 0.120, "BodyPBR", cell="gold_bright", parent=parent,
             loc=knee, shape_scale=(1.0, 1.0, 0.95))
    kit.octa(f"KneeCap{tag}", 0.090, "BodyPBR", cell="porcelain_trim", parent=parent,
             loc=(knee[0] + s * 0.07, knee[1], knee[2] + 0.05),
             shape_scale=(0.8, 0.85, 1.15))
    # Lower obsidian leg segment
    kit.between(f"LowerLeg{tag}", knee, ankle, 0.068, 0.042, 6, "BodyPBR", cell="metal_dark",
                parent=parent, smooth=True)
    # Team-primary trim band wrapped around the lower leg
    bx0 = knee[0] + (ankle[0] - knee[0]) * 0.26
    by0 = knee[1] + (ankle[1] - knee[1]) * 0.26
    bz0 = knee[2] + (ankle[2] - knee[2]) * 0.26
    bx1 = knee[0] + (ankle[0] - knee[0]) * 0.40
    by1 = knee[1] + (ankle[1] - knee[1]) * 0.40
    bz1 = knee[2] + (ankle[2] - knee[2]) * 0.40
    kit.between(f"LegBand{tag}", (bx0, by0, bz0), (bx1, by1, bz1), 0.086, 0.078, 6,
                "OwnerPrimary", parent=parent)
    # Gold shin filament
    kit.between(f"ShinFilament{tag}", (knee[0], knee[1] - 0.06, knee[2]),
                (ankle[0], ankle[1] - 0.055, ankle[2]), 0.018, 0.014, 4, "BodyPBR",
                cell="gold_bright", parent=parent, cap=False)
    # Pointed obsidian hoof with gold toe cap
    kit.cyl(f"Hoof{tag}", 6, 0.105, 0.040, 0.16, "BodyPBR", cell="metal_dark", parent=parent,
            loc=foot, smooth=False)
    kit.octa(f"HoofCap{tag}", 0.070, "BodyPBR", cell="gold_bright", parent=parent,
             loc=foot, shape_scale=(1.05, 1.15, 0.55))
    kit.octa(f"HoofToe{tag}", 0.060, "BodyPBR", cell="gold", parent=parent,
             loc=toe, shape_scale=(0.9, 1.2, 0.45))


def build_weaver(kit):
    B = kit.body

    # Four articulated double-jointed legs: left pair on LegL, right pair on LegR.
    leg_l, leg_r = kit.make_legs(hip_x=0.58, hip_z=1.422)
    _weaver_leg(kit, leg_l, 1.0, -1.0, "LF")
    _weaver_leg(kit, leg_l, 1.0, 1.0, "LR")
    _weaver_leg(kit, leg_r, -1.0, -1.0, "RF")
    _weaver_leg(kit, leg_r, -1.0, 1.0, "RR")

    # Under-belly plate and obsidian rear thorax block.
    kit.box("BellyPlate", (0.94, 1.32, 0.12), "BodyPBR", cell="porcelain_dark", parent=B,
            loc=(0, 0.02, 1.57), bevel=0.02)
    kit.box("BellyTrimFront", (0.82, 0.05, 0.06), "OwnerSecondary", parent=B,
            loc=(0, -0.62, 1.55))
    kit.box("BellyTrimBack", (0.82, 0.05, 0.06), "OwnerSecondary", parent=B,
            loc=(0, 0.66, 1.55))
    kit.box("BellyGold", (0.66, 1.02, 0.05), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.02, 1.50))
    kit.box("ThoraxRear", (0.80, 0.48, 0.60), "BodyPBR", cell="metal_dark", parent=B,
            loc=(0, 0.44, 1.94), bevel=0.02)
    kit.box("ThoraxRearSpine", (0.10, 0.50, 0.07), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.44, 2.26))

    # Stained-glass side windows on the rear thorax with team-primary frames.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _window(kit, f"ThoraxWindow{tag}", 0.42, 0.40, B, (s * 0.405, 0.44, 1.735),
                rot=(0, 0, s * math.pi / 2), depth=0.062, frame_mat="OwnerPrimary",
                frame_cell=None, glass_mat="BodyPBR", glass_cell="glass", frame_scale=1.22)
        kit.box(f"WindowMullionA{tag}", (0.028, 0.035, 0.38), "BodyPBR", cell="gold",
                parent=B, loc=(s * 0.448, 0.42, 1.99))
        kit.box(f"WindowMullionB{tag}", (0.028, 0.54, 0.035), "BodyPBR", cell="gold",
                parent=B, loc=(s * 0.448, 0.44, 2.02))
    # Stained-glass strip on the front face of the rear block (behind the core bay).
    kit.box("ThoraxRearGlass", (0.34, 0.03, 0.34), "BodyPBR", cell="glass", parent=B,
            loc=(0, 0.205, 1.98))
    kit.box("ThoraxRearGlassFrameT", (0.38, 0.04, 0.035), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.20, 2.16))
    kit.box("ThoraxRearGlassFrameB", (0.38, 0.04, 0.035), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.20, 1.80))
    _window(kit, "ThoraxRearWindow", 0.34, 0.36, B, (0, 0.695, 1.745), rot=(0, 0, math.pi),
            depth=0.05, frame_cell="gold", glass_mat="BodyPBR", glass_cell="glass",
            frame_scale=1.22)
    kit.box("RearWindowMullionV", (0.028, 0.035, 0.42), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.735, 1.98))
    kit.box("RearWindowMullionH", (0.30, 0.035, 0.035), "BodyPBR", cell="gold", parent=B,
            loc=(0, 0.735, 2.02))
    kit.octa("RearWindowGem", 0.045, "OwnerAccent", parent=B, loc=(0, 0.745, 1.78),
             shape_scale=(0.9, 0.4, 1.2))

    # Arched porcelain lancet ribs framing the core bay and thorax.
    front_arch = [(-0.68, 1.46), (-0.74, 1.88), (-0.60, 2.30), (-0.34, 2.58), (0.0, 2.70),
                  (0.34, 2.58), (0.60, 2.30), (0.74, 1.88), (0.68, 1.46), (0.50, 1.46),
                  (0.54, 1.86), (0.44, 2.20), (0.26, 2.40), (0.0, 2.49), (-0.26, 2.40),
                  (-0.44, 2.20), (-0.54, 1.86), (-0.50, 1.46)]
    kit.prism_xz("FrontArch", front_arch, 0.12, "BodyPBR", cell="porcelain", parent=B,
                 loc=(0, -0.66, 0))
    kit.prism_xz("RearArch", front_arch, 0.12, "BodyPBR", cell="porcelain", parent=B,
                 loc=(0, 0.66, 0))
    mid_arch = [(-0.72, 1.82), (-0.60, 2.28), (-0.34, 2.56), (0.0, 2.68), (0.34, 2.56),
                (0.60, 2.28), (0.72, 1.82), (0.62, 1.80), (0.51, 2.18), (0.28, 2.42),
                (0.0, 2.52), (-0.28, 2.42), (-0.51, 2.18), (-0.62, 1.80)]
    kit.prism_xz("MidArch", mid_arch, 0.09, "BodyPBR", cell="porcelain_trim", parent=B,
                 loc=(0, 0.20, 0))
    kit.octa("FrontArchGem", 0.065, "OwnerAccent", parent=B, loc=(0, -0.735, 2.62),
             shape_scale=(0.9, 0.5, 1.1))
    kit.octa("RearArchGem", 0.060, "OwnerAccent", parent=B, loc=(0, 0.735, 2.60),
             shape_scale=(0.9, 0.5, 1.1))
    # Spine ridge + longitudinal rails + side lancet buttress ribs.
    kit.box("SpineRidge", (0.14, 1.40, 0.10), "BodyPBR", cell="porcelain", parent=B,
            loc=(0, 0.0, 2.64))
    kit.box("SpineGold", (0.05, 1.42, 0.05), "BodyPBR", cell="gold_bright", parent=B,
            loc=(0, 0.0, 2.71))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.box(f"TopRail{tag}", (0.11, 1.30, 0.07), "BodyPBR", cell="porcelain", parent=B,
                loc=(s * 0.36, 0.0, 2.49), rot=(0, s * 0.55, 0))
        for i, y in enumerate((-0.40, 0.0, 0.42)):
            bp = [(0.0, 0.0), (s * 0.18, 0.10), (s * 0.28, 0.46), (s * 0.16, 0.74),
                  (s * 0.02, 0.56), (0.0, 0.20)]
            kit.prism_xz(f"Buttress{tag}{i}", bp, 0.09, "BodyPBR", cell="porcelain", parent=B,
                         loc=(s * 0.36, y, 1.54))

    # Prow shrine head with triple stained-glass lancet optics.
    kit.prism_xz("ShrineCowl", [(-0.16, 2.14), (-0.18, 2.34), (-0.08, 2.54), (0.0, 2.62),
                                (0.08, 2.54), (0.18, 2.34), (0.16, 2.14)], 0.15, "BodyPBR",
                 cell="porcelain", parent=B, loc=(0, -0.65, 0))
    kit.box("ShrineBrow", (0.34, 0.05, 0.04), "OwnerSecondary", parent=B,
            loc=(0, -0.74, 2.33))
    kit.octa("ShrineCrownGem", 0.050, "OwnerAccent", parent=B, loc=(0, -0.74, 2.60),
             shape_scale=(0.9, 0.5, 1.2))
    _window(kit, "ShrineOpticCenter", 0.070, 0.24, B, (0, -0.735, 2.20), depth=0.035,
            frame_cell="gold", glass_mat="EmissiveAccent", glass_cell=None)
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _window(kit, f"ShrineOptic{tag}", 0.055, 0.16, B, (s * 0.088, -0.735, 2.22),
                depth=0.035, frame_cell="gold", glass_mat="BodyPBR", glass_cell="glass")

    # Top spire and floating halo ring.
    kit.cyl("SpireStem", 6, 0.060, 0.032, 0.12, "BodyPBR", cell="gold_dark", parent=B,
            loc=(0, 0, 2.76))
    kit.octa("SpireFinial", 0.070, "BodyPBR", cell="gold_bright", parent=B,
             loc=(0, 0, 2.86), shape_scale=(0.85, 0.85, 1.25))
    _ring(kit, "BodyHaloRing", 0.20, 0.018, "BodyPBR", B, loc=(0, 0, 2.80),
          cell="gold_bright", seg=12)

    # Nested golden astrolabe neural core inside the open stained-glass bay.
    C = (0.0, -0.14, 1.86)
    sp = kit.make_spin(C, inner=True)
    kit.glow.location = C
    G = kit.glow
    kit.ico("NeuralCore", 2, 0.19, "EmissiveGlow", parent=G, loc=(0, 0, 0))
    _ring(kit, "CoreLatticeRing", 0.215, 0.016, "BodyPBR", G, loc=(0, 0, 0),
          rot=(0.50, 0, 0), cell="gold_bright", seg=12)
    lattice_dirs = ((0.85, 0.0, 0.52), (-0.85, 0.0, 0.52), (0.0, 0.85, -0.52),
                    (0.0, -0.85, -0.52), (0.60, 0.60, 0.52), (-0.60, -0.60, 0.52))
    for i, (dx, dy, dz) in enumerate(lattice_dirs):
        kit.octa(f"CoreNode{i}", 0.045, "BodyPBR", cell="gold_bright", parent=G,
                 loc=(dx * 0.22, dy * 0.22, dz * 0.22), shape_scale=(1.0, 1.0, 1.0))
    # Outer astrolabe rings (Spin).
    _ring(kit, "AstrolabeRingA", 0.46, 0.030, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(0.55, 0, 0.35), cell="gold_bright", seg=16)
    _ring(kit, "AstrolabeRingB", 0.40, 0.022, "BodyPBR", sp, loc=(0, 0, 0),
          rot=(-0.75, 0.45, 0), cell="gold", seg=12)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        kit.octa(f"AstrolabeBead{i}", 0.045, "OwnerAccent" if i % 2 == 0 else "BodyPBR",
                 cell=None if i % 2 == 0 else "gold_bright", parent=sp,
                 loc=(0.46 * math.sin(a), 0.0, 0.46 * math.cos(a)),
                 shape_scale=(0.9, 0.9, 0.9))
    # Inner gyro rings (SpinInner).
    spi = kit.spin_inner
    _ring(kit, "CoreRingXZ", 0.30, 0.022, "BodyPBR", spi, loc=(0, 0, 0),
          rot=(math.pi / 2, 0, 0), cell="gold_bright", seg=16)
    _ring(kit, "CoreRingYZ", 0.26, 0.018, "BodyPBR", spi, loc=(0, 0, 0),
          rot=(0, math.pi / 2, 0), cell="gold", seg=12)

    # Hanging golden arc-filament appendages (Weapon + Muzzle).
    kit.weapon.location = (0, -0.56, 1.58)
    W = kit.weapon
    kit.octa("ArcAnchor", 0.065, "BodyPBR", cell="gold_bright", parent=W, loc=(0, 0, 0),
             shape_scale=(1.0, 1.0, 0.7))
    kit.prism_xz("ArcSpike", [(-0.035, 0.02), (0.035, 0.02), (0.022, -0.30), (0.0, -0.62),
                              (-0.022, -0.30)], 0.04, "BodyPBR", cell="gold_bright", parent=W,
                 loc=(0, 0, 0))
    kit.octa("ArcSpikeGlow", 0.050, "EmissiveGlow", parent=W, loc=(0, -0.01, -0.55),
             shape_scale=(0.55, 0.55, 1.6))
    arc_pts = [(0.05, 0.0), (0.15, -0.02), (0.36, -0.24), (0.38, -0.52), (0.26, -0.74),
               (0.18, -0.70), (0.28, -0.50), (0.27, -0.28), (0.12, -0.10), (0.04, -0.08)]
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        kit.prism_xz(f"ArcProng{tag}", _mirror_pts(arc_pts, s), 0.045, "BodyPBR",
                     cell="gold_bright", parent=W, loc=(0, 0, 0))
        kit.octa(f"ArcProngTip{tag}", 0.040, "EmissiveGlow", parent=W,
                 loc=(s * 0.24, -0.02, -0.70), shape_scale=(0.6, 0.6, 1.4))
    kit.muzzle.location = (0, -0.10, -0.66)


# ---------------------------------------------------------------------------
# Registry / entrypoint
# ---------------------------------------------------------------------------

BUILDERS.update({
    "cantor": build_cantor,
    "censer": build_censer,
    "chanter": build_chanter,
    "herald": build_herald,
    "hymn": build_hymn,
    "pilgrim": build_pilgrim,
    "seraph": build_seraph,
    "shepherd": build_shepherd,
    "visitor": build_visitor,
    "weaver": build_weaver,
    "willbearer": build_willbearer,
})


def build(kit, slug: str):
    fn = BUILDERS.get(slug)
    if fn is None:
        raise NotImplementedError(f"No rorgh builder registered for '{slug}'")
    fn(kit)
