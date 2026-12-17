#!/usr/bin/env python3
"""Builds the Blender-authored earthans.chancery model (building, <=3000 tris)."""
from __future__ import annotations

import math
import sys
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[5] / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import blender_common as bc  # noqa: E402

OCT_ROT = (0.0, 0.0, math.radians(22.5))


def radial(angle_deg: float, radius: float, z: float = 0.0):
    ang = math.radians(angle_deg)
    return (radius * math.cos(ang), radius * math.sin(ang), z)


def build():
    textures = Path(__file__).resolve().parent / "textures"
    mb = bc.ModelBuilder(textures)
    mb.load_atlas("default", textures / "atlas.json")
    mb.add_pbr_material("BuildingPBR", "atlas.png", atlas="default", roughness=0.72)
    mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.65)
    mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.65)
    mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.65)
    mb.add_solid_material("LanternGlow", "#ffd48a", roughness=0.35, emission_color="#ffb347", emission_strength=1.0)
    mb.add_solid_material("SealGlow", "#ffe59c", roughness=0.3, emission_color="#ffe08a", emission_strength=1.0)

    root = mb.make_empty("Root")

    # ---------------- Stepped octagonal foundation (skirt to -0.14) ----------------
    mb.add_cylinder("FoundationBase", 8, 1.60, 1.56, 0.28, "BuildingPBR", cell="stone_dark",
                    parent=root, location=(0, 0, 0.0), rotation=OCT_ROT)
    mb.add_cylinder("FoundationMid", 8, 1.42, 1.38, 0.18, "BuildingPBR", cell="foundation",
                    parent=root, location=(0, 0, 0.23), rotation=OCT_ROT)
    mb.add_cylinder("FoundationTop", 8, 1.26, 1.22, 0.12, "BuildingPBR", cell="stone",
                    parent=root, location=(0, 0, 0.38), rotation=OCT_ROT)
    mb.add_cylinder("FoundationGoldBand", 8, 1.465, 1.465, 0.038, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 0.165), rotation=OCT_ROT)
    mb.add_cylinder("FoundationJadeBand", 8, 1.435, 1.435, 0.036, "BuildingPBR", cell="jade_inlay",
                    parent=root, location=(0, 0, 0.335), rotation=OCT_ROT)
    # Front steps (-Y)
    mb.add_box("StepUpper", (0.95, 0.26, 0.16), "BuildingPBR", cell="stone",
               parent=root, location=(0, -1.38, 0.32))
    mb.add_box("StepMid", (1.06, 0.26, 0.16), "BuildingPBR", cell="foundation",
               parent=root, location=(0, -1.62, 0.18))
    mb.add_box("StepLow", (1.17, 0.26, 0.16), "BuildingPBR", cell="stone_dark",
               parent=root, location=(0, -1.86, 0.04))
    mb.add_box("StepJadeTrim", (0.90, 0.06, 0.035), "BuildingPBR", cell="jade_inlay",
               parent=root, location=(0, -1.24, 0.41))

    # ---------------- Lower octagonal court hall ----------------
    mb.add_cylinder("LowerHall", 8, 1.05, 1.02, 0.82, "BuildingPBR", cell="plaster",
                    parent=root, location=(0, 0, 0.85), rotation=OCT_ROT)
    mb.add_cylinder("LowerBaseBand", 8, 1.065, 1.065, 0.06, "BuildingPBR", cell="pillar_red",
                    parent=root, location=(0, 0, 0.48), rotation=OCT_ROT)
    mb.add_cylinder("LowerTopBeam", 8, 1.085, 1.085, 0.09, "BuildingPBR", cell="pillar_red",
                    parent=root, location=(0, 0, 1.225), rotation=OCT_ROT)
    mb.add_cylinder("LowerTopGold", 8, 1.10, 1.10, 0.04, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 1.275), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        pos = radial(ang, 0.995, 0.85)
        mb.add_cylinder(f"LowerPillar{k}", 6, 0.08, 0.075, 0.80, "BuildingPBR", cell="pillar_red",
                        parent=root, location=pos)
        mb.add_cylinder(f"LowerPillarCap{k}", 6, 0.105, 0.095, 0.07, "BuildingPBR", cell="gold",
                        parent=root, location=(pos[0], pos[1], 1.245))

    # Doorway, frame and seal on the front face (-Y)
    mb.add_box("DoorPanel", (0.56, 0.10, 0.66), "BuildingPBR", cell="wood_door",
               parent=root, location=(0, -0.995, 0.77))
    mb.add_box("DoorPostL", (0.075, 0.13, 0.74), "BuildingPBR", cell="gold",
               parent=root, location=(0.33, -1.005, 0.80))
    mb.add_box("DoorPostR", (0.075, 0.13, 0.74), "BuildingPBR", cell="gold",
               parent=root, location=(-0.33, -1.005, 0.80))
    mb.add_box("DoorLintel", (0.77, 0.14, 0.11), "BuildingPBR", cell="gold",
               parent=root, location=(0, -1.005, 1.155))
    mb.add_box("DoorThreshold", (0.78, 0.17, 0.06), "BuildingPBR", cell="gold",
               parent=root, location=(0, -1.02, 0.47))
    mb.add_octa("DoorSeal", 0.11, "OwnerAccent", parent=root, location=(0, -1.06, 0.80),
                scale=(1.0, 0.24, 1.0))
    # Glowing court windows on front diagonal faces
    for idx, ang in enumerate((-45.0, -135.0, 45.0, 135.0)):
        pos = radial(ang, 1.045, 0.92)
        mb.add_box(f"LowerWindow{idx}", (0.25, 0.06, 0.34), "LanternGlow",
                   parent=root, location=pos, rotation=(0, 0, math.radians(ang + 90.0)))
        mb.add_box(f"LowerWindowLintel{idx}", (0.30, 0.08, 0.045), "BuildingPBR", cell="gold",
                   parent=root, location=(pos[0], pos[1], 1.10),
                   rotation=(0, 0, math.radians(ang + 90.0)))

    # ---------------- Lower flared vermilion roof ----------------
    mb.add_cylinder("LowerRoof", 8, 1.58, 0.74, 0.38, "BuildingPBR", cell="vermilion_roof",
                    parent=root, location=(0, 0, 1.42), rotation=OCT_ROT)
    mb.add_cylinder("LowerEavePrimary", 8, 1.60, 1.57, 0.09, "OwnerPrimary",
                    parent=root, location=(0, 0, 1.225), rotation=OCT_ROT)
    mb.add_cylinder("LowerEaveSecondary", 8, 1.615, 1.615, 0.036, "OwnerSecondary",
                    parent=root, location=(0, 0, 1.285), rotation=OCT_ROT)
    mb.add_cylinder("LowerEaveUnderside", 8, 1.50, 1.50, 0.05, "BuildingPBR", cell="roof_eave",
                    parent=root, location=(0, 0, 1.19), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        pos = radial(ang, 1.565, 1.24)
        mb.add_octa(f"LowerRoofTip{k}", 0.062, "BuildingPBR", cell="gold", parent=root,
                    location=pos, scale_xyz=(0.9, 0.9, 1.45))

    # ---------------- Second tier drum ----------------
    mb.add_cylinder("SecondDrum", 8, 0.74, 0.70, 0.44, "BuildingPBR", cell="plaster",
                    parent=root, location=(0, 0, 1.80), rotation=OCT_ROT)
    mb.add_cylinder("SecondBaseBand", 8, 0.76, 0.76, 0.055, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 1.61), rotation=OCT_ROT)
    mb.add_cylinder("SecondTopBeam", 8, 0.735, 0.735, 0.07, "BuildingPBR", cell="pillar_red",
                    parent=root, location=(0, 0, 1.99), rotation=OCT_ROT)
    mb.add_cylinder("SecondTopGold", 8, 0.75, 0.75, 0.032, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 2.03), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        size = 0.05
        pos = radial(ang, 0.705, 1.80)
        mb.add_cylinder(f"SecondPillar{k}", 6, size, size, 0.40, "BuildingPBR", cell="pillar_red",
                        parent=root, location=pos)
    for idx, ang in enumerate((-45.0, -135.0, 45.0, 135.0)):
        pos = radial(ang, 0.745, 1.82)
        mb.add_box(f"SecondWindow{idx}", (0.20, 0.055, 0.26), "LanternGlow",
                   parent=root, location=pos, rotation=(0, 0, math.radians(ang + 90.0)))
    mb.add_octa("SecondSeal", 0.075, "OwnerAccent", parent=root, location=(0, -0.77, 1.82),
                scale=(1.0, 0.24, 1.0))

    # ---------------- Upper flared vermilion roof ----------------
    mb.add_cylinder("UpperRoof", 8, 1.18, 0.12, 0.46, "BuildingPBR", cell="vermilion_roof",
                    parent=root, location=(0, 0, 2.25), rotation=OCT_ROT)
    mb.add_cylinder("UpperEavePrimary", 8, 1.20, 1.17, 0.075, "OwnerPrimary",
                    parent=root, location=(0, 0, 2.035), rotation=OCT_ROT)
    mb.add_cylinder("UpperEaveSecondary", 8, 1.215, 1.215, 0.032, "OwnerSecondary",
                    parent=root, location=(0, 0, 2.085), rotation=OCT_ROT)
    mb.add_cylinder("UpperEaveUnderside", 8, 1.10, 1.10, 0.04, "BuildingPBR", cell="roof_eave",
                    parent=root, location=(0, 0, 2.005), rotation=OCT_ROT)
    for k in range(8):
        ang = 22.5 + k * 45.0
        pos = radial(ang, 1.165, 2.045)
        mb.add_octa(f"UpperRoofTip{k}", 0.052, "BuildingPBR", cell="gold", parent=root,
                    location=pos, scale_xyz=(0.9, 0.9, 1.45))
    mb.add_cylinder("RoofPeakCollar", 6, 0.085, 0.07, 0.06, "BuildingPBR", cell="gold",
                    parent=root, location=(0, 0, 2.495))

    # ---------------- Four corner stone lantern braziers ----------------
    for idx, ang in enumerate((45.0, 135.0, 225.0, 315.0)):
        bx, by, _ = radial(ang, 1.33, 0.0)
        mb.add_cylinder(f"BrazierPost{idx}", 6, 0.06, 0.052, 0.32, "BuildingPBR", cell="stone_dark",
                        parent=root, location=(bx, by, 0.48))
        mb.add_box(f"BrazierBase{idx}", (0.21, 0.21, 0.065), "BuildingPBR", cell="stone_dark",
                   parent=root, location=(bx, by, 0.655))
        mb.add_box(f"BrazierGlow{idx}", (0.145, 0.145, 0.17), "LanternGlow",
                   parent=root, location=(bx, by, 0.77))
        mb.add_box(f"BrazierCap{idx}", (0.25, 0.25, 0.05), "BuildingPBR", cell="stone_dark",
                   parent=root, location=(bx, by, 0.875))
        mb.add_cylinder(f"BrazierRoof{idx}", 4, 0.17, 0.025, 0.12, "BuildingPBR", cell="roof_eave",
                        parent=root, location=(bx, by, 0.955), rotation=(0, 0, math.radians(45.0)))
        mb.add_octa(f"BrazierFinial{idx}", 0.036, "BuildingPBR", cell="gold", parent=root,
                    location=(bx, by, 1.04), scale_xyz=(0.85, 0.85, 1.35))

    # ---------------- Edict Mast, Great Edict Banner, Spin & Glow ----------------
    mast_x, mast_y = 0.0, 0.0
    mb.add_cylinder("MastPole", 6, 0.034, 0.028, 0.70, "BuildingPBR", cell="gold",
                    parent=root, location=(mast_x, mast_y, 2.70))
    mb.add_cylinder("MastBaseCollar", 6, 0.08, 0.06, 0.07, "BuildingPBR", cell="gold",
                    parent=root, location=(mast_x, mast_y, 2.42))
    # Horizontal yard carrying the streaming Great Edict Banner to +X
    mb.add_cylinder("MastCrossbar", 6, 0.02, 0.02, 1.02, "BuildingPBR", cell="gold",
                    parent=root, location=(0.51, mast_y, 2.94), rotation=(0, math.pi / 2, 0))
    mb.add_octa("CrossbarTipL", 0.038, "BuildingPBR", cell="gold", parent=root,
                location=(-0.015, mast_y, 2.94), scale_xyz=(0.85, 0.85, 1.3))
    mb.add_octa("CrossbarTipR", 0.052, "BuildingPBR", cell="gold", parent=root,
                location=(1.02, mast_y, 2.94), scale_xyz=(0.85, 0.85, 1.3))

    banner = mb.make_empty("Banner", parent=root, location=(mast_x, mast_y, 2.94))
    banner_points = [
        (0.04, -0.02), (0.36, -0.08), (0.70, -0.04), (1.02, -0.11),
        (1.00, -0.34), (0.90, -0.27), (0.80, -0.38), (0.67, -0.28),
        (0.54, -0.38), (0.40, -0.28), (0.25, -0.36), (0.14, -0.29),
        (0.04, -0.32),
    ]
    mb.add_prism("EdictBannerCloth", banner_points, 0.026, "OwnerPrimary", parent=banner,
                 location=(0, -0.07, 0))
    mb.add_box("EdictBannerTrimTop", (0.94, 0.032, 0.048), "BuildingPBR", cell="banner_gold",
               parent=banner, location=(0.53, -0.088, -0.07), rotation=(0, 0.095, 0))
    mb.add_box("EdictBannerTrimBottom", (0.95, 0.032, 0.042), "BuildingPBR", cell="banner_gold",
               parent=banner, location=(0.53, -0.088, -0.345))
    mb.add_octa("EdictSealBacking", 0.13, "BuildingPBR", cell="banner_gold", parent=banner,
                location=(0.49, -0.095, -0.20), scale=(1.0, 0.24, 1.0))
    mb.add_octa("EdictSeal", 0.098, "OwnerAccent", parent=banner,
                location=(0.49, -0.108, -0.20), scale=(1.0, 0.22, 1.0))

    # Concentric rotating wind-vane rings above the upper roof
    spin = mb.make_empty("Spin", parent=root, location=(mast_x, mast_y, 2.55))
    mb.add_torus("SpinRing", 0.36, 0.022, 12, 4, "BuildingPBR", cell="gold", parent=spin)
    for idx, ang in enumerate((0.0, 90.0, 180.0, 270.0)):
        px, py, _ = radial(ang, 0.36, 0.0)
        mat = "OwnerAccent" if idx % 2 == 0 else "LanternGlow"
        mb.add_octa(f"SpinOrb{idx}", 0.052, mat, parent=spin, location=(px, py, 0.0),
                    scale_xyz=(0.85, 0.85, 1.35))
    spin_inner = mb.make_empty("SpinInner", parent=root, location=(mast_x, mast_y, 2.62))
    mb.add_torus("SpinInnerRing", 0.17, 0.016, 8, 4, "BuildingPBR", cell="gold", parent=spin_inner)
    for idx, ang in enumerate((30.0, 150.0, 270.0)):
        px, py, _ = radial(ang, 0.17, 0.0)
        mb.add_octa(f"SpinInnerShard{idx}", 0.045, "OwnerAccent", parent=spin_inner,
                    location=(px, py, 0.0), scale_xyz=(0.85, 0.85, 1.35))

    glow = mb.make_empty("Glow", parent=root, location=(mast_x, mast_y, 3.06))
    mb.add_octa("SealOrb", 0.08, "SealGlow", parent=glow, location=(0, 0, 0),
                scale_xyz=(1.0, 1.0, 1.2))
    mb.add_cylinder("SealCollar", 6, 0.065, 0.05, 0.045, "BuildingPBR", cell="gold",
                    parent=glow, location=(0, 0, -0.095))

    # ---------------- Animation clips (all start/end at rest) ----------------
    def z_spin(steps, start_frame, end_frame):
        keys = []
        for i in range(steps + 1):
            frame = round(start_frame + (end_frame - start_frame) * i / steps)
            keys.append((frame, (0.0, 0.0, 2.0 * math.pi * i / steps)))
        return keys

    mb.add_clip("idle", {
        "Spin": {"rotation_euler": z_spin(4, 1, 48)},
        "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.16, 1.16, 1.16)), (48, (1, 1, 1))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (24, (0.04, 0, 0.02)), (48, (0, 0, 0))]},
    })
    mb.add_clip("move", {
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (12, (0.14, 0, 0.05)), (24, (-0.11, 0, -0.04)),
                                       (36, (0, 0, 0))]},
        "Spin": {"rotation_euler": z_spin(4, 1, 36)},
    })
    mb.add_clip("attack", {
        "Spin": {"rotation_euler": z_spin(4, 1, 24)},
        "SpinInner": {"rotation_euler": [(1, (0, 0, 0)), (7, (0, 0, -1.2)), (13, (0, 0, -2.4)),
                                          (19, (0, 0, -3.6)), (24, (0, 0, -2.0 * math.pi))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (6, (1.45, 1.45, 1.45)), (12, (1.22, 1.22, 1.22)),
                           (24, (1, 1, 1))]},
        "EdictSeal": {"scale": [(1, (1, 0.24, 1)), (6, (1.28, 0.31, 1.28)), (24, (1, 0.24, 1))]},
    })
    mb.add_clip("cast", {
        "Spin": {"rotation_euler": z_spin(8, 1, 36)},
        "SpinInner": {"rotation_euler": [(f, (0, 0, -2.0 * math.pi * 2 * i / 8))
                                          for i, (f, _) in enumerate(z_spin(8, 1, 36))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (18, (1.5, 1.5, 1.5)), (36, (1, 1, 1))]},
        "Root": {"location": [(1, (0, 0, 0)), (18, (0, 0, 0.06)), (36, (0, 0, 0))]},
        "Banner": {"rotation_euler": [(1, (0, 0.0, 0)), (18, (-0.12, 0, 0.05)), (36, (0, 0, 0))]},
    })
    mb.add_clip("death", {
        "Root": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.05, 0, 0.03)), (30, (0.10, 0, 0.06))],
                 "location": [(1, (0, 0, 0)), (30, (0, 0, -0.06))]},
        "Glow": {"scale": [(1, (1, 1, 1)), (30, (0.25, 0.25, 0.25))]},
        "Spin": {"rotation_euler": [(1, (0, 0, 0)), (30, (0, 0, 0.25))]},
        "Banner": {"rotation_euler": [(1, (0, 0, 0)), (30, (0.35, 0, 0.10))]},
    })
    mb.apply_animations()
    return {
        "builder": mb,
        "preview_target": (0.0, 0.0, 1.55),
        "preview_ortho_scale": 3.95,
        "preview_ground_z": -0.15,
        "preview_resolution": 512,
        "preview_samples": 24,
    }


builder = None
if __name__ == "__main__":
    result = build()
    builder = result["builder"]
