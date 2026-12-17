"""Builders for Blender-authored choir units (called by tools/unit_models.py).

Choir aesthetic: dignified intelligent animals/plants built from bone/chitin ivory
(porcelain cells), bark/wood, moss/leaf, coral petals and glowing mint mycelium.
Front is -Y in Blender (+Z glTF).
"""
from __future__ import annotations

import math


# ---------------------------------------------------------------------------
# Small authoring helpers
# ---------------------------------------------------------------------------

def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _leaf2d(ax, ay, bx, by, w):
    """7-point leaf/petal polygon in 2D from base (ax,ay) to tip (bx,by)."""
    dx, dy = bx - ax, by - ay
    length = math.hypot(dx, dy) or 1e-6
    ux, uy = dx / length, dy / length
    px, py = -uy, ux
    return [
        (ax - px * w * 0.30, ay - py * w * 0.30),
        (ax + dx * 0.40 - px * w, ay + dy * 0.40 - py * w),
        (ax + dx * 0.78 - px * w * 0.45, ay + dy * 0.78 - py * w * 0.45),
        (bx, by),
        (ax + dx * 0.78 + px * w * 0.45, ay + dy * 0.78 + py * w * 0.45),
        (ax + dx * 0.40 + px * w, ay + dy * 0.40 + py * w),
        (ax + px * w * 0.30, ay + py * w * 0.30),
    ]


def _leaf_xz(kit, name, ax, az, bx, bz, w, thick, mat, cell=None, parent=None, y=0.0):
    return kit.prism_xz(name, _leaf2d(ax, az, bx, bz, w), thick, mat, cell=cell,
                        parent=parent, loc=(0.0, y, 0.0))


def _prism_xy(kit, name, pts_xy, thick, mat, cell=None, parent=None,
              loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0)):
    # unit_kit.prism_xy mirrors Y internally; pre-negate so intended (x, y) lands on +Y.
    prism_xy_fn = kit.prism_xy
    return prism_xy_fn(name, [(x, -y) for x, y in pts_xy], thick, mat, cell=cell,
                       parent=parent, loc=loc, rot=rot)


def _leaf_xy(kit, name, ax, ay, bx, by, w, thick, mat, cell=None, parent=None, z=0.0):
    return _prism_xy(kit, name, _leaf2d(ax, ay, bx, by, w), thick, mat, cell=cell,
                     parent=parent, loc=(0.0, 0.0, z))


def _leaf_yz(kit, name, ay, az, by, bz, w, thick, mat, cell=None, parent=None, x=0.0):
    return kit.prism_xz(name, _leaf2d(ay, az, by, bz, w), thick, mat, cell=cell,
                        parent=parent, loc=(x, 0.0, 0.0), rot=(0.0, 0.0, math.pi / 2))


def _sym_between(kit, name, p0, p1, r0, r1, mat, parent=None, verts=6, smooth=True, cell=None):
    return kit.between(name, p0, p1, r0, r1, verts, mat, cell=cell, parent=parent, smooth=smooth)


# ---------------------------------------------------------------------------
# 1. FORAGER - compact hunched badger/pangolin worker with twin seed-panniers
# ---------------------------------------------------------------------------

def build_forager(kit):
    # Hunched body + pale chest bib
    kit.ico("for_body", 2, 1.0, "wood_dark", parent=kit.body, loc=(0.0, 0.06, 0.98), scale=(0.42, 0.60, 0.38))
    kit.ico("for_hump", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.16, 1.08), scale=(0.40, 0.44, 0.36))
    kit.ico("for_rump", 2, 1.0, "wood_dark", parent=kit.body, loc=(0.0, 0.34, 0.92), scale=(0.36, 0.36, 0.32))
    kit.ico("for_bib", 2, 1.0, "porcelain_dark", parent=kit.body, loc=(0.0, -0.40, 0.92), scale=(0.26, 0.20, 0.28))

    # Overlapping ivory pangolin scutes along the back
    scutes = [
        ((0.0, -0.44, 1.26), (0.36, 0.28), (0.24, 0.20), 0.10, -0.25, "porcelain"),
        ((0.0, -0.20, 1.40), (0.44, 0.34), (0.30, 0.24), 0.12, -0.08, "porcelain_trim"),
        ((0.0, 0.06, 1.38), (0.42, 0.34), (0.28, 0.22), 0.12, 0.10, "porcelain_dark"),
        ((0.0, 0.32, 1.24), (0.34, 0.30), (0.20, 0.18), 0.10, 0.32, "porcelain"),
    ]
    for i, (loc, sb, st, h, rx, mat) in enumerate(scutes):
        kit.frustum(f"for_scute{i}", sb, st, h, mat, parent=kit.body, loc=loc, rot=(rx, 0.0, 0.0))

    # Head: badger mask, snout, ears, eyes, whiskers
    kit.ico("for_head", 2, 1.0, "porcelain", parent=kit.body, loc=(0.0, -0.60, 1.10), scale=(0.23, 0.24, 0.21))
    kit.frustum("for_snout", (0.22, 0.20), (0.11, 0.10), 0.30, "porcelain_trim",
                parent=kit.body, loc=(0.0, -0.78, 1.04), rot=(math.pi / 2, 0.0, 0.0))
    kit.ico("for_nose", 1, 0.045, "hair", parent=kit.body, loc=(0.0, -0.94, 1.05), scale=(1.0, 0.8, 0.75))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box(f"for_mask{tag}", (0.055, 0.30, 0.045), "wood_dark", parent=kit.body,
                loc=(s * 0.105, -0.71, 1.155), rot=(0.12, 0.0, s * 0.10))
        kit.ico(f"for_eye{tag}", 1, 1.0, "eye", parent=kit.body, loc=(s * 0.12, -0.76, 1.12), scale=(0.032, 0.03, 0.035))
        kit.ico(f"for_ear{tag}", 1, 1.0, "wood_dark", parent=kit.body, loc=(s * 0.185, -0.53, 1.29), scale=(0.07, 0.04, 0.085))
        kit.octa(f"for_earin{tag}", 0.04, "accent_dark", parent=kit.body, loc=(s * 0.185, -0.565, 1.29), shape_scale=(1.0, 0.4, 1.0))
        for w in range(2):
            kit.box(f"for_whisk{tag}{w}", (0.012, 0.16, 0.012), "porcelain_trim", parent=kit.body,
                    loc=(s * (0.15 + 0.02 * w), -0.82, 1.02 - 0.03 * w), rot=(0.15 * (w - 0.5), 0.0, s * (0.35 + 0.25 * w)))

    # Glowing antenna-mushroom crest (Glow)
    glow_loc = (0.0, -0.40, 1.38)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.cyl("for_gl_stem", 6, 0.036, 0.028, 0.22, "porcelain_trim", parent=G, loc=(0.0, -0.02, 0.10), smooth=True)
    kit.sphere("for_gl_cap", 8, 6, 0.135, "EmissiveGlow", parent=G, loc=(0.0, -0.02, 0.24), scale=(1.0, 1.0, 0.62))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.cyl(f"for_gl_sstem{tag}", 6, 0.022, 0.018, 0.13, "porcelain_trim", parent=G,
                loc=(s * 0.115, 0.02, 0.055), smooth=True)
        kit.sphere(f"for_gl_scap{tag}", 6, 4, 0.08, "EmissiveGlow", parent=G,
                   loc=(s * 0.115, 0.02, 0.125), scale=(1.0, 1.0, 0.65))
        kit.between(f"for_gl_antenna{tag}", (s * 0.055, 0.0, 0.28), (s * 0.14, 0.05, 0.46), 0.014, 0.004, 4,
                    "EmissiveGlow", parent=G)
    for i, (dx, dy, dz) in enumerate(((0.045, -0.10, 0.27), (-0.055, -0.04, 0.29), (0.02, 0.06, 0.285))):
        kit.octa(f"for_gl_spot{i}", 0.032, "EmissiveAccent", parent=G, loc=(dx, dy, dz), shape_scale=(1.0, 1.0, 0.5))

    # Twin woven seed-panniers with painted cloth covers
    for s, tag in ((1, "L"), (-1, "R")):
        bx = s * 0.555
        kit.cyl(f"for_basket{tag}", 8, 0.17, 0.235, 0.36, "weave", parent=kit.body,
                loc=(bx, 0.14, 0.94), rot=(0.0, -s * 0.14, 0.0), smooth=False)
        kit.torus(f"for_basketrim{tag}", 0.225, 0.028, 10, 3, "weave_dark", parent=kit.body,
                  loc=(s * 0.585, 0.14, 1.115), rot=(0.0, -s * 0.14, 0.0))
        kit.box(f"for_basketband{tag}", (0.30, 0.36, 0.05), "weave_dark", parent=kit.body,
                loc=(bx, 0.14, 0.88), rot=(0.0, -s * 0.14, 0.0))
        kit.frustum(f"for_basketcloth{tag}", (0.24, 0.34), (0.32, 0.40), 0.055, "OwnerPrimary",
                    parent=kit.body, loc=(s * 0.59, 0.14, 1.155), rot=(0.0, -s * 0.14, 0.0))
        kit.box(f"for_baskettrim{tag}", (0.31, 0.075, 0.04), "OwnerSecondary", parent=kit.body,
                loc=(s * 0.605, 0.14, 1.19), rot=(0.0, -s * 0.14, 0.0))
        kit.octa(f"for_emblem{tag}", 0.075, "OwnerAccent", parent=kit.body,
                 loc=(s * 0.72, 0.14, 0.985), shape_scale=(0.30, 1.0, 1.0))
        # wicker shoulder straps
        kit.box_between(f"for_strap{tag}", (s * 0.50, 0.12, 1.16), (s * 0.16, 0.02, 1.42), 0.075, 0.028,
                        "OwnerSecondary", parent=kit.body)
        # gourds / seeds poking from the basket top
        seeds = [
            ((s * 0.48, 0.02, 1.24), 0.062, "accent_bright"),
            ((s * 0.63, 0.10, 1.245), 0.07, "gold_bright"),
            ((s * 0.54, 0.24, 1.235), 0.058, "core_bright"),
        ]
        for i, (loc, r, mat) in enumerate(seeds):
            kit.ico(f"for_seed{tag}{i}", 1, r, mat, parent=kit.body, loc=loc)
        # grain sheaf poking out back
        kit.between(f"for_wheat{tag}", (s * 0.60, 0.30, 1.18), (s * 0.68, 0.42, 1.42), 0.026, 0.008, 4,
                    "gold", parent=kit.body)

    # Tail tuft
    kit.ico("for_tail0", 1, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 0.66, 0.94), scale=(0.11, 0.16, 0.10))
    kit.ico("for_tail1", 1, 1.0, "porcelain", parent=kit.body, loc=(0.0, 0.80, 1.0), scale=(0.07, 0.10, 0.07))

    # Four digging legs (two per empty)
    leg_l, leg_r = kit.make_legs(0.27, 0.72)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        for fi, (ly, front) in enumerate(((-0.28, True), (0.34, False))):
            xo = 0.03
            kit.between(f"for_leg{tag}_{fi}_up", (0.0, ly, -0.02), (s * xo, ly, -0.34), 0.105, 0.075, 6,
                        "wood_dark", parent=leg, smooth=True)
            kit.between(f"for_leg{tag}_{fi}_lo", (s * xo, ly, -0.34), (s * xo, ly - 0.02, -0.60), 0.07, 0.052, 6,
                        "metal_dark", parent=leg, smooth=True)
            kit.frustum(f"for_leg{tag}_{fi}_paw", (0.17, 0.22), (0.12, 0.15), 0.10, "porcelain_dark",
                        parent=leg, loc=(s * xo, ly - 0.04, -0.67))
            n_cl = 3 if front else 2
            for ci in range(n_cl):
                dx = (ci - (n_cl - 1) / 2.0) * 0.055
                tip_len = 0.14 if front else 0.09
                kit.between(f"for_leg{tag}_{fi}_claw{ci}", (s * (xo + dx), ly - 0.13, -0.685),
                            (s * (xo + dx), ly - 0.13 - tip_len, -0.70), 0.030 if front else 0.024, 0.006, 4,
                            "porcelain", parent=leg)

    # Weapon: wicker-shafted root-digging fork tucked in the right harness
    wl = (0.44, -0.16, 1.02)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("for_w_shaft", _sub((0.46, -0.14, 0.62), wl), _sub((0.44, -0.22, 1.62), wl), 0.035, 0.028, 6,
                "wood", parent=W, smooth=True)
    kit.between("for_w_grip", _sub((0.452, -0.175, 0.86), wl), _sub((0.448, -0.20, 1.04), wl), 0.045, 0.042, 6,
                "leather_dark", parent=W)
    kit.between("for_w_collar", _sub((0.44, -0.215, 1.54), wl), _sub((0.44, -0.222, 1.63), wl), 0.05, 0.045, 6,
                "weave", parent=W)
    kit.ico("for_w_knot", 1, 0.055, "gold", parent=W, loc=_sub((0.44, -0.22, 1.65), wl))
    for i, (dx, dy, dz) in enumerate(((0.0, -0.24, 1.80), (0.11, -0.20, 1.73), (-0.11, -0.20, 1.73))):
        kit.between(f"for_w_prong{i}", _sub((0.44, -0.22, 1.64), wl), _sub((0.44 + dx, dy, dz), wl),
                    0.022, 0.005, 4, "porcelain", parent=W)
    kit.octa("for_w_leaf", 0.06, "core_bright", parent=W, loc=_sub((0.43, -0.21, 1.46), wl),
             shape_scale=(0.45, 1.0, 1.5))
    kit.muzzle.location = _sub((0.44, -0.46, 1.80), wl)


# ---------------------------------------------------------------------------
# 2. WOLFPACK - low loping canine with bushy tail and glowing throat chime
# ---------------------------------------------------------------------------

