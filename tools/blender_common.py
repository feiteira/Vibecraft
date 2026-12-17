#!/usr/bin/env python3
"""Shared Blender 4.0 helper library for Vibecraft procedural 3D model builders.

Runs inside Blender's bundled Python (bpy, bmesh, mathutils, numpy, PIL).
"""
from __future__ import annotations

import math
import shutil
import tempfile
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector
from PIL import Image

# ---------------------------------------------------------------------------
# Scene / materials
# ---------------------------------------------------------------------------


def reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 24
    scene.frame_start = 0
    scene.frame_end = 48
    scene.frame_set(0)
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False


def srgb_to_linear(color) -> tuple[float, float, float]:
    if isinstance(color, str):
        value = color.strip().lstrip("#")
        if len(value) == 3:
            value = "".join(ch * 2 for ch in value)
        vals = [int(value[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    else:
        vals = [float(v) for v in color]
        if any(v > 1.0 for v in vals):
            vals = [v / 255.0 for v in vals]
    out = []
    for c in vals[:3]:
        c = max(0.0, min(1.0, c))
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)


def solid_material(name: str, color="#ffffff", roughness: float = 0.65, metallic: float = 0.0,
                   emission_color=None, emission_strength: float = 1.0,
                   backface_culling: bool = False, alpha: float = 1.0):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.use_backface_culling = backface_culling
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    linear = srgb_to_linear(color)
    bsdf.inputs["Base Color"].default_value = (*linear, alpha)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Alpha"].default_value = alpha
    if emission_color is not None:
        em = srgb_to_linear(emission_color)
        bsdf.inputs["Emission Color"].default_value = (*em, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    else:
        bsdf.inputs["Emission Color"].default_value = (0.0, 0.0, 0.0, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 0.0
    mat.diffuse_color = (*linear, alpha)
    return mat


def pbr_texture_material(name: str, image_path: Path | str, roughness: float = 0.7,
                         metallic: float = 0.0, backface_culling: bool = False):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.use_backface_culling = backface_culling
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Emission Strength"].default_value = 0.0
    tex = nodes.new("ShaderNodeTexImage")
    tex.name = "BaseColorTex"
    tex.label = Path(image_path).name
    image = bpy.data.images.load(str(Path(image_path).resolve()), check_existing=True)
    image.colorspace_settings.name = "sRGB"
    tex.image = image
    tex.interpolation = "Linear"
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


# ---------------------------------------------------------------------------
# Bmesh primitives (all centered at local origin unless noted)
# ---------------------------------------------------------------------------


def _recalc(bm: bmesh.types.BMesh) -> bmesh.types.BMesh:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def _bevel(bm: bmesh.types.BMesh, bevel: float, segments: int = 1) -> None:
    if bevel <= 0.0 or not bm.edges:
        return
    bmesh.ops.bevel(
        bm,
        geom=list(bm.edges),
        offset=bevel,
        offset_type="OFFSET",
        segments=max(1, segments),
        profile=0.5,
        affect="EDGES",
        clamp_overlap=True,
    )


def bm_box(size, bevel: float = 0.0, segments: int = 1) -> bmesh.types.BMesh:
    sx, sy, sz = size if isinstance(size, (tuple, list)) else (size, size, size)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz
    if bevel > 0:
        _bevel(bm, bevel, segments)
    return _recalc(bm)


def bm_frustum_box(size_bottom, size_top, height: float, bevel: float = 0.0, segments: int = 1) -> bmesh.types.BMesh:
    bx, by = size_bottom
    tx, ty = size_top
    hz = height * 0.5
    bm = bmesh.new()
    verts = [
        bm.verts.new((-bx * 0.5, -by * 0.5, -hz)),
        bm.verts.new((bx * 0.5, -by * 0.5, -hz)),
        bm.verts.new((bx * 0.5, by * 0.5, -hz)),
        bm.verts.new((-bx * 0.5, by * 0.5, -hz)),
        bm.verts.new((-tx * 0.5, -ty * 0.5, hz)),
        bm.verts.new((tx * 0.5, -ty * 0.5, hz)),
        bm.verts.new((tx * 0.5, ty * 0.5, hz)),
        bm.verts.new((-tx * 0.5, ty * 0.5, hz)),
    ]
    bm.faces.new((verts[0], verts[3], verts[2], verts[1]))
    bm.faces.new((verts[4], verts[5], verts[6], verts[7]))
    bm.faces.new((verts[0], verts[1], verts[5], verts[4]))
    bm.faces.new((verts[1], verts[2], verts[6], verts[5]))
    bm.faces.new((verts[2], verts[3], verts[7], verts[6]))
    bm.faces.new((verts[3], verts[0], verts[4], verts[7]))
    if bevel > 0:
        _bevel(bm, bevel, segments)
    return _recalc(bm)


def bm_cylinder(vertices: int, radius1: float, radius2: float, depth: float,
                cap: bool = True, smooth: bool = False) -> bmesh.types.BMesh:
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=cap,
        cap_tris=False,
        segments=max(3, vertices),
        radius1=radius1,
        radius2=radius2,
        depth=depth,
    )
    return _recalc(bm)


def bm_uv_sphere(u_segments: int, v_segments: int, radius: float) -> bmesh.types.BMesh:
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(
        bm,
        u_segments=max(3, u_segments),
        v_segments=max(2, v_segments),
        radius=radius,
    )
    return _recalc(bm)


def bm_icosphere(subdivisions: int, radius: float) -> bmesh.types.BMesh:
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=max(1, subdivisions), radius=radius)
    return _recalc(bm)


def bm_octahedron(radius: float, scale=(1.0, 1.0, 1.0)) -> bmesh.types.BMesh:
    sx, sy, sz = scale
    r = radius
    bm = bmesh.new()
    verts = [
        bm.verts.new((r * sx, 0, 0)),
        bm.verts.new((-r * sx, 0, 0)),
        bm.verts.new((0, r * sy, 0)),
        bm.verts.new((0, -r * sy, 0)),
        bm.verts.new((0, 0, r * sz)),
        bm.verts.new((0, 0, -r * sz)),
    ]
    for face in [
        (0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4),
        (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5),
    ]:
        bm.faces.new([verts[i] for i in face])
    return _recalc(bm)


def bm_torus(major_radius: float, minor_radius: float, major_segments: int = 16, minor_segments: int = 6) -> bmesh.types.BMesh:
    bm = bmesh.new()
    grid = []
    for i in range(major_segments):
        theta = 2.0 * math.pi * i / major_segments
        ring = []
        for j in range(minor_segments):
            phi = 2.0 * math.pi * j / minor_segments
            r = major_radius + minor_radius * math.cos(phi)
            x = r * math.cos(theta)
            y = r * math.sin(theta)
            z = minor_radius * math.sin(phi)
            ring.append(bm.verts.new((x, y, z)))
        grid.append(ring)
    for i in range(major_segments):
        i_next = (i + 1) % major_segments
        for j in range(minor_segments):
            j_next = (j + 1) % minor_segments
            bm.faces.new((grid[i][j], grid[i_next][j], grid[i_next][j_next], grid[i][j_next]))
    return _recalc(bm)


def bm_prism_polygon(points_xz, thickness_y: float) -> bmesh.types.BMesh:
    pts = list(points_xz)
    if len(pts) < 3:
        raise ValueError("Prism polygon needs at least 3 points.")
    hy = thickness_y * 0.5
    bm = bmesh.new()
    front = [bm.verts.new((x, -hy, z)) for x, z in pts]
    back = [bm.verts.new((x, hy, z)) for x, z in pts]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((front[j], front[i], back[i], back[j]))
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
    return _recalc(bm)


# ---------------------------------------------------------------------------
# ModelBuilder
# ---------------------------------------------------------------------------


class ModelBuilder:
    def __init__(self, textures_dir: Path | str | None = None):
        self.textures_dir = Path(textures_dir) if textures_dir is not None else None
        self.atlases: dict[str, dict] = {}
        self.materials: dict[str, object] = {}
        self._material_info: dict[str, dict] = {}
        self.nodes: dict[str, object] = {}
        self.objects: list = []
        self.clips: dict[str, dict] = {}
        self.scene = bpy.context.scene

    # -- atlases / materials -------------------------------------------------
    def load_atlas(self, name: str, layout_path: Path | str, textures_dir: Path | str | None = None):
        import json
        layout_path = Path(layout_path)
        layout = json.loads(layout_path.read_text(encoding="utf-8"))
        base_dir = Path(textures_dir) if textures_dir is not None else layout_path.parent
        self.atlases[name] = {"layout": layout, "base_dir": base_dir}
        return layout

    def add_solid_material(self, name: str, color="#ffffff", roughness: float = 0.65,
                           metallic: float = 0.0, emission_color=None, emission_strength: float = 1.0,
                           backface_culling: bool = False):
        mat = solid_material(name, color, roughness=roughness, metallic=metallic,
                             emission_color=emission_color, emission_strength=emission_strength,
                             backface_culling=backface_culling)
        self.materials[name] = mat
        self._material_info[name] = {"atlas": None, "textured": False}
        return mat

    def add_pbr_material(self, name: str, image_name: str, atlas: str = "default",
                         roughness: float = 0.75, metallic: float = 0.0, backface_culling: bool = False):
        if atlas not in self.atlases:
            raise KeyError(f"Atlas {atlas!r} is not loaded.")
        base_dir = self.atlases[atlas]["base_dir"]
        image_path = Path(image_name)
        if not image_path.is_absolute():
            image_path = base_dir / image_name
        mat = pbr_texture_material(name, image_path, roughness=roughness, metallic=metallic,
                                   backface_culling=backface_culling)
        self.materials[name] = mat
        self._material_info[name] = {"atlas": atlas, "textured": True}
        return mat

    def _cell_rect(self, material: str, cell: str | None):
        info = self._material_info[material]
        if not info["textured"]:
            return 0.01, 0.01, 0.05, 0.05
        if cell is None:
            raise ValueError(f"Textured material {material!r} requires a cell name.")
        layout = self.atlases[info["atlas"]]["layout"]
        cells = layout.get("cells", {})
        if cell not in cells:
            raise KeyError(f"Cell {cell!r} not found in atlas {info['atlas']!r}")
        rect = cells[cell]
        return rect["u0"], rect["v0"], rect["u1"], rect["v1"]

    # -- nodes ---------------------------------------------------------------
    def _register(self, obj):
        name = obj.name
        if name in self.nodes:
            raise ValueError(f"Duplicate node name: {name}")
        self.nodes[name] = obj
        self.objects.append(obj)
        return obj

    def make_empty(self, name: str, parent=None, location=(0.0, 0.0, 0.0)):
        if name in self.nodes:
            raise ValueError(f"Duplicate node name: {name}")
        obj = bpy.data.objects.new(name, None)
        obj.empty_display_type = "PLAIN_AXES"
        obj.empty_display_size = 0.25
        self.scene.collection.objects.link(obj)
        obj.location = location
        if parent is not None:
            obj.parent = parent if not isinstance(parent, str) else self.nodes[parent]
            obj.matrix_parent_inverse = Matrix.Identity(4)
        self._register(obj)
        return obj

    # -- meshes --------------------------------------------------------------
    def add_mesh(self, name: str, bm: bmesh.types.BMesh, material: str, cell: str | None = None,
                 parent=None, location=(0.0, 0.0, 0.0), rotation=(0.0, 0.0, 0.0),
                 scale=(1.0, 1.0, 1.0), smooth: bool = False, uv_scale=None):
        if name in self.nodes:
            raise ValueError(f"Duplicate node name: {name}")
        if material not in self.materials:
            raise KeyError(f"Unknown material {material!r}")
        mat = self.materials[material]
        rect = self._cell_rect(material, cell)
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
        bm.normal_update()
        uv_layer = bm.loops.layers.uv.verify()
        if not bm.verts:
            raise ValueError("Mesh has no vertices.")
        xs = [v.co.x for v in bm.verts]
        ys = [v.co.y for v in bm.verts]
        zs = [v.co.z for v in bm.verts]
        mins = (min(xs), min(ys), min(zs))
        maxs = (max(xs), max(ys), max(zs))
        inv = [1.0 / (maxs[i] - mins[i]) if maxs[i] > mins[i] else 0.0 for i in range(3)]
        u0, v0, u1, v1 = rect
        pad_u = (u1 - u0) * 0.055
        pad_v = (v1 - v0) * 0.055
        iu0, iu1 = u0 + pad_u, u1 - pad_u
        iv0, iv1 = v0 + pad_v, v1 - pad_v
        for face in bm.faces:
            n = face.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            if az >= ax and az >= ay:
                a_i, b_i = 0, 1
            elif ay >= ax and ay >= az:
                a_i, b_i = 0, 2
            else:
                a_i, b_i = 1, 2
            for loop in face.loops:
                co = loop.vert.co
                fa = (co[a_i] - mins[a_i]) * inv[a_i]
                fb = (co[b_i] - mins[b_i]) * inv[b_i]
                if uv_scale is not None:
                    su, sv = uv_scale if isinstance(uv_scale, (tuple, list)) else (uv_scale, uv_scale)
                    fa = (fa * su) % 1.0
                    fb = (fb * sv) % 1.0
                loop[uv_layer].uv = (iu0 + fa * (iu1 - iu0), iv0 + fb * (iv1 - iv0))
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        mesh.materials.append(mat)
        if smooth:
            for poly in mesh.polygons:
                poly.use_smooth = True
        obj = bpy.data.objects.new(name, mesh)
        self.scene.collection.objects.link(obj)
        obj.location = location
        obj.rotation_euler = rotation
        obj.scale = scale
        if parent is not None:
            obj.parent = parent if not isinstance(parent, str) else self.nodes[parent]
            obj.matrix_parent_inverse = Matrix.Identity(4)
        self._register(obj)
        return obj

    # convenience wrappers
    def add_box(self, name, size, material, cell=None, parent=None, location=(0, 0, 0),
                rotation=(0, 0, 0), scale=(1, 1, 1), bevel=0.0, segments=1, smooth=False, uv_scale=None):
        return self.add_mesh(name, bm_box(size, bevel=bevel, segments=segments), material, cell=cell,
                             parent=parent, location=location, rotation=rotation, scale=scale,
                             smooth=smooth, uv_scale=uv_scale)

    def add_frustum(self, name, size_bottom, size_top, height, material, cell=None, parent=None,
                    location=(0, 0, 0), rotation=(0, 0, 0), scale=(1, 1, 1), bevel=0.0,
                    segments=1, smooth=False, uv_scale=None):
        return self.add_mesh(name, bm_frustum_box(size_bottom, size_top, height, bevel=bevel, segments=segments),
                             material, cell=cell, parent=parent, location=location, rotation=rotation,
                             scale=scale, smooth=smooth, uv_scale=uv_scale)

    def add_cylinder(self, name, vertices, radius1, radius2, depth, material, cell=None, parent=None,
                     location=(0, 0, 0), rotation=(0, 0, 0), scale=(1, 1, 1), cap=True,
                     smooth=False, uv_scale=None):
        return self.add_mesh(name, bm_cylinder(vertices, radius1, radius2, depth, cap=cap, smooth=smooth),
                             material, cell=cell, parent=parent, location=location, rotation=rotation,
                             scale=scale, smooth=smooth, uv_scale=uv_scale)

    def add_sphere(self, name, u_segments, v_segments, radius, material, cell=None, parent=None,
                   location=(0, 0, 0), rotation=(0, 0, 0), scale=(1, 1, 1), smooth=True, uv_scale=None):
        return self.add_mesh(name, bm_uv_sphere(u_segments, v_segments, radius), material, cell=cell,
                             parent=parent, location=location, rotation=rotation, scale=scale,
                             smooth=smooth, uv_scale=uv_scale)

    def add_icosphere(self, name, subdivisions, radius, material, cell=None, parent=None,
                      location=(0, 0, 0), rotation=(0, 0, 0), scale=(1, 1, 1), smooth=True, uv_scale=None):
        return self.add_mesh(name, bm_icosphere(subdivisions, radius), material, cell=cell,
                             parent=parent, location=location, rotation=rotation, scale=scale,
                             smooth=smooth, uv_scale=uv_scale)

    def add_octa(self, name, radius, material, cell=None, parent=None, location=(0, 0, 0),
                 rotation=(0, 0, 0), scale=(1, 1, 1), smooth=False, uv_scale=None, scale_xyz=(1, 1, 1)):
        return self.add_mesh(name, bm_octahedron(radius, scale=scale_xyz), material, cell=cell,
                             parent=parent, location=location, rotation=rotation, scale=scale,
                             smooth=smooth, uv_scale=uv_scale)

    def add_torus(self, name, major_radius, minor_radius, major_segments, minor_segments,
                  material, cell=None, parent=None, location=(0, 0, 0), rotation=(0, 0, 0),
                  scale=(1, 1, 1), smooth=True, uv_scale=None):
        return self.add_mesh(name, bm_torus(major_radius, minor_radius, major_segments, minor_segments),
                             material, cell=cell, parent=parent, location=location, rotation=rotation,
                             scale=scale, smooth=smooth, uv_scale=uv_scale)

    def add_prism(self, name, points_xz, thickness_y, material, cell=None, parent=None,
                  location=(0, 0, 0), rotation=(0, 0, 0), scale=(1, 1, 1), smooth=False, uv_scale=None):
        return self.add_mesh(name, bm_prism_polygon(points_xz, thickness_y), material, cell=cell,
                             parent=parent, location=location, rotation=rotation, scale=scale,
                             smooth=smooth, uv_scale=uv_scale)

    # -- animations ----------------------------------------------------------
    def add_clip(self, name: str, channels: dict) -> None:
        clip = self.clips.setdefault(name, {})
        for node_name, paths in channels.items():
            node_paths = clip.setdefault(node_name, {})
            for data_path, keys in paths.items():
                if data_path not in ("location", "rotation_euler", "scale"):
                    raise ValueError(f"Unsupported animation data path: {data_path}")
                node_paths[data_path] = [(int(frame), value) for frame, value in keys]

    def apply_animations(self) -> None:
        self.scene.frame_set(0)
        for clip_name, channels in self.clips.items():
            for node_name, paths in channels.items():
                if node_name not in self.nodes:
                    raise KeyError(f"Animation clip {clip_name!r} references unknown node {node_name!r}")
                obj = self.nodes[node_name]
                obj.rotation_mode = "XYZ"
                obj.animation_data_create()
                action = bpy.data.actions.new(f"{clip_name}__{node_name}")
                obj.animation_data.action = action
                first_frame = None
                for data_path, keys in paths.items():
                    keys = sorted(keys, key=lambda item: item[0])
                    if not keys:
                        continue
                    if first_frame is None:
                        first_frame = keys[0][0]
                    else:
                        first_frame = min(first_frame, keys[0][0])
                    for index in range(3):
                        fc = action.fcurves.new(data_path=data_path, index=index, action_group=node_name)
                        for frame, value in keys:
                            if isinstance(value, (tuple, list)):
                                comp = float(value[index])
                            else:
                                comp = float(value)
                            kp = fc.keyframe_points.insert(frame, comp, options={"FAST"})
                            kp.interpolation = "LINEAR"
                        fc.update()
                obj.animation_data.action = None
                if first_frame is None:
                    first_frame = 1
                track = obj.animation_data.nla_tracks.new()
                track.name = clip_name
                strip = track.strips.new(clip_name, int(first_frame), action)
                strip.name = clip_name
                # HOLD keeps frame 0 aligned with the first (rest) keyframe so the
                # exported node base transform stays at the authored rest pose.
                strip.extrapolation = "HOLD"
                strip.blend_type = "REPLACE"
        self.scene.frame_set(0)

    # -- export / preview ----------------------------------------------------
    def export_glb(self, out_path: Path | str, export_animations: bool = True) -> None:
        out_path = Path(out_path)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        self.scene.frame_set(0)
        # Blender 4.0's NLA_TRACKS exporter leaves child object local transforms
        # in the last sampled animation pose, so snapshot and restore rest TRS.
        snapshot = {
            obj: (tuple(obj.location), tuple(obj.rotation_euler), tuple(obj.scale))
            for obj in self.objects
        }
        try:
            bpy.ops.export_scene.gltf(
                filepath=str(out_path),
                export_format="GLB",
                export_yup=True,
                export_texcoords=True,
                export_normals=True,
                export_tangents=False,
                export_materials="EXPORT",
                export_image_format="AUTO",
                export_animations=export_animations,
                export_animation_mode="NLA_TRACKS",
                export_nla_strips=True,
                export_optimize_animation_size=False,
                export_apply=True,
                export_cameras=False,
                export_lights=False,
                export_extras=False,
                export_skins=False,
                export_morph=False,
                use_selection=False,
            )
        finally:
            for obj, (loc, rot, scale) in snapshot.items():
                obj.location = loc
                obj.rotation_euler = rot
                obj.scale = scale
            self.scene.frame_set(0)


# ---------------------------------------------------------------------------
# Preview contact sheet (Cycles CPU, denoising disabled)
# ---------------------------------------------------------------------------


def _make_mesh_from_faces(name: str, verts, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    return mesh


def render_contact_sheet(out_path: Path | str, target=(0.0, 0.0, 1.2), ortho_scale: float = 2.9,
                         ground_z: float = 0.0, resolution: int = 512, samples: int = 24,
                         views=None) -> None:
    out_path = Path(out_path)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.frame_set(0)
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = samples
    scene.render.resolution_x = resolution
    scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"

    world = bpy.data.worlds.get("PreviewWorld") or bpy.data.worlds.new("PreviewWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.16, 0.17, 0.20, 1.0)
        bg.inputs[1].default_value = 0.8
    scene.world = world

    target_v = Vector(target)

    plane_mesh = _make_mesh_from_faces(
        "PreviewGround",
        [(-8, -8, 0), (8, -8, 0), (8, 8, 0), (-8, 8, 0)],
        [(0, 1, 2, 3)],
    )
    ground_mat = bpy.data.materials.get("PreviewGroundMat") or bpy.data.materials.new("PreviewGroundMat")
    ground_mat.use_nodes = True
    gb = ground_mat.node_tree.nodes.get("Principled BSDF")
    if gb is not None:
        gb.inputs["Base Color"].default_value = (0.13, 0.13, 0.15, 1.0)
        gb.inputs["Roughness"].default_value = 0.95
    plane_mesh.materials.append(ground_mat)
    ground = bpy.data.objects.new("PreviewGround", plane_mesh)
    scene.collection.objects.link(ground)
    ground.location = (0, 0, ground_z)

    def add_area(name, location, energy, size=5.0):
        light_data = bpy.data.lights.new(name, type="AREA")
        light_data.energy = energy
        light_data.size = size
        obj = bpy.data.objects.new(name, light_data)
        scene.collection.objects.link(obj)
        obj.location = location
        direction = target_v - Vector(location)
        obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return obj

    add_area("PreviewKey", (-3.5, -4.5, 5.0), 500.0, 5.0)
    add_area("PreviewFill", (4.0, -3.0, 3.8), 240.0, 4.0)
    add_area("PreviewRim", (0.5, 4.5, 4.5), 360.0, 4.0)

    sun_data = bpy.data.lights.new("PreviewSun", type="SUN")
    sun_data.energy = 2.4
    sun_data.angle = math.radians(18.0)
    sun = bpy.data.objects.new("PreviewSun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(48.0), 0.0, math.radians(28.0))

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.05
    cam_data.clip_end = 100.0
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    if views is None:
        views = [
            ("front", 0.0, 5.0),
            ("three_quarter", 35.0, 16.0),
            ("side", 90.0, 5.0),
            ("back", 180.0, 5.0),
        ]
    tmp_dir = Path(tempfile.mkdtemp(prefix="vibecraft_preview_"))
    try:
        tiles = []
        dist = 12.0
        for label, azimuth, elevation in views:
            az = math.radians(azimuth)
            el = math.radians(elevation)
            pos = target_v + Vector((
                dist * math.cos(el) * math.sin(az),
                -dist * math.cos(el) * math.cos(az),
                dist * math.sin(el),
            ))
            cam.location = pos
            cam.rotation_euler = (target_v - pos).to_track_quat("-Z", "Y").to_euler()
            tile_path = tmp_dir / f"{label}.png"
            scene.render.filepath = str(tile_path)
            bpy.ops.render.render(write_still=True)
            tiles.append(tile_path)
        strip = Image.new("RGB", (resolution * len(tiles), resolution), (30, 30, 34))
        for i, tile_path in enumerate(tiles):
            if tile_path.exists():
                with Image.open(tile_path) as tile:
                    strip.paste(tile.convert("RGB"), (i * resolution, 0))
        strip.save(out_path, format="PNG", optimize=True)
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)
