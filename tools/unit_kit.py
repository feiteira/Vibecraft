#!/usr/bin/env python3
"""Shared Blender authoring kit for Vibecraft Blender-authored units.

Runs inside Blender. Race modules (`unit_race_*.py`) use `UnitKit` helpers to
assemble geometry, then `build_unit()` in `unit_models.py` calls `kit.finish()`.
"""
from __future__ import annotations

import math
from pathlib import Path

import bpy
from mathutils import Vector

import blender_common as bc

SOLID_MATERIALS = {
    "BodyPBR", "OwnerPrimary", "OwnerSecondary", "OwnerAccent",
    "EmissiveGlow", "EmissiveAccent",
}

RACE_EMISSIVE = {
    "earthans": ("#ffcf5e", "#ff9440"),
    "choir": ("#6ff0b4", "#ffb45e"),
    "rorgh": ("#ffe29a", "#b698ff"),
    "unwritten": ("#4fe3ff", "#f04e37"),
}


def z_spin(turns: float, steps: int, start_frame: int, end_frame: int):
    keys = []
    for i in range(steps + 1):
        frame = round(start_frame + (end_frame - start_frame) * i / steps)
        keys.append((frame, (0.0, 0.0, turns * 2.0 * math.pi * i / steps)))
    return keys


class UnitKit:
    def __init__(self, unit_id: str, textures_dir: Path | str):
        self.unit_id = unit_id
        self.race = unit_id.split(".")[0]
        self.textures_dir = Path(textures_dir)
        self.required_nodes: list[str] = []
        self.needs_legs = False
        self.needs_wings = False

        mb = bc.ModelBuilder(self.textures_dir)
        mb.load_atlas("default", self.textures_dir / "atlas.json")
        metallic = 0.06 if self.race == "earthans" else (0.04 if self.race == "unwritten" else 0.05)
        mb.add_pbr_material("BodyPBR", "atlas.png", atlas="default", roughness=0.72, metallic=metallic)
        mb.add_solid_material("OwnerPrimary", "#ffffff", roughness=0.65)
        mb.add_solid_material("OwnerSecondary", "#ffffff", roughness=0.65)
        mb.add_solid_material("OwnerAccent", "#ffffff", roughness=0.65)
        glow, accent = RACE_EMISSIVE.get(self.race, ("#ffcf5e", "#ff9440"))
        mb.add_solid_material("EmissiveGlow", glow, roughness=0.35, emission_color=glow, emission_strength=1.0)
        mb.add_solid_material("EmissiveAccent", accent, roughness=0.35, emission_color=accent, emission_strength=1.0)
        self.mb = mb
        self.used_materials: set[str] = set()
        self.body_parts = 0

        self.root = mb.make_empty("Root")
        self.body = mb.make_empty("Body", parent=self.root)
        self.glow = mb.make_empty("Glow", parent=self.body, location=(0.0, 0.0, 1.0))
        self.weapon = mb.make_empty("Weapon", parent=self.body, location=(0.0, 0.0, 1.0))
        self.muzzle = mb.make_empty("Muzzle", parent=self.weapon, location=(0.0, 0.0, 1.2))
        self.leg_l = None
        self.leg_r = None
        self.wing_l = None
        self.wing_r = None
        self.spin = None
        self.spin_inner = None
        self.extra_empty_names: list[str] = []

    # ------------------------------------------------------------------ utils
    def empty(self, name: str, parent=None, location=(0.0, 0.0, 0.0)):
        if parent is None:
            parent = self.body
        obj = self.mb.make_empty(name, parent=parent, location=location)
        self.extra_empty_names.append(name)
        return obj

    def _resolve(self, mat: str, cell: str | None):
        if cell is not None or mat not in SOLID_MATERIALS:
            return "BodyPBR", cell if cell is not None else mat
        return mat, None

    def _record(self, material: str):
        self.used_materials.add(material)

    def _add_mesh(self, name, bm, mat, cell, parent, loc, rot, scale, smooth):
        material, resolved_cell = self._resolve(mat, cell)
        if parent is None:
            parent = self.body
        obj = self.mb.add_mesh(name, bm, material, cell=resolved_cell, parent=parent,
                               location=loc, rotation=rot, scale=scale, smooth=smooth)
        self._record(material)
        if material == "BodyPBR":
            self.body_parts += 1
        return obj

    def make_legs(self, hip_x: float = 0.14, hip_z: float = 0.85, parent=None):
        if self.leg_l is None:
            if parent is None:
                parent = self.root
            self.leg_l = self.mb.make_empty("LegL", parent=parent, location=(hip_x, 0.0, hip_z))
            self.leg_r = self.mb.make_empty("LegR", parent=parent, location=(-hip_x, 0.0, hip_z))
        return self.leg_l, self.leg_r

    def make_wings(self, x: float = 0.12, y: float = 0.0, z: float = 1.2, parent=None):
        if self.wing_l is None:
            if parent is None:
                parent = self.body
            self.wing_l = self.mb.make_empty("WingL", parent=parent, location=(x, y, z))
            self.wing_r = self.mb.make_empty("WingR", parent=parent, location=(-x, y, z))
        return self.wing_l, self.wing_r

    def make_spin(self, location=(0.0, 0.0, 1.4), parent=None, inner: bool = False):
        if self.spin is None:
            if parent is None:
                parent = self.body
            self.spin = self.mb.make_empty("Spin", parent=parent, location=location)
        if inner and self.spin_inner is None:
            if parent is None:
                parent = self.body
            self.spin_inner = self.mb.make_empty("SpinInner", parent=parent, location=location)
        return self.spin

    # --------------------------------------------------------------- geometry
    def box(self, name, size, mat, cell=None, parent=None, loc=(0, 0, 0), rot=(0, 0, 0),
            scale=(1, 1, 1), bevel=0.0, segments=1, smooth=False):
        return self._add_mesh(name, bc.bm_box(size, bevel=bevel, segments=segments), mat, cell,
                              parent, loc, rot, scale, smooth)

    def frustum(self, name, size_bottom, size_top, height, mat, cell=None, parent=None,
                loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), bevel=0.0, segments=1, smooth=False):
        return self._add_mesh(name, bc.bm_frustum_box(size_bottom, size_top, height, bevel=bevel, segments=segments),
                              mat, cell, parent, loc, rot, scale, smooth)

    def cyl(self, name, vertices, radius1, radius2, depth, mat, cell=None, parent=None,
            loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), cap=True, smooth=False):
        return self._add_mesh(name, bc.bm_cylinder(vertices, radius1, radius2, depth, cap=cap, smooth=smooth),
                              mat, cell, parent, loc, rot, scale, smooth)

    def sphere(self, name, u_segments, v_segments, radius, mat, cell=None, parent=None,
               loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), smooth=True):
        return self._add_mesh(name, bc.bm_uv_sphere(u_segments, v_segments, radius), mat, cell,
                              parent, loc, rot, scale, smooth)

    def ico(self, name, subdivisions, radius, mat, cell=None, parent=None,
            loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), smooth=True):
        return self._add_mesh(name, bc.bm_icosphere(subdivisions, radius), mat, cell,
                              parent, loc, rot, scale, smooth)

    def octa(self, name, radius, mat, cell=None, parent=None, loc=(0, 0, 0), rot=(0, 0, 0),
             scale=(1, 1, 1), shape_scale=(1, 1, 1), smooth=False):
        return self._add_mesh(name, bc.bm_octahedron(radius, scale=shape_scale), mat, cell,
                              parent, loc, rot, scale, smooth)

    def torus(self, name, major_radius, minor_radius, major_segments, minor_segments, mat,
              cell=None, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), smooth=True):
        return self._add_mesh(name, bc.bm_torus(major_radius, minor_radius, major_segments, minor_segments),
                              mat, cell, parent, loc, rot, scale, smooth)

    def prism_xz(self, name, points_xz, thickness_y, mat, cell=None, parent=None,
                 loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), smooth=False):
        return self._add_mesh(name, bc.bm_prism_polygon(points_xz, thickness_y), mat, cell,
                              parent, loc, rot, scale, smooth)

    def prism_xy(self, name, points_xy, thickness_z, mat, cell=None, parent=None,
                 loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), smooth=False):
        # Build an XZ prism then remap coords so the polygon lies in the XY plane.
        bm = bc.bm_prism_polygon([(x, -y) for x, y in points_xy], thickness_z)
        for v in bm.verts:
            x, y, z = v.co
            v.co = (x, z, -y)
        bmesh_mod = __import__("bmesh")
        bmesh_mod.ops.recalc_face_normals(bm, faces=bm.faces[:])
        return self._add_mesh(name, bm, mat, cell, parent, loc, rot, scale, smooth)

    def between(self, name, p0, p1, r0, r1, vertices, mat, cell=None, parent=None,
                cap=True, smooth=False):
        v0 = Vector(p0)
        v1 = Vector(p1)
        delta = v1 - v0
        length = delta.length
        if length <= 1e-6:
            return None
        mid = (v0 + v1) * 0.5
        bm = bc.bm_cylinder(vertices, r0, r1, length, cap=cap)
        e = delta.normalized().to_track_quat("Z", "Y").to_euler()
        return self._add_mesh(name, bm, mat, cell, parent, tuple(mid), (e.x, e.y, e.z),
                              (1, 1, 1), smooth)

    def box_between(self, name, p0, p1, width, thickness, mat, cell=None, parent=None):
        v0 = Vector(p0)
        v1 = Vector(p1)
        delta = v1 - v0
        length = delta.length
        if length <= 1e-6:
            return None
        mid = (v0 + v1) * 0.5
        bm = bc.bm_box((width, thickness, length))
        e = delta.normalized().to_track_quat("Z", "Y").to_euler()
        return self._add_mesh(name, bm, mat, cell, parent, tuple(mid), (e.x, e.y, e.z),
                              (1, 1, 1), False)

    def team_trim(self, parent=None, loc=(0.0, 0.0, 1.0), width=0.36, height=0.08, depth=0.28):
        """Adds a clear OwnerPrimary sash, OwnerSecondary trim and OwnerAccent emblem."""
        if parent is None:
            parent = self.body
        x, y, z = loc
        self.box("TeamSash", (width, depth, height), "OwnerPrimary",
                 parent=parent, loc=(x, y, z))
        self.box("TeamTrim", (width * 0.72, depth * 1.04, height * 0.42), "OwnerSecondary",
                 parent=parent, loc=(x, y - 0.005, z + height * 0.62))
        self.octa("TeamEmblem", 0.065, "OwnerAccent", parent=parent,
                  loc=(x, y - depth * 0.55, z + height * 0.72), shape_scale=(1.0, 0.35, 1.0))

    # ------------------------------------------------------------------ finish
    def finish(self, height_hint: float | None = None):
        required = set(self.required_nodes)
        if "LegL" in required or "LegR" in required:
            if self.leg_l is None:
                self.make_legs()
            required.discard("LegL")
            required.discard("LegR")
        if "WingL" in required or "WingR" in required:
            if self.wing_l is None:
                self.make_wings()
            required.discard("WingL")
            required.discard("WingR")
        missing_required = required - set(self.mb.nodes.keys())
        if missing_required:
            raise RuntimeError(f"{self.unit_id}: missing required nodes {sorted(missing_required)}")

        # Guarantee every required material is referenced by at least one primitive.
        if "BodyPBR" not in self.used_materials:
            self.team_trim(loc=(0.0, 0.0, 0.9))
        if not {"OwnerPrimary", "OwnerSecondary", "OwnerAccent"}.issubset(self.used_materials):
            z = 1.0
            if self.glow is not None:
                z = max(0.4, self.glow.location.z * 0.7)
            if "OwnerPrimary" not in self.used_materials:
                self.box("AutoPrimaryTrim", (0.30, 0.26, 0.07), "OwnerPrimary",
                         parent=self.body, loc=(0.0, 0.0, z))
            if "OwnerSecondary" not in self.used_materials:
                self.box("AutoSecondaryTrim", (0.24, 0.28, 0.035), "OwnerSecondary",
                         parent=self.body, loc=(0.0, 0.0, z + 0.065))
            if "OwnerAccent" not in self.used_materials:
                self.octa("AutoAccentMark", 0.06, "OwnerAccent", parent=self.body,
                          loc=(0.0, -0.16, z + 0.03), shape_scale=(1.0, 0.35, 1.0))

        # Make sure Weapon/Muzzle/Glow/Root exist and are named as required.
        nodes = self.mb.nodes
        for node_name in ("Root", "Body", "LegL", "LegR", "WingL", "WingR", "Muzzle", "Glow"):
            if node_name in required and node_name not in nodes:
                raise RuntimeError(f"{self.unit_id}: required node {node_name} missing at finish")

        body_loc = tuple(self.body.location)
        weapon_loc = tuple(self.weapon.location)
        glow_loc = tuple(self.glow.location)
        wings = self.wing_l is not None and self.wing_r is not None
        legs = self.leg_l is not None and self.leg_r is not None
        weapon_drop = (weapon_loc[0] - 0.08, weapon_loc[1] - 0.24, max(0.05, weapon_loc[2] - 0.55))

        idle = {"Body": {
            "location": [(1, body_loc), (24, (body_loc[0], body_loc[1], body_loc[2] + 0.022)), (48, body_loc)],
            "rotation_euler": [(1, (0, 0, 0)), (24, (0.018, 0, 0.012)), (48, (0, 0, 0))],
        }, "Glow": {"scale": [(1, (1, 1, 1)), (24, (1.12, 1.12, 1.12)), (48, (1, 1, 1))]},
            "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (24, (0.035, 0, 0.02)), (48, (0, 0, 0))]}}
        if wings:
            idle["WingL"] = {"rotation_euler": [(1, (0, 0, 0)), (24, (0, -0.10, 0)), (48, (0, 0, 0))]}
            idle["WingR"] = {"rotation_euler": [(1, (0, 0, 0)), (24, (0, 0.10, 0)), (48, (0, 0, 0))]}
        if self.spin is not None:
            idle["Spin"] = {"rotation_euler": z_spin(1.0, 8, 1, 48)}

        move = {
            "Body": {
                "location": [(1, body_loc), (8, (body_loc[0], body_loc[1], body_loc[2] + 0.045)),
                             (15, body_loc), (22, (body_loc[0], body_loc[1], body_loc[2] + 0.045)), (28, body_loc)],
                "rotation_euler": [(1, (0, 0, 0)), (8, (0.045, 0, 0.03)), (15, (0, 0, 0)),
                                   (22, (0.045, 0, -0.03)), (28, (0, 0, 0))],
            },
            "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (8, (0.06, 0, 0.05)), (15, (0, 0, 0)),
                                          (22, (0.06, 0, -0.05)), (28, (0, 0, 0))]},
        }
        if legs:
            move["LegL"] = {"rotation_euler": [(1, (0, 0, 0)), (8, (0.55, 0, 0)), (15, (0, 0, 0)),
                                                (22, (-0.55, 0, 0)), (28, (0, 0, 0))]}
            move["LegR"] = {"rotation_euler": [(1, (0, 0, 0)), (8, (-0.55, 0, 0)), (15, (0, 0, 0)),
                                                (22, (0.55, 0, 0)), (28, (0, 0, 0))]}
        if wings:
            move["WingL"] = {"rotation_euler": [(1, (0, 0, 0)), (7, (0, -0.48, 0)), (14, (0, 0.38, 0)),
                                                (21, (0, -0.38, 0)), (28, (0, 0, 0))]}
            move["WingR"] = {"rotation_euler": [(1, (0, 0, 0)), (7, (0, 0.48, 0)), (14, (0, -0.38, 0)),
                                                (21, (0, 0.38, 0)), (28, (0, 0, 0))]}
        if self.spin is not None:
            move["Spin"] = {"rotation_euler": z_spin(1.0, 4, 1, 28)}

        attack = {
            "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.5, 0, 0.2)), (10, (0.75, 0, -0.35)),
                                          (14, (0.26, 0, -0.14)), (18, (0, 0, 0))]},
            "Body": {"rotation_euler": [(1, (0, 0, 0)), (5, (-0.12, 0, 0)), (10, (0.20, 0, 0)), (18, (0, 0, 0))],
                     "location": [(1, body_loc), (10, (body_loc[0], body_loc[1] - 0.05, body_loc[2])), (18, body_loc)]},
            "Glow": {"scale": [(1, (1, 1, 1)), (5, (1.35, 1.35, 1.35)), (10, (1.65, 1.65, 1.65)), (18, (1, 1, 1))]},
        }
        if legs:
            attack["LegL"] = {"rotation_euler": [(1, (0, 0, 0)), (9, (0.22, 0, 0)), (18, (0, 0, 0))]}
            attack["LegR"] = {"rotation_euler": [(1, (0, 0, 0)), (9, (-0.22, 0, 0)), (18, (0, 0, 0))]}
        if wings:
            attack["WingL"] = {"rotation_euler": [(1, (0, 0, 0)), (9, (0, -0.25, 0)), (18, (0, 0, 0))]}
            attack["WingR"] = {"rotation_euler": [(1, (0, 0, 0)), (9, (0, 0.25, 0)), (18, (0, 0, 0))]}

        cast = {
            "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (12, (-0.35, 0, 0)), (24, (-0.35, 0, 0)), (36, (0, 0, 0))],
                       "location": [(1, weapon_loc), (12, (weapon_loc[0], weapon_loc[1], weapon_loc[2] + 0.06)),
                                    (24, (weapon_loc[0], weapon_loc[1], weapon_loc[2] + 0.06)), (36, weapon_loc)]},
            "Body": {"location": [(1, body_loc), (12, (body_loc[0], body_loc[1], body_loc[2] + 0.07)),
                                  (24, (body_loc[0], body_loc[1], body_loc[2] + 0.07)), (36, body_loc)]},
            "Glow": {"scale": [(1, (1, 1, 1)), (12, (1.45, 1.45, 1.45)), (24, (1.35, 1.35, 1.35)), (36, (1, 1, 1))]},
        }
        if self.spin is not None:
            cast["Spin"] = {"rotation_euler": z_spin(2.0, 8, 1, 36)}
        if self.spin_inner is not None:
            cast["SpinInner"] = {"rotation_euler": [(f, (0, 0, -2.0 * math.pi * 2 * i / 8))
                                                    for i, (f, _) in enumerate(z_spin(2.0, 8, 1, 36))]}
        if wings:
            cast["WingL"] = {"rotation_euler": [(1, (0, 0, 0)), (18, (0, -0.32, 0)), (36, (0, 0, 0))]}
            cast["WingR"] = {"rotation_euler": [(1, (0, 0, 0)), (18, (0, 0.32, 0)), (36, (0, 0, 0))]}

        death = {
            "Body": {
                "rotation_euler": [(1, (0, 0, 0)), (12, (-0.32, 0, 0.08)), (30, (-1.02, 0, 0.16))],
                "location": [(1, body_loc), (12, (body_loc[0], body_loc[1] + 0.02, body_loc[2] - 0.10)),
                             (30, (body_loc[0], body_loc[1] + 0.12, body_loc[2] - 0.46))],
            },
            "Weapon": {"rotation_euler": [(1, (0, 0, 0)), (15, (0.5, 0, 0.25)), (30, (1.25, 0, 0.5))],
                       "location": [(1, weapon_loc), (30, weapon_drop)]},
            "Glow": {"scale": [(1, (1, 1, 1)), (30, (0.18, 0.18, 0.18))]},
        }
        if legs:
            death["LegL"] = {"rotation_euler": [(1, (0, 0, 0)), (15, (0.55, 0, 0)), (30, (0.95, 0, 0))]}
            death["LegR"] = {"rotation_euler": [(1, (0, 0, 0)), (15, (-0.30, 0, 0)), (30, (-0.55, 0, 0))]}
        if wings:
            death["WingL"] = {"rotation_euler": [(1, (0, 0, 0)), (30, (0, 0.55, 0))]}
            death["WingR"] = {"rotation_euler": [(1, (0, 0, 0)), (30, (0, -0.55, 0))]}

        self.mb.add_clip("idle", idle)
        self.mb.add_clip("move", move)
        self.mb.add_clip("attack", attack)
        self.mb.add_clip("cast", cast)
        self.mb.add_clip("death", death)
        self.mb.apply_animations()

        # Estimate preview framing from final rest geometry.
        bpy.context.scene.frame_set(0)
        bpy.context.view_layer.update()
        min_v = Vector((math.inf, math.inf, math.inf))
        max_v = Vector((-math.inf, -math.inf, -math.inf))
        found = False
        for obj in self.mb.objects:
            if obj.type != "MESH":
                continue
            mw = obj.matrix_world
            for v in obj.data.vertices:
                p = mw @ v.co
                found = True
                min_v.x = min(min_v.x, p.x); min_v.y = min(min_v.y, p.y); min_v.z = min(min_v.z, p.z)
                max_v.x = max(max_v.x, p.x); max_v.y = max(max_v.y, p.y); max_v.z = max(max_v.z, p.z)
        if not found:
            min_v = Vector((-0.5, -0.5, 0.0)); max_v = Vector((0.5, 0.5, height_hint or 2.0))
        size = max_v - min_v
        center = (min_v + max_v) * 0.5
        ortho = max(size.x, size.y, size.z, 0.6) * 1.28
        return {
            "builder": self.mb,
            "preview_target": (center.x, center.y, center.z),
            "preview_ortho_scale": ortho,
            "preview_ground_z": min_v.z - 0.015,
            "preview_resolution": 384,
            "preview_samples": 12,
        }