def build_wolfpack(kit):
    # Torso: chest, barrel, hips
    kit.ico("wp_chest", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.20, 1.15), scale=(0.28, 0.42, 0.32))
    kit.ico("wp_barrel", 2, 1.0, "cloth_dark", parent=kit.body, loc=(0.0, 0.10, 1.10), scale=(0.23, 0.34, 0.26))
    kit.ico("wp_hips", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 0.38, 1.12), scale=(0.25, 0.30, 0.27))
    kit.box("wp_belly", (0.22, 0.50, 0.08), "porcelain_dark", parent=kit.body, loc=(0.0, -0.04, 0.90))

    # mossy silver fur streaks along flanks
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box(f"wp_streak_f{tag}", (0.03, 0.34, 0.075), "porcelain_trim", parent=kit.body,
                loc=(s * 0.245, -0.14, 1.22), rot=(0.18, 0.0, s * 0.08))
        kit.box(f"wp_streak_h{tag}", (0.03, 0.28, 0.07), "porcelain_trim", parent=kit.body,
                loc=(s * 0.235, 0.36, 1.24), rot=(-0.15, 0.0, s * 0.08))
        # shoulder ridge tufts
        kit.octa(f"wp_tuft_sh{tag}", 0.075, "porcelain_trim", parent=kit.body,
                 loc=(s * 0.24, -0.26, 1.40), shape_scale=(0.6, 1.2, 1.0))
    # dorsal neck hackles
    for i, (y, z, h) in enumerate(((-0.42, 1.38, 0.20), (-0.31, 1.43, 0.17), (0.42, 1.34, 0.18), (0.52, 1.26, 0.15))):
        kit.between(f"wp_hackle{i}", (0.0, y, z), (0.0, y + 0.10, z + h), 0.055, 0.006, 4,
                    "metal_dark" if i % 2 == 0 else "porcelain_trim", parent=kit.body)

    # Saddle cloth / harness (team colors)
    kit.frustum("wp_saddle", (0.38, 0.34), (0.34, 0.28), 0.05, "OwnerPrimary", parent=kit.body,
                loc=(0.0, 0.04, 1.365))
    kit.box("wp_saddle_trim_f", (0.36, 0.055, 0.03), "OwnerSecondary", parent=kit.body, loc=(0.0, -0.10, 1.398))
    kit.box("wp_saddle_trim_b", (0.36, 0.055, 0.03), "OwnerSecondary", parent=kit.body, loc=(0.0, 0.18, 1.398))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box(f"wp_saddle_flap{tag}", (0.035, 0.24, 0.20), "OwnerPrimary", parent=kit.body,
                loc=(s * 0.225, 0.04, 1.27))
        kit.box(f"wp_saddle_flap_tip{tag}", (0.04, 0.25, 0.045), "OwnerSecondary", parent=kit.body,
                loc=(s * 0.228, 0.04, 1.185))
    kit.octa("wp_emblem", 0.062, "OwnerAccent", parent=kit.body, loc=(0.0, -0.31, 1.36), shape_scale=(1.0, 0.4, 1.2))

    # Neck, head, ears, face
    kit.between("wp_neck", (0.0, -0.34, 1.18), (0.0, -0.58, 1.44), 0.17, 0.145, 8, "cloth_dark", parent=kit.body, smooth=True)
    kit.ico("wp_head", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.64, 1.50), scale=(0.20, 0.24, 0.19))
    kit.frustum("wp_snout", (0.17, 0.16), (0.085, 0.08), 0.30, "metal_dark", parent=kit.body,
                loc=(0.0, -0.88, 1.44), rot=(math.pi / 2, 0.0, 0.0))
    kit.ico("wp_nose", 1, 0.046, "hair", parent=kit.body, loc=(0.0, -1.03, 1.45), scale=(1.0, 0.8, 0.75))
    for s, tag in ((1, "L"), (-1, "R")):
        # triangular ears
        pts = [(s * 0.05, 1.61), (s * 0.20, 1.61), (s * 0.215, 1.98)] if s > 0 else [(-0.20, 1.61), (-0.05, 1.61), (-0.215, 1.98)]
        kit.prism_xz(f"wp_ear{tag}", pts, 0.055, "metal_dark", parent=kit.body, loc=(0.0, -0.60, 0.0))
        pts_in = [(s * 0.085, 1.655), (s * 0.175, 1.655), (s * 0.195, 1.88)] if s > 0 else [(-0.175, 1.655), (-0.085, 1.655), (-0.195, 1.88)]
        kit.prism_xz(f"wp_earin{tag}", pts_in, 0.03, "accent_dark", parent=kit.body, loc=(0.0, -0.635, 0.0))
        kit.sphere(f"wp_eye{tag}", 6, 4, 0.036, "EmissiveAccent", parent=kit.body, loc=(s * 0.108, -0.765, 1.54))
        kit.box(f"wp_brow{tag}", (0.09, 0.05, 0.035), "porcelain_trim", parent=kit.body,
                loc=(s * 0.105, -0.755, 1.585), rot=(0.0, 0.0, s * -0.25))
        kit.ico(f"wp_cheek{tag}", 1, 0.07, "porcelain_trim", parent=kit.body,
                loc=(s * 0.185, -0.56, 1.39), scale=(0.55, 0.8, 1.15))
    # white muzzle mask patch
    kit.box("wp_mask", (0.115, 0.20, 0.035), "porcelain_trim", parent=kit.body, loc=(0.0, -0.86, 1.50))

    # Braided-vine collar + glowing throat chime (Glow)
    kit.torus("wp_collar", 0.235, 0.048, 12, 4, "wood", parent=kit.body, loc=(0.0, -0.45, 1.38), rot=(math.pi / 2, 0.0, 0.0))
    kit.torus("wp_collar_wrap", 0.25, 0.022, 12, 3, "weave", parent=kit.body, loc=(0.0, -0.465, 1.38), rot=(math.pi / 2, 0.0, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.octa(f"wp_collar_bead{tag}", 0.045, "gold_bright", parent=kit.body, loc=(s * 0.225, -0.47, 1.33))
    glow_loc = (0.0, -0.50, 1.12)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.between("wp_chime_cord", (0.0, 0.0, 0.08), (0.0, 0.03, 0.27), 0.014, 0.014, 4, "gold_bright", parent=G)
    kit.sphere("wp_chime_bell", 8, 6, 0.09, "EmissiveGlow", parent=G, loc=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.15))
    kit.ico("wp_chime_cap", 1, 0.045, "gold_bright", parent=G, loc=(0.0, 0.0, 0.095))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"wp_chime_rod{tag}", (s * 0.115, 0.02, 0.20), (s * 0.125, 0.02, 0.04), 0.012, 0.012, 4,
                    "weave", parent=G)
        kit.octa(f"wp_chime_drop{tag}", 0.04, "EmissiveGlow", parent=G, loc=(s * 0.125, 0.02, -0.01), shape_scale=(0.8, 0.8, 1.4))

    # Bushy swept tail
    kit.ico("wp_tail0", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 0.66, 1.16), scale=(0.13, 0.22, 0.12))
    kit.ico("wp_tail1", 2, 1.0, "cloth_dark", parent=kit.body, loc=(0.0, 0.88, 1.22), scale=(0.15, 0.24, 0.14))
    kit.ico("wp_tail2", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 1.08, 1.14), scale=(0.12, 0.20, 0.11))
    kit.ico("wp_tail3", 1, 1.0, "porcelain_trim", parent=kit.body, loc=(0.0, 1.22, 0.98), scale=(0.08, 0.13, 0.07))
    kit.between("wp_tailtip", (0.0, 1.24, 0.98), (0.0, 1.32, 0.86), 0.055, 0.01, 5, "porcelain_trim", parent=kit.body, smooth=True)

    # Weapon: snapping lower jaw + long ivory fangs (Muzzle at fang tips)
    wl = (0.0, -0.64, 1.38)
    kit.weapon.location = wl
    W = kit.weapon
    kit.frustum("wp_w_jaw", (0.15, 0.065), (0.075, 0.04), 0.32, "metal_dark", parent=W,
                loc=_sub((0.0, -0.80, 1.30), wl), rot=(math.pi / 2, 0.0, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"wp_w_fang{tag}", _sub((s * 0.065, -0.92, 1.30), wl), _sub((s * 0.075, -1.00, 1.50), wl),
                    0.030, 0.006, 5, "porcelain", parent=W, smooth=True)
        kit.between(f"wp_w_tooth{tag}", _sub((s * 0.075, -0.78, 1.31), wl), _sub((s * 0.08, -0.80, 1.43), wl),
                    0.022, 0.005, 4, "porcelain_trim", parent=W)
    kit.box("wp_w_tongue", (0.07, 0.20, 0.025), "accent_dark", parent=W, loc=_sub((0.0, -0.80, 1.325), wl))
    kit.muzzle.location = _sub((0.0, -1.00, 1.50), wl)

    # Four loping legs (two per empty) with chitin foreleg bracers
    leg_l, leg_r = kit.make_legs(0.20, 0.98)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        # front leg
        kit.between(f"wp_leg{tag}_fu", (0.0, -0.28, -0.02), (s * 0.06, -0.32, -0.40), 0.10, 0.065, 6,
                    "cloth_dark", parent=leg, smooth=True)
        kit.between(f"wp_leg{tag}_fl", (s * 0.06, -0.32, -0.40), (s * 0.05, -0.34, -0.78), 0.056, 0.038, 6,
                    "metal_dark", parent=leg, smooth=True)
        kit.between(f"wp_leg{tag}_fbracer", (s * 0.058, -0.323, -0.43), (s * 0.052, -0.332, -0.58), 0.064, 0.052, 6,
                    "porcelain_dark", parent=leg)
        kit.octa(f"wp_leg{tag}_fshelf", 0.07, "accent", parent=leg,
                 loc=(s * 0.125, -0.30, -0.44), shape_scale=(1.0, 0.6, 0.5))
        kit.frustum(f"wp_leg{tag}_fpaw", (0.15, 0.22), (0.11, 0.15), 0.10, "metal_dark", parent=leg,
                    loc=(s * 0.05, -0.38, -0.93))
        for ci in (-1, 1):
            kit.between(f"wp_leg{tag}_fclaw{ci}", (s * (0.05 + ci * 0.035), -0.47, -0.945),
                        (s * (0.05 + ci * 0.035), -0.55, -0.955), 0.024, 0.005, 4, "porcelain_trim", parent=leg)
        # hind leg (hocked)
        kit.between(f"wp_leg{tag}_hu", (0.0, 0.36, -0.02), (s * 0.07, 0.36, -0.40), 0.105, 0.065, 6,
                    "cloth_dark", parent=leg, smooth=True)
        kit.between(f"wp_leg{tag}_hl", (s * 0.07, 0.36, -0.40), (s * 0.06, 0.50, -0.76), 0.055, 0.036, 6,
                    "metal_dark", parent=leg, smooth=True)
        kit.between(f"wp_leg{tag}_hmeta", (s * 0.06, 0.50, -0.76), (s * 0.06, 0.42, -0.88), 0.038, 0.034, 5,
                    "metal_dark", parent=leg, smooth=True)
        kit.frustum(f"wp_leg{tag}_hpaw", (0.15, 0.21), (0.11, 0.14), 0.10, "metal_dark", parent=leg,
                    loc=(s * 0.06, 0.40, -0.93))
        for ci in (-1, 1):
            kit.between(f"wp_leg{tag}_hclaw{ci}", (s * (0.06 + ci * 0.035), 0.31, -0.945),
                        (s * (0.06 + ci * 0.035), 0.23, -0.955), 0.022, 0.005, 4, "porcelain_trim", parent=leg)


# ---------------------------------------------------------------------------
# 3. SPITTER - upright coiled cobra-lizard with flared botanical hood frill
# ---------------------------------------------------------------------------

def build_spitter(kit):
    # Coiled base + curled tail
    kit.torus("sp_coil", 0.30, 0.13, 12, 5, "core", parent=kit.body, loc=(0.0, 0.02, 0.15),
              scale=(1.05, 1.0, 0.88))
    kit.torus("sp_coil_ridge", 0.31, 0.035, 12, 3, "core_bright", parent=kit.body, loc=(0.0, 0.02, 0.25),
              scale=(1.03, 0.98, 1.0))
    kit.between("sp_tail0", (0.30, 0.02, 0.16), (0.46, 0.24, 0.14), 0.105, 0.075, 6, "core", parent=kit.body, smooth=True)
    kit.between("sp_tail1", (0.46, 0.24, 0.14), (0.34, 0.44, 0.12), 0.075, 0.05, 6, "core_swirl", parent=kit.body, smooth=True)
    kit.between("sp_tail2", (0.34, 0.44, 0.12), (0.12, 0.48, 0.10), 0.05, 0.018, 5, "core", parent=kit.body, smooth=True)
    kit.octa("sp_tailtip", 0.055, "accent_bright", parent=kit.body, loc=(0.08, 0.49, 0.109), shape_scale=(1.4, 0.6, 0.5))

    # S-curved upright torso
    spine = [
        (0.0, 0.02, 0.22, 0.215),
        (0.0, 0.10, 0.48, 0.195),
        (0.0, 0.02, 0.78, 0.17),
        (0.0, -0.10, 1.05, 0.15),
        (0.0, -0.06, 1.28, 0.14),
        (0.0, -0.14, 1.50, 0.125),
        (0.0, -0.22, 1.68, 0.108),
    ]
    for i in range(len(spine) - 1):
        a, b = spine[i], spine[i + 1]
        kit.between(f"sp_torso{i}", a[:3], b[:3], a[3], b[3], 8, "core" if i % 2 == 0 else "core_swirl",
                    parent=kit.body, smooth=True)
    for i, (x, y, z, r) in enumerate(spine):
        kit.sphere(f"sp_joint{i}", 6, 4, r, "core" if i % 2 == 0 else "core_swirl", parent=kit.body, loc=(x, y, z))
    # pale belly plates following the front of the torso
    for i, (y, z, w) in enumerate(((-0.115, 0.38, 0.22), (-0.155, 0.68, 0.20), (-0.255, 0.98, 0.17),
                                   (-0.215, 1.25, 0.16), (-0.27, 1.47, 0.14))):
        kit.box(f"sp_belly{i}", (w, 0.045, 0.16), "porcelain", parent=kit.body, loc=(0.0, y, z), rot=(0.12 * (i - 1), 0.0, 0.0))
    # dorsal leaf spines
    for i, (y, z, h) in enumerate(((0.27, 0.55, 0.18), (0.22, 0.88, 0.18), (0.10, 1.18, 0.17))):
        _leaf_yz(kit, f"sp_dorsal{i}", y, z, y + 0.16, z + h, 0.055, 0.035, "core_bright", parent=kit.body, x=0.0)

    # Wide flared botanical hood frill (two layered fans of coral/amber petals)
    outer = [
        ((0.0, 1.58), (0.0, 2.34), 0.115, "accent_bright"),
        ((-0.05, 1.60), (-0.34, 2.24), 0.125, "accent"),
        ((0.05, 1.60), (0.34, 2.24), 0.125, "accent"),
        ((-0.10, 1.56), (-0.62, 2.02), 0.135, "gold"),
        ((0.10, 1.56), (0.62, 2.02), 0.135, "gold"),
        ((-0.13, 1.52), (-0.76, 1.72), 0.13, "accent"),
        ((0.13, 1.52), (0.76, 1.72), 0.13, "accent_bright"),
    ]
    for i, ((ax, az), (bx, bz), w, mat) in enumerate(outer):
        _leaf_xz(kit, f"sp_frill_o{i}", ax, az, bx, bz, w, 0.05, mat, parent=kit.body, y=0.0)
    inner = [
        ((0.0, 1.64), (0.0, 2.16), 0.075, "gold_bright"),
        ((-0.04, 1.62), (-0.26, 2.06), 0.08, "accent_bright"),
        ((0.04, 1.62), (0.26, 2.06), 0.08, "accent_bright"),
        ((-0.08, 1.58), (-0.48, 1.86), 0.085, "gold_bright"),
        ((0.08, 1.58), (0.48, 1.86), 0.085, "gold_bright"),
    ]
    for i, ((ax, az), (bx, bz), w, mat) in enumerate(inner):
        _leaf_xz(kit, f"sp_frill_i{i}", ax, az, bx, bz, w, 0.045, mat, parent=kit.body, y=-0.055)
    # frill ribs
    for i, (tx, tz) in enumerate(((0.0, 2.30), (-0.32, 2.20), (0.32, 2.20), (-0.58, 2.0), (0.58, 2.0))):
        kit.between(f"sp_frill_rib{i}", (0.0, 0.035, 1.56), (tx, 0.035, tz), 0.022, 0.008, 4,
                    "wood", parent=kit.body)

    # Head (reptilian snout), eyes, brow leaves, crest
    kit.ico("sp_head", 2, 1.0, "core", parent=kit.body, loc=(0.0, -0.34, 1.86), scale=(0.17, 0.22, 0.15))
    kit.frustum("sp_snout", (0.19, 0.13), (0.10, 0.075), 0.30, "core_bright", parent=kit.body,
                loc=(0.0, -0.62, 1.83), rot=(math.pi / 2, 0.0, 0.0))
    kit.box("sp_snout_stripe", (0.12, 0.20, 0.025), "porcelain_trim", parent=kit.body, loc=(0.0, -0.64, 1.905))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"sp_eye{tag}", 6, 4, 0.042, "EmissiveAccent", parent=kit.body, loc=(s * 0.125, -0.52, 1.90))
        kit.box(f"sp_pupil{tag}", (0.012, 0.05, 0.045), "hair", parent=kit.body, loc=(s * 0.158, -0.535, 1.90))
        kit.box(f"sp_brow{tag}", (0.14, 0.10, 0.045), "accent", parent=kit.body,
                loc=(s * 0.11, -0.50, 1.965), rot=(0.1, s * -0.25, s * 0.2))
        kit.octa(f"sp_cheek_leaf{tag}", 0.07, "accent_bright", parent=kit.body,
                 loc=(s * 0.19, -0.42, 1.82), shape_scale=(0.7, 1.1, 0.5))
    # coral head crest sweeping back
    _leaf_yz(kit, "sp_crest0", -0.34, 1.97, -0.16, 2.16, 0.07, 0.04, "accent_bright", parent=kit.body)
    _leaf_yz(kit, "sp_crest1", -0.27, 1.99, 0.0, 2.12, 0.06, 0.035, "accent", parent=kit.body)
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_yz(kit, f"sp_crest_side{tag}", -0.42, 1.98, -0.22, 2.10, 0.05, 0.035, "gold", parent=kit.body, x=s * 0.10)

    # Glowing acid throat sacs (Glow)
    glow_loc = (0.0, -0.42, 1.58)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.sphere("sp_sac_main", 8, 6, 0.145, "EmissiveGlow", parent=G, loc=(0.0, -0.06, 0.0), scale=(0.88, 0.88, 1.16))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"sp_sac_cheek{tag}", 6, 4, 0.085, "EmissiveGlow", parent=G,
                   loc=(s * 0.12, -0.02, 0.085), scale=(1.0, 1.0, 1.05))
        kit.sphere(f"sp_sac_bub{tag}", 6, 4, 0.045, "core_bright", parent=G, loc=(s * 0.055, -0.14, -0.035))
    kit.octa("sp_sac_drip0", 0.042, "EmissiveGlow", parent=G, loc=(0.03, -0.07, -0.20), shape_scale=(0.8, 0.8, 1.3))
    kit.octa("sp_sac_drip1", 0.03, "EmissiveGlow", parent=G, loc=(-0.045, -0.05, -0.27), shape_scale=(0.8, 0.8, 1.3))

    # Mossy bandolier + pouches (team colors)
    kit.box_between("sp_bandolier", (0.20, -0.06, 1.44), (-0.24, 0.0, 0.92), 0.10, 0.035, "OwnerPrimary", parent=kit.body)
    kit.box_between("sp_bandolier_trim", (0.215, -0.08, 1.43), (-0.18, -0.015, 1.16), 0.04, 0.04, "OwnerSecondary", parent=kit.body)
    kit.box("sp_pouch", (0.13, 0.11, 0.15), "weave", parent=kit.body, loc=(-0.255, -0.02, 0.94), rot=(0.0, 0.12, 0.1))
    kit.box("sp_pouch_flap", (0.14, 0.12, 0.04), "weave_dark", parent=kit.body, loc=(-0.255, -0.02, 1.015), rot=(0.0, 0.12, 0.1))
    kit.octa("sp_emblem", 0.068, "OwnerAccent", parent=kit.body, loc=(0.115, -0.25, 1.29), shape_scale=(1.0, 0.4, 1.2))
    _leaf_xz(kit, "sp_shoulder_leafL", 0.19, 1.38, 0.32, 1.22, 0.045, 0.03, "core_bright", parent=kit.body, y=-0.10)
    _leaf_xz(kit, "sp_shoulder_leafR", -0.19, 1.38, -0.30, 1.20, 0.04, 0.03, "core", parent=kit.body, y=-0.10)

    # Small clawed lizard legs at the coil (two per empty)
    leg_l, leg_r = kit.make_legs(0.26, 0.40)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        kit.between(f"sp_leg{tag}_u", (s * 0.02, 0.08, 0.02), (s * 0.16, 0.04, -0.14), 0.078, 0.056, 6,
                    "core", parent=leg, smooth=True)
        kit.between(f"sp_leg{tag}_l", (s * 0.16, 0.04, -0.14), (s * 0.14, -0.08, -0.32), 0.048, 0.032, 6,
                    "core_swirl", parent=leg, smooth=True)
        kit.frustum(f"sp_leg{tag}_foot", (0.14, 0.20), (0.09, 0.13), 0.06, "core", parent=leg,
                    loc=(s * 0.15, -0.11, -0.37))
        for ci in (-1, 0, 1):
            kit.between(f"sp_leg{tag}_toe{ci}", (s * (0.15 + ci * 0.04), -0.18, -0.382),
                        (s * (0.15 + ci * 0.055), -0.26, -0.388), 0.022, 0.005, 4, "porcelain", parent=leg)

    # Weapon: lower jaw with fang tubes and acid bead (Muzzle at mouth tip)
    wl = (0.0, -0.48, 1.80)
    kit.weapon.location = wl
    W = kit.weapon
    kit.frustum("sp_w_jaw", (0.14, 0.05), (0.075, 0.035), 0.26, "porcelain", parent=W,
                loc=_sub((0.0, -0.62, 1.730), wl), rot=(math.pi / 2, 0.0, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"sp_w_fang{tag}", _sub((s * 0.06, -0.72, 1.74), wl), _sub((s * 0.062, -0.78, 1.66), wl),
                    0.024, 0.004, 4, "porcelain_trim", parent=W)
        kit.between(f"sp_w_duct{tag}", _sub((s * 0.085, -0.52, 1.76), wl), _sub((s * 0.075, -0.72, 1.74), wl),
                    0.024, 0.016, 4, "accent", parent=W)
    kit.sphere("sp_w_acid", 6, 4, 0.035, "EmissiveGlow", parent=W, loc=_sub((0.0, -0.78, 1.70), wl))
    kit.muzzle.location = _sub((0.0, -0.78, 1.70), wl)


# ---------------------------------------------------------------------------
# 4. BLASTCAP BEETLE - plump scarab with huge glowing amber puffball sac
# ---------------------------------------------------------------------------

def build_blastcap_beetle(kit):
    # Dark chitin carapace + twin elytra
    kit.ico("bl_body", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 0.02, 0.62), scale=(0.50, 0.68, 0.36))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.ico(f"bl_elytra{tag}", 2, 1.0, "wood_dark", parent=kit.body,
                loc=(s * 0.25, 0.08, 0.68), scale=(0.25, 0.60, 0.29))
        kit.box(f"bl_elytra_seam{tag}", (0.035, 1.05, 0.05), "porcelain_trim", parent=kit.body,
                loc=(s * 0.055, 0.06, 0.94), rot=(-0.12, 0.0, 0.0))
        kit.box(f"bl_elytra_edge{tag}", (0.05, 0.9, 0.04), "metal", parent=kit.body,
                loc=(s * 0.47, 0.06, 0.76), rot=(-0.25, 0.0, 0.0))
    # pronotum shield + moss collar
    kit.frustum("bl_pronotum", (0.62, 0.42), (0.46, 0.30), 0.22, "metal_dark", parent=kit.body,
                loc=(0.0, -0.46, 0.62), rot=(0.35, 0.0, 0.0))
    kit.box("bl_pronotum_rim", (0.58, 0.05, 0.055), "porcelain_trim", parent=kit.body,
            loc=(0.0, -0.60, 0.69), rot=(0.35, 0.0, 0.0))
    kit.ico("bl_collar_moss", 1, 1.0, "core", parent=kit.body, loc=(0.0, -0.34, 0.84), scale=(0.34, 0.18, 0.08))
    # head, glowing eyes
    kit.ico("bl_head", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.70, 0.52), scale=(0.25, 0.23, 0.19))
    kit.box("bl_face_plate", (0.22, 0.05, 0.10), "porcelain_dark", parent=kit.body, loc=(0.0, -0.90, 0.54))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"bl_eye{tag}", 6, 4, 0.048, "EmissiveAccent", parent=kit.body, loc=(s * 0.185, -0.84, 0.60))
        kit.octa(f"bl_cheek{tag}", 0.06, "accent", parent=kit.body, loc=(s * 0.25, -0.72, 0.52), shape_scale=(0.6, 1.0, 0.8))
        kit.between(f"bl_antenna{tag}", (s * 0.16, -0.86, 0.66), (s * 0.28, -1.02, 0.78), 0.018, 0.035, 4,
                    "accent_bright", parent=kit.body)

    # Team-color harness wrapped around the pronotum
    kit.frustum("bl_harness_primary", (0.64, 0.24), (0.58, 0.22), 0.09, "OwnerPrimary", parent=kit.body,
                loc=(0.0, -0.40, 0.56), rot=(0.25, 0.0, 0.0))
    kit.frustum("bl_harness_trim", (0.66, 0.14), (0.60, 0.13), 0.045, "OwnerSecondary", parent=kit.body,
                loc=(0.0, -0.44, 0.635), rot=(0.25, 0.0, 0.0))
    kit.octa("bl_emblem", 0.075, "OwnerAccent", parent=kit.body, loc=(0.0, -0.565, 0.705), shape_scale=(1.0, 0.35, 1.1))

    # Huge glowing amber puffball sac (Glow) with spots, motes, and woven collar
    glow_loc = (0.0, 0.06, 1.42)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.ico("bl_sac", 3, 0.62, "EmissiveAccent", parent=G, loc=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 0.92))
    # gills/collar ring at sac base
    kit.torus("bl_sac_collar", 0.46, 0.075, 12, 4, "accent", parent=G, loc=(0.0, 0.01, -0.42), scale=(1.0, 1.02, 0.85))
    kit.torus("bl_sac_weave", 0.49, 0.032, 12, 3, "weave", parent=G, loc=(0.0, 0.01, -0.36), scale=(1.0, 1.02, 0.85))
    # glowing moss + glassy patches on sac surface
    patches = [
        ((0.34, -0.34, 0.30), 0.17, "core_bright", (1.0, 1.0, 0.55)),
        ((-0.42, -0.18, 0.24), 0.15, "core_bright", (1.0, 1.0, 0.55)),
        ((0.12, 0.42, 0.30), 0.16, "core_bright", (1.0, 1.0, 0.55)),
        ((-0.28, 0.36, 0.16), 0.14, "glass", (1.0, 1.0, 0.55)),
        ((0.48, 0.16, -0.02), 0.13, "gold_bright", (0.8, 0.8, 0.8)),
        ((-0.48, 0.10, 0.06), 0.12, "glass", (0.8, 0.8, 0.8)),
        ((0.04, -0.52, 0.06), 0.13, "porcelain_trim", (0.8, 0.8, 0.8)),
    ]
    for i, (loc, r, mat, sc) in enumerate(patches):
        kit.ico(f"bl_patch{i}", 1, r, mat, parent=G, loc=loc, scale=sc)
    # ember motes floating around the sac
    motes = [
        (0.46, -0.26, 0.56, 0.06, "EmissiveGlow"),
        (-0.52, 0.10, 0.52, 0.055, "EmissiveAccent"),
        (0.16, 0.56, 0.60, 0.06, "EmissiveAccent"),
        (-0.22, -0.52, 0.52, 0.05, "EmissiveGlow"),
        (0.60, 0.22, 0.18, 0.045, "EmissiveAccent"),
        (-0.62, -0.12, 0.06, 0.05, "EmissiveGlow"),
        (0.04, 0.02, 0.74, 0.055, "EmissiveAccent"),
    ]
    for i, (x, y, z, r, mat) in enumerate(motes):
        kit.octa(f"bl_mote{i}", r, mat, parent=G, loc=(x, y, z))

    # Weapon: horned scarab face (cephalic horn, side horns, mandibles)
    wl = (0.0, -0.66, 0.66)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("bl_w_horn0", _sub((0.0, -0.74, 0.70), wl), _sub((0.0, -0.90, 0.98), wl), 0.075, 0.052, 6,
                "porcelain", parent=W, smooth=True)
    kit.between("bl_w_horn1", _sub((0.0, -0.90, 0.98), wl), _sub((0.0, -1.02, 1.22), wl), 0.052, 0.022, 6,
                "porcelain", parent=W, smooth=True)
    kit.between("bl_w_horn2", _sub((0.0, -1.02, 1.22), wl), _sub((0.0, -1.14, 1.30), wl), 0.024, 0.005, 5,
                "porcelain_trim", parent=W, smooth=True)
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"bl_w_sidehorn{tag}", _sub((s * 0.16, -0.74, 0.66), wl), _sub((s * 0.30, -0.96, 0.90), wl),
                    0.052, 0.006, 5, "porcelain_trim", parent=W)
        # mandible pincers
        kit.between(f"bl_w_mand0{tag}", _sub((s * 0.10, -0.84, 0.48), wl), _sub((s * 0.17, -1.00, 0.38), wl),
                    0.038, 0.028, 5, "metal_dark", parent=W)
        kit.between(f"bl_w_mand1{tag}", _sub((s * 0.17, -1.00, 0.38), wl), _sub((s * 0.06, -1.10, 0.40), wl),
                    0.028, 0.006, 5, "porcelain_dark", parent=W)
    kit.muzzle.location = _sub((0.0, -1.14, 1.30), wl)

    # Six scuttling scarab legs (three per empty)
    leg_l, leg_r = kit.make_legs(0.44, 0.44)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        for li, ly in enumerate((-0.36, 0.0, 0.36)):
            y2 = ly * 1.16
            y3 = ly * 1.34
            kit.between(f"bl_leg{tag}_{li}_fem", (s * 0.02, ly, 0.0), (s * 0.22, y2, -0.05), 0.06, 0.048, 6,
                        "metal_dark", parent=leg, smooth=True)
            kit.between(f"bl_leg{tag}_{li}_tib", (s * 0.22, y2, -0.05), (s * 0.31, y3, -0.38), 0.046, 0.028, 6,
                        "metal_dark", parent=leg, smooth=True)
            kit.between(f"bl_leg{tag}_{li}_spur", (s * 0.22, y2, -0.05), (s * 0.28, y2 - 0.04 * (1 if ly <= 0 else -1), 0.08),
                        0.032, 0.005, 4, "porcelain_dark", parent=leg)
            kit.between(f"bl_leg{tag}_{li}_claw", (s * 0.31, y3, -0.38), (s * 0.35, y3, -0.445), 0.028, 0.005, 4,
                        "porcelain", parent=leg)


