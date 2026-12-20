#!/usr/bin/env python3
"""Builds the Blender-authored unwritten.draughtsman model (worker, <=5000 tris).

A slender unfinished ivory-plaster anatomist: half-sculpted face with one
luminous cyan eye, graphite crosshatching and a vermilion crop-mark on the
unfinished cheek; origami parchment apron and team-coloured folded scarf;
brass-and-cyan drafting compass halo behind the shoulders (Spin); blueprint
chest core (Glow) and an oversized floating brass-and-cyan ink-nib stylus
(Weapon / Muzzle).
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


def _torus_along(mb, name, p0, p1, major, minor, cell, parent, segs=(10, 3), at=1.0,
                 mat="BodyPBR"):
    v0 = Vector(p0)
    v1 = Vector(p1)
    delta = v1 - v0
    if delta.length <= 1e-6:
        return None
    pos = v0 + delta * at
    rot = delta.normalized().to_track_quat("Z", "Y").to_euler()
    return mb.add_torus(name, major, minor, segs[0], segs[1], mat, cell=cell, parent=parent,
                        location=tuple(pos), rotation=(rot.x, rot.y, rot.z))


def _spin_keys(turns, steps, f0, f1):
    keys = []
    for i in range(steps + 1):
        f = round(f0 + (f1 - f0) * i / steps)
        keys.append((f, (0.0, 0.0, turns * math.tau * i / steps)))
    return keys


def _frame(mb, name, parent, loc, rot):
    e = mb.make_empty(name, parent=parent, location=loc)
    e.rotation_euler = rot
    return e


def _cheek_patch(mb, name, parent, cell, center_x=0.056, center_z=1.762,
                 rx=0.032, rz=0.046, rings=2, segments=10):
    """Elliptical decal patch hugging the front-right cheek of the head."""
    bm = bmesh.new()
    ring_verts = []
    for k in range(1, rings + 1):
        frac = k / rings
        ring = []
        for j in range(segments):
            a = math.tau * j / segments
            x = center_x + rx * frac * math.cos(a)
            z = center_z + rz * frac * math.sin(a)
            nx = max(-0.97, min(0.97, x / 0.096))
            nz = max(-0.97, min(0.97, (z - 1.785) / 0.133))
            ny = -math.sqrt(max(0.02, 1.0 - nx * nx - nz * nz))
            y = -0.006 + ny * 0.1055 - 0.0020
            ring.append(bm.verts.new((x, y, z)))
        ring_verts.append(ring)
    # center vertex snapped to the face surface
    x, z = center_x, center_z
    nx = x / 0.096
    nz = (z - 1.785) / 0.133
    ny = -math.sqrt(max(0.02, 1.0 - nx * nx - nz * nz))
    cv = bm.verts.new((x, -0.006 + ny * 0.1055 - 0.0020, z))
    for j in range(segments):
        bm.faces.new((cv, ring_verts[0][j], ring_verts[0][(j + 1) % segments]))
    for k in range(rings - 1):
        for j in range(segments):
            jn = (j + 1) % segments
            bm.faces.new((ring_verts[k][j], ring_verts[k + 1][j],
                          ring_verts[k + 1][jn], ring_verts[k][jn]))
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # Orient patch normals outward (away from head center).
    if bm.faces:
        f = bm.faces[len(bm.faces) // 2]
        c = f.calc_center_median()
        if f.normal.dot(Vector((c.x, c.y + 0.006, 0.0))) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return mb.add_mesh(name, bm, "BodyPBR", cell=cell, parent=parent,
                       location=(0.0, 0.0, 0.0), smooth=True)


def _sculpted_head(mb, name, parent, cell="plaster_smooth"):
    """Classical oval plaster bust with tapered jaw, brow ridge, cheeks and chin."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=10, radius=1.0)
    for v in bm.verts:
        nx, ny, nz = v.co
        t = nz
        if t < 0.0:
            k = (-t) ** 1.35
            fx = 1.0 - 0.34 * k
            fy = 1.0 - 0.14 * k
        else:
            fx = 1.0 - 0.05 * (t ** 1.6)
            fy = 1.0 - 0.02 * t
        x = nx * fx * 0.098
        y = ny * fy * 0.106
        z = nz * 0.135
        if ny < 0.0:
            front = min(1.0, -ny * 1.4)
            y -= 0.0065 * math.exp(-((t - 0.48) / 0.16) ** 2) * math.exp(-((abs(nx) - 0.42) / 0.42) ** 2) * front
            y -= 0.0055 * math.exp(-(((abs(nx) - 0.58) / 0.30) ** 2) - ((t + 0.08) / 0.28) ** 2) * front
            y -= 0.0080 * math.exp(-((t + 0.78) / 0.16) ** 2) * math.exp(-(nx / 0.42) ** 2) * front
            y += 0.0035 * math.exp(-(((abs(nx) - 0.38) / 0.20) ** 2) - ((t - 0.22) / 0.14) ** 2) * front
        v.co = (x, y, z)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return mb.add_mesh(name, bm, "BodyPBR", cell=cell, parent=parent,
                       location=(0.0, -0.006, 1.785), smooth=True)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BodyPBR", "atlas.png", atlas="default", roughness=0.66, metallic=0.06)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.70)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.70)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.62)
    mb.add_solid_material("EmissiveGlow", "#4fe3ff", roughness=0.28,
                          emission_color="#4fe3ff", emission_strength=1.25)
    mb.add_solid_material("EmissiveAccent", "#e03a26", roughness=0.42,
                          emission_color="#e03a26", emission_strength=0.35)

    N = _counter("Dg")
    root = mb.make_empty("Root")
    body = mb.make_empty("Body", parent=root, location=(0.0, 0.0, 0.0))

    # ------------------------------------------------------------------ legs
    hip_x, hip_z = 0.105, 0.940
    leg_l = mb.make_empty("LegL", parent=root, location=(hip_x, 0.0, hip_z))
    leg_r = mb.make_empty("LegR", parent=root, location=(-hip_x, 0.0, hip_z))
    for s, leg, tag in ((1.0, leg_l, "L"), (-1.0, leg_r, "R")):
        _between(mb, N(f"thigh{tag}"), (0.0, 0.005, 0.015), (s * 0.018, -0.010, -0.425),
                 0.084, 0.065, 8, "plaster_grid", parent=leg, smooth=True)
        # Sculpted thigh front plane.
        mb.add_icosphere(N(f"thighPlane{tag}"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=leg,
                         location=(s * 0.018, -0.056, -0.215), scale=(0.056, 0.026, 0.125), smooth=True)
        mb.add_icosphere(N(f"knee{tag}"), 1, 0.062, "BodyPBR", cell="plaster_dark", parent=leg,
                         location=(s * 0.018, -0.024, -0.440), scale=(1.0, 1.06, 0.96), smooth=True)
        mb.add_octa(N(f"kneePin{tag}"), 0.028, "BodyPBR", cell="brass_bright", parent=leg,
                    location=(s * 0.018, -0.084, -0.440), scale_xyz=(1.0, 0.55, 1.0))
        mb.add_octa(N(f"kneeDot{tag}"), 0.014, "EmissiveAccent", parent=leg,
                    location=(s * 0.018, -0.096, -0.440), scale_xyz=(1.0, 0.6, 1.0))
        _between(mb, N(f"shin{tag}"), (s * 0.018, -0.012, -0.440), (s * 0.006, 0.006, -0.855),
                 0.063, 0.045, 8, "plaster_grid", parent=leg, smooth=True)
        # Origami vellum greave with a glowing cyan drafting line.
        greave = [(-0.052, 0.130), (0.056, 0.100), (0.050, -0.090), (0.006, -0.185), (-0.044, -0.080)]
        mb.add_prism(N(f"greave{tag}"), greave, 0.026, "BodyPBR", cell="vellum_grid", parent=leg,
                     location=(s * 0.012, -0.055, -0.665), rotation=(-0.03, 0.0, 0.0))
        mb.add_box(N(f"greaveLine{tag}"), (0.009, 0.016, 0.205), "EmissiveGlow", parent=leg,
                   location=(s * 0.012, -0.076, -0.668), rotation=(-0.03, 0.0, 0.0))
        mb.add_box(N(f"greaveMark{tag}"), (0.030, 0.016, 0.010), "BodyPBR", cell="redline", parent=leg,
                   location=(s * 0.012, -0.080, -0.582), rotation=(-0.03, 0.0, 0.0))
        mb.add_cylinder(N(f"ankleCuff{tag}"), 6, 0.060, 0.050, 0.048, "BodyPBR", cell="vellum_fold",
                        parent=leg, location=(s * 0.006, 0.004, -0.855))
        mb.add_icosphere(N(f"foot{tag}"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=leg,
                         location=(s * 0.006, -0.042, -0.885), scale=(0.060, 0.118, 0.052),
                         smooth=True)
        mb.add_icosphere(N(f"toe{tag}"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=leg,
                         location=(s * 0.006, -0.148, -0.900), scale=(0.055, 0.072, 0.041),
                         smooth=True)
        mb.add_box(N(f"sole{tag}"), (0.112, 0.246, 0.022), "BodyPBR", cell="graphite_dark", parent=leg,
                   location=(s * 0.006, -0.048, -0.927))

    # --------------------------------------------------------- pelvis & torso
    mb.add_icosphere(N("pelvis"), 2, 1.0, "BodyPBR", cell="plaster_dark", parent=body,
                     location=(0.0, 0.0, 1.005), scale=(0.160, 0.112, 0.115), smooth=True)
    mb.add_frustum(N("abdomen"), (0.196, 0.130), (0.236, 0.155), 0.200, "BodyPBR", cell="plaster_grid",
                   parent=body, location=(0.0, 0.0, 1.180), bevel=0.012)
    mb.add_frustum(N("chest"), (0.236, 0.155), (0.336, 0.186), 0.270, "BodyPBR", cell="plaster_smooth",
                   parent=body, location=(0.0, 0.0, 1.405), bevel=0.014)
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_icosphere(N(f"pec{tag}"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                         location=(s * 0.076, -0.104, 1.408), scale=(0.078, 0.030, 0.098), smooth=True)
        mb.add_box(N(f"clavicle{tag}"), (0.118, 0.016, 0.012), "BodyPBR", cell="graphite", parent=body,
                   location=(s * 0.076, -0.112, 1.500), rotation=(0.0, 0.0, s * -0.18))
    mb.add_box(N("sternum"), (0.010, 0.016, 0.240), "BodyPBR", cell="graphite", parent=body,
               location=(0.0, -0.120, 1.398))
    mb.add_box(N("bellyLine"), (0.008, 0.014, 0.175), "BodyPBR", cell="graphite", parent=body,
               location=(0.0, -0.112, 1.205))
    mb.add_box(N("backPlate"), (0.262, 0.052, 0.250), "BodyPBR", cell="plaster_grid", parent=body,
               location=(0.0, 0.104, 1.412))
    # Graphite neck with brass + cyan bands.
    mb.add_cylinder(N("neck"), 8, 0.063, 0.054, 0.140, "BodyPBR", cell="graphite", parent=body,
                    location=(0.0, 0.002, 1.575), smooth=True)
    mb.add_torus(N("neckBand"), 0.064, 0.014, 10, 3, "BodyPBR", cell="brass_bright", parent=body,
                 location=(0.0, 0.002, 1.548))
    mb.add_torus(N("neckGlowBand"), 0.061, 0.008, 10, 3, "EmissiveGlow", parent=body,
                 location=(0.0, 0.002, 1.596))

    # ---------------------------------------------- blueprint chest core (Glow)
    mb.add_cylinder(N("coreRecess"), 10, 0.112, 0.112, 0.028, "BodyPBR", cell="ink_void",
                    parent=body, location=(0.0, -0.112, 1.386), rotation=(math.pi * 0.5, 0.0, 0.0))
    glow = mb.make_empty("Glow", parent=body, location=(0.0, -0.137, 1.386))
    G = glow
    mb.add_torus(N("coreRingOuter"), 0.092, 0.011, 14, 3, "EmissiveGlow", parent=G,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("coreRingInner"), 0.056, 0.007, 10, 3, "EmissiveGlow", parent=G,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_icosphere(N("coreCenter"), 1, 0.032, "EmissiveGlow", parent=G,
                     location=(0.0, -0.006, 0.0), scale=(1.0, 0.55, 1.0), smooth=True)
    for i in range(6):
        a = i * math.tau / 6.0 + math.pi / 6.0
        mb.add_octa(N(f"coreHex{i}"), 0.027, "BodyPBR", cell="white_chalk", parent=G,
                    location=(0.076 * math.cos(a), -0.014, 0.076 * math.sin(a)),
                    rotation=(0.0, -a, 0.0), scale_xyz=(0.95, 0.38, 1.15))
    for i in range(3):
        a = i * math.tau / 3.0 + math.pi / 2.0
        mb.add_box(N(f"coreTick{i}"), (0.013, 0.014, 0.052), "EmissiveGlow", parent=G,
                   location=(0.126 * math.sin(a), 0.0, 0.126 * math.cos(a)),
                   rotation=(0.0, a, 0.0))

    # ------------------------------------------------------- sash & origami apron
    mb.add_cylinder(N("sash"), 10, 0.185, 0.175, 0.075, "OwnerSecondary", parent=body,
                    location=(0.0, 0.0, 1.095), scale=(1.0, 0.72, 1.0))
    mb.add_box(N("sashKnot"), (0.105, 0.085, 0.085), "OwnerSecondary", parent=body,
               location=(0.105, -0.100, 1.085), bevel=0.012)
    mb.add_octa(N("buckleBase"), 0.080, "BodyPBR", cell="brass_bright", parent=body,
                location=(0.0, -0.126, 1.095), scale_xyz=(1.0, 0.36, 1.0))
    mb.add_octa(N("buckleGem"), 0.052, "OwnerAccent", parent=body,
                location=(0.0, -0.141, 1.095), scale_xyz=(1.0, 0.32, 1.0))
    # Sash tail from the knot.
    mb.add_prism(N("sashTail"), [(-0.040, 0.0), (0.040, 0.0), (0.048, -0.160), (0.012, -0.245),
                                 (-0.034, -0.165)],
                 0.020, "OwnerSecondary", parent=body, location=(0.140, -0.128, 1.030),
                 rotation=(0.06, 0.0, -0.18))
    # Origami parchment apron: under panel, blueprint wrap, folded flap, side & back panels.
    under_pts = [(-0.135, 0.340), (0.135, 0.340), (0.155, 0.080), (0.112, -0.220),
                 (0.012, -0.350), (-0.092, -0.230), (-0.150, 0.040)]
    mb.add_prism(N("apronUnder"), under_pts, 0.024, "BodyPBR", cell="vellum_fold", parent=body,
                 location=(0.0, -0.120, 0.800), rotation=(-0.12, 0.0, 0.0))
    front_pts = [(-0.150, 0.320), (0.110, 0.330), (0.160, 0.070), (0.126, -0.220),
                 (0.044, -0.370), (-0.040, -0.280), (-0.108, -0.040), (-0.160, 0.100)]
    mb.add_prism(N("apronFront"), front_pts, 0.028, "BodyPBR", cell="vellum_blueprint", parent=body,
                 location=(0.0, -0.142, 0.795), rotation=(-0.12, 0.0, 0.0))
    fold_pts = [(-0.146, -0.050), (-0.038, 0.095), (-0.075, -0.200), (-0.030, -0.330)]
    mb.add_prism(N("apronFold"), fold_pts, 0.020, "BodyPBR", cell="vellum", parent=body,
                 location=(0.0, -0.164, 0.795), rotation=(-0.12, 0.0, 0.0))
    # Crease and proof marks on the apron.
    mb.add_box(N("apronCrease"), (0.010, 0.016, 0.440), "BodyPBR", cell="graphite", parent=body,
               location=(0.036, -0.163, 0.800), rotation=(-0.12, 0.0, 0.05))
    mb.add_box(N("apronProofA"), (0.056, 0.016, 0.012), "BodyPBR", cell="redline", parent=body,
               location=(-0.070, -0.153, 0.585), rotation=(-0.12, 0.0, 0.16))
    mb.add_box(N("apronProofB"), (0.012, 0.016, 0.056), "BodyPBR", cell="redline", parent=body,
               location=(-0.096, -0.143, 0.610), rotation=(-0.12, 0.0, 0.16))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        hip_pts = [(-0.090, 0.240), (0.090, 0.240), (0.110, 0.040), (0.060, -0.180),
                   (0.0, -0.250), (-0.060, -0.180), (-0.110, 0.040)]
        mb.add_prism(N(f"hipPanel{tag}"), hip_pts, 0.024, "BodyPBR",
                     cell="vellum_grid" if s > 0 else "vellum_fold", parent=body,
                     location=(s * 0.166, -0.006, 0.800), rotation=(0.05, 0.0, s * 1.25))
    back_pts = [(-0.140, 0.320), (0.140, 0.320), (0.160, 0.050), (0.110, -0.240),
                (0.010, -0.360), (-0.100, -0.220), (-0.155, 0.060)]
    mb.add_prism(N("apronBack"), back_pts, 0.026, "BodyPBR", cell="vellum_grid", parent=body,
                 location=(0.0, 0.118, 0.800), rotation=(0.10, 0.0, 0.0))
    mb.add_box(N("apronBackLine"), (0.010, 0.016, 0.420), "BodyPBR", cell="graphite", parent=body,
               location=(0.0, 0.150, 0.800), rotation=(0.10, 0.0, 0.0))
    # Team-coloured bookmark ribbon with a secondary border, hanging at the left hip.
    bookmark_border = [(-0.043, 0.024), (0.043, 0.024), (0.052, -0.245), (0.012, -0.345),
                       (-0.040, -0.255)]
    bookmark = [(-0.037, 0.020), (0.037, 0.020), (0.045, -0.238), (0.010, -0.330),
                (-0.034, -0.248)]
    mb.add_prism(N("bookmarkTrim"), bookmark_border, 0.018, "OwnerSecondary", parent=body,
                 location=(0.176, -0.140, 1.055), rotation=(-0.06, 0.0, -0.07))
    mb.add_prism(N("bookmark"), bookmark, 0.022, "OwnerPrimary", parent=body,
                 location=(0.176, -0.130, 1.055), rotation=(-0.06, 0.0, -0.07))
    mb.add_box(N("bookmarkNotch"), (0.016, 0.018, 0.060), "BodyPBR", cell="redline", parent=body,
               location=(0.159, -0.134, 0.760), rotation=(-0.06, 0.0, -0.07))
    # Brass drafting divider clipped at the right hip.
    hinge = (-0.180, -0.062, 1.072)
    mb.add_octa(N("dividerHinge"), 0.038, "BodyPBR", cell="brass_bright", parent=body,
                location=hinge, scale_xyz=(0.95, 0.55, 1.0))
    mb.add_torus(N("dividerHingeRing"), 0.030, 0.008, 8, 3, "BodyPBR", cell="brass_dark", parent=body,
                 location=hinge)
    _between(mb, N("dividerLegA"), hinge, (-0.222, -0.086, 0.748), 0.012, 0.007, 5, "brass_bright",
             parent=body)
    _between(mb, N("dividerLegB"), hinge, (-0.132, -0.096, 0.770), 0.012, 0.007, 5, "brass",
             parent=body)
    mb.add_octa(N("dividerTip"), 0.018, "EmissiveGlow", parent=body,
                location=(-0.224, -0.088, 0.734), scale_xyz=(0.7, 0.7, 1.35))
    # Rolled vellum scroll tucked at the left-rear hip.
    scroll_p0 = (0.180, 0.072, 1.038)
    scroll_p1 = (0.214, 0.104, 0.736)
    _between(mb, N("hipScroll"), scroll_p0, scroll_p1, 0.036, 0.033, 8, "vellum_grid", parent=body,
             smooth=True)
    _torus_along(mb, N("hipScrollBandA"), scroll_p0, scroll_p1, 0.039, 0.010, "brass_dark", body,
                 segs=(8, 3), at=0.08)
    _torus_along(mb, N("hipScrollBandB"), scroll_p0, scroll_p1, 0.037, 0.010, "brass_dark", body,
                 segs=(8, 3), at=0.92)
    _torus_along(mb, N("hipScrollTie"), scroll_p0, scroll_p1, 0.038, 0.012, None, body,
                 segs=(8, 3), at=0.52, mat="OwnerSecondary")

    # ------------------------------------------------- origami scarf & tails
    mb.add_cylinder(N("scarfCollar"), 8, 0.084, 0.100, 0.085, "OwnerPrimary", parent=body,
                    location=(0.0, 0.004, 1.592), scale=(1.0, 0.86, 1.0))
    mb.add_cylinder(N("scarfCollarEdge"), 8, 0.103, 0.099, 0.020, "OwnerSecondary", parent=body,
                    location=(0.0, 0.004, 1.638), scale=(1.0, 0.86, 1.0))
    # Popped origami collar wings behind the neck.
    wing_r = [(0.040, 0.015), (0.108, 0.000), (0.168, 0.112), (0.094, 0.090)]
    wing_l = [(-x, z) for x, z in reversed(wing_r)]
    mb.add_prism(N("collarWingR"), wing_l, 0.022, "OwnerPrimary", parent=body,
                 location=(0.0, 0.060, 1.560), rotation=(0.16, 0.0, 0.0))
    mb.add_prism(N("collarWingL"), wing_r, 0.022, "OwnerPrimary", parent=body,
                 location=(0.0, 0.064, 1.560), rotation=(0.16, 0.0, 0.0))
    lapel_r = [(0.025, 0.085), (0.176, 0.030), (0.132, -0.118), (0.028, -0.055)]
    lapel_l = [(-x, z) for x, z in reversed(lapel_r)]
    mb.add_prism(N("lapelR"), lapel_l, 0.024, "OwnerPrimary", parent=body,
                 location=(0.0, -0.113, 1.520))
    mb.add_prism(N("lapelL"), lapel_r, 0.024, "OwnerPrimary", parent=body,
                 location=(0.0, -0.116, 1.520))
    mb.add_prism(N("lapelTrimR"), [(-0.052, 0.036), (-0.166, 0.006), (-0.136, -0.042), (-0.062, -0.012)],
                 0.016, "OwnerSecondary", parent=body, location=(0.0, -0.126, 1.520))
    mb.add_prism(N("lapelTrimL"), [(0.052, 0.036), (0.166, 0.006), (0.136, -0.042), (0.062, -0.012)],
                 0.016, "OwnerSecondary", parent=body, location=(0.0, -0.131, 1.520))
    mb.add_octa(N("scarfBroochBase"), 0.058, "BodyPBR", cell="brass_bright", parent=body,
                location=(0.0, -0.138, 1.528), scale_xyz=(1.0, 0.40, 1.15))
    mb.add_octa(N("scarfBrooch"), 0.038, "OwnerAccent", parent=body,
                location=(0.0, -0.152, 1.528), scale_xyz=(1.0, 0.35, 1.15))
    # Trailing folded scarf tails behind the left shoulder.
    tail_a = [(-0.048, 0.030), (0.048, 0.020), (0.064, -0.180), (0.028, -0.330),
              (-0.010, -0.240), (-0.062, -0.210)]
    mb.add_prism(N("scarfTailA"), tail_a, 0.022, "OwnerPrimary", parent=body,
                 location=(0.158, 0.145, 1.585), rotation=(0.34, 0.12, -0.34))
    tail_b = [(-0.036, 0.022), (0.036, 0.012), (0.050, -0.150), (0.012, -0.270),
              (-0.016, -0.180), (-0.050, -0.150)]
    mb.add_prism(N("scarfTailB"), tail_b, 0.018, "OwnerSecondary", parent=body,
                 location=(0.106, 0.182, 1.565), rotation=(0.28, 0.18, -0.58))
    mb.add_octa(N("scarfTailTipA"), 0.026, "BodyPBR", cell="redline", parent=body,
                location=(0.222, 0.292, 1.305), scale_xyz=(0.75, 0.5, 1.25))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_prism(N(f"shoulderFold{tag}"),
                     [(-0.078, 0.015), (0.075, 0.045), (0.105, -0.020), (0.020, -0.080), (-0.075, -0.040)],
                     0.036, "BodyPBR", cell="vellum_grid", parent=body,
                     location=(s * 0.215, -0.015, 1.520), rotation=(0.0, s * 0.25, s * 0.20))

    # ------------------------------------------------------------- arms & hands
    # Left arm (+X) holds a rolled blueprint scroll.
    mb.add_icosphere(N("shoulderL"), 2, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                     location=(0.196, 0.0, 1.475), scale=(0.082, 0.080, 0.082), smooth=True)
    _between(mb, N("upperArmL"), (0.205, 0.0, 1.46), (0.280, -0.020, 1.255), 0.057, 0.049, 8,
             "plaster_grid", parent=body, smooth=True)
    mb.add_icosphere(N("elbowL"), 1, 0.054, "BodyPBR", cell="plaster_dark", parent=body,
                     location=(0.283, -0.026, 1.240), smooth=True)
    mb.add_octa(N("elbowPinL"), 0.026, "BodyPBR", cell="brass_bright", parent=body,
                location=(0.283, -0.078, 1.240), scale_xyz=(1.0, 0.55, 1.0))
    _between(mb, N("forearmL"), (0.283, -0.026, 1.240), (0.262, -0.145, 1.045), 0.049, 0.041, 8,
             "plaster_grid", parent=body, smooth=True)
    _between(mb, N("cuffL"), (0.267, -0.122, 1.082), (0.260, -0.152, 1.032), 0.052, 0.064, 6,
             "vellum_fold", parent=body)
    mb.add_icosphere(N("palmL"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                     location=(0.250, -0.176, 0.994), scale=(0.040, 0.037, 0.054), smooth=True)
    for i, dx in enumerate((-0.022, 0.0, 0.022)):
        _between(mb, N(f"fingerL{i}"), (0.250 + dx, -0.188, 0.984),
                 (0.250 + dx, -0.224, 0.953), 0.013, 0.009, 5, "plaster_smooth", parent=body,
                 smooth=True)
    _between(mb, N("thumbL"), (0.230, -0.178, 1.004), (0.228, -0.208, 0.976), 0.014, 0.010, 5,
             "plaster_smooth", parent=body, smooth=True)
    # Rolled blueprint scroll held by the left hand.
    sc0 = (0.218, -0.322, 1.020)
    sc1 = (0.320, -0.070, 0.955)
    _between(mb, N("scroll"), sc0, sc1, 0.038, 0.036, 8, "vellum_grid", parent=body, smooth=True)
    _torus_along(mb, N("scrollBandA"), sc0, sc1, 0.040, 0.010, "brass_dark", body, segs=(10, 3), at=0.08)
    _torus_along(mb, N("scrollBandB"), sc0, sc1, 0.039, 0.010, "brass_dark", body, segs=(10, 3), at=0.92)
    _torus_along(mb, N("scrollRibbon"), sc0, sc1, 0.041, 0.013, None, body, segs=(10, 3), at=0.55,
                 mat="OwnerPrimary")

    # Right arm (-X) raised, presenting the floating stylus.
    mb.add_icosphere(N("shoulderR"), 2, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                     location=(-0.196, 0.0, 1.475), scale=(0.082, 0.080, 0.082), smooth=True)
    _between(mb, N("upperArmR"), (-0.205, -0.005, 1.46), (-0.320, -0.070, 1.265), 0.057, 0.049, 8,
             "plaster_grid", parent=body, smooth=True)
    mb.add_icosphere(N("elbowR"), 1, 0.054, "BodyPBR", cell="plaster_dark", parent=body,
                     location=(-0.325, -0.078, 1.250), smooth=True)
    mb.add_octa(N("elbowPinR"), 0.026, "BodyPBR", cell="brass_bright", parent=body,
                location=(-0.330, -0.130, 1.248), scale_xyz=(1.0, 0.55, 1.0))
    _between(mb, N("forearmR"), (-0.325, -0.078, 1.250), (-0.355, -0.215, 1.365), 0.049, 0.041, 8,
             "plaster_grid", parent=body, smooth=True)
    _between(mb, N("cuffR"), (-0.340, -0.155, 1.310), (-0.354, -0.202, 1.354), 0.052, 0.064, 6,
             "vellum_fold", parent=body)
    mb.add_icosphere(N("palmR"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                     location=(-0.360, -0.242, 1.390), scale=(0.040, 0.037, 0.052),
                     rotation=(-0.35, 0.0, 0.0), smooth=True)
    for i, dx in enumerate((-0.020, 0.0, 0.020)):
        _between(mb, N(f"fingerR{i}"), (-0.360 + dx, -0.256, 1.412),
                 (-0.366 + dx * 1.45, -0.272, 1.466), 0.012, 0.008, 5, "plaster_smooth",
                 parent=body, smooth=True)
    _between(mb, N("thumbR"), (-0.334, -0.250, 1.394), (-0.316, -0.276, 1.426), 0.014, 0.010, 5,
             "plaster_smooth", parent=body, smooth=True)

    # -------------------------------------------------- unfinished sculpted head
    _sculpted_head(mb, N("head"), body, cell="plaster_smooth")
    _between(mb, N("noseBridge"), (0.0, -0.098, 1.834), (0.0, -0.113, 1.772), 0.010, 0.016, 6,
             "plaster_smooth", parent=body, smooth=True)
    mb.add_sphere(N("noseTip"), 6, 4, 0.020, "BodyPBR", cell="plaster_smooth", parent=body,
                  location=(0.0, -0.111, 1.748), scale=(0.88, 0.88, 0.72), smooth=True)
    mb.add_box(N("nostril"), (0.026, 0.010, 0.004), "BodyPBR", cell="plaster_dark", parent=body,
               location=(0.0, -0.120, 1.727))
    for s, tag in ((1.0, "L"), (-1.0, "R")):
        mb.add_icosphere(N(f"brow{tag}"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                         location=(s * 0.045, -0.096, 1.846), rotation=(0.0, 0.0, s * -0.18),
                         scale=(0.029, 0.009, 0.008), smooth=True)
        mb.add_icosphere(N(f"ear{tag}"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                         location=(s * 0.094, 0.002, 1.788), scale=(0.021, 0.030, 0.050), smooth=True)
        mb.add_icosphere(N(f"earInner{tag}"), 1, 1.0, "BodyPBR", cell="plaster_dark", parent=body,
                         location=(s * 0.101, -0.012, 1.788), scale=(0.010, 0.015, 0.031), smooth=True)
    # Luminous cyan eye on the finished side (viewer-left = character right, -X).
    mb.add_icosphere(N("eyeSocketGlow"), 1, 1.0, "BodyPBR", cell="graphite", parent=body,
                     location=(-0.043, -0.100, 1.801), scale=(0.034, 0.016, 0.024), smooth=True)
    mb.add_sphere(N("eyeGlow"), 8, 5, 0.020, "EmissiveGlow", parent=body,
                  location=(-0.043, -0.109, 1.801), scale=(0.98, 0.44, 0.78), smooth=True)
    mb.add_octa(N("eyeGlint"), 0.008, "BodyPBR", cell="white_chalk", parent=body,
                location=(-0.049, -0.119, 1.810))
    mb.add_box(N("eyeGlowLid"), (0.040, 0.012, 0.006), "BodyPBR", cell="plaster_dark", parent=body,
               location=(-0.043, -0.103, 1.822), rotation=(0.10, 0.0, 0.12))
    # Unfinished blind eye sketched onto the +X side.
    mb.add_icosphere(N("eyeBlankSocket"), 1, 1.0, "BodyPBR", cell="plaster_dark", parent=body,
                     location=(0.043, -0.102, 1.800), scale=(0.033, 0.015, 0.021), smooth=True)
    mb.add_box(N("eyeBlankLashA"), (0.038, 0.010, 0.005), "BodyPBR", cell="graphite", parent=body,
               location=(0.043, -0.114, 1.803), rotation=(0.10, 0.0, -0.16))
    mb.add_box(N("eyeBlankLashB"), (0.036, 0.010, 0.005), "BodyPBR", cell="graphite", parent=body,
               location=(0.043, -0.114, 1.797), rotation=(0.10, 0.0, 0.16))
    mb.add_box(N("eyeBlankLine"), (0.040, 0.012, 0.006), "BodyPBR", cell="plaster_dark", parent=body,
               location=(0.043, -0.104, 1.821), rotation=(0.10, 0.0, -0.12))
    # Graphite crosshatch decal hugging the unfinished cheek (+X).
    _cheek_patch(mb, N("cheekHatch"), body, "plaster_hatch", center_x=0.056, center_z=1.758,
                 rx=0.032, rz=0.046)
    # Vermilion editor bracket mark `[` at the unfinished temple (+X).
    mb.add_box(N("cropBar"), (0.010, 0.012, 0.072), "EmissiveAccent", parent=body,
               location=(0.072, -0.066, 1.854), rotation=(0.0, 0.0, 0.10))
    for i, zz in enumerate((1.887, 1.821)):
        mb.add_box(N(f"cropArm{i}"), (0.043, 0.011, 0.010), "EmissiveAccent", parent=body,
                   location=(0.051, -0.080, zz), rotation=(0.0, 0.0, 0.62))
    # Calm sculpted mouth.
    mb.add_icosphere(N("lipUpper"), 1, 1.0, "BodyPBR", cell="plaster_smooth", parent=body,
                     location=(0.0, -0.084, 1.694), scale=(0.028, 0.009, 0.005), smooth=True)
    mb.add_icosphere(N("lipLower"), 1, 1.0, "BodyPBR", cell="plaster_dark", parent=body,
                     location=(0.0, -0.083, 1.683), scale=(0.021, 0.008, 0.006), smooth=True)
    mb.add_box(N("mouthLine"), (0.032, 0.008, 0.003), "BodyPBR", cell="plaster_dark", parent=body,
               location=(0.0, -0.089, 1.688))

    # --------------------------------------------- floating drafting compass (Spin)
    spin = mb.make_empty("Spin", parent=body, location=(0.0, 0.185, 1.375))
    mb.add_torus(N("compassOuter"), 0.395, 0.022, 20, 4, "BodyPBR", cell="brass_bright", parent=spin,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("compassCyan"), 0.330, 0.010, 16, 3, "EmissiveGlow", parent=spin,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("compassInner"), 0.255, 0.009, 14, 3, "BodyPBR", cell="brass", parent=spin,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    # Graduation ticks (brass cardinal points, vermilion proof diagonals).
    for i in range(8):
        a = i * math.tau / 8.0
        cell = "brass_bright" if i % 2 == 0 else "redline"
        mb.add_box(N(f"compassTick{i}"), (0.028, 0.036, 0.072), "BodyPBR", cell=cell, parent=spin,
                   location=(0.358 * math.sin(a), 0.0, 0.358 * math.cos(a)),
                   rotation=(0.0, a, 0.0))
    # Compass rose needles.
    mb.add_octa(N("needleNorth"), 0.070, "EmissiveGlow", parent=spin,
                location=(0.0, -0.012, 0.175), scale_xyz=(0.38, 0.26, 1.95))
    mb.add_octa(N("needleSouth"), 0.070, "BodyPBR", cell="redline", parent=spin,
                location=(0.0, -0.012, -0.175), scale_xyz=(0.38, 0.26, 1.95))
    for s, tag in ((1.0, "E"), (-1.0, "W")):
        mb.add_octa(N(f"needle{tag}"), 0.050, "BodyPBR", cell="brass_bright", parent=spin,
                    location=(s * 0.142, -0.012, 0.0), scale_xyz=(1.65, 0.26, 0.36))
    mb.add_icosphere(N("compassHub"), 1, 0.056, "BodyPBR", cell="brass_bright", parent=spin,
                     smooth=True)
    mb.add_torus(N("compassHubRing"), 0.074, 0.014, 12, 3, "BodyPBR", cell="brass", parent=spin,
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_octa(N("compassHubGem"), 0.032, "OwnerAccent", parent=spin,
                location=(0.0, -0.046, 0.0))
    # Small redline calibration brackets on the inner ring.
    for i in range(4):
        a = i * math.tau / 4.0 + math.pi / 4.0
        mb.add_octa(N(f"compassMark{i}"), 0.036, "BodyPBR", cell="redline", parent=spin,
                    location=(0.255 * math.sin(a), 0.0, 0.255 * math.cos(a)),
                    rotation=(0.0, a, 0.0), scale_xyz=(0.9, 0.65, 1.2))

    # ------------------------------------------ oversized floating ink-nib stylus
    weapon = mb.make_empty("Weapon", parent=body, location=(-0.425, -0.225, 1.235))
    W = weapon
    axis = Vector((-0.16, 0.11, 1.0)).normalized()
    rot_axis = axis.to_track_quat("Z", "Y").to_euler()

    def P(t):
        v = axis * t
        return (v.x, v.y, v.z)

    _between(mb, N("stylusShaft"), P(-0.18), P(0.42), 0.041, 0.032, 8, "graphite", parent=W, smooth=True)
    _between(mb, N("stylusGrip"), P(-0.015), P(0.185), 0.045, 0.045, 8, "graphite_light", parent=W,
             smooth=True)
    for i, (t0, t1, rad, cell) in enumerate(((0.185, 0.228, 0.055, "brass_bright"),
                                             (0.258, 0.290, 0.048, "brass"),
                                             (-0.085, -0.045, 0.054, "brass_bright"))):
        _between(mb, N(f"stylusCollar{i}"), P(t0), P(t1), rad, rad, 8, cell, parent=W)
    _torus_along(mb, N("stylusGlowBandA"), P(0.0), P(1.0), 0.050, 0.010, None, W, segs=(10, 3),
                 at=0.240, mat="EmissiveGlow")
    _torus_along(mb, N("stylusGlowBandB"), P(0.0), P(1.0), 0.054, 0.009, None, W, segs=(10, 3),
                 at=-0.064, mat="EmissiveGlow")
    mb.add_octa(N("stylusFinial"), 0.060, "BodyPBR", cell="brass_bright", parent=W,
                location=P(0.478), rotation=(rot_axis.x, rot_axis.y, rot_axis.z),
                scale_xyz=(0.82, 0.82, 1.55))
    mb.add_icosphere(N("stylusFinialTip"), 1, 0.022, "EmissiveGlow", parent=W,
                     location=P(0.558), smooth=True)
    _between(mb, N("nibHolder"), P(-0.170), P(-0.335), 0.040, 0.076, 8, "brass_bright", parent=W,
             smooth=True)
    _torus_along(mb, N("nibRing"), P(0.0), P(1.0), 0.078, 0.012, "brass", W, segs=(12, 3), at=-0.338)
    _torus_along(mb, N("nibRingDark"), P(0.0), P(1.0), 0.045, 0.010, "brass_dark", W, segs=(10, 3),
                 at=-0.162)
    nib_frame = _frame(mb, "NibFrame", W, P(-0.300), (rot_axis.x, rot_axis.y, rot_axis.z))
    nib_pts = [(-0.068, 0.015), (0.068, 0.015), (0.094, -0.070), (0.072, -0.170),
               (0.036, -0.275), (0.000, -0.345), (-0.036, -0.275), (-0.072, -0.170),
               (-0.094, -0.070)]
    mb.add_prism(N("nibBlade"), nib_pts, 0.030, "BodyPBR", cell="brass_bright", parent=nib_frame)
    mb.add_prism(N("nibInset"), [(-0.044, -0.035), (0.044, -0.035), (0.034, -0.170),
                                  (0.0, -0.270), (-0.034, -0.170)],
                 0.034, "BodyPBR", cell="brass", parent=nib_frame)
    mb.add_box(N("nibSlit"), (0.018, 0.044, 0.215), "EmissiveGlow", parent=nib_frame,
               location=(0.0, 0.0, -0.185))
    mb.add_cylinder(N("nibBreather"), 8, 0.023, 0.023, 0.048, "EmissiveGlow", parent=nib_frame,
                    location=(0.0, 0.0, -0.072), rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(N("nibBreatherRing"), 0.030, 0.008, 10, 3, "BodyPBR", cell="brass_dark",
                 parent=nib_frame, location=(0.0, 0.0, -0.072),
                 rotation=(math.pi * 0.5, 0.0, 0.0))
    mb.add_octa(N("nibTip"), 0.020, "EmissiveGlow", parent=nib_frame,
                location=(0.0, 0.0, -0.350), scale_xyz=(0.85, 0.85, 1.25))
    mb.add_icosphere(N("inkDrop"), 1, 0.024, "EmissiveGlow", parent=W,
                     location=P(-0.665), scale=(0.85, 0.85, 1.25), smooth=True)
    muzzle = mb.make_empty("Muzzle", parent=W, location=P(-0.630))

    # --------------------------------------------------------------- clips
    mb.add_clip("idle", {
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (24, (0.0, 0.0, 0.018)), (48, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (24, (0.014, 0.0, 0.010)),
                                    (48, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (24, (1.12, 1.12, 1.12)), (48, (1.0, 1.0, 1.0))]},
        "Spin": {"rotation_euler": _spin_keys(1.0, 8, 1, 48)},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (24, (0.028, 0.0, 0.020)),
                                      (48, (0.0, 0.0, 0.0))],
                   "location": [(1, (-0.425, -0.225, 1.235)), (24, (-0.425, -0.225, 1.258)),
                                (48, (-0.425, -0.225, 1.235))]},
    })
    mb.add_clip("move", {
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.52, 0.0, 0.0)), (15, (0.0, 0.0, 0.0)),
                                     (22, (-0.52, 0.0, 0.0)), (28, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (-0.52, 0.0, 0.0)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.52, 0.0, 0.0)), (28, (0.0, 0.0, 0.0))]},
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (8, (0.0, 0.0, 0.040)), (15, (0.0, 0.0, 0.006)),
                               (22, (0.0, 0.0, 0.040)), (28, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.035, 0.0, 0.025)), (15, (0.0, 0.0, 0.0)),
                                     (22, (0.035, 0.0, -0.025)), (28, (0.0, 0.0, 0.0))]},
        "Spin": {"rotation_euler": _spin_keys(1.0, 4, 1, 28)},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (8, (0.05, 0.0, 0.04)),
                                      (15, (0.0, 0.0, 0.0)), (22, (0.05, 0.0, -0.04)),
                                      (28, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (8, (1.06, 1.06, 1.06)), (15, (1.0, 1.0, 1.0)),
                            (22, (1.06, 1.06, 1.06)), (28, (1.0, 1.0, 1.0))]},
    })
    mb.add_clip("attack", {
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (-0.58, 0.0, 0.20)),
                                      (10, (0.86, 0.0, -0.36)), (14, (0.28, 0.0, -0.12)),
                                      (18, (0.0, 0.0, 0.0))]},
        "Body": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (5, (-0.13, 0.0, 0.0)),
                                     (10, (0.22, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))],
                 "location": [(1, (0.0, 0.0, 0.0)), (10, (0.0, -0.045, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (9, (0.20, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (9, (-0.20, 0.0, 0.0)), (18, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (5, (1.30, 1.30, 1.30)), (10, (1.48, 1.48, 1.48)),
                            (18, (1.0, 1.0, 1.0))]},
        "Spin": {"rotation_euler": _spin_keys(2.0, 6, 1, 18)},
    })
    mb.add_clip("cast", {
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (12, (-0.42, 0.0, 0.10)),
                                      (24, (-0.42, 0.0, 0.10)), (36, (0.0, 0.0, 0.0))],
                   "location": [(1, (-0.425, -0.225, 1.235)), (12, (-0.425, -0.245, 1.315)),
                                (24, (-0.425, -0.245, 1.315)), (36, (-0.425, -0.225, 1.235))]},
        "Body": {"location": [(1, (0.0, 0.0, 0.0)), (12, (0.0, 0.0, 0.060)),
                               (24, (0.0, 0.0, 0.060)), (36, (0.0, 0.0, 0.0))],
                 "rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (-0.04, 0.0, 0.0)), (36, (0.0, 0.0, 0.0))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (12, (1.50, 1.50, 1.50)), (24, (1.36, 1.36, 1.36)),
                            (36, (1.0, 1.0, 1.0))]},
        "Spin": {"rotation_euler": _spin_keys(2.0, 8, 1, 36)},
    })
    mb.add_clip("death", {
        "Body": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (12, (-0.34, 0.0, 0.09)),
                                     (30, (-1.02, 0.0, 0.16))],
                 "location": [(1, (0.0, 0.0, 0.0)), (12, (0.0, 0.02, -0.09)),
                              (30, (0.0, 0.12, -0.44))]},
        "LegL": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (0.55, 0.0, 0.0)), (30, (0.92, 0.0, 0.0))]},
        "LegR": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (-0.28, 0.0, 0.0)), (30, (-0.50, 0.0, 0.0))]},
        "Weapon": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (15, (0.48, 0.0, 0.22)),
                                      (30, (1.22, 0.0, 0.46))],
                   "location": [(1, (-0.425, -0.225, 1.235)), (30, (-0.500, -0.500, 0.260))]},
        "Spin": {"rotation_euler": [(1, (0.0, 0.0, 0.0)), (18, (0.25, 0.0, 1.4)),
                                    (30, (0.65, 0.28, 2.6))],
                 "location": [(1, (0.0, 0.185, 1.375)), (30, (0.08, 0.260, 0.800))]},
        "Glow": {"scale": [(1, (1.0, 1.0, 1.0)), (30, (0.20, 0.20, 0.20))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, -0.05, 1.00),
        "preview_ortho_scale": 2.42,
        "preview_ground_z": 0.0,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
