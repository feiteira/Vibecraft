#!/usr/bin/env python3
"""Builds the Blender-authored rorgh.pilgrim model (worker, <=5000 tris).

A hovering-ankled porcelain acolyte-automaton: pointed glazed cowl with a gold
lancet bezel and smoked-obsidian faceplate bearing one warm choir-eye, flared
plum bell-robe under seven gilded porcelain panels, a team-coloured front stole,
a double halo, and a levitating golden filigree censer-ring with orbiting gems
and motes around a floating bowl (Weapon / Spin / Glow / Muzzle).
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


def _counter(prefix: str):
    counts: dict[str, int] = {}

    def name(tag: str) -> str:
        counts[tag] = counts.get(tag, 0) + 1
        return f"{prefix}_{tag}_{counts[tag]}"

    return name


def _between(mb, name, p0, p1, r0, r1, verts, cell=None, parent=None, mat="BodyPBR",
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


def _torus_along(mb, name, p0, p1, major, minor, cell, parent, segs=(12, 4), at=1.0, mat="BodyPBR"):
    v0 = Vector(p0)
    v1 = Vector(p1)
    delta = v1 - v0
    if delta.length <= 1e-6:
        return None
    pos = v0 + delta * at
    rot = delta.normalized().to_track_quat("Z", "Y").to_euler()
    return mb.add_torus(name, major, minor, segs[0], segs[1], mat, cell=cell, parent=parent,
                        location=tuple(pos), rotation=(rot.x, rot.y, rot.z))


def _arch_pts(w, h, shoulder=0.62):
    """Pointed gothic arch outline (x, z) anchored at z=0."""
    hw = w * 0.5
    return [
        (-hw, 0.0), (-hw, h * shoulder), (-hw * 0.70, h * 0.82),
        (-hw * 0.30, h * 0.95), (0.0, h), (hw * 0.30, h * 0.95),
        (hw * 0.70, h * 0.82), (hw, h * shoulder), (hw, 0.0),
    ]


def _lathe_rows(mb, name, rows, center_y, angular_steps, cell, parent=None,
                radial_offset=0.0, mat="BodyPBR", smooth=True, side=1, band=None):
    """Curved shell around the vertical axis at (0, center_y).

    rows: list of (radius, z, opening_half_angle). With band=None the shell spans
    from +opening to 2*pi-opening (closing smoothly when opening == 0). With
    band=(a, b) it builds a ribbon strip offset from the opening edge on the
    left (side=+1) or right (side=-1) flank.
    """
    bm = bmesh.new()
    rings = []
    for r, z, op in rows:
        if band is None:
            th0, th1 = op, math.tau - op
        elif side > 0:
            th0, th1 = op + band[0], op + band[1]
        else:
            th0, th1 = math.tau - op - band[1], math.tau - op - band[0]
        ring = []
        for j in range(angular_steps + 1):
            t = th0 + (th1 - th0) * j / angular_steps
            rr = r + radial_offset
            ring.append(bm.verts.new((rr * math.sin(t), center_y - rr * math.cos(t), z)))
        rings.append(ring)
    for i in range(len(rows) - 1):
        for j in range(angular_steps):
            v00, v01 = rings[i][j], rings[i][j + 1]
            v10, v11 = rings[i + 1][j], rings[i + 1][j + 1]
            if len({v00, v01, v10, v11}) == 4:
                try:
                    bm.faces.new((v00, v10, v11, v01))
                except ValueError:
                    pass
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    if bm.faces:
        # Ensure outward normals on the shell / flank ribbons.
        mid_face = bm.faces[len(bm.faces) // 2]
        c = mid_face.calc_center_median()
        radial = Vector((c.x, c.y - center_y, 0.0))
        if radial.length > 1e-6 and mid_face.normal.dot(radial) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
            bm.normal_update()
    return mb.add_mesh(name, bm, mat, cell=cell, parent=parent, location=(0.0, 0.0, 0.0),
                       smooth=smooth)


def _frame(mb, name, parent, loc, rot):
    e = mb.make_empty(name, parent=parent, location=loc)
    e.rotation_euler = rot
    return e


def _spin_keys(turns, steps, f0, f1):
    keys = []
    for i in range(steps + 1):
        f = round(f0 + (f1 - f0) * i / steps)
        keys.append((f, (0.0, 0.0, turns * math.tau * i / steps)))
    return keys


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BodyPBR", "atlas.png", atlas="default", roughness=0.56, metallic=0.10)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.66)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.58)
    mb.add_solid_material("EmissiveGlow", "#ffe29a", roughness=0.30,
                          emission_color="#ffe29a", emission_strength=1.30)
    mb.add_solid_material("EmissiveAccent", "#b698ff", roughness=0.30,
                          emission_color="#b698ff", emission_strength=1.05)

    N = _counter("Pl")
    root = mb.make_empty("Root")
    body = mb.make_empty("Body", parent=root, location=(0.0, 0.0, 0.0))

    # -------------------------------------------------------- hovering pods
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        leg = mb.make_empty(f"Leg{tag}", parent=root, location=(s * 0.105, 0.0, 0.340))
        mb.add_cylinder(N(f"pod{tag}"), 8, 0.036, 0.070, 0.150, "BodyPBR", cell="porcelain_smooth",
                        parent=leg, location=(0.0, -0.005, -0.195), smooth=True)
        mb.add_cylinder(N(f"podCrown{tag}"), 8, 0.074, 0.058, 0.050, "BodyPBR", cell="gold",
                        parent=leg, location=(0.0, -0.005, -0.100))
        mb.add_torus(N(f"podBand{tag}"), 0.052, 0.011, 8, 3, "BodyPBR", cell="gold_bright",
                     parent=leg, location=(0.0, -0.005, -0.200))
        mb.add_octa(N(f"podTip{tag}"), 0.034, "BodyPBR", cell="gold_bright", parent=leg,
                    location=(0.0, -0.005, -0.278), scale_xyz=(0.85, 0.85, 0.90))
        mb.add_icosphere(N(f"podHoverGlow{tag}"), 1, 0.018, "EmissiveAccent", parent=leg,
                         location=(0.0, -0.005, -0.298), smooth=True)

    # ----------------------------------------------------------- plum robe
    mb.add_cylinder(N("skirtCore"), 14, 0.365, 0.210, 0.780, "BodyPBR", cell="cloth_plum",
                    parent=body, location=(0.0, 0.0, 0.710), smooth=True)
    mb.add_cylinder(N("hemBand"), 14, 0.373, 0.365, 0.055, "BodyPBR", cell="cloth_plum_light",
                    parent=body, location=(0.0, 0.0, 0.345))
    mb.add_torus(N("hemGold"), 0.363, 0.019, 14, 3, "BodyPBR", cell="gold_bright", parent=body,
                 location=(0.0, 0.0, 0.307))
    mb.add_torus(N("hemPiping"), 0.355, 0.010, 14, 3, "BodyPBR", cell="gold", parent=body,
                 location=(0.0, 0.0, 0.382))
    # Subtle raised pleat ridges visible in the gaps between porcelain panels.
    for i, deg in enumerate((-18.0, 18.0, -69.0, 69.0, -118.0, 118.0, 162.0, -162.0)):
        a = math.radians(deg)
        r0, r1 = 0.360, 0.211
        p0 = (r0 * math.sin(a), -r0 * math.cos(a), 0.34)
        p1 = (r1 * math.sin(a), -r1 * math.cos(a), 1.07)
        _between(mb, N(f"pleat{i}"), p0, p1, 0.016, 0.011, 4, "cloth_plum_light", parent=body)

    # Seven gilded porcelain over-robe panels (front left open for the stole).
    panel_pts = [(-0.070, 0.500), (0.070, 0.500), (0.112, 0.340), (0.150, 0.080),
                 (0.132, -0.180), (0.072, -0.360), (0.000, -0.480), (-0.072, -0.360),
                 (-0.132, -0.180), (-0.150, 0.080), (-0.112, 0.340)]
    panel_border = [(x * 1.09, z * 1.04 - 0.012) for x, z in panel_pts]
    for i, deg in enumerate((-44.0, 44.0, -94.0, 94.0, -143.0, 143.0, 180.0)):
        a = math.radians(deg)
        frame = _frame(mb, f"SkirtPanel{i}", body,
                       (0.300 * math.sin(a), -0.300 * math.cos(a), 0.815), (-0.215, 0.0, a))
        cell = "porcelain_smooth" if i % 2 == 0 else "porcelain_panel"
        mb.add_prism(N(f"panelTrim{i}"), panel_border, 0.020, "BodyPBR", cell="gold",
                     parent=frame, location=(0.0, 0.016, 0.0))
        mb.add_prism(N(f"panel{i}"), panel_pts, 0.032, "BodyPBR", cell=cell, parent=frame)
        mb.add_box(N(f"panelVein{i}"), (0.014, 0.020, 0.560), "BodyPBR", cell="gold", parent=frame,
                   location=(0.0, -0.022, 0.040))
        mb.add_octa(N(f"panelTip{i}"), 0.032, "BodyPBR", cell="gold_bright", parent=frame,
                    location=(0.0, -0.038, -0.455), scale_xyz=(0.82, 0.50, 1.22))
        mb.add_octa(N(f"panelDiamond{i}"), 0.026, "OwnerAccent", parent=frame,
                    location=(0.0, -0.038, 0.180), scale_xyz=(0.82, 0.45, 1.28))

    # ------------------------------------------------- front stole (team)
    stole = _frame(mb, "StoleFrame", body, (0.0, -0.296, 0.848), (-0.215, 0.0, 0.0))
    stole_pts = [(-0.108, 0.500), (0.108, 0.500), (0.130, 0.230), (0.148, -0.070),
                 (0.120, -0.300), (0.000, -0.520), (-0.120, -0.300), (-0.148, -0.070),
                 (-0.130, 0.230)]
    stole_border = [(x * 1.10, z * 1.04 + (-0.010 if z < 0 else 0.0)) for x, z in stole_pts]
    mb.add_prism(N("stoleTrim"), stole_border, 0.020, "OwnerSecondary", parent=stole,
                 location=(0.0, 0.014, 0.0))
    mb.add_prism(N("stole"), stole_pts, 0.026, "OwnerPrimary", parent=stole)
    mb.add_box(N("stoleBandTop"), (0.210, 0.022, 0.036), "BodyPBR", cell="gold_bright",
               parent=stole, location=(0.0, -0.021, 0.395))
    mb.add_box(N("stoleBandLow"), (0.250, 0.022, 0.026), "BodyPBR", cell="gold",
               parent=stole, location=(0.0, -0.021, 0.235))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_box(N(f"stolePin{tag}"), (0.010, 0.020, 0.300), "BodyPBR", cell="gold",
                   parent=stole, location=(s * 0.084, -0.021, 0.050),
                   rotation=(0.0, s * 0.085, 0.0))
    mb.add_octa(N("stoleSealBase"), 0.088, "BodyPBR", cell="emblem_celestial", parent=stole,
                location=(0.0, -0.028, 0.085), scale_xyz=(1.0, 0.32, 1.14))
    mb.add_octa(N("stoleSeal"), 0.058, "OwnerAccent", parent=stole,
                location=(0.0, -0.043, 0.085), scale_xyz=(1.0, 0.28, 1.14))
    mb.add_octa(N("stoleDropA"), 0.030, "BodyPBR", cell="gold_bright", parent=stole,
                location=(0.0, -0.030, -0.300), scale_xyz=(0.8, 0.5, 1.3))
    mb.add_octa(N("stoleTip"), 0.036, "BodyPBR", cell="gold_bright", parent=stole,
                location=(0.0, -0.030, -0.545), scale_xyz=(0.85, 0.5, 1.25))

    # ------------------------------------------------------- belt & tassels
    mb.add_torus(N("girdle"), 0.228, 0.024, 14, 3, "BodyPBR", cell="gold_bright", parent=body,
                 location=(0.0, 0.0, 1.102), scale=(1.0, 0.86, 1.0))
    mb.add_torus(N("girdleLow"), 0.236, 0.012, 12, 3, "BodyPBR", cell="gold_dark", parent=body,
                 location=(0.0, 0.0, 1.070), scale=(1.0, 0.86, 1.0))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _between(mb, N(f"tasselCord{tag}"), (s * 0.210, -0.055, 1.075),
                 (s * 0.242, -0.075, 0.955), 0.010, 0.008, 5, "gold", parent=body)
        mb.add_octa(N(f"tasselBead{tag}"), 0.035, "BodyPBR", cell="gold_bright", parent=body,
                    location=(s * 0.246, -0.078, 0.930), scale_xyz=(0.80, 0.80, 1.28))
        mb.add_octa(N(f"tasselGem{tag}"), 0.022, "OwnerAccent", parent=body,
                    location=(s * 0.248, -0.082, 0.895), scale_xyz=(0.85, 0.55, 1.15))

    # ---------------------------------------------------- bodice & mantle
    mb.add_cylinder(N("bodice"), 12, 0.214, 0.192, 0.420, "BodyPBR", cell="porcelain_smooth",
                    parent=body, location=(0.0, 0.0, 1.280), smooth=True)
    mb.add_cylinder(N("mantle"), 14, 0.292, 0.150, 0.270, "BodyPBR", cell="porcelain_panel",
                    parent=body, location=(0.0, 0.0, 1.370), smooth=True)
    mb.add_torus(N("mantleRim"), 0.291, 0.016, 14, 3, "BodyPBR", cell="gold", parent=body,
                 location=(0.0, 0.0, 1.246))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_icosphere(N(f"pauldron{tag}"), 2, 1.0, "BodyPBR", cell="porcelain_smooth", parent=body,
                         location=(s * 0.246, 0.005, 1.405), rotation=(0.0, s * 0.44, 0.0),
                         scale=(0.132, 0.172, 0.064), smooth=True)
        mb.add_icosphere(N(f"pauldronTier{tag}"), 1, 1.0, "BodyPBR", cell="porcelain_smooth", parent=body,
                         location=(s * 0.296, 0.005, 1.350), rotation=(0.0, s * 0.56, 0.0),
                         scale=(0.106, 0.145, 0.042), smooth=True)
        mb.add_octa(N(f"pauldronStud{tag}"), 0.030, "BodyPBR", cell="gold_bright", parent=body,
                    location=(s * 0.255, -0.130, 1.430), scale_xyz=(0.9, 0.6, 0.9))
        mb.add_octa(N(f"pauldronGem{tag}"), 0.022, "OwnerAccent", parent=body,
                    location=(s * 0.322, -0.018, 1.428), scale_xyz=(0.8, 0.9, 1.0))
    # Rolled plum cowl scarf and folded loop.
    mb.add_torus(N("cowlScarf"), 0.186, 0.062, 14, 4, "BodyPBR", cell="cloth_plum", parent=body,
                 location=(0.0, 0.010, 1.505), scale=(1.04, 0.96, 0.86))
    mb.add_torus(N("cowlScarfFold"), 0.197, 0.032, 10, 3, "BodyPBR", cell="cloth_plum_light",
                 parent=body, location=(0.0, -0.004, 1.468), rotation=(0.10, 0.0, 0.0),
                 scale=(1.05, 0.95, 0.74))
    # Draped plum scarf tails on the left-front side.
    tail_pts = [(-0.050, 0.200), (0.050, 0.200), (0.066, 0.040), (0.044, -0.140),
                (0.000, -0.215), (-0.044, -0.140), (-0.066, 0.040)]
    mb.add_prism(N("scarfTailA"), tail_pts, 0.024, "BodyPBR", cell="cloth_plum_light", parent=body,
                 location=(0.192, -0.205, 1.240), rotation=(0.20, 0.0, -0.25))
    mb.add_octa(N("scarfTailTipA"), 0.026, "BodyPBR", cell="gold_bright", parent=body,
                location=(0.140, -0.258, 1.005), scale_xyz=(0.78, 0.45, 1.35))
    mb.add_prism(N("scarfTailB"), [(-0.040, 0.150), (0.040, 0.150), (0.052, 0.015),
                                   (0.034, -0.110), (0.0, -0.170), (-0.034, -0.110),
                                   (-0.052, 0.015)],
                 0.020, "BodyPBR", cell="cloth_plum", parent=body,
                 location=(0.105, -0.252, 1.235), rotation=(0.24, 0.0, -0.48))
    mb.add_octa(N("scarfTailTipB"), 0.022, "BodyPBR", cell="gold", parent=body,
                location=(0.032, -0.304, 1.045), scale_xyz=(0.78, 0.45, 1.30))

    # ---------------------------------------------------------- back cape
    veil_pts = [(-0.205, 0.360), (0.205, 0.360), (0.255, 0.120), (0.205, -0.200),
                (0.000, -0.420), (-0.205, -0.200), (-0.255, 0.120)]
    veil_border = [(x * 1.075, z * 1.045 - 0.004) for x, z in veil_pts]
    mb.add_prism(N("veilTrim"), veil_border, 0.022, "BodyPBR", cell="gold", parent=body,
                 location=(0.0, 0.242, 1.040))
    mb.add_prism(N("veil"), veil_pts, 0.036, "BodyPBR", cell="cloth_plum", parent=body,
                 location=(0.0, 0.258, 1.040))
    mb.add_octa(N("veilSealBase"), 0.098, "BodyPBR", cell="emblem_celestial", parent=body,
                location=(0.0, 0.286, 1.030), scale_xyz=(1.0, 0.32, 1.15))
    mb.add_octa(N("veilSeal"), 0.064, "OwnerAccent", parent=body,
                location=(0.0, 0.302, 1.030), scale_xyz=(1.0, 0.28, 1.15))
    mb.add_box(N("veilSpine"), (0.018, 0.020, 0.360), "BodyPBR", cell="gold", parent=body,
               location=(0.0, 0.280, 1.245))

    # ------------------------------------------------------- sleeves & hands
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        shoulder = (s * 0.252, 0.000, 1.402)
        elbow = (s * 0.315, -0.090, 1.225)
        wrist = (s * 0.178, -0.286, 1.118)
        _between(mb, N(f"upperSleeve{tag}"), shoulder, elbow, 0.070, 0.060, 8,
                 "porcelain_smooth", parent=body, smooth=True)
        _between(mb, N(f"foreSleeve{tag}"), elbow, wrist, 0.060, 0.088, 8,
                 "porcelain_smooth", parent=body, smooth=True)
        _torus_along(mb, N(f"cuff{tag}"), elbow, wrist, 0.088, 0.016, "gold_bright", body,
                     segs=(10, 3), at=0.98)
        _between(mb, N(f"sleeveLining{tag}"), wrist, (wrist[0] - s * 0.012, wrist[1] - 0.018, wrist[2] - 0.010),
                 0.072, 0.055, 8, "cloth_plum_dark", parent=body)
        mb.add_icosphere(N(f"hand{tag}"), 1, 0.044, "BodyPBR", cell="porcelain_smooth", parent=body,
                         location=(s * 0.150, -0.320, 1.090), scale=(0.90, 1.08, 0.80), smooth=True)
        mb.add_octa(N(f"handKnuckle{tag}"), 0.026, "BodyPBR", cell="gold_bright", parent=body,
                    location=(s * 0.158, -0.340, 1.116), scale_xyz=(0.85, 0.7, 0.8))

    # ---------------------------------------------- floating censer (bowl)
    weapon = mb.make_empty("Weapon", parent=body, location=(0.0, -0.360, 1.075))
    W = weapon
    mb.add_cylinder(N("bowlOuter"), 12, 0.072, 0.150, 0.105, "BodyPBR", cell="gold", parent=W,
                    location=(0.0, 0.0, 0.040), smooth=True)
    mb.add_torus(N("bowlRim"), 0.150, 0.016, 14, 3, "BodyPBR", cell="gold_bright", parent=W,
                 location=(0.0, 0.0, 0.092))
    mb.add_cylinder(N("bowlInner"), 12, 0.132, 0.132, 0.016, "BodyPBR", cell="censer_dark",
                    parent=W, location=(0.0, 0.0, 0.100))
    mb.add_torus(N("bowlBand"), 0.104, 0.011, 12, 3, "BodyPBR", cell="gold_bright", parent=W,
                 location=(0.0, 0.0, 0.022))
    mb.add_cylinder(N("bowlStem"), 8, 0.050, 0.028, 0.085, "BodyPBR", cell="gold", parent=W,
                    location=(0.0, 0.0, -0.055), smooth=True)
    mb.add_cylinder(N("bowlFoot"), 10, 0.060, 0.032, 0.032, "BodyPBR", cell="gold_bright", parent=W,
                    location=(0.0, 0.0, -0.108))
    mb.add_octa(N("bowlFinial"), 0.036, "BodyPBR", cell="gold_bright", parent=W,
                location=(0.0, 0.0, -0.146), scale_xyz=(0.9, 0.9, 1.15))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_torus(N(f"bowlHandle{tag}"), 0.042, 0.010, 8, 3, "BodyPBR", cell="gold_bright",
                     parent=W, location=(s * 0.150, 0.0, 0.062),
                     rotation=(0.0, math.pi * 0.5, 0.0), scale=(1.0, 1.0, 1.0))
    for i, (dx, dy, dz, sc) in enumerate(((0.070, -0.100, 0.062, 1.0), (-0.070, -0.100, 0.062, 1.0),
                                          (0.000, -0.136, 0.062, 1.22))):
        mb.add_octa(N(f"bowlDrop{i}"), 0.023 * sc, "BodyPBR", cell="gold_bright", parent=W,
                    location=(dx, dy, dz), scale_xyz=(0.85, 0.60, 1.25))

    # Orbiting censer ring assembly (Spin node rotates around vertical axis).
    spin = mb.make_empty("Spin", parent=body, location=(0.0, -0.360, 1.340))
    mb.add_torus(N("gatherRingOuter"), 0.174, 0.020, 16, 4, "BodyPBR", cell="gold_bright",
                 parent=spin, rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("gatherRingInner"), 0.124, 0.009, 12, 3, "BodyPBR", cell="gold",
                 parent=spin, rotation=(math.pi * 0.5, 0.0, 0.0))
    # Filigree spokes and alternating gem/bead stations on the vertical wheel.
    for i in range(4):
        a = i * math.tau / 4.0
        p0 = (0.124 * math.cos(a), 0.0, 0.124 * math.sin(a))
        p1 = (0.168 * math.cos(a), 0.0, 0.168 * math.sin(a))
        _between(mb, N(f"ringSpoke{i}"), p0, p1, 0.012, 0.015, 5, "gold_bright", parent=spin)
        b = a + math.pi * 0.25
        gx, gz = 0.174 * math.cos(b), 0.174 * math.sin(b)
        mb.add_octa(N(f"ringGem{i}"), 0.032, "OwnerAccent", parent=spin,
                    location=(gx, 0.0, gz), rotation=(0.0, -b + math.pi * 0.5, 0.0),
                    scale_xyz=(0.82, 0.72, 1.30))
    # Horizontal orbit ring around the bowl with orbit gems and glowing motes.
    mb.add_torus(N("orbitRing"), 0.215, 0.012, 16, 3, "BodyPBR", cell="gold", parent=spin,
                 location=(0.0, 0.0, -0.075))
    for i in range(4):
        a = i * math.tau / 4.0 + 0.4
        x, y = 0.215 * math.cos(a), 0.215 * math.sin(a)
        if i % 2 == 0:
            mb.add_octa(N(f"orbitGem{i}"), 0.030, "OwnerAccent", parent=spin,
                        location=(x, y, -0.075), rotation=(0.0, 0.0, a), scale_xyz=(1.10, 0.65, 1.0))
        else:
            mb.add_icosphere(N(f"orbitMote{i}"), 1, 0.020, "EmissiveGlow", parent=spin,
                             location=(x * 0.93, y * 0.93, -0.045), smooth=True)
    for i in range(4):
        a = i * math.tau / 4.0
        mb.add_octa(N(f"orbitStud{i}"), 0.022, "BodyPBR", cell="gold_bright", parent=spin,
                    location=(0.215 * math.cos(a), 0.215 * math.sin(a), -0.075))

    # Levitated orb, clay clods and motes (Glow follows the censer bowl).
    glow = mb.make_empty("Glow", parent=W, location=(0.0, 0.0, 0.103))
    mb.add_sphere(N("censerOrb"), 10, 6, 1.0, "EmissiveGlow", parent=glow,
                  location=(0.0, 0.0, 0.036), scale=(0.060, 0.060, 0.068), smooth=True)
    mb.add_octa(N("censerOrbGlint"), 0.016, "EmissiveAccent", parent=glow,
                location=(0.030, -0.050, 0.074))
    # Faceted loam/ember shards lifted from the bowl.
    for i, (dx, dy, dz, rad, cell) in enumerate(((-0.092, 0.010, 0.052, 0.028, "clay_loam"),
                                                   (0.098, 0.000, 0.070, 0.024, "clay_ember"),
                                                   (0.014, 0.026, 0.124, 0.020, "clay_pale"))):
        mb.add_octa(N(f"clayShard{i}"), rad, "BodyPBR", cell=cell, parent=glow,
                    location=(dx, dy, dz), rotation=(i * 0.5, i * 0.4, i * 0.3),
                    scale_xyz=(0.85, 0.85, 1.25))
    for i, (dx, dy, dz, mat, rad) in enumerate(((0.125, -0.010, 0.155, "EmissiveGlow", 0.019),
                                                 (-0.132, -0.005, 0.130, "EmissiveAccent", 0.017),
                                                 (0.050, -0.035, 0.190, "EmissiveGlow", 0.015))):
        mb.add_octa(N(f"censerMote{i}"), rad, mat, parent=glow, location=(dx, dy, dz),
                    scale_xyz=(0.85, 0.85, 1.30))
    muzzle = mb.make_empty("Muzzle", parent=W, location=(0.0, -0.015, 0.137))

    # ---------------------------------------------------- hood, face & halo
    # Rounded gothic cowl shell whose face opening narrows smoothly to a closed
    # point at the crown, with gold piping and layered lappet ribbons.
    hood_center_y = 0.045
    hood_rows = [
        (0.228, 1.455, 0.80), (0.254, 1.545, 0.80), (0.261, 1.660, 0.80),
        (0.248, 1.765, 0.76), (0.212, 1.860, 0.64), (0.174, 1.925, 0.46),
        (0.128, 1.978, 0.24), (0.082, 2.020, 0.00), (0.032, 2.056, 0.00),
        (0.006, 2.070, 0.00),
    ]
    _lathe_rows(mb, N("hoodShell"), hood_rows, hood_center_y, 12, "porcelain_smooth",
                parent=body)
    edge_rows = hood_rows[1:6]
    lappet_rows = hood_rows[1:6]
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        _lathe_rows(mb, N(f"hoodEdge{tag}"), edge_rows, hood_center_y, 2, "gold_bright",
                    parent=body, radial_offset=0.006, side=s, band=(0.00, 0.11))
        _lathe_rows(mb, N(f"hoodLappet{tag}"), lappet_rows, hood_center_y, 3,
                    "porcelain_smooth", parent=body, radial_offset=0.016, side=s,
                    band=(0.13, 0.55))
        _lathe_rows(mb, N(f"hoodLappetTrim{tag}"), lappet_rows, hood_center_y, 2,
                    "gold", parent=body, radial_offset=0.023, side=s, band=(0.50, 0.58))

    # Recessed plum lining, gold lancet bezel and obsidian faceplate.
    lining_pts = [(-0.148, 1.440), (-0.170, 1.560), (-0.176, 1.680), (-0.160, 1.780),
                  (-0.118, 1.865), (-0.062, 1.930), (0.000, 1.962), (0.062, 1.930),
                  (0.118, 1.865), (0.160, 1.780), (0.176, 1.680), (0.170, 1.560),
                  (0.148, 1.440)]
    mb.add_prism(N("hoodLining"), lining_pts, 0.024, "BodyPBR",
                 cell="ink_glass", parent=body, location=(0.0, -0.108, 0.0))
    mb.add_prism(N("hoodBezel"), _arch_pts(0.316, 0.475, 0.630), 0.030, "BodyPBR",
                 cell="gold_bright", parent=body, location=(0.0, -0.152, 1.415))
    mb.add_sphere(N("faceplate"), 10, 6, 0.115, "BodyPBR", cell="obsidian", parent=body,
                  location=(0.0, -0.176, 1.700), scale=(1.0, 0.50, 1.48), smooth=True)
    # Single warm choir-eye with gold bezel, team-tinted iris ring and violet glint.
    mb.add_torus(N("eyeBezel"), 0.064, 0.014, 10, 3, "BodyPBR", cell="gold_bright", parent=body,
                 location=(0.0, -0.226, 1.706), rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("eyeIrisRing"), 0.046, 0.010, 10, 3, "OwnerPrimary", parent=body,
                 location=(0.0, -0.238, 1.706), rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_sphere(N("eyeCore"), 8, 5, 1.0, "EmissiveGlow", parent=body,
                  location=(0.0, -0.232, 1.706), scale=(0.034, 0.022, 0.035), smooth=True)
    mb.add_octa(N("eyeGlint"), 0.015, "EmissiveAccent", parent=body,
                location=(0.022, -0.250, 1.730))
    mb.add_octa(N("eyeTear"), 0.024, "BodyPBR", cell="gold", parent=body,
                location=(0.0, -0.207, 1.604), scale_xyz=(0.75, 0.42, 1.35))
    # Small gold studs anchoring the lappets at the shoulders.
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_octa(N(f"hoodStud{tag}"), 0.028, "BodyPBR", cell="gold_bright", parent=body,
                    location=(s * 0.190, -0.162, 1.478), scale_xyz=(0.8, 0.55, 1.1))
    # Gold crown crest above the brow.
    mb.add_prism(N("hoodCrest"), [(-0.058, 0.000), (0.000, 0.120), (0.058, 0.000),
                                  (0.030, -0.024), (0.000, 0.036), (-0.030, -0.024)],
                 0.026, "BodyPBR", cell="gold_bright", parent=body,
                 location=(0.0, -0.138, 1.886))
    mb.add_octa(N("hoodCrestGem"), 0.030, "OwnerAccent", parent=body,
                location=(0.0, -0.160, 1.932), scale_xyz=(0.85, 0.55, 1.28))
    # Double liturgical halo behind the cowl.
    mb.add_torus(N("haloOuter"), 0.300, 0.016, 16, 4, "BodyPBR", cell="gold_bright", parent=body,
                 location=(0.0, 0.238, 1.715), rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("haloInner"), 0.225, 0.011, 14, 3, "BodyPBR", cell="gold", parent=body,
                 location=(0.0, 0.258, 1.736), rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_octa(N("haloTop"), 0.040, "OwnerAccent", parent=body,
                location=(0.0, 0.236, 2.018), scale_xyz=(0.9, 0.60, 1.15))
    mb.add_octa(N("haloBottom"), 0.030, "BodyPBR", cell="gold_bright", parent=body,
                location=(0.0, 0.236, 1.412), scale_xyz=(0.9, 0.60, 1.15))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_octa(N(f"haloStud{tag}"), 0.036, "BodyPBR", cell="porcelain_crackle", parent=body,
                    location=(s * 0.302, 0.236, 1.715), scale_xyz=(0.90, 0.60, 1.05))

    # --------------------------------------------------------------- clips
    mb.add_clip("idle", {
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (24, (0.0, 0.0, 0.020)), (48, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (24, (0.016, 0.0, 0.010)),
                                    (48, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (24, (1.12, 1.12, 1.12)), (48, (1.0, 1.0, 1.0))]},
        "Spin": {"rotation_euler": _spin_keys(1.0, 8, 1, 48)},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (24, (0.025, 0.0, 0.018)),
                                      (48, (0.0, 0.0, 0.0))]},
    })
    mb.add_clip("move", {
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.34, 0.0, 0.0)), (15, (0.0, 0.0, 0.0)),
                                     (22, (-0.34, 0.0, 0.0)), (28, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (-0.34, 0.0, 0.0)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.34, 0.0, 0.0)), (28, (0.0, 0.0, 0.0))]},
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (8, (0.0, 0.0, 0.044)), (15, (0.0, 0.0, 0.008)),
                               (22, (0.0, 0.0, 0.044)), (28, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.038, 0.0, 0.024)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.038, 0.0, -0.024)), (28, (0.0, 0.0, 0.0))]},
        "Spin": {"rotation_euler": _spin_keys(1.0, 4, 1, 28)},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.05, 0.0, 0.035)),
                                      (15, (0.0, 0.0, 0.0)), (22, (0.05, 0.0, -0.035)),
                                      (28, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (8, (1.06, 1.06, 1.06)), (15, (1.0, 1.0, 1.0)),
                            (22, (1.06, 1.06, 1.06)), (28, (1.0, 1.0, 1.0))]},
    })
    mb.add_clip("attack", {
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (-0.52, 0.0, 0.16)),
                                      (10, (0.74, 0.0, -0.30)), (14, (0.26, 0.0, -0.10)),
                                      (18, (0.0, 0.0, 0.0))]},
        "Body": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (-0.13, 0.0, 0.0)),
                                     (10, (0.22, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))],
                 "location": [(1, (0.0, 0.0, 0.0)), (10, (0.0, -0.045, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (9, (0.20, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (9, (-0.20, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (5, (1.32, 1.32, 1.32)), (10, (1.56, 1.56, 1.56)),
                            (18, (1.0, 1.0, 1.0))]},
        "Spin": {"rotation_euler": _spin_keys(2.0, 6, 1, 18)},
    })
    mb.add_clip("cast", {
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (12, (-0.36, 0.0, 0.08)),
                                      (24, (-0.36, 0.0, 0.08)), (36, (0.0, 0.0, 0.0))],
                   "location": [(1, (0.0, -0.360, 1.075)), (12, (0.0, -0.360, 1.155)),
                                (24, (0.0, -0.360, 1.155)), (36, (0.0, -0.360, 1.075))]},
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (12, (0.0, 0.0, 0.070)),
                               (24, (0.0, 0.0, 0.070)), (36, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (-0.045, 0.0, 0.0)), (36, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (12, (1.50, 1.50, 1.50)), (24, (1.36, 1.36, 1.36)),
                            (36, (1.0, 1.0, 1.0))]},
        "Spin": {"rotation_euler": _spin_keys(2.0, 8, 1, 36)},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (-0.14, 0.0, 0.0)), (36, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (0.14, 0.0, 0.0)), (36, (0.0, 0.0, 0.0))]},
    })
    mb.add_clip("death", {
        "Body": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (12, (-0.34, 0.0, 0.09)),
                                     (30, (-1.02, 0.0, 0.18))],
                 "location": [(1, (0.0, 0.0, 0.0)), (12, (0.0, 0.02, -0.09)),
                              (30, (0.0, 0.11, -0.44))]},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (0.55, 0.0, 0.0)), (30, (0.92, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (-0.28, 0.0, 0.0)), (30, (-0.50, 0.0, 0.0))]},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (0.48, 0.0, 0.22)),
                                      (30, (1.22, 0.0, 0.46))],
                   "location": [(1, (0.0, -0.360, 1.075)), (30, (0.12, -0.560, 0.240))]},
        "Spin": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (0.34, 0.0, 2.0)), (30, (0.85, 0.30, 3.6))],
                 "location": [(1, (0.0, -0.360, 1.340)), (30, (0.10, -0.500, 0.590))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (30, (0.20, 0.20, 0.20))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.08, 1.035),
        "preview_ortho_scale": 2.55,
        "preview_ground_z": 0.0,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