# ---------------------------------------------------------------------------
# 5. ROOTWEAVER - antlered stag/dryad with hanging glowing lanterns + spin ring
# ---------------------------------------------------------------------------

def build_rootweaver(kit):
    # Slender deer body
    kit.ico("rw_chest", 2, 1.0, "wood_light", parent=kit.body, loc=(0.0, -0.18, 1.26), scale=(0.25, 0.40, 0.30))
    kit.ico("rw_barrel", 2, 1.0, "wood", parent=kit.body, loc=(0.0, 0.12, 1.22), scale=(0.22, 0.33, 0.25))
    kit.ico("rw_rump", 2, 1.0, "wood_light", parent=kit.body, loc=(0.0, 0.36, 1.24), scale=(0.24, 0.32, 0.28))
    kit.box("rw_belly", (0.26, 0.52, 0.09), "porcelain_dark", parent=kit.body, loc=(0.0, 0.02, 1.02))
    # pale dappled spots on flanks
    for s, tag in ((1, "L"), (-1, "R")):
        kit.ico(f"rw_spot_f{tag}", 1, 0.12, "porcelain", parent=kit.body,
                loc=(s * 0.235, -0.20, 1.34), scale=(0.35, 1.0, 0.75))
        kit.ico(f"rw_spot_r{tag}", 1, 0.11, "porcelain", parent=kit.body,
                loc=(s * 0.23, 0.36, 1.36), scale=(0.35, 1.0, 0.75))
        # moss tufts at shoulders/hips
        _leaf_yz(kit, f"rw_moss_sh{tag}", -0.32, 1.44, -0.08, 1.30, 0.07, 0.05, "core", parent=kit.body, x=s * 0.16)
        _leaf_yz(kit, f"rw_moss_hp{tag}", 0.34, 1.44, 0.54, 1.30, 0.07, 0.05, "core_bright", parent=kit.body, x=s * 0.16)

    # Team-color saddle blanket + trim + emblem
    kit.frustum("rw_blanket", (0.46, 0.42), (0.40, 0.36), 0.05, "OwnerPrimary", parent=kit.body, loc=(0.0, 0.05, 1.485))
    kit.box("rw_blanket_trim_f", (0.42, 0.06, 0.03), "OwnerSecondary", parent=kit.body, loc=(0.0, -0.155, 1.512))
    kit.box("rw_blanket_trim_b", (0.42, 0.06, 0.03), "OwnerSecondary", parent=kit.body, loc=(0.0, 0.255, 1.512))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box(f"rw_blanket_side{tag}", (0.04, 0.30, 0.18), "OwnerPrimary", parent=kit.body,
                loc=(s * 0.24, 0.05, 1.38))
        kit.box(f"rw_tassel{tag}", (0.045, 0.05, 0.11), "OwnerSecondary", parent=kit.body,
                loc=(s * 0.245, 0.05, 1.25))
    kit.octa("rw_emblem", 0.075, "OwnerAccent", parent=kit.body, loc=(0.0, -0.525, 1.40), shape_scale=(1.0, 0.35, 1.2))

    # Graceful neck
    kit.between("rw_neck0", (0.0, -0.34, 1.44), (0.0, -0.45, 1.68), 0.135, 0.105, 8, "wood_light", parent=kit.body, smooth=True)
    kit.between("rw_neck1", (0.0, -0.45, 1.68), (0.0, -0.53, 1.88), 0.105, 0.088, 8, "wood_light", parent=kit.body, smooth=True)
    for i, (ya, za, yb, zb) in enumerate(((-0.28, 1.56, -0.14, 1.42), (-0.38, 1.74, -0.24, 1.60))):
        _leaf_yz(kit, f"rw_mane{i}", ya, za, yb, zb, 0.06, 0.04, "core", parent=kit.body)

    # Head, ears, eyes
    kit.ico("rw_head", 2, 1.0, "wood_light", parent=kit.body, loc=(0.0, -0.58, 1.94), scale=(0.15, 0.22, 0.17))
    kit.frustum("rw_snout", (0.15, 0.14), (0.085, 0.08), 0.26, "porcelain", parent=kit.body,
                loc=(0.0, -0.80, 1.865), rot=(math.pi / 2, 0.0, 0.0))
    kit.ico("rw_nose", 1, 0.042, "hair", parent=kit.body, loc=(0.0, -0.94, 1.87), scale=(1.0, 0.8, 0.75))
    kit.box("rw_brow", (0.18, 0.06, 0.04), "porcelain_trim", parent=kit.body, loc=(0.0, -0.66, 2.075))
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_xz(kit, f"rw_ear{tag}", s * 0.11, 2.0, s * 0.36, 2.11, 0.075, 0.04, "wood_light", parent=kit.body, y=-0.55)
        _leaf_xz(kit, f"rw_earin{tag}", s * 0.14, 2.01, s * 0.32, 2.085, 0.04, 0.045, "core", parent=kit.body, y=-0.575)
        kit.sphere(f"rw_eye{tag}", 6, 4, 0.036, "EmissiveAccent", parent=kit.body, loc=(s * 0.12, -0.69, 1.985))
        kit.box(f"rw_eyebrow{tag}", (0.10, 0.06, 0.035), "core_bright", parent=kit.body,
                loc=(s * 0.12, -0.68, 2.035), rot=(0.0, 0.0, s * -0.2))

    # Wide branching antlers (wood beams with glowing rune bands, blossoms)
    antlers = [
        ("a0", (0.08, -0.56, 2.03), (0.20, -0.58, 2.16), 0.048, 0.038),
        ("a1", (0.20, -0.58, 2.16), (0.38, -0.55, 2.27), 0.038, 0.030),
        ("a2", (0.38, -0.55, 2.27), (0.58, -0.49, 2.32), 0.030, 0.019),
        ("a3", (0.58, -0.49, 2.32), (0.74, -0.42, 2.28), 0.019, 0.006),
        ("t1", (0.14, -0.57, 2.09), (0.11, -0.72, 2.27), 0.028, 0.006),
        ("t2", (0.22, -0.58, 2.17), (0.27, -0.72, 2.35), 0.026, 0.006),
        ("t3", (0.40, -0.55, 2.28), (0.44, -0.52, 2.44), 0.025, 0.006),
        ("t4", (0.52, -0.51, 2.31), (0.60, -0.44, 2.42), 0.022, 0.006),
    ]
    for s, tag in ((1, "L"), (-1, "R")):
        for name, p0, p1, r0, r1 in antlers:
            mat = "wood_light" if name.startswith("t") else "wood"
            kit.between(f"rw_ant{tag}_{name}", (s * p0[0], p0[1], p0[2]), (s * p1[0], p1[1], p1[2]),
                        r0, r1, 6, mat, parent=kit.body, smooth=True)
        # glowing rune sleeve bands on antler base
        kit.between(f"rw_rune{tag}0", (s * 0.115, -0.573, 2.075), (s * 0.155, -0.577, 2.115), 0.052, 0.050, 6,
                    "EmissiveGlow", parent=kit.body)
        kit.between(f"rw_rune{tag}1", (s * 0.30, -0.565, 2.22), (s * 0.34, -0.56, 2.245), 0.043, 0.041, 6,
                    "EmissiveGlow", parent=kit.body)
        # winding flowering vine + blossoms
        kit.between(f"rw_vine{tag}", (s * 0.10, -0.52, 2.08), (s * 0.36, -0.46, 2.29), 0.014, 0.012, 4,
                    "core", parent=kit.body)
        for i, loc in enumerate(((s * 0.11, -0.74, 2.29), (s * 0.28, -0.73, 2.37), (s * 0.45, -0.53, 2.445), (s * 0.61, -0.45, 2.425))):
            kit.octa(f"rw_bloom{tag}{i}", 0.05, "accent_bright" if i % 2 == 0 else "core_bright",
                     parent=kit.body, loc=loc, shape_scale=(1.0, 0.7, 1.0))

    # Glow: hanging glowing vine lanterns + glowing rune beads at the crown
    glow_loc = (0.0, -0.50, 2.04)
    kit.glow.location = glow_loc
    G = kit.glow
    # center hanging lantern
    kit.between("rw_lantern_cord", (0.0, 0.02, 0.06), (0.0, 0.04, -0.16), 0.014, 0.012, 4, "core", parent=G)
    kit.sphere("rw_lantern_main", 8, 6, 0.105, "EmissiveGlow", parent=G, loc=(0.0, 0.04, -0.26), scale=(1.0, 1.0, 1.22))
    kit.ico("rw_lantern_cap", 1, 0.05, "gold_bright", parent=G, loc=(0.0, 0.04, -0.14), scale=(1.0, 1.0, 0.6))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"rw_lantern_cord{tag}", (s * 0.34, 0.03, 0.16), (s * 0.34, 0.03, -0.01), 0.012, 0.010, 4,
                    "core", parent=G)
        kit.sphere(f"rw_lantern_side{tag}", 6, 4, 0.078, "EmissiveGlow", parent=G,
                   loc=(s * 0.34, 0.03, -0.10), scale=(1.0, 1.0, 1.15))
        kit.ico(f"rw_lantern_scap{tag}", 1, 0.038, "gold_bright", parent=G, loc=(s * 0.34, 0.03, 0.0))
        kit.octa(f"rw_crown_gem{tag}", 0.045, "EmissiveGlow", parent=G, loc=(s * 0.15, -0.05, 0.13), shape_scale=(0.8, 0.8, 1.3))
    kit.between("rw_lantern_tassel", (0.0, 0.04, -0.38), (0.0, 0.04, -0.48), 0.022, 0.004, 4, "core_bright", parent=G)

    # Spin: orbiting pollen ring
    spin_loc = (0.0, -0.20, 1.72)
    kit.make_spin(location=spin_loc)
    S = kit.spin
    for i in range(6):
        ang = i * math.pi / 3.0 + 0.35
        rad = 0.58 + 0.05 * (i % 2)
        x = rad * math.cos(ang)
        y = rad * math.sin(ang)
        z = -0.28 + 0.14 * (i % 3)
        kit.octa(f"rw_pollen{i}", 0.05, "EmissiveAccent", parent=S, loc=(x, y, z), shape_scale=(1.0, 1.0, 1.2))
        kit.octa(f"rw_pollen_leaf{i}", 0.04, "core_bright" if i % 2 == 0 else "gold_bright", parent=S,
                 loc=(x * 0.9, y * 0.9, z + 0.08), shape_scale=(0.6, 1.4, 0.5))

    # Tail leaf tuft
    _leaf_yz(kit, "rw_tail", 0.56, 1.30, 0.80, 1.44, 0.075, 0.06, "porcelain", parent=kit.body)
    kit.octa("rw_tail_moss", 0.06, "core_bright", parent=kit.body, loc=(0.0, 0.80, 1.47), shape_scale=(0.8, 1.1, 0.8))

    # Four slender legs (two per empty)
    leg_l, leg_r = kit.make_legs(0.20, 0.98)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        for fi, (ly, front) in enumerate(((-0.30, True), (0.36, False))):
            kit.between(f"rw_leg{tag}_{fi}_up", (0.0, ly, -0.01), (s * 0.035, ly + 0.02, -0.36), 0.068, 0.045, 6,
                        "wood_light", parent=leg, smooth=True)
            kit.ico(f"rw_leg{tag}_{fi}_knee", 1, 0.055, "porcelain_dark", parent=leg,
                    loc=(s * 0.035, ly + 0.02, -0.37), scale=(0.85, 1.0, 0.9))
            kit.between(f"rw_leg{tag}_{fi}_lo", (s * 0.035, ly + 0.02, -0.38), (s * 0.03, ly - 0.01, -0.85), 0.038, 0.028, 6,
                        "wood", parent=leg, smooth=True)
            kit.frustum(f"rw_leg{tag}_{fi}_hoof", (0.105, 0.14), (0.08, 0.10), 0.13, "metal_dark", parent=leg,
                        loc=(s * 0.03, ly - 0.03, -0.915))
            kit.box(f"rw_leg{tag}_{fi}_coronet", (0.105, 0.11, 0.03), "porcelain_trim", parent=leg,
                    loc=(s * 0.03, ly - 0.02, -0.85))
        # trailing aerial roots dangling from the forelimb/shoulder (body-attached)
        for ri, (dy, rz) in enumerate(((-0.26, 0.34), (-0.18, 0.42))):
            p0 = (s * 0.24, dy, 1.10)
            pm = (s * 0.31, dy + 0.03, 0.72)
            p1 = (s * 0.29, dy + 0.02, rz)
            kit.between(f"rw_root{tag}{ri}a", p0, pm, 0.022, 0.017, 4, "core", parent=kit.body)
            kit.between(f"rw_root{tag}{ri}b", pm, p1, 0.017, 0.007, 4, "core_bright", parent=kit.body)
            kit.octa(f"rw_root{tag}{ri}_bud", 0.04, "EmissiveGlow", parent=kit.body, loc=(p1[0], p1[1], p1[2] - 0.03))

    # Weapon: gnarled heartwood staff with spiral crook and glowing bulb
    wl = (0.35, -0.36, 1.12)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("rw_w_shaft", _sub((0.36, -0.30, 0.06), wl), _sub((0.37, -0.36, 1.20), wl), 0.042, 0.034, 6,
                "wood", parent=W, smooth=True)
    kit.ico("rw_w_knot0", 1, 0.065, "wood_light", parent=W, loc=_sub((0.365, -0.33, 0.62), wl))
    kit.ico("rw_w_knot1", 1, 0.055, "wood", parent=W, loc=_sub((0.37, -0.35, 1.05), wl))
    kit.between("rw_w_ring", _sub((0.37, -0.36, 1.12), wl), _sub((0.372, -0.365, 1.17), wl), 0.055, 0.055, 6,
                "gold", parent=W)
    kit.between("rw_w_crook0", _sub((0.37, -0.36, 1.20), wl), _sub((0.39, -0.46, 1.42), wl), 0.034, 0.027, 6,
                "wood", parent=W, smooth=True)
    kit.between("rw_w_crook1", _sub((0.39, -0.46, 1.42), wl), _sub((0.45, -0.60, 1.50), wl), 0.027, 0.020, 6,
                "wood_light", parent=W, smooth=True)
    kit.between("rw_w_crook2", _sub((0.45, -0.60, 1.50), wl), _sub((0.49, -0.70, 1.40), wl), 0.020, 0.013, 6,
                "wood_light", parent=W, smooth=True)
    kit.between("rw_w_crook3", _sub((0.49, -0.70, 1.40), wl), _sub((0.47, -0.74, 1.26), wl), 0.013, 0.005, 5,
                "wood", parent=W, smooth=True)
    kit.sphere("rw_w_bulb", 6, 4, 0.068, "EmissiveGlow", parent=W, loc=_sub((0.47, -0.74, 1.22), wl))
    for i, (dx, dy, dz) in enumerate(((0.07, 0.0, 0.05), (-0.03, -0.06, 0.02), (-0.02, 0.05, 0.07))):
        kit.octa(f"rw_w_leaf{i}", 0.065, "core" if i % 2 == 0 else "core_bright", parent=W,
                 loc=_sub((0.46 + dx, -0.56 + dy, 1.74 + dz - 0.20), wl), shape_scale=(0.6, 1.3, 0.5))
    kit.muzzle.location = _sub((0.47, -0.74, 1.18), wl)


# ---------------------------------------------------------------------------
# 6. SCYTHE MANTIS - tall stilt-legged mantis with twin oversized scythes
# ---------------------------------------------------------------------------

def build_scythe_mantis(kit):
    # Segmented abdomen + upright thorax
    kit.ico("sm_abdo0", 2, 1.0, "core_swirl", parent=kit.body, loc=(0.0, 0.36, 1.06), scale=(0.16, 0.22, 0.16))
    kit.ico("sm_abdo1", 2, 1.0, "core", parent=kit.body, loc=(0.0, 0.29, 1.28), scale=(0.15, 0.20, 0.16))
    kit.ico("sm_abdo2", 2, 1.0, "core_swirl", parent=kit.body, loc=(0.0, 0.22, 1.48), scale=(0.14, 0.18, 0.15))
    kit.between("sm_thorax0", (0.0, 0.12, 1.50), (0.0, 0.02, 1.78), 0.125, 0.10, 8, "core", parent=kit.body, smooth=True)
    kit.between("sm_thorax1", (0.0, 0.02, 1.78), (0.0, -0.04, 2.04), 0.10, 0.072, 8, "core_swirl", parent=kit.body, smooth=True)
    kit.ico("sm_neck", 1, 0.075, "core", parent=kit.body, loc=(0.0, -0.05, 2.07), scale=(1.0, 1.0, 1.15))
    # ventral ivory plates
    for i, (y, z, w) in enumerate(((0.16, 1.62, 0.17), (0.10, 1.78, 0.15), (0.04, 1.93, 0.13))):
        kit.box(f"sm_ventral{i}", (w, 0.04, 0.12), "porcelain", parent=kit.body, loc=(0.0, y - 0.10, z))
    kit.box("sm_abdo_belly", (0.16, 0.10, 0.28), "porcelain_dark", parent=kit.body, loc=(0.0, 0.16, 1.26), rot=(-0.35, 0.0, 0.0))

    # Folded leaf wings along the back (two layered leaf pairs + veins)
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_yz(kit, f"sm_wing_in{tag}", 0.06, 1.96, 0.52, 0.96, 0.17, 0.055, "core_bright", parent=kit.body, x=s * 0.09)
        _leaf_yz(kit, f"sm_wing_out{tag}", 0.10, 1.92, 0.60, 1.02, 0.18, 0.05, "core", parent=kit.body, x=s * 0.155)
        _leaf_yz(kit, f"sm_wing_vein{tag}", 0.10, 1.86, 0.46, 1.16, 0.055, 0.03, "cloth_weave", parent=kit.body, x=s * 0.185)
        kit.between(f"sm_wing_rib{tag}a", (s * 0.185, 0.12, 1.90), (s * 0.185, 0.42, 1.48), 0.016, 0.010, 4,
                    "wood", parent=kit.body)
        kit.between(f"sm_wing_rib{tag}b", (s * 0.185, 0.42, 1.48), (s * 0.185, 0.56, 1.10), 0.010, 0.005, 4,
                    "wood", parent=kit.body)
    _leaf_yz(kit, "sm_wing_tail", 0.10, 1.48, 0.42, 0.86, 0.10, 0.035, "core_swirl", parent=kit.body, x=0.0)

    # Head: triangular prism, pale face wedge, glowing compound eyes, antennae
    head_pts = [(-0.15, 2.36), (0.15, 2.36), (0.18, 2.26), (0.09, 2.12), (0.0, 2.06), (-0.09, 2.12), (-0.18, 2.26)]
    kit.prism_xz("sm_head", head_pts, 0.15, "core", parent=kit.body, loc=(0.0, -0.10, 0.0))
    face_pts = [(-0.10, 2.33), (0.10, 2.33), (0.12, 2.25), (0.05, 2.14), (0.0, 2.10), (-0.05, 2.14), (-0.12, 2.25)]
    kit.prism_xz("sm_face", face_pts, 0.045, "porcelain_trim", parent=kit.body, loc=(0.0, -0.19, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"sm_eye{tag}", 8, 6, 0.075, "EmissiveGlow", parent=kit.body,
                   loc=(s * 0.145, -0.185, 2.285), scale=(1.0, 0.82, 1.0))
        # coral glowing antennae
        kit.between(f"sm_antenna{tag}", (s * 0.05, -0.12, 2.34), (s * 0.11, -0.18, 2.42), 0.018, 0.013, 4,
                    "accent_bright", parent=kit.body)
        kit.between(f"sm_antenna2{tag}", (s * 0.11, -0.18, 2.42), (s * 0.15, -0.22, 2.48), 0.013, 0.007, 4,
                    "accent", parent=kit.body)
        kit.octa(f"sm_antenna_tip{tag}", 0.036, "EmissiveAccent", parent=kit.body,
                 loc=(s * 0.155, -0.225, 2.49), shape_scale=(0.8, 0.8, 1.3))
        kit.between(f"sm_mandible{tag}", (s * 0.04, -0.18, 2.12), (s * 0.015, -0.25, 2.045), 0.02, 0.005, 4,
                    "porcelain", parent=kit.body)
    # coral Understory headband + team ribbon tails
    kit.box("sm_headband", (0.31, 0.07, 0.055), "accent", parent=kit.body, loc=(0.0, -0.185, 2.335))
    kit.box("sm_headband_team", (0.25, 0.075, 0.03), "OwnerPrimary", parent=kit.body, loc=(0.0, -0.19, 2.375))
    kit.octa("sm_emblem", 0.052, "OwnerAccent", parent=kit.body, loc=(0.0, -0.245, 2.34), shape_scale=(1.0, 0.4, 1.1))
    _leaf_yz(kit, "sm_ribbon0", 0.02, 2.34, 0.10, 2.04, 0.045, 0.025, "OwnerPrimary", parent=kit.body, x=0.045)
    _leaf_yz(kit, "sm_ribbon1", 0.04, 2.32, 0.16, 2.00, 0.04, 0.025, "OwnerSecondary", parent=kit.body, x=-0.045)
    kit.box("sm_belt", (0.28, 0.20, 0.065), "OwnerPrimary", parent=kit.body, loc=(0.0, 0.06, 1.70), rot=(0.1, 0.0, 0.0))
    kit.box("sm_belt_trim", (0.29, 0.21, 0.028), "OwnerSecondary", parent=kit.body, loc=(0.0, 0.06, 1.745), rot=(0.1, 0.0, 0.0))

    # Glow: orchid throat bloom lure
    glow_loc = (0.0, -0.14, 2.06)
    kit.glow.location = glow_loc
    G = kit.glow
    for i, (s, tag) in enumerate(((1, "L"), (-1, "R"))):
        _leaf_xz(kit, f"sm_gl_petal{tag}", s * 0.01, 0.02, s * 0.11, -0.06, 0.035, 0.025, "accent_bright", parent=G, y=-0.03)
        _leaf_xz(kit, f"sm_gl_petaltop{tag}", s * 0.01, 0.02, s * 0.06, 0.10, 0.03, 0.025, "porcelain_trim", parent=G, y=-0.03)
    kit.sphere("sm_gl_core", 6, 4, 0.06, "EmissiveGlow", parent=G, loc=(0.0, -0.04, 0.0))
    kit.octa("sm_gl_dew0", 0.032, "EmissiveGlow", parent=G, loc=(0.0, -0.05, -0.10), shape_scale=(0.8, 0.8, 1.4))
    kit.octa("sm_gl_dew1", 0.022, "EmissiveGlow", parent=G, loc=(0.05, -0.04, -0.16), shape_scale=(0.8, 0.8, 1.3))

    # Weapon: twin elongated raptorial scythe arms
    wl = (0.0, -0.10, 1.60)
    kit.weapon.location = wl
    W = kit.weapon
    blade_pts = [(-0.30, 0.46), (-0.52, 0.50), (-0.76, 0.42), (-0.94, 0.20), (-1.02, -0.18),
                 (-0.86, 0.00), (-0.70, 0.20), (-0.50, 0.28), (-0.34, 0.26)]
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"sm_w_arm0{tag}", (s * 0.14, 0.0, 0.10), (s * 0.26, -0.26, 0.30), 0.05, 0.04, 6,
                    "core_swirl", parent=W, smooth=True)
        kit.ico(f"sm_w_elbow{tag}", 1, 0.058, "porcelain_trim", parent=W, loc=(s * 0.26, -0.26, 0.30))
        kit.between(f"sm_w_arm1{tag}", (s * 0.26, -0.26, 0.30), (s * 0.30, -0.40, 0.36), 0.045, 0.038, 6,
                    "core", parent=W, smooth=True)
        # big curved scythe blade (lies in Y-Z plane, thickness along X)
        kit.prism_xz(f"sm_w_blade{tag}", blade_pts, 0.055, "porcelain", parent=W,
                     loc=(s * 0.30, 0.0, 0.0), rot=(0.0, 0.0, math.pi / 2))
        # jade inner crescent overlay
        inner_pts = [(-0.40, 0.43), (-0.58, 0.45), (-0.77, 0.36), (-0.91, 0.16), (-0.91, 0.04),
                     (-0.74, 0.25), (-0.55, 0.34), (-0.42, 0.37)]
        kit.prism_xz(f"sm_w_jade{tag}", inner_pts, 0.075, "core_bright", parent=W,
                     loc=(s * 0.30, 0.0, 0.0), rot=(0.0, 0.0, math.pi / 2))
        # bioluminescent serration teeth along blade edge
        for ti, (ty, tz) in enumerate(((-0.52, 0.52), (-0.76, 0.44), (-0.94, 0.22), (-0.68, 0.22), (-0.88, 0.04))):
            kit.octa(f"sm_w_serr{tag}{ti}", 0.045, "EmissiveGlow", parent=W,
                     loc=(s * 0.30, ty, tz), shape_scale=(0.55, 1.0, 1.0))
    kit.muzzle.location = (0.0, -1.02, -0.18)

    # Four stilt wading legs (two per empty)
    leg_l, leg_r = kit.make_legs(0.14, 1.05)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        # front walking leg
        kit.between(f"sm_leg{tag}_ffem", (0.0, 0.0, 0.0), (s * 0.30, -0.06, 0.20), 0.048, 0.036, 6,
                    "core", parent=leg, smooth=True)
        kit.ico(f"sm_leg{tag}_fknee", 1, 0.05, "porcelain_trim", parent=leg, loc=(s * 0.30, -0.06, 0.20))
        kit.between(f"sm_leg{tag}_ftib", (s * 0.30, -0.06, 0.20), (s * 0.22, -0.18, -1.00), 0.034, 0.024, 6,
                    "core_swirl", parent=leg, smooth=True)
        kit.between(f"sm_leg{tag}_fband", (s * 0.286, -0.085, 0.0), (s * 0.266, -0.12, -0.32), 0.04, 0.036, 6,
                    "porcelain_dark", parent=leg)
        kit.box(f"sm_leg{tag}_ffoot", (0.10, 0.22, 0.05), "porcelain_dark", parent=leg,
                loc=(s * 0.22, -0.22, -1.025))
        kit.between(f"sm_leg{tag}_fclaw", (s * 0.22, -0.31, -1.03), (s * 0.22, -0.42, -1.035), 0.024, 0.005, 4,
                    "porcelain", parent=leg, smooth=True)
        # rear walking leg
        kit.between(f"sm_leg{tag}_rfem", (0.0, 0.20, -0.12), (s * 0.28, 0.30, 0.04), 0.042, 0.032, 6,
                    "core", parent=leg, smooth=True)
        kit.ico(f"sm_leg{tag}_rknee", 1, 0.044, "porcelain_trim", parent=leg, loc=(s * 0.28, 0.30, 0.04))
        kit.between(f"sm_leg{tag}_rtib", (s * 0.28, 0.30, 0.04), (s * 0.24, 0.40, -0.98), 0.03, 0.022, 6,
                    "core_swirl", parent=leg, smooth=True)
        kit.box(f"sm_leg{tag}_rfoot", (0.09, 0.20, 0.05), "porcelain_dark", parent=leg,
                loc=(s * 0.24, 0.36, -1.025))
        kit.between(f"sm_leg{tag}_rclaw", (s * 0.24, 0.27, -1.03), (s * 0.24, 0.17, -1.035), 0.022, 0.005, 4,
                    "porcelain", parent=leg, smooth=True)


# ---------------------------------------------------------------------------
# 7. STORM OWL - air owl with sweeping wings, ear tufts, chest talisman
# ---------------------------------------------------------------------------

def build_storm_owl(kit):
    # Upright torso + pale chest bib
    kit.ico("so_body", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 0.04, 1.52), scale=(0.34, 0.30, 0.46))
    kit.sphere("so_bib", 8, 6, 1.0, "porcelain", parent=kit.body, loc=(0.0, -0.155, 1.50), scale=(0.25, 0.16, 0.33))
    for i, (dx, dz) in enumerate(((-0.11, 1.62), (0.11, 1.62), (0.0, 1.55), (-0.10, 1.44), (0.10, 1.44), (0.0, 1.34))):
        kit.ico(f"so_speckle{i}", 1, 1.0, "metal", parent=kit.body, loc=(dx, -0.305, dz), scale=(0.055, 0.02, 0.075))
    # shoulder copper feather plates
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_yz(kit, f"so_shoulder{tag}", 0.08, 1.82, 0.34, 1.38, 0.11, 0.055, "metal", parent=kit.body, x=s * 0.27)
        _leaf_yz(kit, f"so_shoulder_tip{tag}", 0.24, 1.50, 0.36, 1.28, 0.06, 0.06, "gold_bright", parent=kit.body, x=s * 0.28)

    # Head, facial discs, eyes, hooked beak, brow, ear tufts
    kit.ico("so_head", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.02, 2.00), scale=(0.33, 0.30, 0.29))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"so_disc{tag}", 8, 6, 1.0, "porcelain", parent=kit.body, loc=(s * 0.125, -0.245, 2.00), scale=(0.16, 0.085, 0.18))
        kit.sphere(f"so_disc_ring{tag}", 8, 6, 1.0, "porcelain_dark", parent=kit.body,
                   loc=(s * 0.125, -0.29, 2.00), scale=(0.115, 0.04, 0.13))
        kit.sphere(f"so_eye{tag}", 8, 6, 0.062, "EmissiveAccent", parent=kit.body, loc=(s * 0.125, -0.322, 2.00), scale=(1.0, 0.72, 1.0))
        kit.octa(f"so_pupil{tag}", 0.026, "hair", parent=kit.body, loc=(s * 0.125, -0.368, 2.00), shape_scale=(0.7, 0.5, 1.2))
        kit.box(f"so_brow{tag}", (0.20, 0.075, 0.05), "porcelain_dark", parent=kit.body,
                loc=(s * 0.12, -0.27, 2.13), rot=(0.0, s * 0.22, s * -0.18))
        # horned ear tufts with emissive blue-mint tips
        kit.between(f"so_tuft{tag}a", (s * 0.17, -0.02, 2.16), (s * 0.26, 0.02, 2.36), 0.078, 0.042, 6,
                    "metal_dark", parent=kit.body, smooth=True)
        kit.between(f"so_tuft{tag}b", (s * 0.26, 0.02, 2.36), (s * 0.31, 0.045, 2.47), 0.042, 0.010, 5,
                    "metal_dark", parent=kit.body, smooth=True)
        kit.between(f"so_tuft{tag}tip", (s * 0.30, 0.042, 2.46), (s * 0.335, 0.06, 2.51), 0.020, 0.003, 4,
                    "EmissiveGlow", parent=kit.body)
        kit.between(f"so_tuft{tag}in", (s * 0.12, 0.0, 2.20), (s * 0.20, 0.02, 2.38), 0.048, 0.008, 5,
                    "metal_dark", parent=kit.body, smooth=True)
        kit.ico(f"so_tuft_copper{tag}", 1, 0.06, "gold", parent=kit.body, loc=(s * 0.19, -0.02, 2.23), scale=(0.55, 0.8, 1.1))
    # hooked beak
    kit.between("so_beak0", (0.0, -0.28, 1.985), (0.0, -0.39, 1.925), 0.055, 0.024, 6, "gold_bright", parent=kit.body, smooth=True)
    kit.between("so_beak1", (0.0, -0.39, 1.925), (0.0, -0.39, 1.85), 0.024, 0.004, 5, "gold_bright", parent=kit.body, smooth=True)

    # Wings (WingL/WingR actual animated wings). Local geometry extends +X on L, -X on R.
    wing_l, wing_r = kit.make_wings(0.24, 0.05, 1.72)
    wing_poly = [(0.02, -0.16), (0.32, -0.22), (0.68, -0.16), (0.98, -0.02), (1.08, 0.10),
                 (0.92, 0.20), (0.62, 0.34), (0.30, 0.36), (0.04, 0.22)]
    for s, wing, tag in ((1, wing_l, "L"), (-1, wing_r, "R")):
        _prism_xy(kit, f"so_wing_main{tag}", [(s * x, y) for x, y in wing_poly], 0.065, "metal_dark",
                     parent=wing, loc=(0.0, 0.0, 0.0), rot=(0.0, s * 0.14, 0.0))
        # layered flight feathers
        feathers = [
            ((0.18, 0.16), (0.20, 0.56), 0.085, "metal_dark", (0.0, 0.0, -0.015)),
            ((0.34, 0.24), (0.38, 0.68), 0.09, "metal", (0.0, 0.0, -0.015)),
            ((0.52, 0.26), (0.58, 0.66), 0.09, "metal_dark", (0.0, 0.0, -0.01)),
            ((0.70, 0.22), (0.78, 0.58), 0.08, "metal", (0.0, 0.0, -0.005)),
            ((0.86, 0.16), (0.96, 0.44), 0.07, "metal_dark", (0.0, 0.0, 0.0)),
        ]
        for fi, ((ax, ay), (bx, by), w, mat, loc) in enumerate(feathers):
            # leaf polygon in wing-local XY, rotated to droop with the wing
            pts = _leaf2d(s * ax, ay, s * bx, by, w)
            _prism_xy(kit, f"so_feather{tag}{fi}", pts, 0.042, mat, parent=wing, loc=loc, rot=(0.0, s * 0.14, 0.0))
            # copper/emissive tip overlay
            tbx = ax + (bx - ax) * 0.72
            tby = ay + (by - ay) * 0.72
            tip_mat = "EmissiveGlow" if fi in (2, 4) else "gold_bright"
            tpts = _leaf2d(s * tbx, tby, s * bx, by, w * 0.62)
            _prism_xy(kit, f"so_feather_tip{tag}{fi}", tpts, 0.05, tip_mat, parent=wing,
                         loc=(0.0, 0.0, loc[2] + 0.004), rot=(0.0, s * 0.14, 0.0))
        # leading-edge coverts
        cpts = _leaf2d(s * 0.10, -0.08, s * 0.72, -0.08, 0.075)
        _prism_xy(kit, f"so_covert{tag}", cpts, 0.055, "metal", parent=wing, loc=(0.0, 0.0, 0.035),
                     rot=(0.0, s * 0.14, 0.0))
        # glowing wingtip arc feathers
        for gi, (ax, ay, bx, by) in enumerate(((0.90, 0.06, 1.20, 0.02), (0.82, 0.16, 1.08, 0.24))):
            gpts = _leaf2d(s * ax, ay, s * bx, by, 0.045)
            _prism_xy(kit, f"so_wing_glow{tag}{gi}", gpts, 0.026, "EmissiveGlow", parent=wing,
                         loc=(0.0, 0.0, 0.025), rot=(0.0, s * 0.14, 0.0))

    # Tail feathers hanging down/back to ground-height range
    tail_specs = [
        (0.0, 0.26, 1.22, 0.76, 0.20, "metal_dark"),
        (0.08, 0.26, 1.22, 0.80, 0.23, "metal"),
        (-0.08, 0.26, 1.22, 0.80, 0.23, "metal"),
        (0.16, 0.25, 1.20, 0.72, 0.27, "metal_dark"),
        (-0.16, 0.25, 1.20, 0.72, 0.27, "metal_dark"),
    ]
    for i, (x, ya, za, yb, zb, mat) in enumerate(tail_specs):
        _leaf_yz(kit, f"so_tail{i}", ya, za, yb, zb, 0.075, 0.045, mat, parent=kit.body, x=x)
        # pale band + glowing tip on outer feathers
        my = ya + (yb - ya) * 0.55
        mz = za + (zb - za) * 0.55
        _leaf_yz(kit, f"so_tail_band{i}", my, mz, my + (yb - my) * 0.55, mz + (zb - mz) * 0.55, 0.05, 0.052,
                 "porcelain_trim", parent=kit.body, x=x)
        if i in (0, 3, 4):
            _leaf_yz(kit, f"so_tail_tip{i}", yb - 0.12, zb + 0.045, yb + 0.04, zb - 0.035, 0.035, 0.05,
                     "EmissiveGlow" if i == 0 else "gold_bright", parent=kit.body, x=x)

    # Team harness straps + emblem on chest
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box_between(f"so_harness{tag}", (s * 0.24, -0.16, 1.76), (0.0, -0.255, 1.30), 0.085, 0.035,
                        "OwnerPrimary", parent=kit.body)
        kit.box_between(f"so_harness_side{tag}", (s * 0.24, -0.16, 1.76), (s * 0.30, 0.20, 1.42), 0.075, 0.03,
                        "OwnerSecondary", parent=kit.body)
    kit.box("so_belt", (0.40, 0.055, 0.075), "OwnerPrimary", parent=kit.body, loc=(0.0, -0.235, 1.245))
    kit.box("so_belt_trim", (0.42, 0.06, 0.032), "OwnerSecondary", parent=kit.body, loc=(0.0, -0.238, 1.205))
    kit.octa("so_emblem", 0.062, "OwnerAccent", parent=kit.body, loc=(0.0, -0.275, 1.29), shape_scale=(1.0, 0.4, 1.1))

    # Chest talisman + glowing resonator core (Glow)
    glow_loc = (0.0, -0.32, 1.52)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.torus("so_talisman_ring", 0.115, 0.03, 12, 4, "wood", parent=G, loc=(0.0, 0.0, 0.0), rot=(math.pi / 2, 0.0, 0.0))
    kit.cyl("so_talisman_disc", 8, 0.092, 0.092, 0.032, "accent", parent=G, loc=(0.0, 0.015, 0.0), rot=(math.pi / 2, 0.0, 0.0))
    kit.sphere("so_resonator", 8, 6, 0.078, "EmissiveGlow", parent=G, loc=(0.0, -0.02, 0.0), scale=(1.0, 0.7, 1.0))
    for i, (dx, dz) in enumerate(((0.15, 0.06), (-0.15, 0.06), (0.14, -0.10), (-0.14, -0.10))):
        kit.octa(f"so_talisman_prong{i}", 0.045, "accent_bright", parent=G, loc=(dx, 0.02, dz), shape_scale=(0.8, 0.5, 1.2))
    kit.box("so_talisman_strap", (0.05, 0.03, 0.42), "leather_dark", parent=kit.body, loc=(0.0, -0.267, 1.60), rot=(0.12, 0.0, 0.0))

    # Weapon: twin dangling talons (Muzzle at talon tips)
    wl = (0.0, -0.06, 0.96)
    kit.weapon.location = wl
    W = kit.weapon
    for s, tag in ((1, "L"), (-1, "R")):
        kit.ico(f"so_w_thigh{tag}", 1, 1.0, "porcelain", parent=W, loc=_sub((s * 0.13, -0.02, 0.90), wl), scale=(0.10, 0.12, 0.15))
        kit.between(f"so_w_tarsus{tag}", _sub((s * 0.13, -0.02, 0.84), wl), _sub((s * 0.12, -0.12, 0.42), wl),
                    0.048, 0.032, 6, "porcelain_dark", parent=W, smooth=True)
        kit.octa(f"so_w_cuff{tag}", 0.05, "gold_bright", parent=W, loc=_sub((s * 0.125, -0.07, 0.62), wl), shape_scale=(1.0, 1.0, 0.6))
        # three front toes + one back toe with curved talons
        foot = (s * 0.12, -0.13, 0.40)
        for ti, (dx, dy) in enumerate(((0.0, -0.14), (0.075, -0.10), (-0.075, -0.10))):
            p_mid = (foot[0] + dx * 0.6, foot[1] + dy * 0.6, foot[2] - 0.02)
            p_tip = (foot[0] + dx, foot[1] + dy, foot[2] - 0.085)
            kit.between(f"so_w_toe{tag}{ti}", _sub((foot[0], foot[1], foot[2]), wl), _sub(p_mid, wl), 0.028, 0.022, 4,
                        "gold_bright", parent=W)
            kit.between(f"so_w_claw{tag}{ti}", _sub(p_mid, wl), _sub(p_tip, wl), 0.022, 0.004, 4,
                        "porcelain", parent=W)
        kit.between(f"so_w_backtoe{tag}", _sub((foot[0], foot[1], foot[2]), wl), _sub((foot[0], foot[1] + 0.12, foot[2] - 0.03), wl),
                    0.024, 0.005, 4, "gold_bright", parent=W)
    kit.muzzle.location = _sub((0.0, -0.27, 0.315), wl)


# ---------------------------------------------------------------------------
# 8. CHORISTER - tall crowned crane/heron with S-neck, petal mantle, spiral chime
# ---------------------------------------------------------------------------

def build_chorister(kit):
    # Egg-shaped body
    kit.ico("cho_body", 2, 1.0, "porcelain", parent=kit.body, loc=(0.0, 0.02, 1.28), scale=(0.30, 0.35, 0.42))
    kit.ico("cho_back", 2, 1.0, "cloth_dark", parent=kit.body, loc=(0.0, 0.15, 1.30), scale=(0.27, 0.26, 0.36))

    # Layered living-petal mantle on the back and sides
    back_petals = [
        ((0.0, 1.60), (0.0, 0.72), 0.13, "accent", 0.34),
        ((-0.08, 1.58), (-0.32, 0.80), 0.12, "accent_bright", 0.31),
        ((0.08, 1.58), (0.32, 0.80), 0.12, "accent_bright", 0.31),
        ((-0.14, 1.54), (-0.50, 0.98), 0.11, "accent_dark", 0.27),
        ((0.14, 1.54), (0.50, 0.98), 0.11, "accent_dark", 0.27),
    ]
    for i, ((ax, az), (bx, bz), w, mat, y) in enumerate(back_petals):
        _leaf_xz(kit, f"cho_petal_b{i}", ax, az, bx, bz, w, 0.045, mat, parent=kit.body, y=y)
    inner_petals = [
        ((0.0, 1.56), (0.0, 0.92), 0.095, "core_bright", 0.385),
        ((-0.06, 1.54), (-0.24, 1.00), 0.085, "core", 0.375),
        ((0.06, 1.54), (0.24, 1.00), 0.085, "core", 0.375),
    ]
    for i, ((ax, az), (bx, bz), w, mat, y) in enumerate(inner_petals):
        _leaf_xz(kit, f"cho_petal_i{i}", ax, az, bx, bz, w, 0.04, mat, parent=kit.body, y=y)
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_xz(kit, f"cho_petal_side{tag}", s * 0.25, 1.50, s * 0.47, 0.98, 0.10, 0.05, "accent", parent=kit.body, y=0.08)
        _leaf_xz(kit, f"cho_petal_side_in{tag}", s * 0.22, 1.46, s * 0.40, 1.06, 0.075, 0.045, "core_bright", parent=kit.body, y=0.02)

    # S-curved neck
    neck = [
        (0.0, -0.10, 1.60, 0.11),
        (0.0, -0.26, 1.76, 0.088),
        (0.0, -0.18, 1.94, 0.073),
        (0.0, -0.26, 2.08, 0.070),
        (0.0, -0.35, 2.16, 0.072),
    ]
    for i in range(len(neck) - 1):
        a, b = neck[i], neck[i + 1]
        kit.between(f"cho_neck{i}", a[:3], b[:3], a[3], b[3], 8, "porcelain", parent=kit.body, smooth=True)
    for i in (1, 2, 3):
        x, y, z, r = neck[i]
        kit.sphere(f"cho_neckj{i}", 6, 4, r, "porcelain", parent=kit.body, loc=(x, y, z))
    kit.torus("cho_neck_ring", 0.125, 0.026, 10, 3, "gold", parent=kit.body, loc=(0.0, -0.13, 1.64), rot=(0.5, 0.0, 0.0))

    # Head, eyes, golden beak, coral crown patch
    kit.ico("cho_head", 2, 1.0, "porcelain", parent=kit.body, loc=(0.0, -0.36, 2.16), scale=(0.125, 0.16, 0.12))
    kit.between("cho_beak_u", (0.0, -0.46, 2.15), (0.0, -0.78, 2.04), 0.055, 0.006, 6, "gold_bright", parent=kit.body, smooth=True)
    kit.between("cho_beak_l", (0.0, -0.46, 2.11), (0.0, -0.72, 2.025), 0.035, 0.004, 5, "gold", parent=kit.body, smooth=True)
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"cho_eye{tag}", 6, 4, 0.03, "EmissiveAccent", parent=kit.body, loc=(s * 0.095, -0.44, 2.195))
        kit.box(f"cho_eyering{tag}", (0.045, 0.03, 0.05), "accent_dark", parent=kit.body, loc=(s * 0.10, -0.465, 2.195))
        kit.octa(f"cho_cheek{tag}", 0.05, "core_bright", parent=kit.body, loc=(s * 0.105, -0.40, 2.10), shape_scale=(0.6, 1.0, 1.2))
    kit.ico("cho_crown_patch", 1, 1.0, "accent_bright", parent=kit.body, loc=(0.0, -0.34, 2.25), scale=(0.085, 0.13, 0.055))

    # Wide crown-feather fan
    crown = [
        (-0.26, 2.34, 0.032, "accent_bright"),
        (-0.15, 2.43, 0.032, "gold_bright"),
        (0.0, 2.47, 0.035, "gold_bright"),
        (0.15, 2.43, 0.032, "gold_bright"),
        (0.26, 2.34, 0.032, "accent_bright"),
    ]
    for i, (tx, tz, w, mat) in enumerate(crown):
        _leaf_xz(kit, f"cho_crown{i}", tx * 0.18, 2.26, tx, tz, w, 0.028, mat, parent=kit.body, y=-0.31)
        if abs(tx) > 0.05:
            # small coral tip beads
            kit.octa(f"cho_crown_tip{i}", 0.028, "accent", parent=kit.body,
                     loc=(tx * 0.95, -0.31, tz - 0.02), shape_scale=(0.8, 0.5, 1.3))
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_xz(kit, f"cho_crown_back{tag}", s * 0.05, 2.24, s * 0.20, 2.32, 0.03, 0.026, "core_bright", parent=kit.body, y=-0.27)

    # Team-color chest tabard + trim + emblem
    kit.box("cho_tabard", (0.25, 0.05, 0.30), "OwnerPrimary", parent=kit.body, loc=(0.0, -0.31, 1.22), rot=(-0.12, 0.0, 0.0))
    kit.box("cho_tabard_trim", (0.27, 0.055, 0.06), "OwnerSecondary", parent=kit.body, loc=(0.0, -0.315, 1.355), rot=(-0.12, 0.0, 0.0))
    kit.octa("cho_emblem", 0.06, "OwnerAccent", parent=kit.body, loc=(0.0, -0.355, 1.22), shape_scale=(1.0, 0.35, 1.15))

    # Hanging glowing spiral coral chime in front of chest (Glow)
    glow_loc = (0.0, -0.47, 1.46)
    kit.glow.location = glow_loc
    G = kit.glow
    # suspension cord from S-neck to chime top (static on body)
    kit.between("cho_chime_cord", (0.0, -0.265, 1.76), (0.0, -0.46, 1.66), 0.014, 0.012, 4, "weave", parent=kit.body)
    # spiral made of short accent/gold segments
    spiral_pts = []
    for i in range(9):
        t = i / 8.0
        ang = math.pi / 2.0 + t * 2.0 * math.pi * 1.35
        rad = 0.20 * (1.0 - 0.82 * t)
        spiral_pts.append((rad * math.cos(ang), 0.0, rad * math.sin(ang)))
    for i in range(8):
        p0 = spiral_pts[i]
        p1 = spiral_pts[i + 1]
        mat = "accent_bright" if i % 2 == 0 else "gold_bright"
        kit.between(f"cho_chime_seg{i}", p0, p1, 0.028, 0.025, 5, mat, parent=G, smooth=False)
    for i in (2, 4, 6):
        p = spiral_pts[i]
        kit.octa(f"cho_chime_bead{i}", 0.038, "gold_bright", parent=G, loc=(p[0], p[1] - 0.02, p[2]))
    kit.sphere("cho_chime_core", 8, 6, 0.072, "EmissiveGlow", parent=G, loc=(0.0, 0.0, 0.0))
    # hanging glowing drops
    drops = [((0.0, 0.0, -0.20), 0.05), ((-0.13, 0.0, -0.11), 0.036), ((0.13, 0.0, -0.11), 0.036)]
    for i, (loc, r) in enumerate(drops):
        kit.between(f"cho_drop_cord{i}", (loc[0] * 0.75, 0.0, 0.02 + loc[2] * 0.35), (loc[0], 0.0, loc[2] + r), 0.010, 0.008, 4,
                    "gold_bright", parent=G)
        kit.sphere(f"cho_drop{i}", 6, 4, r, "EmissiveGlow", parent=G, loc=loc, scale=(1.0, 1.0, 1.3))

    # Stilt legs (one per empty; slight stride offset)
    leg_l, leg_r = kit.make_legs(0.12, 1.02)
    for s, leg, tag, yoff in ((1, leg_l, "L", -0.05), (-1, leg_r, "R", 0.05)):
        kit.ico(f"cho_leg{tag}_thigh", 1, 1.0, "porcelain", parent=leg, loc=(0.0, yoff, -0.08), scale=(0.095, 0.105, 0.16))
        kit.frustum(f"cho_leg{tag}_cuff", (0.16, 0.17), (0.09, 0.10), 0.10, "accent", parent=leg, loc=(0.0, yoff, -0.20))
        kit.ico(f"cho_leg{tag}_knee", 1, 0.038, "gold", parent=leg, loc=(0.0, yoff, -0.25))
        kit.between(f"cho_leg{tag}_shin", (0.0, yoff, -0.25), (0.0, yoff - 0.05, -0.88), 0.028, 0.022, 6,
                    "accent_dark", parent=leg, smooth=True)
        kit.ico(f"cho_leg{tag}_ankle", 1, 0.032, "gold_bright", parent=leg, loc=(0.0, yoff - 0.05, -0.88))
        # three forward toes + back toe
        for ti, (dx, dy) in enumerate(((-0.075, -0.16), (0.0, -0.20), (0.075, -0.16))):
            kit.between(f"cho_leg{tag}_toe{ti}", (0.0, yoff - 0.05, -0.99), (dx, yoff - 0.05 + dy, -0.995),
                        0.024, 0.006, 4, "accent_dark", parent=leg, smooth=True)
        kit.between(f"cho_leg{tag}_backtoe", (0.0, yoff - 0.05, -0.99), (0.0, yoff + 0.08, -0.995),
                    0.022, 0.005, 4, "accent_dark", parent=leg, smooth=True)

    # Weapon: resonance crook staff with coral spiral + glowing bead
    wl = (0.34, -0.14, 1.05)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("cho_w_shaft", _sub((0.34, -0.12, 0.09), wl), _sub((0.36, -0.24, 1.67), wl), 0.032, 0.026, 6,
                "wood", parent=W, smooth=True)
    kit.between("cho_w_grip", _sub((0.345, -0.16, 1.14), wl), _sub((0.35, -0.18, 1.28), wl), 0.040, 0.038, 6,
                "gold", parent=W)
    kit.between("cho_w_crook0", _sub((0.36, -0.24, 1.67), wl), _sub((0.38, -0.32, 1.85), wl), 0.026, 0.022, 6,
                "accent_bright", parent=W, smooth=True)
    kit.between("cho_w_crook1", _sub((0.38, -0.32, 1.85), wl), _sub((0.44, -0.40, 1.93), wl), 0.022, 0.018, 6,
                "gold_bright", parent=W, smooth=True)
    kit.between("cho_w_crook2", _sub((0.44, -0.40, 1.93), wl), _sub((0.50, -0.44, 1.85), wl), 0.018, 0.012, 6,
                "accent_bright", parent=W, smooth=True)
    kit.between("cho_w_crook3", _sub((0.50, -0.44, 1.85), wl), _sub((0.48, -0.47, 1.73), wl), 0.012, 0.005, 5,
                "gold_bright", parent=W, smooth=True)
    kit.sphere("cho_w_bead", 6, 4, 0.05, "EmissiveGlow", parent=W, loc=_sub((0.48, -0.47, 1.69), wl))
    kit.octa("cho_w_leaf", 0.06, "core_bright", parent=W, loc=_sub((0.42, -0.30, 1.60), wl), shape_scale=(0.5, 1.0, 1.4))
    kit.muzzle.location = _sub((0.48, -0.47, 1.66), wl)


# ---------------------------------------------------------------------------
# 9. HORNET CLOUD - trio of armored pollen-wasps with orbiting wingmates
# ---------------------------------------------------------------------------

def build_hornet_cloud(kit):
    def wasp_parts(prefix, parent, ox, oy, oz, sc, include_wings, include_weapon, simple=False):
        def P(x, y, z):
            return (ox + x * sc, oy + y * sc, oz + z * sc)

        def S(x, y, z):
            return (x * sc, y * sc, z * sc)

        # thorax + gold dorsal shield
        kit.ico(f"{prefix}_thorax", 2, 1.0, "core_swirl", parent=parent, loc=P(0.0, -0.06, 0.04), scale=S(0.17, 0.19, 0.16))
        kit.ico(f"{prefix}_shield", 1, 1.0, "gold", parent=parent, loc=P(0.0, -0.04, 0.14), scale=S(0.13, 0.15, 0.09))
        # head
        kit.sphere(f"{prefix}_head", 8, 6, 0.135 * sc, "metal_dark", parent=parent, loc=P(0.0, -0.30, 0.02))
        for s, tag in ((1, "L"), (-1, "R")):
            kit.ico(f"{prefix}_eye{tag}", 1, 1.0, "EmissiveAccent", parent=parent,
                    loc=P(s * 0.10, -0.38, 0.06), scale=S(0.062, 0.075, 0.082))
            kit.between(f"{prefix}_antenna{tag}", P(s * 0.05, -0.40, 0.12), P(s * 0.12, -0.58, 0.24),
                        0.014 * sc, 0.004 * sc, 4, "gold_bright", parent=parent)
            kit.between(f"{prefix}_mand{tag}", P(s * 0.05, -0.42, -0.04), P(s * 0.025, -0.50, -0.09),
                        0.022 * sc, 0.004 * sc, 4, "gold", parent=parent)
        # segmented abdomen
        kit.ico(f"{prefix}_abdo0", 2, 1.0, "gold_bright", parent=parent, loc=P(0.0, 0.14, 0.0), scale=S(0.155, 0.16, 0.145))
        kit.ico(f"{prefix}_abdo1", 2, 1.0, "metal_dark", parent=parent, loc=P(0.0, 0.28, -0.03), scale=S(0.145, 0.155, 0.135))
        kit.ico(f"{prefix}_abdo2", 2, 1.0, "gold_bright", parent=parent, loc=P(0.0, 0.42, -0.07), scale=S(0.10, 0.13, 0.095))
        # team chevron bands + collar
        kit.between(f"{prefix}_band0", P(0.0, 0.205, -0.015), P(0.0, 0.235, -0.02), 0.155 * sc, 0.148 * sc, 8,
                    "OwnerPrimary", parent=parent)
        kit.between(f"{prefix}_band1", P(0.0, 0.345, -0.048), P(0.0, 0.37, -0.054), 0.12 * sc, 0.11 * sc, 8,
                    "OwnerPrimary", parent=parent)
        kit.between(f"{prefix}_collar", P(0.0, -0.19, 0.03), P(0.0, -0.215, 0.025), 0.148 * sc, 0.142 * sc, 8,
                    "OwnerSecondary", parent=parent)
        kit.octa(f"{prefix}_emblem", 0.055 * sc, "OwnerAccent", parent=parent,
                 loc=P(0.0, -0.06, 0.22), shape_scale=(0.8, 1.3, 0.5))
        # tucked legs
        leg_specs = ((-0.12, -0.04), (0.0, 0.0), (0.12, 0.04))
        for s, tag in ((1, "L"), (-1, "R")):
            for li, (ly, lz) in enumerate(leg_specs):
                knee = P(s * 0.20, ly - 0.06, -0.08 + lz)
                foot = P(s * 0.24, ly - 0.10, -0.20 + lz - (0.18 if prefix == "hor_wc" else 0.0))
                kit.between(f"{prefix}_leg{tag}{li}a", P(s * 0.10, ly, -0.06 + lz), knee, 0.028 * sc, 0.02 * sc, 4,
                            "metal_dark", parent=parent)
                kit.between(f"{prefix}_leg{tag}{li}b", knee, foot, 0.02 * sc, 0.008 * sc, 4,
                            "gold_bright" if li == 1 else "metal_dark", parent=parent)
        # stinger + glowing venom (for wingmates; main wasp handled by Weapon/Glow)
        if not include_weapon:
            kit.between(f"{prefix}_sting0", P(0.0, 0.50, -0.09), P(0.0, 0.66, -0.12), 0.045 * sc, 0.022 * sc, 5,
                        "metal_dark", parent=parent)
            kit.between(f"{prefix}_sting1", P(0.0, 0.66, -0.12), P(0.0, 0.78, -0.24), 0.022 * sc, 0.004 * sc, 5,
                        "gold", parent=parent)
            kit.sphere(f"{prefix}_venom", 6, 4, 0.045 * sc, "EmissiveGlow", parent=parent, loc=P(0.0, 0.77, -0.27))
        # static gossamer wings for wingmates (main wasp uses WingL/R)
        if include_wings:
            _leaf_xy(kit, f"{prefix}_wingF_L", ox + 0.02 * sc, oy + 0.0 * sc, ox + 0.46 * sc, oy + 0.16 * sc,
                     0.09 * sc, 0.022, "glass", parent=parent, z=oz + 0.09 * sc)
            _leaf_xy(kit, f"{prefix}_wingF_R", ox - 0.02 * sc, oy + 0.0 * sc, ox - 0.46 * sc, oy + 0.16 * sc,
                     0.09 * sc, 0.022, "glass", parent=parent, z=oz + 0.09 * sc)
            _leaf_xy(kit, f"{prefix}_wingH_L", ox + 0.02 * sc, oy + 0.09 * sc, ox + 0.34 * sc, oy + 0.32 * sc,
                     0.07 * sc, 0.02, "core_bright", parent=parent, z=oz + 0.055 * sc)
            _leaf_xy(kit, f"{prefix}_wingH_R", ox - 0.02 * sc, oy + 0.09 * sc, ox - 0.34 * sc, oy + 0.32 * sc,
                     0.07 * sc, 0.02, "core_bright", parent=parent, z=oz + 0.055 * sc)

    # Main wasp centered at (0, 0, 1.38)
    wasp_parts("hor_m", kit.body, 0.0, 0.0, 1.38, 1.0, include_wings=False, include_weapon=True)

    # Main wasp animated wings under WingL/WingR
    wing_l, wing_r = kit.make_wings(0.15, -0.05, 1.50)
    for s, wing, tag in ((1, wing_l, "L"), (-1, wing_r, "R")):
        for wi, (bx, by, tx, ty, w, mat, z) in enumerate((
            (0.02, 0.00, 0.52, 0.16, 0.10, "glass", 0.0),
            (0.02, 0.09, 0.36, 0.34, 0.075, "core_bright", -0.025),
        )):
            _leaf_xy(kit, f"hor_m_wing{tag}{wi}", s * bx, by, s * tx, ty, w, 0.024, mat, parent=wing, z=z)
        kit.between(f"hor_m_wingrib{tag}", (s * 0.04, 0.01, 0.02), (s * 0.46, 0.14, 0.02), 0.014, 0.005, 4,
                    "gold_bright", parent=wing)
    # Main wasp venom glow sacs under the abdomen
    glow_loc = (0.0, 0.24, 1.25)
    kit.glow.location = glow_loc
    G = kit.glow
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"hor_venom{tag}", 8, 6, 0.085, "EmissiveGlow", parent=G,
                   loc=(s * 0.075, 0.0, -0.01), scale=(1.0, 0.9, 0.85))
    kit.sphere("hor_venom_drop", 6, 4, 0.05, "EmissiveGlow", parent=G, loc=(0.0, 0.04, -0.10))
    kit.octa("hor_venom_spark", 0.03, "EmissiveAccent", parent=G, loc=(0.0, -0.08, 0.02))

    # Main wasp stinger under Weapon
    wl = (0.0, 0.50, 1.31)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("hor_w_barb0", _sub((0.0, 0.46, 1.31), wl), _sub((0.0, 0.66, 1.29), wl), 0.055, 0.03, 6,
                "metal_dark", parent=W, smooth=True)
    kit.between("hor_w_barb1", _sub((0.0, 0.66, 1.29), wl), _sub((0.0, 0.82, 1.15), wl), 0.03, 0.005, 6,
                "gold_bright", parent=W, smooth=True)
    kit.sphere("hor_w_drip0", 6, 4, 0.042, "EmissiveGlow", parent=W, loc=_sub((0.0, 0.83, 1.14), wl))
    kit.octa("hor_w_drip1", 0.03, "EmissiveGlow", parent=W, loc=_sub((0.0, 0.845, 1.06), wl), shape_scale=(0.8, 0.8, 1.4))
    kit.muzzle.location = _sub((0.0, 0.84, 1.14), wl)

    # Wingmates orbiting under Spin (staggered formation around center)
    spin_loc = (0.0, 0.0, 1.38)
    kit.make_spin(location=spin_loc)
    S_ = kit.spin
    wasp_parts("hor_wb", S_, -0.42, 0.16, 0.88, 0.78, include_wings=True, include_weapon=False, simple=True)
    wasp_parts("hor_wc", S_, 0.42, 0.22, -0.82, 0.72, include_wings=True, include_weapon=False, simple=True)


# ---------------------------------------------------------------------------
# 10. MAMMOTH - colossal forest mammoth with tusks and living-tree howdah
# ---------------------------------------------------------------------------

def build_mammoth(kit):
    # Massive body masses
    kit.ico("mam_body", 2, 1.0, "wood_dark", parent=kit.body, loc=(0.0, 0.12, 1.22), scale=(0.68, 0.92, 0.66))
    kit.ico("mam_shoulders", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.34, 1.36), scale=(0.60, 0.62, 0.62))
    kit.ico("mam_rump", 2, 1.0, "wood_dark", parent=kit.body, loc=(0.0, 0.55, 1.20), scale=(0.60, 0.56, 0.58))
    # shaggy moss/bark flank drapes
    for s, tag in ((1, "L"), (-1, "R")):
        for i, (ya, za, yb, zb) in enumerate(((-0.10, 1.00, 0.14, 0.58), (0.20, 0.92, 0.42, 0.55), (0.46, 0.86, 0.64, 0.58))):
            _leaf_yz(kit, f"mam_drape{tag}{i}", ya, za, yb, zb, 0.15, 0.07,
                     "core" if i % 2 == 0 else "core_swirl", parent=kit.body, x=s * 0.64)
        # glowing turquoise lichen spots on shoulders/flanks
        for i, (x, y, z) in enumerate(((s * 0.64, -0.30, 1.42), (s * 0.68, 0.18, 1.22), (s * 0.60, 0.56, 1.30))):
            kit.octa(f"mam_lichen{tag}{i}", 0.06, "EmissiveGlow", parent=kit.body, loc=(x, y, z), shape_scale=(0.4, 1.2, 0.9))
    # dorsal moss mantle along shoulders/back
    for i, (y, z, sc) in enumerate(((-0.55, 1.80, 0.24), (-0.24, 1.88, 0.22), (0.42, 1.80, 0.24))):
        kit.ico(f"mam_moss{i}", 1, 1.0, "core" if i % 2 == 0 else "core_bright", parent=kit.body,
                loc=(0.0, y, z), scale=(sc * 1.3, sc, 0.10))

    # Head, brow, ears, eyes
    kit.ico("mam_head", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.82, 1.42), scale=(0.50, 0.52, 0.52))
    kit.ico("mam_brow", 1, 1.0, "core", parent=kit.body, loc=(0.0, -1.02, 1.72), scale=(0.32, 0.20, 0.13))
    kit.ico("mam_brow_moss", 1, 1.0, "core_bright", parent=kit.body, loc=(0.04, -1.10, 1.76), scale=(0.22, 0.12, 0.08))
    kit.octa("mam_brow_lichen", 0.055, "EmissiveGlow", parent=kit.body, loc=(0.18, -1.14, 1.72), shape_scale=(1.2, 0.6, 0.7))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"mam_eye{tag}", 6, 4, 0.05, "EmissiveAccent", parent=kit.body, loc=(s * 0.27, -1.22, 1.54))
        kit.box(f"mam_eyebrow{tag}", (0.18, 0.12, 0.06), "wood", parent=kit.body,
                loc=(s * 0.27, -1.20, 1.62), rot=(0.0, 0.0, s * -0.18))
        # large fan ears (bark shields with mossy inner)
        _leaf_xz(kit, f"mam_ear{tag}", s * 0.42, 1.48, s * 0.84, 1.32, 0.22, 0.065, "wood_light", parent=kit.body, y=-0.68)
        _leaf_xz(kit, f"mam_ear_in{tag}", s * 0.46, 1.45, s * 0.77, 1.34, 0.14, 0.075, "accent_dark", parent=kit.body, y=-0.71)
        _leaf_xz(kit, f"mam_ear_moss{tag}", s * 0.60, 1.50, s * 0.80, 1.38, 0.05, 0.08, "core", parent=kit.body, y=-0.73)

    # Long curling trunk (body)
    trunk = [
        ((0.0, -1.24, 1.30), 0.20),
        ((0.0, -1.40, 1.04), 0.17),
        ((0.0, -1.42, 0.78), 0.14),
        ((0.0, -1.52, 0.58), 0.115),
        ((0.0, -1.66, 0.50), 0.09),
        ((0.0, -1.77, 0.58), 0.07),
    ]
    for i in range(len(trunk) - 1):
        a, b = trunk[i], trunk[i + 1]
        kit.between(f"mam_trunk{i}", a[0], b[0], a[1], b[1], 8, "metal_dark", parent=kit.body, smooth=True)
    for i, (y, z, r) in enumerate((( -1.40, 1.04, 0.175), (-1.42, 0.78, 0.145), (-1.52, 0.58, 0.12))):
        kit.torus(f"mam_trunk_ring{i}", r, 0.018, 8, 3, "wood_dark", parent=kit.body,
                  loc=(0.0, y, z), rot=(math.pi / 2 + 0.15, 0.0, 0.0))
    kit.ico("mam_trunk_tip", 1, 1.0, "core_bright", parent=kit.body, loc=(0.0, -1.80, 0.61), scale=(0.06, 0.08, 0.06))

    # Shaggy tail tuft
    kit.between("mam_tail0", (0.0, 0.98, 1.26), (0.0, 1.12, 1.12), 0.055, 0.025, 5, "wood_dark", parent=kit.body, smooth=True)
    kit.octa("mam_tail_tuft", 0.075, "core_bright", parent=kit.body, loc=(0.0, 1.14, 1.08), shape_scale=(0.8, 1.3, 1.1))

    # Team-color saddle blanket under the howdah
    kit.frustum("mam_blanket", (1.08, 1.30), (0.98, 1.18), 0.09, "OwnerPrimary", parent=kit.body, loc=(0.0, 0.16, 1.84))
    kit.box("mam_blanket_trim_f", (1.00, 0.10, 0.045), "OwnerSecondary", parent=kit.body, loc=(0.0, -0.46, 1.885))
    kit.box("mam_blanket_trim_b", (1.00, 0.10, 0.045), "OwnerSecondary", parent=kit.body, loc=(0.0, 0.78, 1.885))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box(f"mam_blanket_flap{tag}", (0.06, 0.95, 0.26), "OwnerPrimary", parent=kit.body,
                loc=(s * 0.535, 0.16, 1.73), rot=(0.0, s * 0.10, 0.0))

    # Howdah: twisted heartwood base, terraced platform, railings, shields, moss
    kit.between("mam_howdah_trunk", (0.0, 0.10, 1.88), (0.02, 0.14, 2.16), 0.42, 0.34, 8, "wood", parent=kit.body, smooth=True)
    for s, tag in ((1, "L"), (-1, "R")):
        for i, (dy, dx) in enumerate(((-0.28, 0.44), (0.34, 0.42))):
            kit.between(f"mam_root{tag}{i}", (s * 0.10, 0.10 + dy * 0.4, 1.94), (s * dx, 0.12 + dy, 1.86),
                        0.09, 0.035, 5, "wood_dark", parent=kit.body, smooth=True)
    kit.frustum("mam_terrace", (1.02, 1.16), (0.94, 1.08), 0.12, "wood_light", parent=kit.body, loc=(0.0, 0.16, 2.15))
    # railing posts and woven rails
    for s, tag in ((1, "L"), (-1, "R")):
        for fi, y in enumerate((-0.34, 0.66)):
            kit.box(f"mam_post{tag}{fi}", (0.055, 0.055, 0.17), "wood_dark", parent=kit.body,
                    loc=(s * 0.45, y, 2.28))
        kit.box(f"mam_rail_side{tag}", (0.05, 1.04, 0.05), "weave", parent=kit.body, loc=(s * 0.45, 0.16, 2.34))
    for fi, y in enumerate((-0.34, 0.66)):
        kit.box(f"mam_rail_frontback{fi}", (0.94, 0.05, 0.05), "weave", parent=kit.body, loc=(0.0, y, 2.34))
    # hanging moss drapes + bark shields from terrace rim
    for i, (x, y) in enumerate(((-0.34, -0.36), (0.34, -0.36), (-0.34, 0.68), (0.34, 0.68))):
        _leaf_xz(kit, f"mam_howdah_moss_f{i}", x, 2.12, x + (0.06 if x < 0 else -0.06), 1.72, 0.075, 0.045,
                 "core" if i % 2 == 0 else "core_swirl", parent=kit.body, y=y)
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box(f"mam_shield{tag}", (0.06, 0.34, 0.30), "wood_light", parent=kit.body,
                loc=(s * 0.53, 0.10, 2.06), rot=(0.0, s * 0.12, 0.0))
        kit.octa(f"mam_shield_stud{tag}", 0.06, "accent", parent=kit.body,
                 loc=(s * 0.565, 0.10, 2.06), shape_scale=(0.4, 1.0, 1.0))
    # front banner panel (team colors)
    kit.box("mam_banner", (0.30, 0.04, 0.32), "OwnerPrimary", parent=kit.body, loc=(0.0, -0.44, 1.94))
    kit.box("mam_banner_trim", (0.32, 0.045, 0.06), "OwnerSecondary", parent=kit.body, loc=(0.0, -0.443, 2.08))
    kit.octa("mam_emblem", 0.08, "OwnerAccent", parent=kit.body, loc=(0.0, -0.47, 1.95), shape_scale=(1.0, 0.4, 1.25))

    # Living tree canopy crown + leaf clusters
    kit.ico("mam_canopy_main", 2, 1.0, "core", parent=kit.body, loc=(0.0, 0.18, 2.42), scale=(0.62, 0.68, 0.28))
    kit.ico("mam_canopy_L", 2, 1.0, "core_swirl", parent=kit.body, loc=(-0.42, 0.05, 2.35), scale=(0.34, 0.36, 0.23))
    kit.ico("mam_canopy_R", 2, 1.0, "core_swirl", parent=kit.body, loc=(0.42, 0.06, 2.35), scale=(0.34, 0.36, 0.23))
    kit.ico("mam_canopy_F", 2, 1.0, "core_bright", parent=kit.body, loc=(0.0, -0.26, 2.34), scale=(0.38, 0.28, 0.21))
    kit.ico("mam_canopy_B", 2, 1.0, "core_bright", parent=kit.body, loc=(0.0, 0.58, 2.33), scale=(0.38, 0.30, 0.21))
    canopy_leaves = [
        (-0.62, 0.0, 2.39, -0.86, 0.10, 2.31, "core_bright"),
        (0.62, 0.2, 2.39, 0.86, 0.32, 2.29, "core"),
        (0.18, 0.72, 2.37, 0.28, 0.94, 2.27, "core_bright"),
        (-0.26, -0.36, 2.36, -0.38, -0.58, 2.24, "core"),
        (0.22, -0.34, 2.38, 0.34, -0.56, 2.26, "core_bright"),
    ]
    for i, (ax, ay, az, bx, by, bz, mat) in enumerate(canopy_leaves):
        # horizontal leaf blades in XY plane via prism_xy
        _prism_xy(kit, f"mam_leaf{i}", _leaf2d(ax, ay, bx, by, 0.09), 0.045, mat, parent=kit.body, loc=(0.0, 0.0, az))

    # Flowering coral spires rising above the canopy top
    spires = [
        (0.0, 0.16, 2.50, 2.70),
        (-0.26, 0.04, 2.46, 2.67),
        (0.30, 0.30, 2.46, 2.68),
        (0.06, 0.48, 2.44, 2.65),
        (0.16, -0.14, 2.44, 2.63),
    ]
    for i, (x, y, z0, z1) in enumerate(spires):
        kit.between(f"mam_spire_stem{i}", (x, y, z0), (x, y, z1), 0.024, 0.012, 4, "core_bright", parent=kit.body)
        for pi, (dx, dy, dz, mat) in enumerate(((0.07, 0.0, 0.0, "accent_bright"), (-0.07, 0.0, 0.0, "accent_bright"),
                                                (0.0, 0.07, 0.0, "accent"), (0.0, -0.07, 0.0, "accent"))):
            kit.octa(f"mam_spire_petal{i}{pi}", 0.052, mat, parent=kit.body,
                     loc=(x + dx, y + dy, z1 + dz), shape_scale=(1.1, 1.1, 0.6))
        kit.octa(f"mam_spire_bud{i}", 0.04, "EmissiveAccent", parent=kit.body, loc=(x, y, z1 + 0.045), shape_scale=(1.0, 1.0, 1.1))

    # Glow: howdah mycelium heart + hanging lantern bulbs
    glow_loc = (0.0, 0.12, 2.26)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.sphere("mam_gl_heart", 8, 6, 0.13, "EmissiveGlow", parent=G, loc=(0.0, 0.04, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"mam_gl_side{tag}", 6, 4, 0.09, "EmissiveGlow", parent=G, loc=(s * 0.40, 0.02, 0.14))
        kit.sphere(f"mam_gl_low{tag}", 6, 4, 0.07, "EmissiveGlow", parent=G, loc=(s * 0.34, -0.34, -0.06))
        kit.between(f"mam_gl_cord{tag}", (s * 0.30, -0.30, 0.04), (s * 0.34, -0.34, -0.02), 0.014, 0.012, 4,
                    "core", parent=G)
    kit.sphere("mam_gl_front", 6, 4, 0.075, "EmissiveGlow", parent=G, loc=(0.0, -0.42, 0.05))
    kit.sphere("mam_gl_back", 6, 4, 0.075, "EmissiveGlow", parent=G, loc=(0.0, 0.58, 0.10))
    kit.octa("mam_gl_drop", 0.04, "EmissiveGlow", parent=G, loc=(0.0, -0.42, -0.08), shape_scale=(0.8, 0.8, 1.4))

    # Weapon: sweeping ivory tusks bound with bronze-vine rings (Muzzle at tusk tips)
    wl = (0.0, -1.02, 1.16)
    kit.weapon.location = wl
    W = kit.weapon
    tusk_paths = [
        ((0.30, -1.08, 1.14), (0.46, -1.36, 0.98), 0.105, 0.085),
        ((0.46, -1.36, 0.98), (0.62, -1.58, 1.02), 0.085, 0.070),
        ((0.62, -1.58, 1.02), (0.66, -1.74, 1.28), 0.070, 0.050),
        ((0.66, -1.74, 1.28), (0.58, -1.80, 1.58), 0.050, 0.012),
    ]
    for s, tag in ((1, "L"), (-1, "R")):
        for i, (p0, p1, r0, r1) in enumerate(tusk_paths):
            kit.between(f"mam_tusk{tag}{i}", _sub((s * p0[0], p0[1], p0[2]), wl),
                        _sub((s * p1[0], p1[1], p1[2]), wl), r0, r1, 8, "porcelain", parent=W, smooth=True)
        # bronze-vine rings binding the tusks
        kit.between(f"mam_tusk_ring{tag}0", _sub((s * 0.46, -1.35, 0.985), wl),
                    _sub((s * 0.50, -1.42, 0.985), wl), 0.095, 0.090, 6, "metal", parent=W)
        kit.between(f"mam_tusk_ring{tag}1", _sub((s * 0.635, -1.60, 1.045), wl),
                    _sub((s * 0.655, -1.66, 1.13), wl), 0.078, 0.072, 6, "gold", parent=W)
        kit.between(f"mam_tusk_ring{tag}2", _sub((s * 0.665, -1.73, 1.25), wl),
                    _sub((s * 0.66, -1.755, 1.34), wl), 0.060, 0.055, 6, "gold_dark", parent=W)
    kit.muzzle.location = _sub((0.0, -1.80, 1.58), wl)

    # Four massive legs (two per empty)
    leg_l, leg_r = kit.make_legs(0.40, 0.95)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        for fi, (ly, front) in enumerate(((-0.48, True), (0.58, False))):
            kit.between(f"mam_leg{tag}_{fi}_up", (s * 0.02, ly, -0.02), (s * 0.03, ly, -0.42), 0.205, 0.17, 8,
                        "wood_dark", parent=leg, smooth=True)
            kit.between(f"mam_leg{tag}_{fi}_lo", (s * 0.03, ly, -0.42), (s * 0.03, ly, -0.80), 0.165, 0.155, 8,
                        "metal_dark", parent=leg, smooth=True)
            kit.torus(f"mam_leg{tag}_{fi}_ankle", 0.155, 0.025, 10, 3, "wood_dark", parent=leg,
                      loc=(s * 0.03, ly, -0.78))
            kit.frustum(f"mam_leg{tag}_{fi}_foot", (0.36, 0.40), (0.30, 0.32), 0.16, "porcelain_dark", parent=leg,
                        loc=(s * 0.03, ly - 0.02, -0.87))
            for ci, dx in enumerate((-0.10, 0.0, 0.10)):
                kit.box(f"mam_leg{tag}_{fi}_nail{ci}", (0.075, 0.07, 0.085), "porcelain", parent=leg,
                        loc=(s * (0.03 + dx), ly - 0.03 - 0.20 + 0.02, -0.905))


# ---------------------------------------------------------------------------
# 11. QUILLBACK - domed armored wading bruiser with fanned coral-tipped quills
# ---------------------------------------------------------------------------

def build_quillback(kit):
    # Domed bark shell + plated scutes + underbody
    kit.ico("qb_shell", 2, 1.0, "wood", parent=kit.body, loc=(0.0, 0.06, 0.92), scale=(0.68, 0.86, 0.58))
    kit.ico("qb_belly", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, 0.04, 0.62), scale=(0.54, 0.74, 0.30))
    scutes = [
        ((0.0, -0.38, 1.34), (0.46, 0.34), (0.34, 0.24), 0.10, -0.32, "wood_light"),
        ((0.0, -0.04, 1.45), (0.52, 0.38), (0.36, 0.26), 0.11, 0.0, "porcelain_dark"),
        ((0.0, 0.32, 1.36), (0.46, 0.34), (0.30, 0.22), 0.10, 0.32, "wood_light"),
        ((0.0, 0.60, 1.16), (0.40, 0.30), (0.26, 0.20), 0.09, 0.55, "porcelain_dark"),
    ]
    for i, (loc, sb, st, h, rx, mat) in enumerate(scutes):
        kit.frustum(f"qb_scute{i}", sb, st, h, mat, parent=kit.body, loc=loc, rot=(rx, 0.0, 0.0))
    # ivory/bark rim studs around shell
    for s, tag in ((1, "L"), (-1, "R")):
        for i, (y, z) in enumerate(((-0.38, 1.16), (-0.04, 1.28), (0.30, 1.18), (0.62, 0.98))):
            kit.octa(f"qb_stud{tag}{i}", 0.065, "porcelain", parent=kit.body,
                     loc=(s * 0.55, y, z), shape_scale=(0.5, 1.0, 1.0))

    # Head: boar-turtle snout, tusks, brow shields, eyes, ears
    kit.ico("qb_head", 2, 1.0, "metal_dark", parent=kit.body, loc=(0.0, -0.80, 0.74), scale=(0.30, 0.32, 0.26))
    kit.frustum("qb_snout", (0.30, 0.22), (0.20, 0.15), 0.30, "porcelain_dark", parent=kit.body,
                loc=(0.0, -1.08, 0.64), rot=(math.pi / 2, 0.0, 0.0))
    kit.box("qb_jaw", (0.22, 0.30, 0.07), "metal_dark", parent=kit.body, loc=(0.0, -1.05, 0.52))
    kit.ico("qb_nose", 1, 0.075, "hair", parent=kit.body, loc=(0.0, -1.25, 0.64), scale=(1.25, 0.6, 0.85))
    kit.frustum("qb_browplate", (0.38, 0.30), (0.28, 0.20), 0.10, "wood_light", parent=kit.body,
                loc=(0.0, -0.92, 0.96), rot=(0.25, 0.0, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"qb_eye{tag}", 6, 4, 0.04, "EmissiveAccent", parent=kit.body, loc=(s * 0.22, -1.02, 0.82))
        kit.box(f"qb_eyebrow{tag}", (0.15, 0.10, 0.05), "wood_dark", parent=kit.body,
                loc=(s * 0.22, -1.00, 0.88), rot=(0.0, 0.0, s * -0.18))
        # upturned boar tusks
        kit.between(f"qb_tusk{tag}", (s * 0.13, -1.16, 0.55), (s * 0.20, -1.28, 0.78), 0.042, 0.012, 5,
                    "porcelain", parent=kit.body, smooth=True)
        # small ears / horn nubs
        kit.between(f"qb_horn{tag}", (s * 0.26, -0.66, 1.02), (s * 0.38, -0.50, 1.20), 0.062, 0.022, 5,
                    "wood_light", parent=kit.body, smooth=True)
    # trailing river-moss from jaw/chin
    chin_moss = [(-0.14, -0.02, 0.26, -0.03), (-0.07, -0.05, 0.20, -0.02), (0.0, -0.06, 0.24, -0.03),
                 (0.08, -0.04, 0.21, -0.02), (0.15, 0.0, 0.27, -0.03)]
    for i, (x, dy, len_z, dz) in enumerate(chin_moss):
        _leaf_yz(kit, f"qb_chin_moss{i}", -1.12 + dy, 0.50, -1.14 + dy + 0.02, 0.50 - len_z, 0.035, 0.03,
                 "core" if i % 2 == 0 else "core_swirl", parent=kit.body, x=x)
        kit.octa(f"qb_chin_bud{i}", 0.032, "core_bright", parent=kit.body, loc=(x, -1.13 + dy, 0.50 - len_z - 0.02))
    # trailing moss from shoulders/shell sides
    for s, tag in ((1, "L"), (-1, "R")):
        for i, (y, x0, len_z) in enumerate(((-0.18, 0.56, 0.34), (0.14, 0.62, 0.42), (0.42, 0.56, 0.30))):
            _leaf_xz(kit, f"qb_side_moss{tag}{i}", s * x0, 0.96, s * (x0 + 0.08), 0.96 - len_z, 0.05, 0.04,
                     "core" if i % 2 == 0 else "core_swirl", parent=kit.body, y=y)

    # Team harness around shell + emblem
    kit.torus("qb_harness", 0.76, 0.048, 12, 3, "OwnerPrimary", parent=kit.body, loc=(0.0, 0.06, 0.98),
              scale=(0.90, 1.13, 1.0))
    kit.torus("qb_harness_trim", 0.76, 0.024, 12, 3, "OwnerSecondary", parent=kit.body, loc=(0.0, 0.06, 1.035),
              scale=(0.895, 1.125, 1.0))
    kit.octa("qb_emblem", 0.09, "OwnerAccent", parent=kit.body, loc=(0.0, -0.79, 1.22), shape_scale=(1.0, 0.4, 1.15))

    # Glow: glowing moss/coral nodules along the shell ridge
    glow_loc = (0.0, 0.10, 1.56)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.ico("qb_gl_heart", 2, 1.0, "EmissiveGlow", parent=G, loc=(0.0, 0.0, -0.04), scale=(0.16, 0.22, 0.07))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.octa(f"qb_gl_noduleA{tag}", 0.065, "EmissiveGlow", parent=G, loc=(s * 0.36, -0.28, -0.17), shape_scale=(0.8, 1.2, 0.8))
        kit.octa(f"qb_gl_noduleB{tag}", 0.06, "EmissiveGlow", parent=G, loc=(s * 0.38, 0.24, -0.20), shape_scale=(0.8, 1.2, 0.8))
        kit.sphere(f"qb_gl_bud{tag}", 6, 4, 0.05, "EmissiveGlow", parent=G, loc=(s * 0.30, 0.48, -0.28))
    kit.octa("qb_gl_front", 0.055, "EmissiveGlow", parent=G, loc=(0.0, -0.46, -0.20), shape_scale=(0.8, 1.0, 0.8))

    # Quills: 3 front crest quills are the Weapon (launchable volley), rest on body
    def add_quill(name, p0, p1, parent, weapon_local=None, material_shaft="porcelain"):
        if weapon_local is not None:
            a = _sub(p0, weapon_local)
            b = _sub(p1, weapon_local)
        else:
            a, b = p0, p1
        kit.between(f"{name}_shaft", a, b, 0.042, 0.020, 5, material_shaft, parent=parent, smooth=True)
        tip_a = (a[0] * 0.24 + b[0] * 0.76, a[1] * 0.24 + b[1] * 0.76, a[2] * 0.24 + b[2] * 0.76)
        tip_b = (a[0] * 0.06 + b[0] * 0.94, a[1] * 0.06 + b[1] * 0.94, a[2] * 0.06 + b[2] * 0.94)
        kit.between(f"{name}_coral", tip_a, tip_b, 0.028, 0.005, 5, "accent_bright", parent=parent)
        glow_pt = (a[0] * 0.13 + b[0] * 0.87, a[1] * 0.13 + b[1] * 0.87, a[2] * 0.13 + b[2] * 0.87)
        kit.octa(f"{name}_glow", 0.042, "EmissiveAccent", parent=parent, loc=glow_pt)

    wl = (0.0, -0.28, 1.36)
    kit.weapon.location = wl
    W = kit.weapon
    crest = [
        ((0.0, -0.42, 1.30), (0.0, -0.62, 2.02)),
        ((0.0, -0.30, 1.38), (0.0, -0.38, 2.20)),
        ((0.0, -0.16, 1.42), (0.0, -0.12, 2.28)),
    ]
    for i, (p0, p1) in enumerate(crest):
        add_quill(f"qb_crest{i}", p0, p1, W, weapon_local=wl)
    kit.muzzle.location = _sub((0.0, -0.12, 2.28), wl)

    body_quills = [
        ((0.0, -0.02, 1.46), (0.0, 0.16, 2.24)),
        ((0.0, 0.14, 1.44), (0.0, 0.40, 2.10)),
        ((0.0, 0.30, 1.40), (0.0, 0.64, 1.92)),
        ((0.0, 0.46, 1.30), (0.0, 0.86, 1.72)),
        ((0.0, 0.58, 1.16), (0.0, 0.98, 1.48)),
    ]
    for i, (p0, p1) in enumerate(body_quills):
        add_quill(f"qb_backq{i}", p0, p1, kit.body)
    side_quills = [
        ((0.34, -0.25, 1.34), (0.72, -0.34, 1.94)),
        ((0.42, 0.02, 1.38), (0.86, 0.10, 1.92)),
        ((0.44, 0.28, 1.32), (0.84, 0.46, 1.76)),
        ((0.36, 0.52, 1.18), (0.68, 0.76, 1.50)),
    ]
    for s, tag in ((1, "L"), (-1, "R")):
        for i, (p0, p1) in enumerate(side_quills):
            add_quill(f"qb_sideq{tag}{i}", (s * p0[0], p0[1], p0[2]), (s * p1[0], p1[1], p1[2]), kit.body)

    # Four short legs with broad webbed wading feet (two per empty)
    leg_l, leg_r = kit.make_legs(0.38, 0.56)
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        for fi, (ly, front) in enumerate(((-0.50, True), (0.50, False))):
            kit.between(f"qb_leg{tag}_{fi}_up", (s * 0.0, ly, -0.02), (s * 0.06, ly + 0.02, -0.24), 0.135, 0.115, 6,
                        "metal_dark", parent=leg, smooth=True)
            kit.frustum(f"qb_leg{tag}_{fi}_foot", (0.34, 0.42), (0.26, 0.30), 0.18, "metal_dark", parent=leg,
                        loc=(s * 0.08, ly - 0.02, -0.47))
            # three broad webbed toes fanning forward (mirrored per side)
            toe_offsets = (
                ((0.0, -0.08), (0.0, -0.42)),
                ((0.0, -0.06), (0.20, -0.34)),
                ((0.0, -0.06), (-0.18, -0.34)),
            )
            fx, fy = s * 0.08, ly
            for ti, ((oax, oay), (obx, oby)) in enumerate(toe_offsets):
                ax, ay = fx + s * oax, fy + oay
                bx, by = fx + s * obx, fy + oby
                dx, dy = bx - ax, by - ay
                L = math.hypot(dx, dy) or 1.0
                px, py = -dy / L, dx / L
                w = 0.07
                pts = [(ax + px * w, ay + py * w), (ax + dx * 0.55 + px * w * 0.9, ay + dy * 0.55 + py * w * 0.9),
                       (bx, by), (ax + dx * 0.55 - px * w * 0.9, ay + dy * 0.55 - py * w * 0.9),
                       (ax - px * w, ay - py * w)]
                _prism_xy(kit, f"qb_leg{tag}_{fi}_toe{ti}", pts, 0.055, "core" if ti == 0 else "core_swirl",
                             parent=leg, loc=(0.0, 0.0, -0.525))
                # claw nail overlay at the toe tip (same plane, slightly proud)
                ux, uy = dx / L, dy / L
                claw_pts = _leaf2d(bx - ux * 0.09, by - uy * 0.09, bx + ux * 0.04, by + uy * 0.04, 0.03)
                _prism_xy(kit, f"qb_leg{tag}_{fi}_claw{ti}", claw_pts, 0.068, "porcelain_dark",
                          parent=leg, loc=(0.0, 0.0, -0.525))


# ---------------------------------------------------------------------------
# 12. TIDE SERPENT - sinuous S-curved sea-dragon with fanned fins and pectoral pivots
# ---------------------------------------------------------------------------

def build_tide_serpent(kit):
    spine = [
        (0.20, 0.58, 0.14, 0.035),
        (0.14, 0.42, 0.22, 0.075),
        (0.04, 0.24, 0.42, 0.125),
        (-0.05, 0.26, 0.72, 0.165),
        (-0.08, 0.12, 1.00, 0.195),
        (0.00, -0.14, 1.26, 0.215),
        (0.06, -0.28, 1.52, 0.205),
        (0.04, -0.16, 1.76, 0.18),
        (0.00, 0.02, 1.95, 0.15),
        (0.00, -0.18, 2.08, 0.125),
        (0.00, -0.40, 2.05, 0.10),
    ]
    for i in range(len(spine) - 1):
        a, b = spine[i], spine[i + 1]
        kit.between(f"ts_spine{i}", a[:3], b[:3], a[3], b[3], 8, "core" if i % 2 == 0 else "core_swirl",
                    parent=kit.body, smooth=True)
    for i, (x, y, z, r) in enumerate(spine):
        kit.sphere(f"ts_joint{i}", 6, 4, r, "core" if i % 2 == 0 else "core_swirl", parent=kit.body, loc=(x, y, z))

    # pale pearl belly plates on the forward chest/neck
    for i, (y, z, w, rx) in enumerate(((-0.30, 1.24, 0.26, 0.35), (-0.435, 1.49, 0.25, 0.15),
                                       (-0.32, 1.74, 0.22, -0.25), (-0.11, 1.92, 0.18, -0.1))):
        kit.box(f"ts_belly{i}", (w, 0.05, 0.15), "porcelain", parent=kit.body, loc=(0.0, y, z), rot=(rx, 0.0, 0.0))

    # Tail fin near the ground (swept diagonally so it reads from front and side) + dorsal fan fins
    tail_fin_pts = [(0.28, 0.42), (0.55, 0.50), (0.80, 0.38), (0.86, 0.16), (0.72, 0.05), (0.52, 0.16), (0.36, 0.20)]
    tf_ang = math.pi / 2.0 - 0.6
    tf_cos, tf_sin = math.cos(tf_ang), math.sin(tf_ang)
    tf_ox = -0.05
    kit.prism_xz("ts_tail_fin", tail_fin_pts, 0.05, "porcelain_trim", parent=kit.body,
                 loc=(tf_ox, 0.0, 0.0), rot=(0.0, 0.0, tf_ang))
    def _tf(a, z):
        return (tf_ox + tf_cos * a, tf_sin * a, z)
    for i, (ta, tz) in enumerate(((0.55, 0.46), (0.80, 0.34), (0.79, 0.13))):
        kit.between(f"ts_tail_rib{i}", _tf(0.32, 0.33), _tf(ta, tz), 0.014, 0.005, 4, "accent", parent=kit.body)
    kit.prism_xz("ts_tail_fin_in", _leaf2d(0.40, 0.32, 0.78, 0.24, 0.10), 0.056, "core_bright", parent=kit.body,
                 loc=(tf_ox, 0.0, 0.0), rot=(0.0, 0.0, tf_ang))
    dorsal_fins = [
        ([(0.02, 1.42), (0.30, 1.50), (0.48, 1.34), (0.42, 1.12), (0.16, 1.06), (0.0, 1.16)],
         [(0.30, 1.46), (0.46, 1.32), (0.40, 1.14)], (0.04, 1.26)),
        ([(0.34, 0.84), (0.56, 0.88), (0.68, 0.72), (0.58, 0.54), (0.40, 0.48), (0.30, 0.62)],
         [(0.54, 0.84), (0.65, 0.70), (0.55, 0.55)], (0.36, 0.66)),
    ]
    dorsal_inners = [
        _leaf2d(0.10, 1.31, 0.43, 1.29, 0.085),
        _leaf2d(0.38, 0.68, 0.63, 0.67, 0.060),
    ]
    for fi, (pts, rib_tips, base) in enumerate(dorsal_fins):
        kit.prism_xz(f"ts_dorsal{fi}", pts, 0.05, "porcelain_trim", parent=kit.body, loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, math.pi / 2))
        # green inner panel over the ivory fin for colour contrast
        kit.prism_xz(f"ts_dorsal_in{fi}", dorsal_inners[fi], 0.056, "core_bright",
                     parent=kit.body, loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, math.pi / 2))
        for ri, (ty, tz) in enumerate(rib_tips):
            kit.between(f"ts_dorsal{fi}_rib{ri}", (base[0], 0.02, base[1]), (ty, 0.02, tz), 0.016, 0.005, 4,
                        "accent_bright", parent=kit.body)

    # Coral-armored crest behind the head
    crest = [
        ((-0.40, 2.10), (-0.14, 2.44), 0.065, "accent_bright"),
        ((-0.30, 2.10), (-0.02, 2.38), 0.055, "accent"),
        ((-0.20, 2.08), (0.10, 2.30), 0.050, "accent_bright"),
        ((-0.12, 2.02), (0.16, 2.18), 0.042, "gold"),
    ]
    for i, ((ay, az), (by, bz), w, mat) in enumerate(crest):
        _leaf_yz(kit, f"ts_crest{i}", ay, az, by, bz, w, 0.045, mat, parent=kit.body)
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_xz(kit, f"ts_crest_side{tag}", s * 0.13, 2.10, s * 0.36, 2.33, 0.055, 0.045, "accent_bright",
                 parent=kit.body, y=-0.38)
        _leaf_xz(kit, f"ts_crest_side2{tag}", s * 0.14, 2.02, s * 0.34, 2.14, 0.045, 0.04, "gold",
                 parent=kit.body, y=-0.44)

    # Head: streamlined dolphin-serpent skull + snout, eyes, barbels
    kit.ico("ts_head", 2, 1.0, "core", parent=kit.body, loc=(0.0, -0.56, 2.02), scale=(0.16, 0.24, 0.15))
    kit.between("ts_snout", (0.0, -0.68, 2.01), (0.0, -0.96, 1.96), 0.10, 0.042, 8, "core_bright", parent=kit.body, smooth=True)
    kit.between("ts_snout_top", (0.0, -0.62, 2.07), (0.0, -0.90, 2.01), 0.06, 0.025, 6, "core_swirl", parent=kit.body, smooth=True)
    kit.box("ts_snout_plate", (0.10, 0.20, 0.025), "porcelain_trim", parent=kit.body,
            loc=(0.0, -0.84, 2.015), rot=(0.10, 0.0, 0.0))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"ts_eye{tag}", 6, 4, 0.042, "EmissiveAccent", parent=kit.body, loc=(s * 0.125, -0.62, 2.06))
        kit.box(f"ts_pupil{tag}", (0.012, 0.05, 0.045), "hair", parent=kit.body, loc=(s * 0.16, -0.635, 2.06))
        kit.box(f"ts_brow{tag}", (0.15, 0.09, 0.04), "accent", parent=kit.body,
                loc=(s * 0.11, -0.58, 2.115), rot=(0.0, s * -0.2, s * 0.15))
        kit.between(f"ts_barbel{tag}", (s * 0.08, -0.88, 1.955), (s * 0.18, -0.72, 1.82), 0.018, 0.004, 4,
                    "core", parent=kit.body)
        kit.between(f"ts_range{tag}", (s * 0.13, -0.56, 2.02), (s * 0.30, -0.46, 2.04), 0.02, 0.005, 4,
                    "accent_bright", parent=kit.body)

    # Glowing lateral line studs along both flanks (body emissive)
    for i in (3, 4, 5, 6, 7, 8):
        x, y, z, r = spine[i]
        for s, tag in ((1, "L"), (-1, "R")):
            kit.octa(f"ts_lateral{i}{tag}", 0.045, "EmissiveGlow", parent=kit.body,
                     loc=(x + s * r * 0.95, y, z), shape_scale=(0.5, 1.0, 1.0))

    # Team harness + streaming ribbon flags + emblem
    kit.torus("ts_harness", 0.185, 0.035, 10, 3, "OwnerPrimary", parent=kit.body, loc=(0.0, -0.04, 1.92),
              rot=(0.45, 0.0, 0.0))
    kit.octa("ts_harness_buckle", 0.05, "OwnerSecondary", parent=kit.body, loc=(0.0, -0.225, 1.90), shape_scale=(1.0, 0.4, 1.0))
    kit.octa("ts_emblem", 0.072, "OwnerAccent", parent=kit.body, loc=(0.0, -0.455, 1.62), shape_scale=(1.0, 0.35, 1.15))
    for s, tag in ((1, "L"), (-1, "R")):
        _leaf_yz(kit, f"ts_ribbon{tag}", -0.02, 1.90, 0.26, 1.74, 0.065, 0.03, "OwnerSecondary", parent=kit.body, x=s * 0.14)

    # Glow: forehead/cheek bioluminescent nodes
    glow_loc = (0.0, -0.62, 2.08)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.sphere("ts_gl_lure", 6, 4, 0.072, "EmissiveGlow", parent=G, loc=(0.0, -0.045, 0.015), scale=(1.0, 1.0, 0.85))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.octa(f"ts_gl_cheek{tag}", 0.04, "EmissiveGlow", parent=G, loc=(s * 0.13, 0.05, 0.0), shape_scale=(0.6, 1.0, 1.0))
    kit.octa("ts_gl_brow", 0.045, "EmissiveGlow", parent=G, loc=(0.0, 0.03, 0.12), shape_scale=(0.8, 0.8, 1.3))

    # Spin: orbiting wake bubbles / glow motes
    spin_loc = (0.0, 0.04, 1.25)
    kit.make_spin(location=spin_loc)
    S = kit.spin
    for i in range(6):
        ang = i * math.pi / 3.0
        rad = 0.56 + 0.06 * (i % 2)
        x = rad * math.cos(ang)
        y = rad * math.sin(ang)
        z = -0.34 + 0.12 * (i % 4)
        kit.octa(f"ts_bubble{i}", 0.045, "EmissiveGlow" if i % 2 == 0 else "core_bright", parent=S,
                 loc=(x, y, z), shape_scale=(0.8, 0.8, 1.2))
        kit.octa(f"ts_wake{i}", 0.032, "glass", parent=S, loc=(x * 0.75, y * 0.75, z + 0.15), shape_scale=(1.0, 1.0, 0.8))

    # Pectoral fins on LegL/LegR pivots (paired fin stroke)
    leg_l, leg_r = kit.make_legs(0.26, 1.50)
    fin_pts = [(-0.06, 0.10), (0.18, 0.14), (0.52, 0.06), (0.72, -0.10), (0.66, -0.30),
               (0.46, -0.44), (0.22, -0.46), (-0.02, -0.26)]
    rib_tips = [(0.50, 0.04), (0.70, -0.12), (0.62, -0.30), (0.42, -0.41)]
    for s, leg, tag in ((1, leg_l, "L"), (-1, leg_r, "R")):
        kit.prism_xz(f"ts_fin{tag}", [(s * x, z) for x, z in fin_pts], 0.045, "porcelain_trim", parent=leg,
                     loc=(0.0, -0.22, 0.0))
        kit.prism_xz(f"ts_fin{tag}_inner", [(s * x, z) for x, z in
                                           _leaf2d(0.08, -0.06, 0.56, -0.22, 0.12)], 0.052, "core_bright",
                     parent=leg, loc=(0.0, -0.22, 0.0))
        for ri, (tx, tz) in enumerate(rib_tips):
            kit.between(f"ts_fin{tag}_rib{ri}", (s * 0.02, -0.22, -0.02), (s * tx, -0.22, tz), 0.018, 0.005, 4,
                        "accent_bright", parent=leg)
        kit.octa(f"ts_fin{tag}_edge", 0.05, "porcelain_trim", parent=leg, loc=(s * 0.64, -0.22, -0.24),
                 shape_scale=(0.8, 0.4, 1.4))

    # Weapon: lower jaw + fang pair + acid bead (Muzzle at mouth tip)
    wl = (0.0, -0.62, 1.95)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("ts_w_jaw", _sub((0.0, -0.64, 1.90), wl), _sub((0.0, -0.92, 1.885), wl), 0.068, 0.028, 6,
                "porcelain", parent=W, smooth=True)
    for s, tag in ((1, "L"), (-1, "R")):
        kit.between(f"ts_w_fang{tag}", _sub((s * 0.045, -0.84, 1.91), wl), _sub((s * 0.05, -0.89, 1.83), wl),
                    0.022, 0.004, 4, "porcelain_trim", parent=W)
    kit.between("ts_w_barbel", _sub((0.0, -0.88, 1.87), wl), _sub((0.0, -1.00, 1.76), wl), 0.016, 0.004, 4,
                "core", parent=W)
    kit.sphere("ts_w_acid", 6, 4, 0.032, "EmissiveGlow", parent=W, loc=_sub((0.0, -0.94, 1.80), wl))
    kit.muzzle.location = _sub((0.0, -0.94, 1.86), wl)


# ---------------------------------------------------------------------------
# 13. SKYHERD - floating sky-jellyfish biosphere with manta wings and root cradle
# ---------------------------------------------------------------------------

def build_skyherd(kit):
    # Huge rounded parasol canopy
    kit.sphere("sk_canopy", 12, 7, 1.0, "porcelain", parent=kit.body, loc=(0.0, 0.02, 2.04), scale=(1.18, 1.02, 0.56))

    def dome_pt(theta, phi):
        r_xy = math.sin(phi)
        return (1.18 * r_xy * math.cos(theta), 0.02 + 1.02 * r_xy * math.sin(theta), 2.04 + 0.56 * math.cos(phi))

    # OwnerPrimary petal meridian stripes + glowing mycelium veins
    stripe_angles = (-math.pi / 2, -math.pi / 6, math.pi / 6, math.pi / 2, 5 * math.pi / 6, 7 * math.pi / 6)
    for i, th in enumerate(stripe_angles):
        for si, (p0, p1) in enumerate(((0.10, 0.62), (0.62, 1.16))):
            kit.box_between(f"sk_stripe{i}_{si}", dome_pt(th, p0), dome_pt(th, p1), 0.115, 0.032,
                            "OwnerPrimary", parent=kit.body)
        rim = dome_pt(th, 1.20)
        kit.octa(f"sk_stripe_tip{i}", 0.06, "OwnerSecondary", parent=kit.body,
                 loc=(rim[0] * 0.99, 0.02 + (rim[1] - 0.02) * 0.99, rim[2]), shape_scale=(1.2, 1.2, 0.5))
    vein_angles = tuple(a + math.pi / 6 for a in stripe_angles)
    for i, th in enumerate(vein_angles):
        for si, (p0, p1) in enumerate(((0.16, 0.66), (0.66, 1.10))):
            kit.box_between(f"sk_vein{i}_{si}", dome_pt(th, p0), dome_pt(th, p1), 0.036, 0.026,
                            "EmissiveGlow", parent=kit.body)
        vp = dome_pt(th, 0.45)
        kit.octa(f"sk_vein_node{i}", 0.045, "EmissiveGlow", parent=kit.body, loc=(vp[0], vp[1], vp[2] + 0.02))
    # underside bloom rim + gill ring
    kit.torus("sk_rim", 1.10, 0.055, 14, 3, "porcelain_dark", parent=kit.body, loc=(0.0, 0.02, 1.86),
              scale=(1.016, 0.878, 1.0))
    kit.torus("sk_rim_inner", 0.86, 0.035, 12, 3, "core_swirl", parent=kit.body, loc=(0.0, 0.02, 1.72),
              scale=(1.0, 0.88, 1.0))
    # drooping gas-blossom rim petals around the canopy edge
    for i in range(8):
        th = i * math.pi / 4.0 + math.pi / 8.0
        rx = math.cos(th) * 1.09
        ry = 0.02 + math.sin(th) * 0.95
        petal_pts = _leaf2d(0.0, 0.02, 0.24, -0.12, 0.085)
        kit.prism_xz(f"sk_rim_petal{i}", petal_pts, 0.055,
                     "OwnerPrimary" if i % 2 == 0 else "porcelain_dark",
                     parent=kit.body, loc=(rx, ry, 1.87), rot=(0.0, 0.0, th))
    # apex gas-blossom flower
    for i in range(5):
        ang = i * 2 * math.pi / 5.0
        dx, dy = math.cos(ang) * 0.10, math.sin(ang) * 0.10
        kit.octa(f"sk_apex_petal{i}", 0.065, "accent_bright", parent=kit.body,
                 loc=(dx, 0.02 + dy, 2.61), shape_scale=(1.2, 1.2, 0.45))
    kit.octa("sk_apex_core", 0.05, "EmissiveGlow", parent=kit.body, loc=(0.0, 0.02, 2.65))

    # Face under the front rim (whale/manta brow), eyes, mouth, cheek fins, barbels
    kit.ico("sk_face", 2, 1.0, "porcelain_dark", parent=kit.body, loc=(0.0, -0.78, 1.86), scale=(0.36, 0.36, 0.24))
    kit.ico("sk_brow", 1, 1.0, "porcelain", parent=kit.body, loc=(0.0, -0.93, 2.00), scale=(0.30, 0.21, 0.11))
    kit.box("sk_mouth", (0.20, 0.05, 0.028), "metal_dark", parent=kit.body, loc=(0.0, -1.125, 1.78))
    for s, tag in ((1, "L"), (-1, "R")):
        kit.sphere(f"sk_eye{tag}", 8, 6, 0.06, "EmissiveGlow", parent=kit.body,
                   loc=(s * 0.20, -1.055, 1.90), scale=(1.0, 0.72, 0.9))
        kit.box(f"sk_lid{tag}", (0.15, 0.045, 0.032), "porcelain_dark", parent=kit.body,
                loc=(s * 0.20, -1.06, 1.975), rot=(0.0, 0.0, s * -0.16))
        # coral cheek fins
        _prism_xy(kit, f"sk_cheekfin{tag}", _leaf2d(s * 0.27, -0.86, s * 0.64, -0.54, 0.075), 0.04, "accent",
                     parent=kit.body, loc=(0.0, 0.0, 1.82))
        _prism_xy(kit, f"sk_cheekfin2{tag}", _leaf2d(s * 0.24, -0.82, s * 0.54, -0.40, 0.06), 0.035, "accent_bright",
                     parent=kit.body, loc=(0.0, 0.0, 1.78))
        # trailing cephalic lobes/barbels
        kit.between(f"sk_barbel{tag}", (s * 0.10, -1.04, 1.72), (s * 0.16, -0.86, 1.42), 0.022, 0.006, 4,
                    "core", parent=kit.body)

    # Manta side wings (WingL/WingR). Left extends +X locally, right -X.
    wing_l, wing_r = kit.make_wings(0.98, 0.02, 2.00)
    wing_poly = [(0.0, -0.18), (0.16, -0.24), (0.34, -0.12), (0.48, 0.08),
                 (0.39, 0.20), (0.20, 0.28), (0.02, 0.22)]
    for s, wing, tag in ((1, wing_l, "L"), (-1, wing_r, "R")):
        _prism_xy(kit, f"sk_wing{tag}", [(s * x, y) for x, y in wing_poly], 0.065, "porcelain_trim",
                     parent=wing, loc=(0.0, 0.0, 0.0), rot=(0.0, s * 0.14, 0.0))
        _prism_xy(kit, f"sk_wing_inner{tag}", _leaf2d(s * 0.03, 0.02, s * 0.40, 0.10, 0.095), 0.03, "core_bright",
                     parent=wing, loc=(0.0, 0.0, 0.04), rot=(0.0, s * 0.14, 0.0))
        _prism_xy(kit, f"sk_wing_stripe{tag}", _leaf2d(s * 0.05, -0.05, s * 0.43, 0.03, 0.04), 0.018, "OwnerPrimary",
                     parent=wing, loc=(0.0, 0.0, 0.06), rot=(0.0, s * 0.14, 0.0))
        _prism_xy(kit, f"sk_wing_glow{tag}", _leaf2d(s * 0.37, 0.04, s * 0.48, 0.09, 0.032), 0.024, "EmissiveGlow",
                     parent=wing, loc=(0.0, 0.0, 0.02), rot=(0.0, s * 0.14, 0.0))
        kit.octa(f"sk_wing_tip{tag}", 0.035, "EmissiveGlow", parent=wing, loc=(s * 0.465, 0.08, 0.02))

    # Trailing root-cradle hammock under canopy center + two side pouches
    kit.frustum("sk_cradle", (0.42, 0.52), (0.66, 0.78), 0.34, "weave", parent=kit.body, loc=(0.0, 0.05, 0.66))
    kit.torus("sk_cradle_rim", 0.38, 0.042, 12, 3, "OwnerSecondary", parent=kit.body, loc=(0.0, 0.05, 0.83),
              scale=(1.0, 1.25, 1.0))
    for i, (x, y) in enumerate(((0.28, 0.05), (-0.28, 0.05))):
        kit.box(f"sk_cradle_band{i}", (0.055, 0.82, 0.035), "weave_dark", parent=kit.body, loc=(x, 0.05, 0.60))
    # glowing cocoon pods nestled in the cradle
    pods = [((0.0, 0.06, 0.88), 0.105), ((-0.16, 0.0, 0.86), 0.082), ((0.15, 0.17, 0.86), 0.082)]
    for i, (loc, r) in enumerate(pods):
        kit.ico(f"sk_pod{i}", 1, r, "porcelain_trim", parent=kit.body, loc=loc, scale=(1.0, 1.0, 1.15))
        kit.octa(f"sk_pod_glow{i}", 0.04, "EmissiveGlow", parent=kit.body, loc=(loc[0], loc[1], loc[2] + r * 0.8))
    # suspension roots from cradle rim to canopy underside
    cradle_hooks = [(0.28, 0.38), (-0.28, 0.38), (0.28, -0.28), (-0.28, -0.28)]
    for i, (cx, cy) in enumerate(cradle_hooks):
        kit.between(f"sk_susp{i}a", (cx, 0.05 + cy * 0.72, 0.84), (cx * 1.35, 0.02 + cy * 1.1, 1.50),
                    0.024, 0.020, 4, "wood", parent=kit.body)
        kit.between(f"sk_susp{i}b", (cx * 0.6, 0.05 + cy * 0.4, 0.84), (cx * 0.9, 0.02 + cy * 0.7, 1.54),
                    0.018, 0.014, 4, "core", parent=kit.body)
    # two side root-cradle pouches
    for s, tag in ((1, "L"), (-1, "R")):
        px, py = s * 0.62, 0.28
        kit.frustum(f"sk_pouch{tag}", (0.20, 0.24), (0.29, 0.33), 0.17, "weave_dark", parent=kit.body,
                    loc=(px, py, 1.14))
        kit.torus(f"sk_pouch_rim{tag}", 0.17, 0.028, 10, 3, "weave", parent=kit.body,
                  loc=(px, py, 1.225), scale=(1.0, 1.13, 1.0))
        kit.between(f"sk_pouch_cord{tag}a", (px, py, 1.24), (px * 1.08, py - 0.06, 1.80), 0.020, 0.018, 4,
                    "core", parent=kit.body)
        kit.between(f"sk_pouch_cord{tag}b", (px, py + 0.08, 1.24), (px * 1.05, py + 0.10, 1.82), 0.018, 0.016, 4,
                    "wood", parent=kit.body)

    # OwnerPrimary / OwnerSecondary woven ribbons trailing from canopy rim
    for s, tag in ((1, "L"), (-1, "R")):
        kit.box_between(f"sk_ribbon{tag}a", (s * 0.72, -0.36, 1.84), (s * 0.80, -0.30, 1.42), 0.085, 0.024,
                        "OwnerPrimary", parent=kit.body)
        kit.box_between(f"sk_ribbon{tag}b", (s * 0.80, -0.30, 1.42), (s * 0.86, -0.22, 1.02), 0.08, 0.022,
                        "OwnerPrimary", parent=kit.body)
        kit.box_between(f"sk_ribbon{tag}tip", (s * 0.86, -0.22, 1.02), (s * 0.89, -0.18, 0.86), 0.085, 0.024,
                        "OwnerSecondary", parent=kit.body)
        kit.box_between(f"sk_cradle_ribbon{tag}", (s * 0.30, 0.22, 0.82), (s * 0.44, 0.32, 0.42), 0.07, 0.022,
                        "OwnerPrimary", parent=kit.body)
        kit.box_between(f"sk_cradle_ribbon_tip{tag}", (s * 0.44, 0.32, 0.42), (s * 0.48, 0.35, 0.30), 0.075, 0.024,
                        "OwnerSecondary", parent=kit.body)
    kit.octa("sk_emblem", 0.085, "OwnerAccent", parent=kit.body, loc=(0.0, -0.93, 2.16), shape_scale=(1.0, 0.35, 1.15))

    # Trailing roots dangling down to near-ground height (minY in range)
    root_specs = [
        ((0.45, -0.28, 1.58), (0.52, -0.34, 0.86), (0.48, -0.42, 0.15), False),
        ((-0.50, -0.18, 1.58), (-0.58, -0.24, 0.92), (-0.54, -0.30, 0.24), True),
        ((0.72, 0.42, 1.72), (0.78, 0.48, 0.96), (0.72, 0.56, 0.30), False),
        ((-0.70, 0.46, 1.72), (-0.75, 0.54, 0.88), (-0.68, 0.60, 0.22), True),
        ((0.10, 0.62, 1.56), (0.14, 0.70, 0.82), (0.06, 0.76, 0.28), False),
        ((-0.08, -0.58, 1.48), (-0.12, -0.66, 0.74), (-0.04, -0.72, 0.18), False),
    ]
    for i, (p0, pm, p1, bud) in enumerate(root_specs):
        kit.between(f"sk_root{i}a", p0, pm, 0.026, 0.020, 4, "wood", parent=kit.body)
        kit.between(f"sk_root{i}b", pm, p1, 0.020, 0.010, 4, "core", parent=kit.body)
        if bud:
            kit.octa(f"sk_root_bud{i}", 0.042, "EmissiveGlow", parent=kit.body, loc=(p1[0], p1[1], p1[2] - 0.02),
                     shape_scale=(0.8, 0.8, 1.3))

    # Glow: gas-blossom heart cluster under the canopy
    glow_loc = (0.0, 0.02, 1.80)
    kit.glow.location = glow_loc
    G = kit.glow
    kit.sphere("sk_heart", 8, 6, 0.20, "EmissiveGlow", parent=G, loc=(0.0, 0.0, -0.06), scale=(1.0, 1.0, 0.8))
    for i, (x, y, z, r, mat) in enumerate(((0.33, 0.02, -0.10, 0.10, "EmissiveGlow"),
                                           (-0.30, -0.05, -0.12, 0.095, "EmissiveGlow"),
                                           (0.02, 0.32, -0.08, 0.085, "core_bright"),
                                           (0.0, -0.30, -0.10, 0.085, "EmissiveGlow"),
                                           (0.24, -0.24, -0.16, 0.06, "EmissiveGlow"),
                                           (-0.22, 0.26, -0.16, 0.06, "EmissiveGlow"))):
        kit.sphere(f"sk_glowbud{i}", 6, 4, r, mat, parent=G, loc=(x, y, z))
    for i, (x, y) in enumerate(((0.10, 0.0), (-0.11, 0.04))):
        kit.between(f"sk_glowdrip{i}", (x * 0.6, y, -0.20), (x, y, -0.36), 0.014, 0.008, 4, "EmissiveGlow", parent=G)
        kit.octa(f"sk_glowdrop{i}", 0.045, "EmissiveGlow", parent=G, loc=(x, y, -0.4), shape_scale=(0.8, 0.8, 1.3))

    # Spin: orbiting detector fireflies / tiny corvid songbirds
    spin_loc = (0.0, 0.0, 2.20)
    kit.make_spin(location=spin_loc)
    S = kit.spin
    for i in range(5):
        ang = i * 2 * math.pi / 5.0 + 0.4
        rad = 1.24 + 0.07 * (i % 2)
        x = rad * math.cos(ang)
        y = rad * math.sin(ang)
        z = -0.14 + 0.13 * (i % 3)
        kit.octa(f"sk_firefly{i}", 0.05, "EmissiveGlow" if i % 2 == 0 else "EmissiveAccent", parent=S,
                 loc=(x, y, z), shape_scale=(1.0, 1.0, 1.2))
        # tiny wings (two small diamonds) + dark body nub
        for s in (1, -1):
            _prism_xy(kit, f"sk_firefly{i}_wing{s}", _leaf2d(x, y, x + s * 0.10, y - 0.08, 0.026), 0.012,
                         "porcelain_trim", parent=S, loc=(0.0, 0.0, z + 0.04))
        kit.ico(f"sk_firefly{i}_body", 1, 0.032, "metal_dark", parent=S, loc=(x, y - 0.04, z))

    # Weapon: brow song-lure lantern on a curved stalk (Muzzle at lantern tassel tip)
    wl = (0.0, -0.94, 1.80)
    kit.weapon.location = wl
    W = kit.weapon
    kit.between("sk_w_stalk0", _sub((0.0, -0.90, 1.88), wl), _sub((0.0, -1.10, 1.86), wl), 0.030, 0.022, 4,
                "wood_light", parent=W, smooth=True)
    kit.between("sk_w_stalk1", _sub((0.0, -1.10, 1.86), wl), _sub((0.0, -1.24, 1.76), wl), 0.022, 0.014, 4,
                "wood_light", parent=W, smooth=True)
    kit.ico("sk_w_lantern_cap", 1, 0.06, "weave_dark", parent=W, loc=_sub((0.0, -1.25, 1.70), wl), scale=(1.0, 1.0, 0.7))
    kit.sphere("sk_w_lantern", 8, 6, 0.085, "EmissiveGlow", parent=W, loc=_sub((0.0, -1.25, 1.635), wl), scale=(1.0, 1.0, 1.1))
    kit.between("sk_w_tassel", _sub((0.0, -1.25, 1.54), wl), _sub((0.0, -1.25, 1.44), wl), 0.024, 0.006, 4,
                "accent", parent=W)
    kit.muzzle.location = _sub((0.0, -1.25, 1.44), wl)


# ---------------------------------------------------------------------------
# Registry
# ---------------------------------------------------------------------------

BUILDERS = {
    "forager": build_forager,
    "wolfpack": build_wolfpack,
    "spitter": build_spitter,
    "blastcap_beetle": build_blastcap_beetle,
    "rootweaver": build_rootweaver,
    "scythe_mantis": build_scythe_mantis,
    "storm_owl": build_storm_owl,
    "chorister": build_chorister,
    "hornet_cloud": build_hornet_cloud,
    "mammoth": build_mammoth,
    "quillback": build_quillback,
    "tide_serpent": build_tide_serpent,
    "skyherd": build_skyherd,
}


def build(kit, slug: str):
    fn = BUILDERS.get(slug)
    if fn is None:
        raise NotImplementedError(f"No choir builder registered for '{slug}'")
    fn(kit)
