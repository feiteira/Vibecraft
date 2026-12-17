#!/usr/bin/env python3
"""Generates Vibecraft's original CC BY-SA 4.0 imported asset pack.

Outputs deterministic, dependency-free originals:
  data/assets/models/*.gltf        low-poly glTF 2.0 resource models (embedded buffer)
  data/assets/portraits/*.png      original 96x96 campaign speaker/race medallions
  data/assets/audio/sfx/*.wav      original synthesized SFX (16-bit mono PCM)
  data/assets/audio/music/*.wav    original loopable menu/battle/campaign/victory/ambient themes
  data/assets/manifest.json        provenance, counts, speaker mapping, SHA-256 hashes

Run: python3 tools/generate_original_assets.py --data data
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
import math
import struct
import wave
import zlib
from pathlib import Path

from gltf_animations import CLIP_NAMES, apply_animations_to_gltf_text

LICENSE = "CC-BY-SA-4.0"
GENERATOR = "tools/generate_original_assets.py"
AUTHOR = "Vibecraft contributors"


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


# ---------------------------------------------------------------------------
# glTF 2.0 builder
# ---------------------------------------------------------------------------

class GltfBuilder:
    def __init__(self):
        self.bin = bytearray()
        self.buffer_views = []
        self.accessors = []
        self.materials = []
        self.material_index = {}
        self.meshes = []
        self.nodes = []
        self.scene_nodes = []

    def material(self, name, color, emissive=None):
        if name in self.material_index:
            return self.material_index[name]
        material = {
            "name": name,
            "pbrMetallicRoughness": {
                "baseColorFactor": list(color),
                "metallicFactor": 0.0,
                "roughnessFactor": 0.82,
            },
            "doubleSided": True,
        }
        if emissive is not None:
            material["emissiveFactor"] = list(emissive)
        self.materials.append(material)
        self.material_index[name] = len(self.materials) - 1
        return self.material_index[name]

    def _append_view(self, data: bytes, target=None):
        while len(self.bin) % 4 != 0:
            self.bin.append(0)
        offset = len(self.bin)
        self.bin.extend(data)
        view = {"buffer": 0, "byteOffset": offset, "byteLength": len(data)}
        if target is not None:
            view["target"] = target
        self.buffer_views.append(view)
        return len(self.buffer_views) - 1

    def add_mesh_part(self, name, positions, normals, indices, material_index):
        pos_bytes = b"".join(struct.pack("<3f", *p) for p in positions)
        nrm_bytes = b"".join(struct.pack("<3f", *n) for n in normals)
        idx_bytes = b"".join(struct.pack("<H", i) for i in indices)
        pos_view = self._append_view(pos_bytes, 34962)
        nrm_view = self._append_view(nrm_bytes, 34962)
        idx_view = self._append_view(idx_bytes, 34963)
        mins = [min(p[k] for p in positions) for k in range(3)]
        maxs = [max(p[k] for p in positions) for k in range(3)]
        pos_accessor = len(self.accessors)
        self.accessors.append({
            "bufferView": pos_view,
            "componentType": 5126,
            "count": len(positions),
            "type": "VEC3",
            "min": mins,
            "max": maxs,
        })
        nrm_accessor = len(self.accessors)
        self.accessors.append({
            "bufferView": nrm_view,
            "componentType": 5126,
            "count": len(normals),
            "type": "VEC3",
        })
        idx_accessor = len(self.accessors)
        self.accessors.append({
            "bufferView": idx_view,
            "componentType": 5123,
            "count": len(indices),
            "type": "SCALAR",
        })
        self.meshes.append({
            "name": name,
            "primitives": [{
                "attributes": {"POSITION": pos_accessor, "NORMAL": nrm_accessor},
                "indices": idx_accessor,
                "material": material_index,
                "mode": 4,
            }],
        })
        return len(self.meshes) - 1

    def add_node(self, name, mesh=None, translation=None, rotation=None, scale=None, children=None):
        node = {"name": name}
        if mesh is not None:
            node["mesh"] = mesh
        if translation is not None:
            node["translation"] = list(translation)
        if rotation is not None:
            node["rotation"] = list(rotation)
        if scale is not None:
            node["scale"] = list(scale)
        if children:
            node["children"] = list(children)
        self.nodes.append(node)
        return len(self.nodes) - 1

    def add_mesh_node(self, name, part, material, translation=None, rotation=None, scale=None):
        mesh_index = self.add_mesh_part(part[0], part[1], part[2], part[3], material)
        return self.add_node(name, mesh_index, translation, rotation, scale)

    def finish(self, root_index):
        self.bin = bytes(self.bin)
        while len(self.bin) % 4 != 0:
            self.bin += b"\x00"
        uri = "data:application/octet-stream;base64," + base64.b64encode(self.bin).decode("ascii")
        doc = {
            "asset": {
                "version": "2.0",
                "generator": "Vibecraft original asset generator (CC-BY-SA-4.0)",
            },
            "scene": 0,
            "scenes": [{"name": "Scene", "nodes": [root_index]}],
            "nodes": self.nodes,
            "meshes": self.meshes,
            "materials": self.materials,
            "accessors": self.accessors,
            "bufferViews": self.buffer_views,
            "buffers": [{"byteLength": len(self.bin), "uri": uri}],
        }
        return json.dumps(doc, indent=2, sort_keys=False) + "\n"


def geom_box(w, h, d, y=0.0):
    x, z = w / 2.0, d / 2.0
    hy = h / 2.0
    faces = [
        ((0, 0, 1), [(-x, y - hy, z), (x, y - hy, z), (x, y + hy, z), (-x, y + hy, z)]),
        ((0, 0, -1), [(x, y - hy, -z), (-x, y - hy, -z), (-x, y + hy, -z), (x, y + hy, -z)]),
        ((1, 0, 0), [(x, y - hy, z), (x, y - hy, -z), (x, y + hy, -z), (x, y + hy, z)]),
        ((-1, 0, 0), [(-x, y - hy, -z), (-x, y - hy, z), (-x, y + hy, z), (-x, y + hy, -z)]),
        ((0, 1, 0), [(-x, y + hy, z), (x, y + hy, z), (x, y + hy, -z), (-x, y + hy, -z)]),
        ((0, -1, 0), [(-x, y - hy, -z), (x, y - hy, -z), (x, y - hy, z), (-x, y - hy, z)]),
    ]
    positions, normals, indices = [], [], []
    for normal, verts in faces:
        base = len(positions)
        positions.extend(verts)
        normals.extend([normal] * 4)
        indices.extend([base, base + 1, base + 2, base, base + 2, base + 3])
    return ("box", positions, normals, indices)


def geom_cylinder(segments, r_bottom, r_top, height, y_base=0.0):
    positions, normals, indices = [], [], []
    side_slope = r_bottom - r_top
    for i in range(segments):
        a0 = 2.0 * math.pi * i / segments
        a1 = 2.0 * math.pi * (i + 1) / segments
        x0, z0, x1, z1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        v0 = (x0 * r_bottom, y_base, z0 * r_bottom)
        v1 = (x1 * r_bottom, y_base, z1 * r_bottom)
        v2 = (x1 * r_top, y_base + height, z1 * r_top)
        v3 = (x0 * r_top, y_base + height, z0 * r_top)
        n0 = normalize((x0 * height, side_slope, z0 * height))
        n1 = normalize((x1 * height, side_slope, z1 * height))
        base = len(positions)
        positions.extend([v0, v1, v2, v3])
        normals.extend([n0, n1, n1, n0])
        indices.extend([base, base + 1, base + 2, base, base + 2, base + 3])
    # top cap
    if r_top > 0.0001:
        center = (0.0, y_base + height, 0.0)
        top_base = len(positions)
        positions.append(center)
        normals.append((0.0, 1.0, 0.0))
        for i in range(segments):
            a = 2.0 * math.pi * i / segments
            positions.append((math.cos(a) * r_top, y_base + height, math.sin(a) * r_top))
            normals.append((0.0, 1.0, 0.0))
        for i in range(segments):
            i1 = (i + 1) % segments
            indices.extend([top_base, top_base + 1 + i1, top_base + 1 + i])
    # bottom cap
    if r_bottom > 0.0001:
        center = (0.0, y_base, 0.0)
        bot_base = len(positions)
        positions.append(center)
        normals.append((0.0, -1.0, 0.0))
        for i in range(segments):
            a = 2.0 * math.pi * i / segments
            positions.append((math.cos(a) * r_bottom, y_base, math.sin(a) * r_bottom))
            normals.append((0.0, -1.0, 0.0))
        for i in range(segments):
            i1 = (i + 1) % segments
            indices.extend([bot_base, bot_base + 1 + i, bot_base + 1 + i1])
    return ("cylinder", positions, normals, indices)


def geom_octahedron(radius):
    verts = [
        (radius, 0, 0), (-radius, 0, 0), (0, radius, 0),
        (0, -radius, 0), (0, 0, radius), (0, 0, -radius),
    ]
    tris = [
        (0, 2, 4), (4, 2, 1), (1, 2, 5), (5, 2, 0),
        (4, 3, 0), (1, 3, 4), (5, 3, 1), (0, 3, 5),
    ]
    positions, normals, indices = [], [], []
    for a, b, c in tris:
        va, vb, vc = verts[a], verts[b], verts[c]
        face_n = normalize((
            (vb[1] - va[1]) * (vc[2] - va[2]) - (vb[2] - va[2]) * (vc[1] - va[1]),
            (vb[2] - va[2]) * (vc[0] - va[0]) - (vb[0] - va[0]) * (vc[2] - va[2]),
            (vb[0] - va[0]) * (vc[1] - va[1]) - (vb[1] - va[1]) * (vc[0] - va[0]),
        ))
        base = len(positions)
        positions.extend([va, vb, vc])
        normals.extend([face_n, face_n, face_n])
        indices.extend([base, base + 1, base + 2])
    return ("octahedron", positions, normals, indices)


def geom_wedge(w, h, d):
    """Right-triangular prism ramp: vertical back at z=-d/2, sloping down to z=+d/2."""
    x, z = w / 2.0, d / 2.0
    b0, b1 = (-x, 0.0, -z), (x, 0.0, -z)
    t0, t1 = (-x, h, -z), (x, h, -z)
    f0, f1 = (-x, 0.0, z), (x, 0.0, z)
    slope_n = normalize((0.0, d, h))
    faces = [
        ((0.0, 0.0, -1.0), [b1, b0, t0, t1]),
        ((0.0, -1.0, 0.0), [b0, b1, f1, f0]),
        ((-1.0, 0.0, 0.0), [t0, b0, f0]),
        ((1.0, 0.0, 0.0), [t1, f1, b1]),
        (slope_n, [t0, f0, f1, t1]),
    ]
    positions, normals, indices = [], [], []
    for normal, verts in faces:
        base = len(positions)
        positions.extend(verts)
        normals.extend([normal] * len(verts))
        if len(verts) == 4:
            indices.extend([base, base + 1, base + 2, base, base + 2, base + 3])
        else:
            indices.extend([base, base + 1, base + 2])
    return ("wedge", positions, normals, indices)


def normalize(v):
    length = math.sqrt(sum(c * c for c in v)) or 1.0
    return (v[0] / length, v[1] / length, v[2] / length)


def triangle_count(indices):
    return len(indices) // 3


def axis_rotation_z(angle):
    return (0.0, 0.0, math.sin(angle / 2.0), math.cos(angle / 2.0))


def rotation_axis(axis, radians):
    s = math.sin(radians / 2.0)
    c = math.cos(radians / 2.0)
    if axis == "x":
        return (s, 0.0, 0.0, c)
    if axis == "y":
        return (0.0, s, 0.0, c)
    return (0.0, 0.0, s, c)


def build_loam_bed():
    g = GltfBuilder()
    soil = g.material("Soil", (0.24, 0.19, 0.15, 1.0))
    soil_dark = g.material("SoilDark", (0.16, 0.13, 0.11, 1.0))
    pebble = g.material("Pebble", (0.42, 0.38, 0.32, 1.0))
    jade = g.material("JadeSprout", (0.42, 0.68, 0.32, 1.0), (0.012, 0.025, 0.008))
    jade_light = g.material("JadeLeaf", (0.63, 0.84, 0.42, 1.0), (0.015, 0.030, 0.008))
    dew = g.material("DewGlow", (0.72, 0.94, 0.58, 1.0), (0.07, 0.13, 0.05))
    children = []
    children.append(g.add_mesh_node("SoilMound", geom_cylinder(8, 0.42, 0.23, 0.15, 0.0), soil))
    children.append(g.add_mesh_node("SoilClumpA", geom_box(0.20, 0.10, 0.17, 0.08), soil_dark, translation=(0.22, 0.0, 0.12)))
    children.append(g.add_mesh_node("SoilClumpB", geom_box(0.15, 0.08, 0.15, 0.07), soil_dark, translation=(-0.22, 0.0, -0.10)))
    children.append(g.add_mesh_node("SoilClumpC", geom_box(0.17, 0.09, 0.14, 0.07), soil_dark, translation=(-0.04, 0.0, 0.24), rotation=rotation_axis("y", 0.35)))
    for index, (px, pz, radius) in enumerate(((-0.28, 0.16, 0.055), (0.30, -0.10, 0.045), (0.06, -0.28, 0.050), (-0.10, 0.30, 0.040))):
        children.append(g.add_mesh_node(f"Pebble{index + 1}", geom_octahedron(radius), pebble, translation=(px, 0.055, pz), scale=(1.25, 0.65, 1.0)))
    sprout_specs = [
        (-0.14, 0.06, 0.26, 18.0, jade, jade_light),
        (0.07, -0.04, 0.34, -14.0, jade, jade_light),
        (0.12, 0.16, 0.22, 25.0, jade, jade_light),
        (-0.04, -0.14, 0.30, 6.0, jade, jade_light),
        (0.20, -0.08, 0.20, -22.0, jade, jade_light),
    ]
    for index, (sx, sz, height, tilt, stem_mat, leaf_mat) in enumerate(sprout_specs):
        stem = g.add_mesh_node(
            f"SproutStem{index + 1}",
            geom_cylinder(5, 0.030, 0.020, height, 0.0),
            stem_mat,
            translation=(sx, 0.10, sz),
            rotation=axis_rotation_z(math.radians(tilt)),
        )
        leaf = g.add_mesh_node(
            f"SproutLeaf{index + 1}",
            geom_octahedron(0.10), leaf_mat,
            translation=(sx + math.sin(math.radians(tilt)) * height, 0.12 + height, sz),
            scale=(1.5, 0.55, 0.9),
        )
        children.extend([stem, leaf])
        if index < 3:
            side_leaf = g.add_mesh_node(
                f"SproutLeafSide{index + 1}",
                geom_octahedron(0.065), leaf_mat,
                translation=(sx - 0.08 * (1 if index % 2 == 0 else -1), 0.16 + height * 0.68, sz + 0.03),
                scale=(1.2, 0.5, 0.8),
            )
            children.append(side_leaf)
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.07), dew, translation=(0.02, 0.34, 0.02), scale=(1.0, 0.85, 1.0)))
    spin_children = []
    for index in range(4):
        angle = index * math.pi / 2.0 + 0.3
        spin_children.append(g.add_mesh_node(
            f"Pollen{index + 1}",
            geom_octahedron(0.032),
            dew,
            translation=(math.cos(angle) * 0.34, 0.0, math.sin(angle) * 0.34),
            scale=(0.8, 1.4, 0.8),
        ))
    children.append(g.add_node("Spin", translation=(0.0, 0.40, 0.0), children=spin_children))
    root = g.add_node("LoamBed", children=children)
    return g.finish(root)


def build_hearthwell():
    g = GltfBuilder()
    stone = g.material("WellStone", (0.25, 0.28, 0.33, 1.0))
    stone_light = g.material("WellStoneInner", (0.36, 0.40, 0.46, 1.0))
    glow = g.material("WellGlow", (0.96, 0.84, 0.48, 1.0), (0.55, 0.42, 0.14))
    crystal = g.material("WellCrystal", (1.0, 0.93, 0.70, 1.0), (0.75, 0.62, 0.25))
    children = []
    children.append(g.add_mesh_node("WellApron", geom_cylinder(9, 0.47, 0.44, 0.045, 0.0), stone_light))
    children.append(g.add_mesh_node("WellBase", geom_cylinder(9, 0.42, 0.31, 0.12, 0.03), stone))
    children.append(g.add_mesh_node("WellInnerRing", geom_cylinder(9, 0.25, 0.22, 0.06, 0.15), stone_light))
    core = g.add_mesh_node("GlowCore", geom_octahedron(0.17), glow, translation=(0.0, 0.26, 0.0), scale=(1.0, 0.72, 1.0))
    shard_children = []
    for index in range(5):
        angle = 2.0 * math.pi * index / 5.0
        shard = g.add_mesh_node(
            f"Shard{index + 1}",
            geom_octahedron(0.075),
            crystal,
            translation=(math.cos(angle) * 0.21, 0.10, math.sin(angle) * 0.21),
            scale=(0.55, 2.1, 0.55),
            rotation=(math.sin(angle * 0.5) * 0.18, math.sin(angle), math.cos(angle * 0.5) * 0.18, 1.0),
        )
        shard_children.append(shard)
    spin = g.add_node("SpinShards", translation=(0.0, 0.27, 0.0), children=shard_children)
    children.extend([core, spin])
    for index in range(4):
        angle = index * math.pi / 2.0 + math.pi / 4.0
        px, pz = math.cos(angle) * 0.38, math.sin(angle) * 0.38
        children.append(g.add_mesh_node(
            f"RuneStone{index + 1}",
            geom_box(0.13, 0.30, 0.10, 0.16),
            stone,
            translation=(px, 0.03, pz),
            rotation=rotation_axis("y", -angle),
        ))
        children.append(g.add_mesh_node(
            f"RuneCrystal{index + 1}",
            geom_octahedron(0.055),
            crystal,
            translation=(px, 0.35, pz),
            scale=(0.7, 1.5, 0.7),
        ))
    # A low lintel arc of four blocks frames the well without closing it.
    for index, (bx, bz, rot_y) in enumerate(((-0.36, 0.0, 0.0), (0.36, 0.0, 0.0), (0.0, -0.36, math.pi / 2), (0.0, 0.36, math.pi / 2))):
        children.append(g.add_mesh_node(
            f"ArchBlock{index + 1}",
            geom_box(0.20, 0.06, 0.10, 0.40),
            stone_light,
            translation=(bx, 0.0, bz),
            rotation=rotation_axis("y", rot_y),
        ))
    root = g.add_node("Hearthwell", children=children)
    return g.finish(root)


def build_earthans_artisan():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.78, 0.78, 0.78, 1.0))
    secondary = g.material("OwnerSecondary", (0.5, 0.5, 0.5, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    skin = g.material("SkinWarm", (0.78, 0.58, 0.44, 1.0))
    leather = g.material("Leather", (0.32, 0.23, 0.16, 1.0))
    boot = g.material("Boot", (0.10, 0.09, 0.08, 1.0))
    gold = g.material("Gold", (0.88, 0.72, 0.34, 1.0))
    jade = g.material("JadeCharm", (0.36, 0.63, 0.52, 1.0))
    children = []
    children.append(g.add_mesh_node("LegL", geom_box(0.12, 0.44, 0.15, -0.22), leather, translation=(-0.12, 0.46, 0.0)))
    children.append(g.add_mesh_node("LegR", geom_box(0.12, 0.44, 0.15, -0.22), leather, translation=(0.12, 0.46, 0.0)))
    children.append(g.add_mesh_node("BootL", geom_box(0.16, 0.12, 0.24, -0.40), boot, translation=(-0.12, 0.46, 0.04)))
    children.append(g.add_mesh_node("BootR", geom_box(0.16, 0.12, 0.24, -0.40), boot, translation=(0.12, 0.46, 0.04)))
    children.append(g.add_mesh_node("Torso", geom_box(0.42, 0.44, 0.26, 0.70), primary))
    children.append(g.add_mesh_node("ChestPlate", geom_box(0.30, 0.16, 0.28, 0.80), secondary))
    children.append(g.add_mesh_node("Belt", geom_box(0.47, 0.08, 0.30, 0.50), accent))
    children.append(g.add_mesh_node("BeltPouchL", geom_box(0.12, 0.14, 0.10, 0.47), leather, translation=(-0.21, 0.0, 0.10)))
    children.append(g.add_mesh_node("BeltPouchR", geom_box(0.13, 0.15, 0.11, 0.47), leather, translation=(0.21, 0.0, 0.08)))
    children.append(g.add_mesh_node("JadeCharm", geom_octahedron(0.055), jade, translation=(-0.24, 0.48, 0.13), scale=(0.8, 1.35, 0.8)))
    children.append(g.add_mesh_node("Strap", geom_box(0.06, 0.40, 0.035, 0.72), leather, translation=(-0.08, 0.0, 0.145), rotation=rotation_axis("z", -0.55)))
    children.append(g.add_mesh_node("Head", geom_octahedron(0.16), skin, translation=(0.0, 1.04, 0.0), scale=(1.0, 1.05, 0.95)))
    children.append(g.add_mesh_node("HatBrim", geom_cylinder(8, 0.30, 0.30, 0.035, 1.10), secondary))
    children.append(g.add_mesh_node("HatCrown", geom_cylinder(8, 0.20, 0.09, 0.17, 1.13), secondary))
    children.append(g.add_mesh_node("HatBand", geom_cylinder(8, 0.205, 0.185, 0.045, 1.145), accent))
    children.append(g.add_mesh_node("HatTop", geom_octahedron(0.055), gold, translation=(0.0, 1.33, 0.0)))
    children.append(g.add_mesh_node("HatTassel", geom_box(0.045, 0.22, 0.045, 1.06), accent, translation=(0.20, 0.0, -0.06), rotation=rotation_axis("z", -0.35)))
    children.append(g.add_mesh_node("Pack", geom_box(0.28, 0.32, 0.15, 0.76), leather, translation=(0.0, 0.0, -0.20)))
    children.append(g.add_mesh_node("PackRoll", geom_cylinder(5, 0.06, 0.06, 0.24, 0.0), accent, translation=(0.0, 0.95, -0.20), rotation=rotation_axis("z", math.pi / 2)))
    children.append(g.add_mesh_node("Bedroll", geom_cylinder(5, 0.07, 0.07, 0.26, 0.0), accent, translation=(0.0, 0.94, -0.20), rotation=rotation_axis("z", math.pi / 2)))
    children.append(g.add_mesh_node("ArmL", geom_box(0.10, 0.34, 0.12, 0.72), primary, translation=(-0.28, 0.0, 0.0)))
    children.append(g.add_mesh_node("ArmR", geom_box(0.10, 0.34, 0.12, 0.72), secondary, translation=(0.28, 0.0, 0.04)))
    children.append(g.add_mesh_node("ToolShaft", geom_cylinder(5, 0.026, 0.026, 0.44, 0.46), leather, translation=(0.30, 0.0, 0.20)))
    children.append(g.add_mesh_node("ToolHead", geom_box(0.18, 0.10, 0.12, 0.90), gold, translation=(0.30, 0.0, 0.20)))
    children.append(g.add_mesh_node("ToolPick", geom_wedge(0.10, 0.16, 0.12), gold, translation=(0.30, 0.90, 0.20), rotation=rotation_axis("x", math.pi)))
    children.append(g.add_mesh_node("ToolHook", geom_box(0.06, 0.16, 0.05, 0.84), gold, translation=(0.39, 0.0, 0.20)))
    children.append(g.add_mesh_node("Satchel", geom_box(0.16, 0.18, 0.12, 0.56), leather, translation=(-0.30, 0.0, 0.10), rotation=rotation_axis("z", 0.15)))
    root = g.add_node("EarthansArtisan", children=children)
    return g.finish(root)


def build_choir_forager():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.74, 0.74, 0.74, 1.0))
    secondary = g.material("OwnerSecondary", (0.48, 0.48, 0.48, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    stem = g.material("Stem", (0.30, 0.46, 0.24, 1.0))
    bark = g.material("Bark", (0.30, 0.23, 0.17, 1.0))
    cap = g.material("Cap", (0.64, 0.36, 0.28, 1.0))
    leaf = g.material("LeafLight", (0.52, 0.78, 0.48, 1.0))
    glow = g.material("SporeGlow", (0.68, 0.94, 0.72, 1.0), (0.25, 0.5, 0.28))
    children = []
    children.append(g.add_mesh_node("LegL", geom_cylinder(5, 0.055, 0.045, 0.38, -0.38), stem, translation=(-0.11, 0.4, 0.0)))
    children.append(g.add_mesh_node("LegR", geom_cylinder(5, 0.055, 0.045, 0.38, -0.38), stem, translation=(0.11, 0.4, 0.0)))
    children.append(g.add_mesh_node("RootFootL", geom_box(0.14, 0.07, 0.18, 0.04), bark, translation=(-0.11, 0.02, 0.04)))
    children.append(g.add_mesh_node("RootFootR", geom_box(0.14, 0.07, 0.18, 0.04), bark, translation=(0.11, 0.02, 0.04)))
    children.append(g.add_mesh_node("Belly", geom_cylinder(7, 0.23, 0.16, 0.38, 0.38), primary))
    children.append(g.add_mesh_node("BellyBand", geom_cylinder(7, 0.225, 0.205, 0.06, 0.46), accent))
    children.append(g.add_mesh_node("Chest", geom_box(0.30, 0.22, 0.18, 0.72), secondary))
    children.append(g.add_mesh_node("Head", geom_octahedron(0.15), stem, translation=(0.0, 0.94, 0.02), scale=(1.0, 1.1, 1.0)))
    children.append(g.add_mesh_node("CapGills", geom_cylinder(8, 0.27, 0.20, 0.05, 0.96), leaf))
    children.append(g.add_mesh_node("CapBrim", geom_cylinder(8, 0.34, 0.20, 0.10, 1.02), cap))
    children.append(g.add_mesh_node("CapTop", geom_cylinder(8, 0.20, 0.04, 0.16, 1.12), cap))
    children.append(g.add_mesh_node("CapCrest", geom_octahedron(0.07), accent, translation=(0.0, 1.30, 0.0), scale=(0.8, 1.2, 0.8)))
    for index, (gx, gy, gz) in enumerate(((-0.14, 1.12, 0.14), (0.15, 1.12, 0.10), (0.02, 1.14, -0.16), (-0.08, 1.06, 0.24), (0.17, 1.05, -0.10))):
        children.append(g.add_mesh_node(f"GlowSpot{chr(65 + index)}", geom_octahedron(0.042), glow, translation=(gx, gy, gz), scale=(1.0, 0.75, 1.0)))
    children.append(g.add_mesh_node("ArmL", geom_cylinder(5, 0.035, 0.025, 0.34, 0.0), stem, translation=(-0.21, 0.78, 0.04), rotation=rotation_axis("z", 0.95)))
    children.append(g.add_mesh_node("ArmR", geom_cylinder(5, 0.035, 0.025, 0.34, 0.0), stem, translation=(0.21, 0.78, 0.04), rotation=rotation_axis("z", -0.95)))
    children.append(g.add_mesh_node("LeafL", geom_octahedron(0.10), accent, translation=(-0.34, 0.64, 0.06), scale=(1.5, 0.45, 0.9)))
    children.append(g.add_mesh_node("LeafR", geom_octahedron(0.10), accent, translation=(0.34, 0.64, 0.06), scale=(1.5, 0.45, 0.9)))
    children.append(g.add_mesh_node("MantleL", geom_octahedron(0.11), leaf, translation=(-0.20, 0.88, -0.04), scale=(1.1, 0.45, 0.8)))
    children.append(g.add_mesh_node("MantleR", geom_octahedron(0.11), leaf, translation=(0.20, 0.88, -0.04), scale=(1.1, 0.45, 0.8)))
    children.append(g.add_mesh_node("SeedPod", geom_octahedron(0.13), cap, translation=(0.0, 0.68, -0.21), scale=(0.9, 1.3, 0.9)))
    children.append(g.add_mesh_node("SeedPodGlow", geom_octahedron(0.05), glow, translation=(0.0, 0.82, -0.25)))
    children.append(g.add_mesh_node("ForageSatchel", geom_box(0.22, 0.20, 0.14, 0.56), bark, translation=(-0.28, 0.0, -0.04), rotation=rotation_axis("z", 0.12)))
    root = g.add_node("ChoirForager", children=children)
    return g.finish(root)


def build_rorgh_pilgrim():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.78, 0.78, 0.78, 1.0))
    secondary = g.material("OwnerSecondary", (0.5, 0.5, 0.5, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    porcelain = g.material("Porcelain", (0.92, 0.88, 0.78, 1.0))
    gold = g.material("Gold", (0.84, 0.68, 0.32, 1.0))
    robe = g.material("RobeDark", (0.12, 0.12, 0.16, 1.0))
    shadow = g.material("MaskShadow", (0.08, 0.08, 0.10, 1.0))
    glow = g.material("PilgrimGlow", (1.0, 0.88, 0.55, 1.0), (0.55, 0.40, 0.14))
    children = []
    children.append(g.add_mesh_node("LegL", geom_box(0.11, 0.42, 0.14, -0.21), robe, translation=(-0.11, 0.44, 0.0)))
    children.append(g.add_mesh_node("LegR", geom_box(0.11, 0.42, 0.14, -0.21), robe, translation=(0.11, 0.44, 0.0)))
    children.append(g.add_mesh_node("RobeUnder", geom_cylinder(7, 0.30, 0.20, 0.30, 0.42), robe))
    children.append(g.add_mesh_node("Robe", geom_cylinder(7, 0.27, 0.16, 0.54, 0.44), primary))
    children.append(g.add_mesh_node("RobeHem", geom_cylinder(7, 0.285, 0.275, 0.055, 0.45), gold))
    children.append(g.add_mesh_node("RobeTrim", geom_box(0.07, 0.48, 0.03, 0.70), accent, translation=(0.0, 0.0, 0.17)))
    children.append(g.add_mesh_node("Shoulders", geom_box(0.42, 0.12, 0.26, 0.89), secondary))
    children.append(g.add_mesh_node("PauldronL", geom_box(0.16, 0.10, 0.24, 0.22), porcelain, translation=(-0.26, 0.0, 0.0), rotation=rotation_axis("z", 0.2)))
    children.append(g.add_mesh_node("PauldronR", geom_box(0.16, 0.10, 0.24, 0.22), porcelain, translation=(0.26, 0.0, 0.0), rotation=rotation_axis("z", -0.2)))
    children.append(g.add_mesh_node("Head", geom_octahedron(0.16), porcelain, translation=(0.0, 1.09, 0.0), scale=(0.9, 1.1, 0.9)))
    children.append(g.add_mesh_node("MaskSlit", geom_box(0.035, 0.16, 0.02, 1.09), shadow, translation=(0.0, 0.0, 0.145)))
    children.append(g.add_mesh_node("MaskSlitL", geom_box(0.028, 0.11, 0.02, 1.07), shadow, translation=(-0.07, 0.0, 0.135)))
    children.append(g.add_mesh_node("MaskSlitR", geom_box(0.028, 0.11, 0.02, 1.07), shadow, translation=(0.07, 0.0, 0.135)))
    children.append(g.add_mesh_node("MaskBrow", geom_box(0.20, 0.035, 0.035, 1.18), gold, translation=(0.0, 0.0, 0.13)))
    children.append(g.add_mesh_node("Sash", geom_box(0.08, 0.48, 0.03, 0.70), gold, translation=(0.1, 0.0, 0.16), rotation=rotation_axis("z", -0.22)))
    children.append(g.add_mesh_node("HaloRing", geom_cylinder(9, 0.22, 0.22, 0.03, 0.0), gold, translation=(0.0, 1.27, -0.06), rotation=rotation_axis("x", math.pi / 2)))
    children.append(g.add_mesh_node("HaloInner", geom_cylinder(9, 0.15, 0.15, 0.025, 0.0), gold, translation=(0.0, 1.27, -0.06), rotation=rotation_axis("x", math.pi / 2)))
    children.append(g.add_mesh_node("HaloCore", geom_octahedron(0.07), accent, translation=(0.0, 1.27, -0.06)))
    for index in range(4):
        angle = index * math.pi / 2.0 + math.pi / 4.0
        children.append(g.add_mesh_node(
            f"HaloRay{index + 1}",
            geom_octahedron(0.035),
            gold,
            translation=(math.cos(angle) * 0.235, 1.27 + math.sin(angle) * 0.235, -0.06),
            scale=(1.0, 1.0, 0.6),
        ))
    children.append(g.add_mesh_node("ArmL", geom_cylinder(5, 0.045, 0.035, 0.36, 0.0), primary, translation=(-0.23, 0.82, 0.02), rotation=rotation_axis("z", 0.75)))
    children.append(g.add_mesh_node("ArmR", geom_cylinder(5, 0.045, 0.035, 0.36, 0.0), secondary, translation=(0.23, 0.82, 0.02), rotation=rotation_axis("z", -0.75)))
    children.append(g.add_mesh_node("Staff", geom_cylinder(5, 0.024, 0.024, 1.25, 0.18), robe, translation=(0.32, 0.0, 0.10)))
    children.append(g.add_mesh_node("StaffBandA", geom_cylinder(5, 0.036, 0.036, 0.045, 1.08), gold, translation=(0.32, 0.0, 0.10)))
    children.append(g.add_mesh_node("StaffBandB", geom_cylinder(5, 0.036, 0.036, 0.045, 0.44), gold, translation=(0.32, 0.0, 0.10)))
    children.append(g.add_mesh_node("StaffOrb", geom_octahedron(0.09), accent, translation=(0.32, 1.50, 0.10)))
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.065), glow, translation=(0.32, 1.50, 0.10), scale=(1.0, 1.35, 1.0)))
    spin_children = []
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0
        spin_children.append(g.add_mesh_node(
            f"HaloMote{index + 1}",
            geom_octahedron(0.04),
            glow,
            translation=(math.cos(angle) * 0.30, 0.0, math.sin(angle) * 0.30),
        ))
    children.append(g.add_node("Spin", translation=(0.0, 1.27, -0.06), children=spin_children))
    root = g.add_node("RorghPilgrim", children=children)
    return g.finish(root)


def build_unwritten_draughtsman():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.8, 0.8, 0.8, 1.0))
    secondary = g.material("OwnerSecondary", (0.5, 0.5, 0.5, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    parchment = g.material("Parchment", (0.86, 0.80, 0.66, 1.0))
    ink = g.material("Ink", (0.10, 0.12, 0.18, 1.0))
    cyan = g.material("CyanGlow", (0.55, 0.88, 0.98, 1.0), (0.22, 0.48, 0.6))
    children = []
    children.append(g.add_mesh_node("LegL", geom_box(0.10, 0.40, 0.12, -0.20), ink, translation=(-0.10, 0.42, 0.0)))
    children.append(g.add_mesh_node("LegR", geom_box(0.10, 0.40, 0.12, -0.20), ink, translation=(0.10, 0.42, 0.0)))
    children.append(g.add_mesh_node("Cloak", geom_cylinder(6, 0.30, 0.15, 0.58, 0.40), primary))
    children.append(g.add_mesh_node("CloakHem", geom_box(0.08, 0.46, 0.03, 0.64), accent, translation=(0.0, 0.0, 0.19), rotation=rotation_axis("z", 0.18)))
    children.append(g.add_mesh_node("Collar", geom_box(0.36, 0.12, 0.24, 0.94), secondary))
    children.append(g.add_mesh_node("ChestGlyph", geom_box(0.14, 0.10, 0.035, 0.82), cyan, translation=(0.0, 0.0, 0.15)))
    children.append(g.add_mesh_node("Head", geom_octahedron(0.145), parchment, translation=(0.0, 1.08, 0.0), scale=(0.95, 1.05, 0.95)))
    children.append(g.add_mesh_node("InkBrow", geom_box(0.23, 0.045, 0.06, 1.10), ink, translation=(0.0, 0.0, 0.115)))
    children.append(g.add_mesh_node("HatBrim", geom_cylinder(8, 0.27, 0.25, 0.035, 1.17), primary))
    children.append(g.add_mesh_node("HatPeak", geom_cylinder(6, 0.17, 0.04, 0.18, 1.20), ink))
    children.append(g.add_mesh_node("HatBand", geom_cylinder(6, 0.172, 0.155, 0.04, 1.215), cyan))
    children.append(g.add_mesh_node("HatQuill", geom_octahedron(0.055), accent, translation=(0.16, 1.34, -0.03), scale=(0.6, 1.6, 0.6), rotation=rotation_axis("z", -0.35)))
    children.append(g.add_mesh_node("PageL", geom_box(0.18, 0.24, 0.025, 0.0), parchment, translation=(-0.30, 0.68, 0.06), rotation=rotation_axis("z", 0.35)))
    children.append(g.add_mesh_node("PageR", geom_box(0.16, 0.22, 0.025, 0.0), parchment, translation=(0.30, 0.68, 0.06), rotation=rotation_axis("z", -0.35)))
    children.append(g.add_mesh_node("PageGlyph", geom_box(0.06, 0.10, 0.035, 0.0), cyan, translation=(-0.30, 0.68, 0.08), rotation=rotation_axis("z", 0.35)))
    children.append(g.add_mesh_node("QuillShaft", geom_cylinder(5, 0.018, 0.012, 0.52, 0.70), accent, translation=(0.30, 0.0, 0.05), rotation=rotation_axis("x", -0.25)))
    children.append(g.add_mesh_node("QuillVane", geom_octahedron(0.075), parchment, translation=(0.255, 1.17, 0.02), scale=(0.45, 1.7, 0.8), rotation=rotation_axis("x", -0.25)))
    children.append(g.add_mesh_node("FrameShard", geom_octahedron(0.08), cyan, translation=(0.0, 1.42, -0.08), scale=(1.3, 0.45, 1.3)))
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.055), cyan, translation=(0.30, 1.30, 0.03), scale=(0.8, 1.3, 0.8)))
    children.append(g.add_mesh_node("BookStack", geom_box(0.24, 0.09, 0.18, 0.58), parchment, translation=(-0.02, 0.0, -0.20)))
    children.append(g.add_mesh_node("BookStackTop", geom_box(0.20, 0.07, 0.16, 0.64), ink, translation=(-0.02, 0.0, -0.20)))
    children.append(g.add_mesh_node("InkVial", geom_cylinder(5, 0.045, 0.035, 0.10, 0.0), ink, translation=(0.22, 0.50, -0.02)))
    spin_children = []
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0 + 0.4
        page_x, page_z = math.cos(angle) * 0.46, math.sin(angle) * 0.46
        spin_children.append(g.add_mesh_node(
            f"FloatingPage{index + 1}",
            geom_box(0.15, 0.022, 0.20, 0.0),
            parchment,
            translation=(page_x, (index - 1) * 0.09, page_z),
            rotation=rotation_axis("y", angle),
        ))
        spin_children.append(g.add_mesh_node(
            f"FloatingGlyph{index + 1}",
            geom_box(0.05, 0.028, 0.07, 0.0),
            cyan,
            translation=(page_x * 0.96, (index - 1) * 0.09 + 0.014, page_z * 0.96),
            rotation=rotation_axis("y", angle),
        ))
    children.append(g.add_node("Spin", translation=(0.0, 1.0, 0.0), children=spin_children))
    root = g.add_node("UnwrittenDraughtsman", children=children)
    return g.finish(root)


def build_earthans_chancery():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.78, 0.78, 0.78, 1.0))
    secondary = g.material("OwnerSecondary", (0.48, 0.48, 0.48, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    stone = g.material("Stone", (0.37, 0.36, 0.34, 1.0))
    porch = g.material("Porch", (0.78, 0.72, 0.62, 1.0))
    # Imperial lacquer vermilion, calibrated to read under ACES tonemapping (not pitch-black).
    roof = g.material("RoofLacquer", (0.64, 0.18, 0.14, 1.0))
    gold = g.material("Gold", (0.88, 0.72, 0.34, 1.0))
    jade = g.material("JadeTrim", (0.36, 0.63, 0.52, 1.0))
    glow = g.material("LanternGlow", (1.0, 0.86, 0.50, 1.0), (0.6, 0.42, 0.12))
    children = []
    children.append(g.add_mesh_node("Foundation", geom_box(3.24, 0.16, 3.24, 0.08), stone))
    children.append(g.add_mesh_node("FoundationTop", geom_box(3.0, 0.14, 3.0, 0.21), stone))
    children.append(g.add_mesh_node("FrontStairs", geom_box(1.5, 0.10, 0.42, 0.28), porch, translation=(0.0, 0.0, 1.28)))
    children.append(g.add_mesh_node("FrontStairsLow", geom_box(1.8, 0.08, 0.28, 0.12), stone, translation=(0.0, 0.0, 1.50)))
    children.append(g.add_mesh_node("Steps", geom_box(2.3, 0.24, 2.3, 0.38), porch))
    children.append(g.add_mesh_node("Hall", geom_box(1.86, 0.55, 1.86, 0.78), primary))
    children.append(g.add_mesh_node("HallTrim", geom_box(1.92, 0.08, 1.92, 1.02), accent))
    children.append(g.add_mesh_node("RoofLower", geom_box(2.3, 0.14, 2.3, 1.13), roof))
    children.append(g.add_mesh_node("EaveFront", geom_box(2.48, 0.07, 0.16, 1.08), gold, translation=(0.0, 0.0, 1.17)))
    children.append(g.add_mesh_node("EaveBack", geom_box(2.48, 0.07, 0.16, 1.08), gold, translation=(0.0, 0.0, -1.17)))
    children.append(g.add_mesh_node("EaveLeft", geom_box(0.16, 0.07, 2.48, 1.08), gold, translation=(-1.17, 0.0, 0.0)))
    children.append(g.add_mesh_node("EaveRight", geom_box(0.16, 0.07, 2.48, 1.08), gold, translation=(1.17, 0.0, 0.0)))
    for index, (cx, cz) in enumerate(((-1.02, -1.02), (1.02, -1.02), (1.02, 1.02), (-1.02, 1.02))):
        children.append(g.add_mesh_node(
            f"CornerPavilion{index + 1}",
            geom_cylinder(4, 0.34, 0.0, 0.26, 1.18),
            roof,
            translation=(cx, 0.0, cz),
            rotation=rotation_axis("y", math.pi / 4),
        ))
        children.append(g.add_mesh_node(
            f"CornerFinial{index + 1}",
            geom_octahedron(0.07),
            accent,
            translation=(cx, 1.50, cz),
        ))
    children.append(g.add_mesh_node("TierTwo", geom_box(1.34, 0.42, 1.34, 1.40), porch))
    children.append(g.add_mesh_node("TierTwoBand", geom_box(1.40, 0.07, 1.40, 1.72), jade))
    children.append(g.add_mesh_node("RoofMid", geom_box(1.84, 0.14, 1.84, 1.67), roof))
    children.append(g.add_mesh_node("RoofMidEave", geom_box(2.0, 0.06, 2.0, 1.62), gold))
    children.append(g.add_mesh_node("PyramidRoof", geom_cylinder(4, 1.10, 0.0, 0.62, 1.76), roof, rotation=rotation_axis("y", math.pi / 4)))
    children.append(g.add_mesh_node("RoofCollar", geom_cylinder(4, 0.46, 0.42, 0.10, 2.16), jade, rotation=rotation_axis("y", math.pi / 4)))
    children.append(g.add_mesh_node("Spire", geom_cylinder(6, 0.035, 0.07, 0.52, 2.34), accent))
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.16), glow, translation=(0.0, 2.94, 0.0)))
    for index, (sx, sz) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
        children.append(g.add_mesh_node(f"Column{index + 1}", geom_cylinder(8, 0.11, 0.09, 0.78, 0.26), porch, translation=(sx * 1.12, 0.0, sz * 1.12)))
        children.append(g.add_mesh_node(f"ColumnBase{index + 1}", geom_cylinder(8, 0.15, 0.13, 0.06, 0.22), stone, translation=(sx * 1.12, 0.0, sz * 1.12)))
        children.append(g.add_mesh_node(f"ColumnCap{index + 1}", geom_cylinder(8, 0.16, 0.16, 0.06, 1.04), accent, translation=(sx * 1.12, 0.0, sz * 1.12)))
        children.append(g.add_mesh_node(f"ColumnLantern{index + 1}", geom_octahedron(0.08), glow, translation=(sx * 1.12, 1.20, sz * 1.12)))
    children.append(g.add_mesh_node("DoorFrame", geom_box(0.54, 0.60, 0.08, 0.60), roof, translation=(0.0, 0.0, 1.0)))
    children.append(g.add_mesh_node("DoorGlow", geom_box(0.26, 0.32, 0.03, 0.64), accent, translation=(0.0, 0.0, 1.04)))
    children.append(g.add_mesh_node("DoorLanternL", geom_octahedron(0.07), glow, translation=(-0.42, 0.88, 1.04)))
    children.append(g.add_mesh_node("DoorLanternR", geom_octahedron(0.07), glow, translation=(0.42, 0.88, 1.04)))
    children.append(g.add_mesh_node("BannerL", geom_box(0.28, 0.52, 0.03, 1.59), accent, translation=(-1.05, 0.0, 0.55)))
    children.append(g.add_mesh_node("BannerR", geom_box(0.28, 0.52, 0.03, 1.59), accent, translation=(1.05, 0.0, 0.55)))
    children.append(g.add_mesh_node("BannerPoleL", geom_cylinder(5, 0.025, 0.03, 1.30, 0.50), gold, translation=(-1.05, 0.0, 0.55)))
    children.append(g.add_mesh_node("BannerPoleR", geom_cylinder(5, 0.025, 0.03, 1.30, 0.50), gold, translation=(1.05, 0.0, 0.55)))
    spin_children = []
    for index in range(4):
        angle = index * math.pi / 2.0
        spin_children.append(g.add_mesh_node(f"HaloOrb{index + 1}", geom_octahedron(0.075), glow, translation=(math.cos(angle) * 0.58, 0.0, math.sin(angle) * 0.58)))
    spin = g.add_node("Spin", translation=(0.0, 2.18, 0.0), children=spin_children)
    inner_children = []
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0 + 0.4
        inner_children.append(g.add_mesh_node(f"InnerOrb{index + 1}", geom_octahedron(0.055), accent, translation=(math.cos(angle) * 0.32, -0.08, math.sin(angle) * 0.32)))
    spin_inner = g.add_node("SpinInner", translation=(0.0, 2.18, 0.0), children=inner_children)
    children.extend([spin, spin_inner])
    root = g.add_node("EarthansChancery", children=children)
    return g.finish(root)


def build_choir_hearthroot():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.70, 0.72, 0.70, 1.0))
    secondary = g.material("OwnerSecondary", (0.45, 0.48, 0.45, 1.0))
    accent = g.material("OwnerAccent", (0.90, 0.82, 0.48, 1.0))
    bark = g.material("Bark", (0.30, 0.23, 0.17, 1.0))
    leaf = g.material("CanopyLeaf", (0.28, 0.52, 0.32, 1.0))
    leaf_light = g.material("CanopyLight", (0.52, 0.78, 0.48, 1.0))
    glow = g.material("SporeGlow", (0.70, 0.95, 0.74, 1.0), (0.28, 0.52, 0.30))
    children = []
    # Root buttresses and secondary root claws
    for index in range(4):
        angle = index * math.pi / 2.0 + math.pi / 4.0
        children.append(g.add_mesh_node(
            f"Root{index + 1}",
            geom_box(0.30, 0.30, 1.05, 0.15),
            bark,
            translation=(math.cos(angle) * 0.78, 0.0, math.sin(angle) * 0.78),
            rotation=rotation_axis("y", -angle),
        ))
    for index in range(4):
        angle = index * math.pi / 2.0
        children.append(g.add_mesh_node(
            f"RootClaw{index + 1}",
            geom_cylinder(4, 0.12, 0.05, 0.72, 0.0),
            bark,
            translation=(math.cos(angle) * 0.72, 0.04, math.sin(angle) * 0.72),
            rotation=rotation_axis("y", -angle + math.pi / 2),
        ))
    children.append(g.add_mesh_node("BaseMound", geom_cylinder(9, 1.22, 0.82, 0.30, 0.0), primary))
    children.append(g.add_mesh_node("Trunk", geom_cylinder(8, 0.56, 0.34, 1.30, 0.24), bark))
    for index in range(4):
        angle = index * math.pi / 2.0 + 0.4
        children.append(g.add_mesh_node(
            f"BarkRidge{index + 1}",
            geom_box(0.13, 1.05, 0.11, 0.82),
            bark,
            translation=(math.cos(angle) * 0.44, 0.0, math.sin(angle) * 0.44),
            rotation=rotation_axis("y", -angle),
        ))
    children.append(g.add_mesh_node("TrunkKnot", geom_octahedron(0.24), secondary, translation=(0.0, 0.86, 0.40), scale=(1.2, 0.9, 0.6)))
    children.append(g.add_mesh_node("CanopyLower", geom_cylinder(9, 0.88, 0.42, 0.34, 1.44), leaf))
    children.append(g.add_mesh_node("CanopyMid", geom_cylinder(8, 0.64, 0.30, 0.34, 1.76), leaf_light))
    children.append(g.add_mesh_node("CanopyTop", geom_cylinder(7, 0.42, 0.0, 0.44, 2.08), secondary))
    for index in range(4):
        angle = index * math.pi / 2.0 + 0.2
        children.append(g.add_mesh_node(
            f"LeafCluster{index + 1}",
            geom_octahedron(0.22),
            leaf_light if index % 2 == 0 else leaf,
            translation=(math.cos(angle) * 0.60, 1.86, math.sin(angle) * 0.60),
            scale=(1.25, 0.55, 1.25),
        ))
    children.append(g.add_mesh_node("HeartBloom", geom_octahedron(0.22), accent, translation=(0.0, 2.58, 0.0), scale=(1.0, 1.25, 1.0)))
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.085), glow, translation=(0.0, 2.70, 0.0), scale=(0.9, 1.4, 0.9)))
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0
        children.append(g.add_mesh_node(
            f"Branch{index + 1}",
            geom_cylinder(5, 0.10, 0.05, 0.82, 1.34),
            bark,
            translation=(math.cos(angle) * 0.44, 0.0, math.sin(angle) * 0.44),
            rotation=rotation_axis("z", math.cos(angle) * 0.45),
        ))
        children.append(g.add_mesh_node(
            f"BranchLeaf{index + 1}",
            geom_octahedron(0.24),
            leaf_light,
            translation=(math.cos(angle) * 0.86, 2.04, math.sin(angle) * 0.86),
            scale=(1.3, 0.6, 1.3),
        ))
        children.append(g.add_mesh_node(
            f"HangingPod{index + 1}",
            geom_octahedron(0.10),
            glow,
            translation=(math.cos(angle) * 0.86, 1.60, math.sin(angle) * 0.86),
            scale=(0.8, 1.5, 0.8),
        ))
        children.append(g.add_mesh_node(
            f"HangingVine{index + 1}",
            geom_cylinder(4, 0.022, 0.018, 0.44, 2.30),
            leaf,
            translation=(math.cos(angle) * 0.86, 0.0, math.sin(angle) * 0.86),
        ))
    for index in range(3):
        angle = index * math.pi * 2.0 / 3.0 + 0.6
        px, pz = math.cos(angle) * 0.82, math.sin(angle) * 0.82
        children.append(g.add_mesh_node(f"MushroomStem{index + 1}", geom_cylinder(5, 0.04, 0.03, 0.14, 0.10), leaf, translation=(px, 0.0, pz)))
        children.append(g.add_mesh_node(f"MushroomCap{index + 1}", geom_octahedron(0.09), accent, translation=(px, 0.26, pz), scale=(1.2, 0.5, 1.2)))
    spin_children = []
    for index in range(5):
        angle = index * 2.0 * math.pi / 5.0
        spin_children.append(g.add_mesh_node(f"Spore{index + 1}", geom_octahedron(0.055), glow, translation=(math.cos(angle) * 0.72, 0.0, math.sin(angle) * 0.72)))
    children.append(g.add_node("Spin", translation=(0.0, 2.06, 0.0), children=spin_children))
    inner_children = []
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0 + 0.5
        inner_children.append(g.add_mesh_node(f"InnerSpore{index + 1}", geom_octahedron(0.045), accent, translation=(math.cos(angle) * 0.36, 0.28, math.sin(angle) * 0.36)))
    children.append(g.add_node("SpinInner", translation=(0.0, 2.06, 0.0), children=inner_children))
    root = g.add_node("ChoirHearthroot", children=children)
    return g.finish(root)


def build_rorgh_reliquary():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.74, 0.74, 0.74, 1.0))
    secondary = g.material("OwnerSecondary", (0.46, 0.46, 0.46, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    porcelain = g.material("Porcelain", (0.90, 0.86, 0.76, 1.0))
    stone = g.material("DarkStone", (0.13, 0.14, 0.18, 1.0))
    gold = g.material("Gold", (0.86, 0.70, 0.34, 1.0))
    glow = g.material("RelicGlow", (1.0, 0.86, 0.50, 1.0), (0.55, 0.40, 0.12))
    children = []
    children.append(g.add_mesh_node("StepApron", geom_cylinder(8, 1.56, 1.50, 0.05, 0.0), stone))
    children.append(g.add_mesh_node("StepLow", geom_cylinder(8, 1.42, 1.36, 0.16, 0.03), stone))
    children.append(g.add_mesh_node("StepHigh", geom_cylinder(8, 1.14, 1.04, 0.18, 0.18), primary))
    children.append(g.add_mesh_node("GoldTrim", geom_cylinder(8, 1.06, 1.02, 0.07, 0.36), gold))
    for index in range(6):
        angle = index * math.pi / 3.0
        px, pz = math.cos(angle) * 0.78, math.sin(angle) * 0.78
        children.append(g.add_mesh_node(f"ColumnBase{index + 1}", geom_cylinder(6, 0.14, 0.12, 0.08, 0.42), gold, translation=(px, 0.0, pz)))
        children.append(g.add_mesh_node(f"Column{index + 1}", geom_cylinder(6, 0.10, 0.08, 1.18, 0.50), porcelain, translation=(px, 0.0, pz)))
        children.append(g.add_mesh_node(f"ColumnCap{index + 1}", geom_box(0.20, 0.10, 0.20, 1.70), gold, translation=(px, 0.0, pz)))
        # Flying buttress and finial on each column
        bx, bz = math.cos(angle) * 1.08, math.sin(angle) * 1.08
        children.append(g.add_mesh_node(
            f"Buttress{index + 1}",
            geom_box(0.13, 0.86, 0.14, 0.72),
            porcelain,
            translation=(bx, 0.0, bz),
            rotation=rotation_axis("y", -angle),
        ))
        children.append(g.add_mesh_node(
            f"ButtressFinial{index + 1}",
            geom_octahedron(0.075),
            gold,
            translation=(math.cos(angle) * 1.12, 1.20, math.sin(angle) * 1.12),
            scale=(0.8, 1.3, 0.8),
        ))
        # Hanging lamp between columns
        lx, lz = math.cos(angle + math.pi / 6) * 0.84, math.sin(angle + math.pi / 6) * 0.84
        children.append(g.add_mesh_node(f"ColumnLamp{index + 1}", geom_octahedron(0.05), glow, translation=(lx, 1.64, lz)))
    children.append(g.add_mesh_node("CanopyRing", geom_cylinder(8, 0.98, 0.80, 0.20, 1.76), stone))
    children.append(g.add_mesh_node("CanopyGoldBand", geom_cylinder(8, 0.92, 0.90, 0.06, 1.88), gold))
    children.append(g.add_mesh_node("CanopyDome", geom_cylinder(8, 0.62, 0.20, 0.24, 1.98), porcelain))
    children.append(g.add_mesh_node("CanopyFinial", geom_octahedron(0.09), gold, translation=(0.0, 2.24, 0.0), scale=(0.8, 1.5, 0.8)))
    children.append(g.add_mesh_node("InnerSanctum", geom_cylinder(6, 0.46, 0.36, 0.70, 0.42), secondary))
    children.append(g.add_mesh_node("RelicDais", geom_cylinder(8, 0.34, 0.28, 0.16, 0.38), porcelain))
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.32), glow, translation=(0.0, 1.42, 0.0), scale=(1.0, 1.35, 1.0)))
    children.append(g.add_mesh_node("RelicCageA", geom_cylinder(6, 0.44, 0.44, 0.04, 0.0), gold, translation=(0.0, 1.42, 0.0), rotation=rotation_axis("x", math.pi / 2)))
    children.append(g.add_mesh_node("RelicCageB", geom_cylinder(6, 0.44, 0.44, 0.04, 0.0), gold, translation=(0.0, 1.42, 0.0), rotation=rotation_axis("z", math.pi / 2)))
    children.append(g.add_mesh_node("RelicCageC", geom_cylinder(6, 0.36, 0.36, 0.035, 0.0), accent, translation=(0.0, 1.42, 0.0)))
    children.append(g.add_mesh_node("EntryArchL", geom_box(0.18, 0.86, 0.24, 0.88), porcelain, translation=(-0.52, 0.0, 1.04)))
    children.append(g.add_mesh_node("EntryArchR", geom_box(0.18, 0.86, 0.24, 0.88), porcelain, translation=(0.52, 0.0, 1.04)))
    children.append(g.add_mesh_node("EntryLintel", geom_box(1.24, 0.20, 0.28, 1.36), gold, translation=(0.0, 0.0, 1.04)))
    children.append(g.add_mesh_node("EntryCrest", geom_octahedron(0.10), accent, translation=(0.0, 1.52, 1.04), scale=(1.2, 0.7, 0.6)))
    for index, (sx, sz) in enumerate(((-0.78, 1.18), (0.78, 1.18))):
        children.append(g.add_mesh_node(f"EntryLantern{index + 1}", geom_octahedron(0.07), glow, translation=(sx, 1.18, sz)))
    children.append(g.add_mesh_node("EntryStep", geom_box(1.42, 0.10, 0.34, 0.05), stone, translation=(0.0, 0.0, 1.22)))
    spin_children = []
    for index in range(4):
        angle = index * math.pi / 2.0
        spin_children.append(g.add_mesh_node(f"LatticeChip{index + 1}", geom_octahedron(0.07), accent, translation=(math.cos(angle) * 0.62, 0.0, math.sin(angle) * 0.62)))
    children.append(g.add_node("Spin", translation=(0.0, 2.22, 0.0), children=spin_children))
    inner_children = []
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0 + 0.5
        inner_children.append(g.add_mesh_node(f"InnerChip{index + 1}", geom_octahedron(0.05), gold, translation=(math.cos(angle) * 0.34, 0.0, math.sin(angle) * 0.34)))
    children.append(g.add_node("SpinInner", translation=(0.0, 2.22, 0.0), children=inner_children))
    root = g.add_node("RorghReliquary", children=children)
    return g.finish(root)


def build_unwritten_scriptorium():
    g = GltfBuilder()
    primary = g.material("OwnerPrimary", (0.78, 0.78, 0.78, 1.0))
    secondary = g.material("OwnerSecondary", (0.48, 0.48, 0.48, 1.0))
    accent = g.material("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
    parchment = g.material("Parchment", (0.86, 0.80, 0.66, 1.0))
    ink = g.material("Ink", (0.11, 0.13, 0.19, 1.0))
    stone = g.material("Stone", (0.42, 0.40, 0.38, 1.0))
    cyan = g.material("CyanGlow", (0.55, 0.88, 0.98, 1.0), (0.22, 0.48, 0.6))
    children = []
    children.append(g.add_mesh_node("OuterPlinth", geom_box(3.30, 0.10, 3.30, 0.05), ink))
    children.append(g.add_mesh_node("Foundation", geom_box(2.9, 0.18, 2.9, 0.18), stone))
    children.append(g.add_mesh_node("Step", geom_box(2.2, 0.16, 2.2, 0.35), primary))
    children.append(g.add_mesh_node("FrontStairA", geom_box(1.36, 0.10, 0.30, 0.18), parchment, translation=(0.0, 0.0, 1.34)))
    children.append(g.add_mesh_node("FrontStairB", geom_box(1.10, 0.10, 0.24, 0.30), parchment, translation=(0.0, 0.0, 1.24)))
    for index, (sx, sz) in enumerate(((-0.58, -0.46), (0.58, -0.46), (0.58, 0.46), (-0.58, 0.46))):
        children.append(g.add_mesh_node(f"DeskLeg{index + 1}", geom_box(0.12, 0.44, 0.12, 0.58), ink, translation=(sx, 0.0, sz)))
    children.append(g.add_mesh_node("DeskMass", geom_box(1.36, 0.48, 1.20, 0.66), secondary))
    children.append(g.add_mesh_node("DeskTop", geom_box(1.62, 0.12, 1.42, 0.98), parchment))
    children.append(g.add_mesh_node("DeskTrim", geom_box(1.70, 0.05, 0.10, 1.03), ink, translation=(0.0, 0.0, 0.68)))
    children.append(g.add_mesh_node("InkPool", geom_cylinder(8, 0.32, 0.26, 0.10, 1.04), ink, translation=(0.0, 0.0, 0.0)))
    children.append(g.add_mesh_node("InkPoolRim", geom_cylinder(8, 0.36, 0.34, 0.035, 1.04), accent, translation=(0.0, 0.0, 0.0)))
    children.append(g.add_mesh_node("Glow", geom_octahedron(0.12), cyan, translation=(0.0, 1.20, 0.0), scale=(1.2, 0.5, 1.2)))
    # Slanted folio towers with banded spines
    children.append(g.add_mesh_node("FolioTowerL", geom_box(0.64, 1.52, 0.62, 0.76), primary, translation=(-0.84, 0.0, -0.54), rotation=rotation_axis("y", 0.25)))
    children.append(g.add_mesh_node("FolioBandL", geom_box(0.70, 0.07, 0.68, 1.10), ink, translation=(-0.84, 0.0, -0.54), rotation=rotation_axis("y", 0.25)))
    children.append(g.add_mesh_node("FolioTowerR", geom_box(0.56, 1.26, 0.56, 0.63), secondary, translation=(0.74, 0.0, -0.62), rotation=rotation_axis("y", -0.2)))
    children.append(g.add_mesh_node("FolioBandR", geom_box(0.62, 0.07, 0.62, 1.04), ink, translation=(0.74, 0.0, -0.62), rotation=rotation_axis("y", -0.2)))
    children.append(g.add_mesh_node("FolioTowerC", geom_box(0.46, 1.72, 0.46, 0.86), secondary, translation=(0.02, 0.0, -0.82)))
    children.append(g.add_mesh_node("FolioBandC", geom_box(0.52, 0.08, 0.52, 1.36), accent, translation=(0.02, 0.0, -0.82)))
    children.append(g.add_mesh_node("FolioCapC", geom_octahedron(0.12), parchment, translation=(0.02, 1.78, -0.82), scale=(1.2, 0.5, 1.2)))
    # Side book stacks
    stack_specs = [
        (-1.08, 0.04, 0.34, 0.62, 0.42, parchment),
        (1.08, 0.10, 0.40, 0.74, 0.38, secondary),
    ]
    for stack_index, (sx, sz, w, h, d, mat) in enumerate(stack_specs):
        base_y = 0.10
        for layer in range(3):
            lh = h / 3.0
            children.append(g.add_mesh_node(
                f"BookStack{stack_index + 1}_{layer + 1}",
                geom_box(w * (1.0 - layer * 0.08), lh * 0.82, d, 0.0),
                mat if layer != 1 else ink,
                translation=(sx, base_y + lh * (layer + 0.5), sz),
                rotation=rotation_axis("y", (layer - 1) * 0.12 + stack_index * 0.2),
            ))
    # Slanted page slabs and glyph strips
    children.append(g.add_mesh_node("PageSlabA", geom_box(0.92, 0.06, 0.66, 0.0), parchment, translation=(0.10, 1.12, 0.34), rotation=rotation_axis("x", -0.18)))
    children.append(g.add_mesh_node("PageSlabB", geom_box(0.82, 0.06, 0.56, 0.0), parchment, translation=(-0.18, 1.38, 0.22), rotation=rotation_axis("x", -0.28)))
    children.append(g.add_mesh_node("PageSlabC", geom_box(0.62, 0.05, 0.46, 0.0), parchment, translation=(-0.32, 1.62, 0.16), rotation=rotation_axis("x", -0.32)))
    children.append(g.add_mesh_node("PageGlyphA", geom_box(0.26, 0.04, 0.22, 0.0), cyan, translation=(0.10, 1.16, 0.36), rotation=rotation_axis("x", -0.18)))
    children.append(g.add_mesh_node("PageGlyphB", geom_box(0.20, 0.04, 0.16, 0.0), accent, translation=(-0.18, 1.42, 0.24), rotation=rotation_axis("x", -0.28)))
    # Quill spires
    children.append(g.add_mesh_node("QuillSpire", geom_cylinder(5, 0.025, 0.012, 1.50, 0.44), ink, translation=(0.46, 0.0, 0.42), rotation=rotation_axis("x", -0.15)))
    children.append(g.add_mesh_node("QuillTip", geom_octahedron(0.12), accent, translation=(0.46, 2.04, 0.20), scale=(0.6, 1.5, 0.6)))
    children.append(g.add_mesh_node("QuillSpireL", geom_cylinder(5, 0.022, 0.010, 1.16, 0.48), ink, translation=(-0.56, 0.0, 0.50), rotation=rotation_axis("x", -0.12)))
    children.append(g.add_mesh_node("QuillTipL", geom_octahedron(0.11), cyan, translation=(-0.56, 1.66, 0.32), scale=(0.55, 1.45, 0.55)))
    # Frame posts and lintel ring
    for index, (bx, bz) in enumerate(((-1.25, 0.0), (1.25, 0.0), (0.0, -1.25), (0.0, 1.25))):
        children.append(g.add_mesh_node(f"FrameBar{index + 1}", geom_box(0.08, 1.28, 0.08, 0.84), cyan, translation=(bx, 0.0, bz)))
    for index, (bx, bz) in enumerate(((-1.25, -1.25), (1.25, -1.25), (1.25, 1.25), (-1.25, 1.25))):
        children.append(g.add_mesh_node(f"FramePost{index + 1}", geom_box(0.07, 1.62, 0.07, 0.94), cyan, translation=(bx, 0.0, bz)))
    children.append(g.add_mesh_node("FrameTopX", geom_box(2.56, 0.07, 0.07, 1.72), cyan, translation=(0.0, 0.0, -1.25)))
    children.append(g.add_mesh_node("FrameTopZ", geom_box(0.07, 0.07, 2.56, 1.72), cyan, translation=(-1.25, 0.0, 0.0)))
    spin_children = []
    for index in range(6):
        angle = index * math.pi / 3.0 + 0.4
        spin_children.append(g.add_mesh_node(
            f"FloatingPage{index + 1}",
            geom_box(0.20, 0.025, 0.26, 0.0),
            parchment,
            translation=(math.cos(angle) * 0.74, (index % 3 - 1) * 0.12, math.sin(angle) * 0.74),
            rotation=rotation_axis("y", angle),
        ))
    children.append(g.add_node("Spin", translation=(0.0, 1.68, 0.0), children=spin_children))
    inner_children = []
    for index in range(3):
        angle = index * 2.0 * math.pi / 3.0 + 0.9
        inner_children.append(g.add_mesh_node(
            f"InnerGlyph{index + 1}",
            geom_box(0.14, 0.025, 0.10, 0.0),
            cyan if index % 2 == 0 else accent,
            translation=(math.cos(angle) * 0.38, index * 0.06, math.sin(angle) * 0.38),
            rotation=rotation_axis("y", angle),
        ))
    children.append(g.add_node("SpinInner", translation=(0.0, 1.68, 0.0), children=inner_children))
    root = g.add_node("UnwrittenScriptorium", children=children)
    return g.finish(root)


class ModelKit:
    def __init__(self, race):
        self.g = GltfBuilder()
        self.race = race
        # Owner* materials are tinted per player at runtime.
        self.mat("OwnerPrimary", (0.78, 0.78, 0.78, 1.0))
        self.mat("OwnerSecondary", (0.5, 0.5, 0.5, 1.0))
        self.mat("OwnerAccent", (0.92, 0.8, 0.42, 1.0))
        if race == "earthans":
            self.mat("Stone", (0.37, 0.36, 0.34, 1.0))
            self.mat("Porch", (0.78, 0.72, 0.62, 1.0))
            self.mat("Wood", (0.34, 0.24, 0.16, 1.0))
            self.mat("Jade", (0.36, 0.63, 0.52, 1.0))
            self.mat("Lacquer", (0.64, 0.18, 0.14, 1.0))
            self.mat("Metal", (0.55, 0.58, 0.63, 1.0))
            self.mat("Glow", (1.0, 0.86, 0.5, 1.0), (0.6, 0.42, 0.12))
            self.mat("Skin", (0.78, 0.58, 0.44, 1.0))
            self.mat("Cloth", (0.52, 0.54, 0.58, 1.0))
        elif race == "choir":
            self.mat("Bark", (0.30, 0.23, 0.17, 1.0))
            self.mat("Stem", (0.30, 0.46, 0.24, 1.0))
            self.mat("Leaf", (0.28, 0.52, 0.32, 1.0))
            self.mat("LeafLight", (0.52, 0.78, 0.48, 1.0))
            self.mat("Cap", (0.64, 0.36, 0.28, 1.0))
            self.mat("Shell", (0.36, 0.32, 0.28, 1.0))
            self.mat("Glow", (0.70, 0.95, 0.74, 1.0), (0.28, 0.52, 0.30))
            self.mat("Teeth", (0.93, 0.90, 0.80, 1.0))
        elif race == "rorgh":
            self.mat("Porcelain", (0.90, 0.86, 0.76, 1.0))
            self.mat("Gold", (0.86, 0.70, 0.34, 1.0))
            self.mat("DarkStone", (0.13, 0.14, 0.18, 1.0))
            self.mat("Robe", (0.20, 0.19, 0.23, 1.0))
            self.mat("Glass", (0.22, 0.24, 0.33, 1.0))
            self.mat("Glow", (1.0, 0.86, 0.50, 1.0), (0.55, 0.40, 0.12))
        else:
            self.mat("Parchment", (0.86, 0.80, 0.66, 1.0))
            self.mat("Ink", (0.11, 0.13, 0.19, 1.0))
            self.mat("Cyan", (0.55, 0.88, 0.98, 1.0), (0.22, 0.48, 0.6))
            self.mat("Stone", (0.42, 0.40, 0.38, 1.0))
            self.mat("Crimson", (0.72, 0.24, 0.22, 1.0), (0.2, 0.04, 0.04))
            self.mat("Pale", (0.93, 0.90, 0.80, 1.0))

    def mat(self, name, color=None, emissive=None):
        if color is None:
            if name in self.g.material_index:
                return self.g.material_index[name]
            return self.g.material(name, (0.5, 0.5, 0.5, 1.0))
        return self.g.material(name, color, emissive if emissive is not None else None)

    def box(self, name, size, pos, material="OwnerPrimary", rot=None):
        w, h, d = size
        return self.g.add_mesh_node(name, geom_box(w, h, d, 0.0), self.mat(material), translation=pos, rotation=rot)

    def wedge(self, name, size, pos, material="OwnerPrimary", rot=None):
        w, h, d = size
        return self.g.add_mesh_node(name, geom_wedge(w, h, d), self.mat(material), translation=pos, rotation=rot)

    def cyl(self, name, segments, r0, r1, h, pos, material="OwnerPrimary", rot=None, scale=None):
        return self.g.add_mesh_node(name, geom_cylinder(segments, r0, r1, h, 0.0), self.mat(material), translation=pos, rotation=rot, scale=scale)

    def octa(self, name, radius, pos, material="OwnerPrimary", scale=None, rot=None):
        return self.g.add_mesh_node(name, geom_octahedron(radius), self.mat(material), translation=pos, scale=scale, rotation=rot)

    def group(self, name, children, pos=None, rot=None, scale=None):
        return self.g.add_node(name, children=children, translation=pos, rotation=rot, scale=scale)

    def leg_pair(self, children, y, x_sep, height, width, depth, material, z=0.0):
        for side, name in ((-1, "LegL"), (1, "LegR")):
            node_children = []
            node_children.append(self.box(f"{name}Mesh", (width, height, depth), (0.0, -height * 0.5, 0.0), material))
            children.append(self.g.add_node(name, translation=(side * x_sep, y, z), children=node_children))

    def leg_sides(self, children, y, x_sep, height, width, depth, material, front_z, back_z, foot_material=None, foot_h=None):
        for side, name in ((-1, "LegL"), (1, "LegR")):
            node_children = []
            for tag, z in (("F", front_z), ("B", back_z)):
                node_children.append(self.box(f"{name}{tag}Leg", (width, height, depth), (0.0, -height * 0.5, z), material))
                if foot_material:
                    node_children.append(self.box(f"{name}{tag}Foot", (width * 1.15, foot_h or 0.07, depth * 1.2), (0.0, -height + 0.035, z + 0.02), foot_material))
            children.append(self.g.add_node(name, translation=(side * x_sep, y, 0.0), children=node_children))

    def wing_pair(self, children, span, depth, y, material, sweep=0.25, trim=None, feathers=0, feather_material=None, z=0.0, names=("LegL", "LegR"), thickness=0.05):
        for side, name in ((-1, names[0]), (1, names[1])):
            node_children = []
            # Wings extend outward from origin; rotating the node around Z flaps them.
            node_children.append(self.box(f"{name}Inner", (span * 0.46, thickness, depth), (side * span * 0.24, 0.0, -sweep * 0.15), material, rot=rotation_axis("y", side * 0.12)))
            node_children.append(self.box(f"{name}Mid", (span * 0.34, thickness * 0.9, depth * 0.78), (side * span * 0.60, 0.0, -sweep * 0.45), material, rot=rotation_axis("y", side * 0.26)))
            node_children.append(self.box(f"{name}Tip", (span * 0.26, thickness * 0.8, depth * 0.52), (side * span * 0.88, 0.0, -sweep * 0.85), material, rot=rotation_axis("y", side * 0.42)))
            if trim:
                node_children.append(self.box(f"{name}Spar", (span * 0.90, thickness * 1.3, 0.055), (side * span * 0.50, 0.02, -sweep * 0.22 + depth * 0.33), trim, rot=rotation_axis("y", side * 0.22)))
            fm = feather_material or material
            for i in range(feathers):
                t = (i + 0.5) / max(1, feathers)
                node_children.append(self.box(
                    f"{name}Feather{i + 1}",
                    (span * 0.17, thickness * 0.7, depth * 0.42),
                    (side * span * (0.22 + 0.64 * t), -0.02, -sweep * (0.45 + 0.55 * t) - depth * 0.26),
                    fm,
                    rot=rotation_axis("y", side * (0.18 + 0.30 * t)),
                ))
            children.append(self.g.add_node(name, translation=(0.0, y, z), children=node_children))

    def spin_node(self, children, y, orb_specs, orbit=0.0, name="Spin", x=0.0, z=0.0):
        node_children = []
        for index, spec in enumerate(orb_specs):
            kind = spec[0]
            spec_name = spec[1]
            if kind == "octa":
                _, _, radius, material, angle, radius_orbit, scale = spec[:7]
                y_off = spec[7] if len(spec) > 7 else 0.0
                rot = spec[8] if len(spec) > 8 else None
                node_children.append(self.octa(spec_name, radius, (math.cos(angle) * radius_orbit, y_off, math.sin(angle) * radius_orbit), material, scale=scale, rot=rot))
            elif kind == "box":
                _, _, size, material, angle, radius_orbit, rot = spec[:7]
                y_off = spec[7] if len(spec) > 7 else 0.0
                node_children.append(self.box(spec_name, size, (math.cos(angle) * radius_orbit, y_off, math.sin(angle) * radius_orbit), material, rot=rot))
            elif kind == "cyl":
                _, _, segments, r0, r1, h, material, angle, radius_orbit = spec[:9]
                y_off = spec[9] if len(spec) > 9 else 0.0
                node_children.append(self.cyl(spec_name, segments, r0, r1, h, (math.cos(angle) * radius_orbit, y_off, math.sin(angle) * radius_orbit), material))
        children.append(self.g.add_node(name, translation=(x, y, z), children=node_children))
        return len(children) - 1

def build_humanoid_variant(race, local, scale=1.0, flags=None):
    kit = ModelKit(race)
    flags = flags or {}
    g = kit.g
    children = []
    s = scale
    bulk = flags.get("bulk", 1.0)
    # Body/armor colors follow race conventions while Owner* carries team identity.
    arm_mat = {"earthans": "Cloth", "choir": "Stem", "rorgh": "Porcelain", "unwritten": "Ink"}[race]
    head_mat = {"earthans": "Skin", "choir": "Stem", "rorgh": "Porcelain", "unwritten": "Parchment"}[race]
    leg_mat = {"earthans": "Wood", "choir": "Stem", "rorgh": "Robe", "unwritten": "Ink"}[race]
    boot_mat = {"earthans": "Lacquer", "choir": "Bark", "rorgh": "DarkStone", "unwritten": "Ink"}[race]
    slit_mat = {"earthans": "Lacquer", "choir": "Bark", "rorgh": "DarkStone", "unwritten": "Ink"}[race]
    leg_h = 0.44 * s
    torso_y = 0.70 * s
    for side, name in ((-1, "LegL"), (1, "LegR")):
        node_children = [
            kit.box(f"{name}Mesh", (0.12 * s * bulk, leg_h * 0.86, 0.15 * s), (0.0, -leg_h * 0.43, 0.0), leg_mat),
            kit.box(f"{name}Foot", (0.17 * s * bulk, 0.10 * s, 0.25 * s), (0.0, -leg_h + 0.05 * s, 0.04 * s), boot_mat),
        ]
        children.append(g.add_node(name, translation=(side * 0.12 * s * bulk, 0.46 * s, 0.0), children=node_children))
    if race == "choir":
        children.append(kit.cyl("Torso", 7, 0.24 * s * bulk, 0.17 * s, 0.38 * s, (0.0, 0.38 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("Chest", (0.30 * s * bulk, 0.22 * s, 0.18 * s), (0.0, 0.74 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("ChestBand", (0.32 * s * bulk, 0.06 * s, 0.20 * s), (0.0, 0.66 * s, 0.0), "OwnerAccent"))
        children.append(kit.octa("LeafMantleL", 0.13 * s, (-0.20 * s * bulk, 0.88 * s, -0.02 * s), "LeafLight", scale=(1.3, 0.45, 0.9), rot=rotation_axis("z", 0.35)))
        children.append(kit.octa("LeafMantleR", 0.13 * s, (0.20 * s * bulk, 0.88 * s, -0.02 * s), "LeafLight", scale=(1.3, 0.45, 0.9), rot=rotation_axis("z", -0.35)))
        children.append(kit.octa("BackPod", 0.12 * s, (0.0, 0.78 * s, -0.20 * s), "Cap", scale=(0.85, 1.3, 0.85)))
    else:
        children.append(kit.box("Torso", (0.42 * s * bulk, 0.44 * s, 0.26 * s), (0.0, torso_y, 0.0), "OwnerPrimary"))
        children.append(kit.box("ChestArmor", (0.34 * s * bulk, 0.18 * s, 0.29 * s), (0.0, torso_y + 0.08 * s, 0.01 * s), "OwnerSecondary"))
        children.append(kit.box("Belt", (0.44 * s * bulk, 0.07 * s, 0.29 * s), (0.0, torso_y - 0.20 * s, 0.0), "OwnerAccent"))
    if race == "earthans":
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Shoulder{tag}", (0.17 * s, 0.10 * s, 0.24 * s), (side * 0.29 * s * bulk, 0.90 * s, 0.0), "OwnerSecondary", rot=rotation_axis("z", side * 0.18)))
            children.append(kit.box(f"ShoulderTrim{tag}", (0.18 * s, 0.035 * s, 0.25 * s), (side * 0.30 * s * bulk, 0.95 * s, 0.0), "OwnerAccent", rot=rotation_axis("z", side * 0.18)))
        children.append(kit.octa("ChestCharm", 0.055 * s, (0.0, 0.72 * s, 0.155 * s), "Jade", scale=(0.85, 1.2, 0.6)))
    elif race == "rorgh":
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Pauldron{tag}", (0.19 * s * bulk, 0.12 * s, 0.26 * s), (side * 0.27 * s * bulk, 0.90 * s, 0.0), "Porcelain", rot=rotation_axis("z", side * 0.15)))
            children.append(kit.box(f"PauldronTrim{tag}", (0.20 * s * bulk, 0.04 * s, 0.27 * s), (side * 0.28 * s * bulk, 0.95 * s, 0.0), "Gold", rot=rotation_axis("z", side * 0.15)))
        children.append(kit.box("Tabard", (0.09 * s, 0.34 * s, 0.025 * s), (0.0, 0.68 * s, 0.145 * s), "Gold"))
        children.append(kit.box("RobeHemL", (0.04 * s, 0.26 * s, 0.03 * s), (-0.10 * s, 0.42 * s, 0.15 * s), "Gold"))
        children.append(kit.box("RobeHemR", (0.04 * s, 0.26 * s, 0.03 * s), (0.10 * s, 0.42 * s, 0.15 * s), "Gold"))
    elif race == "unwritten":
        children.append(kit.box("Collar", (0.40 * s * bulk, 0.10 * s, 0.22 * s), (0.0, 0.91 * s, 0.0), "Ink"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"PageEpaulette{tag}", (0.14 * s, 0.045 * s, 0.22 * s), (side * 0.30 * s * bulk, 0.94 * s, 0.0), "Parchment", rot=rotation_axis("z", side * 0.25)))
    children.append(kit.octa("Head", 0.16 * s, (0.0, 1.04 * s, 0.0), head_mat, scale=(1.0, 1.05, 0.95)))
    if race == "earthans":
        children.append(kit.box("Visor", (0.23 * s, 0.055 * s, 0.05 * s), (0.0, 1.07 * s, 0.13 * s), "OwnerAccent"))
        children.append(kit.box("Brow", (0.20 * s, 0.035 * s, 0.045 * s), (0.0, 1.12 * s, 0.125 * s), "Lacquer"))
    elif race == "choir":
        children.append(kit.octa("EyeGlowL", 0.032 * s, (-0.06 * s, 1.08 * s, 0.13 * s), "Glow"))
        children.append(kit.octa("EyeGlowR", 0.032 * s, (0.06 * s, 1.08 * s, 0.13 * s), "Glow"))
        children.append(kit.octa("CheekLeafL", 0.075 * s, (-0.13 * s, 1.00 * s, 0.08 * s), "LeafLight", scale=(1.0, 0.55, 0.7)))
        children.append(kit.octa("CheekLeafR", 0.075 * s, (0.13 * s, 1.00 * s, 0.08 * s), "LeafLight", scale=(1.0, 0.55, 0.7)))
    elif race == "rorgh":
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MaskSlit{tag}", (0.026 * s, 0.115 * s, 0.02 * s), (side * 0.058 * s, 1.07 * s, 0.142 * s), "DarkStone"))
        children.append(kit.box("MaskSlitC", (0.034 * s, 0.155 * s, 0.02 * s), (0.0, 1.08 * s, 0.152 * s), "DarkStone"))
        children.append(kit.box("MaskBrow", (0.20 * s, 0.035 * s, 0.04 * s), (0.0, 1.18 * s, 0.13 * s), "Gold"))
    else:
        children.append(kit.box("InkBrow", (0.22 * s, 0.04 * s, 0.05 * s), (0.0, 1.10 * s, 0.125 * s), "Ink"))
        children.append(kit.box("EyeGlyph", (0.055 * s, 0.025 * s, 0.03 * s), (0.06 * s, 1.055 * s, 0.145 * s), "Cyan"))
    children.append(kit.box("ArmL", (0.10 * s * bulk, 0.34 * s, 0.12 * s), (-0.28 * s * bulk, 0.72 * s, 0.0), arm_mat))
    children.append(kit.box("ArmR", (0.10 * s * bulk, 0.34 * s, 0.12 * s), (0.28 * s * bulk, 0.72 * s, 0.04 * s), "OwnerSecondary"))
    children.append(kit.box("CuffL", (0.12 * s * bulk, 0.065 * s, 0.14 * s), (-0.28 * s * bulk, 0.57 * s, 0.0), "OwnerAccent"))
    children.append(kit.box("CuffR", (0.12 * s * bulk, 0.065 * s, 0.14 * s), (0.28 * s * bulk, 0.57 * s, 0.04 * s), "OwnerAccent"))
    children.append(kit.octa("HandL", 0.06 * s, (-0.28 * s * bulk, 0.52 * s, 0.0), head_mat))
    children.append(kit.octa("HandR", 0.06 * s, (0.28 * s * bulk, 0.52 * s, 0.04 * s), head_mat))
    if flags.get("hat", race == "earthans"):
        if race == "earthans":
            children.append(kit.cyl("HatBrim", 8, 0.30 * s, 0.30 * s, 0.035 * s, (0.0, 1.10 * s, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("HatCrown", 8, 0.20 * s, 0.09 * s, 0.17 * s, (0.0, 1.13 * s, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("HatBand", 8, 0.205 * s, 0.185 * s, 0.04 * s, (0.0, 1.15 * s, 0.0), "OwnerAccent"))
            children.append(kit.octa("HatTop", 0.05 * s, (0.0, 1.33 * s, 0.0), "Metal"))
            children.append(kit.box("HatTassel", (0.035 * s, 0.18 * s, 0.035 * s), (0.20 * s, 1.04 * s, -0.05 * s), "OwnerAccent", rot=rotation_axis("z", -0.3)))
        elif race == "choir":
            children.append(kit.cyl("CapGills", 8, 0.26 * s, 0.20 * s, 0.05 * s, (0.0, 0.985 * s, 0.0), "LeafLight"))
            children.append(kit.cyl("CapBrim", 8, 0.34 * s, 0.20 * s, 0.10 * s, (0.0, 1.02 * s, 0.0), "Cap"))
            children.append(kit.cyl("CapTop", 8, 0.20 * s, 0.04 * s, 0.16 * s, (0.0, 1.12 * s, 0.0), "Cap"))
            children.append(kit.octa("CapCrest", 0.06 * s, (0.0, 1.31 * s, 0.0), "OwnerAccent", scale=(0.8, 1.2, 0.8)))
            children.append(kit.octa("CapSpotA", 0.04 * s, (-0.13 * s, 1.14 * s, 0.15 * s), "Glow", scale=(1.0, 0.7, 1.0)))
            children.append(kit.octa("CapSpotB", 0.035 * s, (0.15 * s, 1.12 * s, 0.10 * s), "Glow", scale=(1.0, 0.7, 1.0)))
            children.append(kit.octa("CapSpotC", 0.032 * s, (0.02 * s, 1.15 * s, -0.16 * s), "Glow", scale=(1.0, 0.7, 1.0)))
        elif race == "rorgh":
            children.append(kit.cyl("HaloRing", 9, 0.23 * s, 0.23 * s, 0.03 * s, (0.0, 1.28 * s, -0.06 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("HaloInner", 9, 0.155 * s, 0.155 * s, 0.025 * s, (0.0, 1.28 * s, -0.06 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.octa("HaloCrest", 0.06 * s, (0.0, 1.43 * s, -0.02 * s), "Gold", scale=(0.8, 1.5, 0.8)))
            children.append(kit.octa("Glow", 0.07 * s, (0.0, 1.28 * s, -0.06 * s), "Glow"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                children.append(kit.octa(f"HaloRay{index + 1}", 0.03 * s, (math.cos(angle) * 0.245 * s, 1.28 * s + math.sin(angle) * 0.245 * s, -0.06 * s), "Gold", scale=(1.0, 1.0, 0.6)))
        elif race == "unwritten":
            children.append(kit.cyl("HatBrim", 8, 0.28 * s, 0.25 * s, 0.035 * s, (0.0, 1.17 * s, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("HatPeak", 6, 0.17 * s, 0.04 * s, 0.18 * s, (0.0, 1.20 * s, 0.0), "Ink"))
            children.append(kit.cyl("HatBand", 6, 0.172 * s, 0.155 * s, 0.035 * s, (0.0, 1.215 * s, 0.0), "Cyan"))
            children.append(kit.octa("HatQuill", 0.055 * s, (0.16 * s, 1.33 * s, -0.03 * s), "Parchment", scale=(0.55, 1.6, 0.75), rot=rotation_axis("z", -0.35)))
    if flags.get("skirt"):
        children.append(kit.cyl("Skirt", 7, 0.32 * s * bulk, 0.18 * s, 0.54 * s, (0.0, 0.40 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("SkirtTrim", (0.10 * s, 0.42 * s, 0.035 * s), (0.0, 0.66 * s, 0.19 * s), "OwnerAccent"))
    if flags.get("robe"):
        children.append(kit.cyl("Robe", 7, 0.34 * s * bulk, 0.14 * s, 0.80 * s, (0.0, 0.36 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("RobeHem", 7, 0.35 * s * bulk, 0.345 * s * bulk, 0.05 * s, (0.0, 0.36 * s, 0.0), "OwnerAccent"))
        for index in range(4):
            angle = index * math.pi / 2.0 + 0.3
            children.append(kit.octa(f"RobeLeaf{index + 1}", 0.10 * s, (math.cos(angle) * 0.31 * s, 0.48 * s, math.sin(angle) * 0.31 * s), "LeafLight", scale=(0.7, 1.4, 0.45), rot=rotation_axis("y", -angle)))
    if flags.get("backpack"):
        children.append(kit.box("Pack", (0.28 * s, 0.32 * s, 0.15 * s), (0.0, 0.76 * s, -0.20 * s), arm_mat))
        children.append(kit.cyl("Bedroll", 5, 0.065 * s, 0.065 * s, 0.28 * s, (0.0, 0.94 * s, -0.20 * s), "OwnerAccent", rot=rotation_axis("z", math.pi / 2)))
        children.append(kit.box("PackStrap", (0.05 * s, 0.36 * s, 0.035 * s), (-0.10 * s, 0.72 * s, 0.14 * s), "OwnerAccent", rot=rotation_axis("z", -0.45)))
        if flags.get("crossbow"):
            for index in range(3):
                children.append(kit.box(f"QuiverBolt{index + 1}", (0.025 * s, 0.20 * s, 0.025 * s), (-0.16 * s + index * 0.05 * s, 0.98 * s, -0.21 * s), "Metal"))
    if flags.get("shield"):
        shield_children = [
            kit.box("ShieldFace", (0.44 * s, 0.58 * s, 0.07 * s), (0.0, 0.0, 0.0), "OwnerPrimary"),
            kit.box("ShieldRimTop", (0.48 * s, 0.06 * s, 0.09 * s), (0.0, 0.29 * s, 0.0), "Gold" if race == "rorgh" else "OwnerAccent"),
            kit.box("ShieldRimBottom", (0.48 * s, 0.06 * s, 0.09 * s), (0.0, -0.29 * s, 0.0), "Gold" if race == "rorgh" else "OwnerAccent"),
            kit.box("ShieldRimL", (0.06 * s, 0.58 * s, 0.09 * s), (-0.22 * s, 0.0, 0.0), "Gold" if race == "rorgh" else "OwnerAccent"),
            kit.box("ShieldRimR", (0.06 * s, 0.58 * s, 0.09 * s), (0.22 * s, 0.0, 0.0), "Gold" if race == "rorgh" else "OwnerAccent"),
            kit.octa("ShieldBoss", 0.085 * s, (0.0, 0.02 * s, 0.06 * s), "OwnerAccent"),
            kit.box("ShieldSlit", (0.035 * s, 0.30 * s, 0.025 * s), (0.0, 0.02 * s, 0.05 * s), slit_mat),
        ]
        children.append(kit.group("Shield", shield_children, pos=(-0.32 * s * bulk, 0.73 * s, 0.18 * s), rot=rotation_axis("z", 0.12)))
    if flags.get("blade"):
        blade_mat = {"earthans": "Metal", "choir": "OwnerAccent", "rorgh": "Gold", "unwritten": "Cyan"}[race]
        haft_mat = {"earthans": "Wood", "choir": "Stem", "rorgh": "Robe", "unwritten": "Ink"}[race]
        children.append(kit.cyl("BladeShaft", 5, 0.028 * s, 0.022 * s, 0.74 * s, (0.31 * s, 0.84 * s, 0.12 * s), haft_mat, rot=rotation_axis("x", 0.18)))
        children.append(kit.box("BladeGuard", (0.20 * s, 0.055 * s, 0.09 * s), (0.31 * s, 1.54 * s, 0.17 * s), "Gold" if race == "rorgh" else "OwnerAccent"))
        children.append(kit.box("Blade", (0.075 * s, 0.50 * s, 0.15 * s), (0.31 * s, 1.80 * s, 0.20 * s), blade_mat))
        children.append(kit.octa("BladeTip", 0.09 * s, (0.31 * s, 2.10 * s, 0.21 * s), blade_mat, scale=(0.45, 1.3, 0.75)))
        if race == "rorgh":
            children.append(kit.box("BladeInlay", (0.035 * s, 0.40 * s, 0.085 * s), (0.31 * s, 1.82 * s, 0.21 * s), "Glow"))
        if race == "unwritten":
            children.append(kit.octa("Glow", 0.055 * s, (0.31 * s, 1.56 * s, 0.23 * s), "Cyan", scale=(0.9, 1.3, 0.75)))
    if flags.get("crossbow"):
        stock_mat = "Wood" if race == "earthans" else "OwnerSecondary"
        metal_mat = "Metal" if race == "earthans" else "OwnerPrimary"
        children.append(kit.box("CrossbowStock", (0.12 * s, 0.10 * s, 0.58 * s), (0.30 * s, 0.84 * s, 0.22 * s), stock_mat))
        children.append(kit.box("CrossbowButt", (0.14 * s, 0.12 * s, 0.16 * s), (0.30 * s, 0.82 * s, -0.04 * s), stock_mat))
        children.append(kit.box("CrossbowLimbs", (0.58 * s, 0.055 * s, 0.075 * s), (0.30 * s, 0.88 * s, 0.45 * s), "OwnerAccent"))
        children.append(kit.box("CrossbowLimbTipL", (0.07 * s, 0.075 * s, 0.13 * s), (0.02 * s, 0.88 * s, 0.41 * s), "OwnerAccent", rot=rotation_axis("y", 0.25)))
        children.append(kit.box("CrossbowLimbTipR", (0.07 * s, 0.075 * s, 0.13 * s), (0.58 * s, 0.88 * s, 0.41 * s), "OwnerAccent", rot=rotation_axis("y", -0.25)))
        children.append(kit.box("CrossbowString", (0.48 * s, 0.025 * s, 0.02 * s), (0.30 * s, 0.88 * s, 0.36 * s), "Lacquer" if race == "earthans" else "Ink"))
        children.append(kit.box("RepeaterMag", (0.16 * s, 0.16 * s, 0.18 * s), (0.30 * s, 0.95 * s, 0.10 * s), metal_mat))
        children.append(kit.cyl("RepeaterDrum", 6, 0.07 * s, 0.07 * s, 0.08 * s, (0.30 * s, 0.92 * s, 0.15 * s), "OwnerAccent", rot=rotation_axis("z", math.pi / 2)))
        children.append(kit.box("CrossbowBolt", (0.035 * s, 0.035 * s, 0.42 * s), (0.30 * s, 0.89 * s, 0.50 * s), metal_mat))
        children.append(kit.octa("Glow", 0.04 * s, (0.30 * s, 0.98 * s, 0.22 * s), "Glow"))
        children.append(kit.octa("Muzzle", 0.055 * s, (0.30 * s, 0.89 * s, 0.72 * s), "OwnerAccent", scale=(0.9, 0.9, 1.3)))
    if flags.get("censor_rifle"):
        children.append(kit.box("RifleStock", (0.11 * s, 0.12 * s, 0.54 * s), (0.30 * s, 0.84 * s, 0.06 * s), "Wood"))
        children.append(kit.box("RifleReceiver", (0.12 * s, 0.13 * s, 0.24 * s), (0.30 * s, 0.88 * s, 0.36 * s), "OwnerAccent"))
        children.append(kit.box("RifleBarrel", (0.055 * s, 0.055 * s, 0.96 * s), (0.30 * s, 0.88 * s, 0.82 * s), "Metal"))
        children.append(kit.cyl("RifleScope", 6, 0.045 * s, 0.045 * s, 0.26 * s, (0.30 * s, 0.98 * s, 0.32 * s), "Lacquer", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("RifleScopeLens", 0.035 * s, (0.30 * s, 0.98 * s, 0.46 * s), "Jade"))
        children.append(kit.box("RifleBand", (0.085 * s, 0.085 * s, 0.06 * s), (0.30 * s, 0.88 * s, 0.68 * s), "Jade"))
        children.append(kit.octa("Glow", 0.04 * s, (0.30 * s, 0.80 * s, 0.28 * s), "Glow"))
        children.append(kit.octa("Muzzle", 0.06 * s, (0.30 * s, 0.88 * s, 1.31 * s), "Glow", scale=(0.85, 0.85, 1.5)))
    if flags.get("banner"):
        children.append(kit.cyl("BannerPole", 5, 0.026 * s, 0.03 * s, 1.44 * s, (0.36 * s, 0.84 * s, -0.10 * s), "Wood"))
        children.append(kit.box("BannerCrossbar", (0.40 * s, 0.045 * s, 0.045 * s), (0.55 * s, 1.56 * s, -0.10 * s), "Metal"))
        children.append(kit.box("Banner", (0.38 * s, 0.32 * s, 0.035 * s), (0.56 * s, 1.38 * s, -0.10 * s), "OwnerAccent"))
        children.append(kit.box("BannerPennant", (0.22 * s, 0.18 * s, 0.03 * s), (0.50 * s, 1.10 * s, -0.10 * s), "OwnerSecondary"))
        children.append(kit.octa("BannerEmblem", 0.075 * s, (0.56 * s, 1.38 * s, -0.075 * s), "OwnerPrimary", scale=(1.0, 1.0, 0.3)))
        children.append(kit.box("BannerTassel", (0.035 * s, 0.18 * s, 0.035 * s), (0.75 * s, 1.46 * s, -0.10 * s), "Metal"))
        children.append(kit.octa("BannerFinial", 0.075 * s, (0.36 * s, 2.31 * s, -0.10 * s), "Metal", scale=(0.7, 1.5, 0.7)))
        children.append(kit.octa("Glow", 0.06 * s, (0.36 * s, 1.78 * s, 0.01 * s), "Glow"))
    if flags.get("staff"):
        staff_mat = {"earthans": "Wood", "choir": "Bark", "rorgh": "Gold", "unwritten": "Ink"}[race]
        children.append(kit.cyl("Staff", 5, 0.032 * s, 0.026 * s, 1.34 * s, (0.33 * s, 0.18 * s, 0.08 * s), staff_mat))
        children.append(kit.cyl("StaffCurl", 5, 0.028 * s, 0.018 * s, 0.34 * s, (0.33 * s, 1.52 * s, 0.08 * s), "Stem" if race == "choir" else staff_mat, rot=rotation_axis("x", 0.3)))
        children.append(kit.octa("Glow", 0.10 * s, (0.33 * s, 1.62 * s, 0.14 * s), "Glow" if race in ("earthans", "choir", "rorgh") else "Cyan", scale=(1.0, 1.2, 1.0)))
        children.append(kit.octa("StaffLeafA", 0.09 * s, (0.44 * s, 1.46 * s, 0.10 * s), "LeafLight" if race == "choir" else ("Jade" if race == "earthans" else "Gold"), scale=(1.3, 0.5, 0.8), rot=rotation_axis("z", -0.4)))
        children.append(kit.octa("StaffLeafB", 0.075 * s, (0.23 * s, 1.40 * s, 0.10 * s), "LeafLight" if race == "choir" else ("Jade" if race == "earthans" else "OwnerAccent"), scale=(1.2, 0.5, 0.8), rot=rotation_axis("z", 0.4)))
        kit.spin_node(children, 1.56 * s, [
            ("octa", "SeedMote1", 0.045 * s, "Glow" if race == "choir" else "OwnerAccent", 0.0, 0.38 * s, None, 0.12 * s),
            ("octa", "SeedMote2", 0.040 * s, "LeafLight" if race == "choir" else "OwnerAccent", 2.094, 0.38 * s, None, -0.10 * s),
            ("octa", "SeedMote3", 0.038 * s, "Glow" if race == "choir" else "OwnerAccent", 4.189, 0.38 * s, None, 0.02 * s),
        ])
    if flags.get("mantis_arms"):
        for side, name in ((-1, "ScytheL"), (1, "ScytheR")):
            children.append(kit.cyl(f"{name}Arm", 5, 0.05 * s, 0.035 * s, 0.48 * s, (side * 0.24 * s, 0.90 * s, 0.10 * s), "Stem", rot=rotation_axis("z", side * -0.8)))
            children.append(kit.box(f"{name}Forearm", (0.075 * s, 0.42 * s, 0.12 * s), (side * 0.45 * s, 1.04 * s, 0.20 * s), "Stem", rot=rotation_axis("x", 0.55)))
            children.append(kit.box(f"{name}Blade", (0.07 * s, 0.58 * s, 0.24 * s), (side * 0.48 * s, 1.16 * s, 0.42 * s), "OwnerAccent", rot=rotation_axis("x", 0.55)))
            children.append(kit.box(f"{name}BladeEdge", (0.035 * s, 0.44 * s, 0.09 * s), (side * 0.50 * s, 1.22 * s, 0.50 * s), "Teeth", rot=rotation_axis("x", 0.55)))
            children.append(kit.box(f"{name}BladeSmall", (0.05 * s, 0.32 * s, 0.15 * s), (side * 0.44 * s, 0.86 * s, 0.30 * s), "LeafLight", rot=rotation_axis("x", 0.8)))
            children.append(kit.octa(f"{name}Elbow", 0.06 * s, (side * 0.38 * s, 1.00 * s, 0.14 * s), "OwnerSecondary"))
        children.append(kit.cyl("AntennaL", 4, 0.018 * s, 0.01 * s, 0.36 * s, (-0.07 * s, 1.20 * s, 0.02 * s), "Stem", rot=rotation_axis("x", -0.35), scale=None))
        children.append(kit.cyl("AntennaR", 4, 0.018 * s, 0.01 * s, 0.36 * s, (0.07 * s, 1.20 * s, 0.02 * s), "Stem", rot=rotation_axis("x", -0.35)))
        children.append(kit.octa("AntennaTipL", 0.035 * s, (-0.07 * s, 1.54 * s, 0.16 * s), "Glow"))
        children.append(kit.octa("AntennaTipR", 0.035 * s, (0.07 * s, 1.54 * s, 0.16 * s), "Glow"))
        children.append(kit.octa("BackPodL", 0.09 * s, (-0.12 * s, 0.88 * s, -0.20 * s), "Cap", scale=(0.85, 1.2, 0.85)))
        children.append(kit.octa("BackPodR", 0.09 * s, (0.12 * s, 0.88 * s, -0.20 * s), "Cap", scale=(0.85, 1.2, 0.85)))
        children.append(kit.octa("Glow", 0.09 * s, (0.0, 0.92 * s, -0.24 * s), "Glow"))
        kit.spin_node(children, 1.02 * s, [
            ("octa", "MantisSpore1", 0.04 * s, "Glow", 0.2, 0.44 * s, None, 0.0),
            ("octa", "MantisSpore2", 0.04 * s, "LeafLight", 2.294, 0.44 * s, None, 0.06 * s),
            ("octa", "MantisSpore3", 0.038 * s, "Glow", 4.389, 0.44 * s, None, -0.05 * s),
        ])
    if flags.get("page_pairs"):
        children.append(kit.box("PageL", (0.18 * s, 0.24 * s, 0.025 * s), (-0.30 * s, 0.70 * s, 0.06 * s), "Parchment", rot=rotation_axis("z", 0.35)))
        children.append(kit.box("PageR", (0.18 * s, 0.24 * s, 0.025 * s), (0.30 * s, 0.70 * s, 0.06 * s), "Parchment", rot=rotation_axis("z", -0.35)))
        children.append(kit.box("PageGlyphL", (0.06 * s, 0.10 * s, 0.035 * s), (-0.30 * s, 0.70 * s, 0.08 * s), "Cyan", rot=rotation_axis("z", 0.35)))
        children.append(kit.box("PageGlyphR", (0.055 * s, 0.08 * s, 0.035 * s), (0.30 * s, 0.70 * s, 0.08 * s), "Cyan", rot=rotation_axis("z", -0.35)))
        children.append(kit.octa("GlyphCore", 0.055 * s, (0.0, 0.82 * s, 0.16 * s), "Cyan", scale=(1.0, 1.1, 0.55)))
        kit.spin_node(children, 0.92 * s, [
            ("box", "OrbitPage1", (0.16 * s, 0.022 * s, 0.21 * s), "Parchment", 0.3, 0.44 * s, rotation_axis("y", 0.3)),
            ("box", "OrbitPage2", (0.15 * s, 0.022 * s, 0.20 * s), "Parchment", 2.4, 0.44 * s, rotation_axis("y", 2.4)),
            ("box", "OrbitPage3", (0.14 * s, 0.022 * s, 0.19 * s), "Parchment", 4.5, 0.44 * s, rotation_axis("y", 4.5)),
            ("box", "OrbitGlyph", (0.05 * s, 0.028 * s, 0.07 * s), "Cyan", 1.2, 0.44 * s, rotation_axis("y", 1.2), 0.12 * s),
        ])
    if flags.get("eraser_block"):
        eraser_children = [
            kit.box("EraserBlock", (0.38 * s, 0.26 * s, 0.24 * s), (0.0, 0.0, 0.0), "OwnerPrimary"),
            kit.box("EraserBand", (0.40 * s, 0.09 * s, 0.26 * s), (0.0, 0.0, 0.0), "Cyan"),
            kit.box("EraserBandLower", (0.40 * s, 0.045 * s, 0.26 * s), (0.0, -0.10 * s, 0.0), "Crimson"),
            kit.box("EraserGrip", (0.14 * s, 0.12 * s, 0.12 * s), (0.0, 0.17 * s, -0.02 * s), "Ink"),
            kit.octa("EraserChipA", 0.035 * s, (0.18 * s, 0.14 * s, 0.13 * s), "Pale"),
            kit.octa("EraserChipB", 0.03 * s, (-0.17 * s, -0.15 * s, 0.13 * s), "Pale"),
        ]
        children.append(kit.group("Muzzle", eraser_children, pos=(0.0, 0.60 * s, 0.28 * s), rot=rotation_axis("x", -0.08)))
        children.append(kit.octa("Glow", 0.055 * s, (0.0, 0.84 * s, 0.16 * s), "Cyan", scale=(1.0, 1.2, 0.55)))
        kit.spin_node(children, 0.74 * s, [
            ("octa", "Shaving1", 0.035 * s, "Pale", 0.0, 0.42 * s, None),
            ("octa", "Shaving2", 0.032 * s, "Cyan", 2.094, 0.42 * s, None),
            ("octa", "Shaving3", 0.03 * s, "Parchment", 4.189, 0.42 * s, None),
        ])
    if flags.get("halo"):
        halo_mat = "Gold" if race == "rorgh" else ("Glow" if race in ("earthans", "choir") else "Cyan")
        children.append(kit.cyl("Halo", 9, 0.22 * s, 0.22 * s, 0.03 * s, (0.0, 1.48 * s, 0.0), halo_mat, rot=rotation_axis("x", math.pi / 4)))
    root = g.add_node(local, children=children)
    return g.finish(root)


def build_quadruped_variant(race, local, scale=1.0, bulk=1.0, flags=None):
    kit = ModelKit(race)
    flags = flags or {}
    g = kit.g
    children = []
    s = scale
    style = flags.get("style", "beast")
    body_mat = "OwnerPrimary"
    head_mat = {"earthans": "Metal", "choir": "Stem", "rorgh": "Porcelain", "unwritten": "Parchment"}[race]
    bone = {"earthans": "Wood", "choir": "Stem", "rorgh": "Robe", "unwritten": "Ink"}[race]
    dark_bone = {"earthans": "Lacquer", "choir": "Bark", "rorgh": "DarkStone", "unwritten": "Ink"}[race]
    if style == "mammoth":
        # Colossal shaggy choir mammoth with howdah arbor and long tusks.
        kit.leg_sides(children, 0.50 * s, 0.25 * s * bulk, 0.48 * s, 0.18 * s * bulk, 0.19 * s * bulk, "Stem", 0.34 * s, -0.36 * s, foot_material="Bark", foot_h=0.10 * s)
        children.append(kit.box("TorsoFront", (0.46 * s * bulk, 0.44 * s, 0.58 * s), (0.0, 0.84 * s, 0.18 * s), "OwnerPrimary"))
        children.append(kit.box("TorsoRear", (0.42 * s * bulk, 0.40 * s, 0.54 * s), (0.0, 0.80 * s, -0.27 * s), "OwnerSecondary"))
        children.append(kit.box("Belly", (0.38 * s * bulk, 0.22 * s, 0.94 * s), (0.0, 0.62 * s, -0.04 * s), "Bark"))
        children.append(kit.octa("ShoulderHump", 0.36 * s, (0.0, 1.16 * s, 0.24 * s), "OwnerPrimary", scale=(1.05, 0.62, 0.98)))
        children.append(kit.octa("Haunch", 0.30 * s, (0.0, 0.88 * s, -0.40 * s), "OwnerSecondary", scale=(1.1, 0.85, 0.85)))
        # Shaggy fur strips along flanks and chest fringe
        fur_z = (-0.46, -0.26, -0.06, 0.14, 0.32)
        for index, zf in enumerate(fur_z):
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(
                    f"Fur{tag}{index + 1}",
                    (0.055 * s * bulk, (0.34 - (index % 2) * 0.05) * s, 0.17 * s),
                    (side * (0.22 * s * bulk), 0.64 * s, zf * s),
                    "Bark" if index % 2 == 0 else "Stem",
                    rot=rotation_axis("z", side * 0.08),
                ))
        for index in range(3):
            children.append(kit.box(f"ChestFur{index + 1}", (0.12 * s, 0.28 * s, 0.055 * s), ((index - 1) * 0.14 * s, 0.66 * s, 0.46 * s), "Bark" if index % 2 == 0 else "Stem"))
        # Head dome, leaf ears, eyes and glowing forehead spots
        children.append(kit.octa("HeadDome", 0.30 * s, (0.0, 1.02 * s, 0.60 * s), "OwnerSecondary", scale=(1.0, 0.9, 1.0)))
        children.append(kit.octa("Face", 0.22 * s, (0.0, 0.96 * s, 0.78 * s), "Stem", scale=(0.9, 0.95, 0.9)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Ear{tag}", (0.28 * s, 0.34 * s, 0.055 * s), (side * 0.36 * s, 1.02 * s, 0.58 * s), "Leaf", rot=rotation_axis("y", side * -0.35)))
            children.append(kit.octa(f"Eye{tag}", 0.04 * s, (side * 0.13 * s, 1.08 * s, 0.90 * s), "Glow"))
        children.append(kit.octa("ForeheadCrest", 0.10 * s, (0.0, 1.22 * s, 0.62 * s), "LeafLight", scale=(0.9, 1.3, 0.6)))
        # Curved tusks built from two tapering cones per side
        dir1 = (math.cos(1.25), math.sin(1.25))
        dir2 = (math.cos(0.55), math.sin(0.55))
        for side, tag in ((-1, "L"), (1, "R")):
            tx, ty, tz = side * 0.23 * s, 1.00 * s, 0.80 * s
            children.append(kit.cyl(f"TuskBase{tag}", 5, 0.070 * s, 0.055 * s, 0.42 * s, (tx, ty - 0.08 * s, tz), "Teeth", rot=rotation_axis("x", 1.25)))
            tip_y = ty - 0.08 * s + dir1[0] * 0.42 * s
            tip_z = tz + dir1[1] * 0.42 * s
            children.append(kit.cyl(f"TuskTip{tag}", 5, 0.055 * s, 0.0, 0.34 * s, (tx + side * 0.03 * s, tip_y, tip_z), "Teeth", rot=rotation_axis("x", 0.55)))
        # Segmented trunk curling down and forward
        trunk_specs = [
            ("Trunk1", 0.11 * s, 0.085 * s, 0.34 * s, (0.0, 1.00 * s, 0.84 * s), 2.2),
            ("Trunk2", 0.085 * s, 0.060 * s, 0.28 * s, None, 2.6),
            ("Trunk3", 0.060 * s, 0.030 * s, 0.22 * s, None, 2.9),
        ]
        py, pz = 1.00 * s, 0.84 * s
        for name, r0, r1, length, pos, angle in trunk_specs:
            if pos is None:
                pos = (0.0, py, pz)
            children.append(kit.cyl(name, 5, r0, r1, length, pos, "Stem", rot=rotation_axis("x", angle)))
            py += math.cos(angle) * length
            pz += math.sin(angle) * length
        children.append(kit.octa("TrunkTip", 0.055 * s, (0.0, py + 0.02 * s, pz + 0.02 * s), "LeafLight"))
        # Tail
        children.append(kit.box("Tail", (0.08 * s, 0.08 * s, 0.34 * s), (0.0, 0.70 * s, -0.62 * s), "Stem", rot=rotation_axis("x", -0.25)))
        children.append(kit.octa("TailTuft", 0.10 * s, (0.0, 0.76 * s, -0.82 * s), "Bark", scale=(0.8, 1.1, 1.3)))
        # Howdah saddle, arbor canopy, totems and glowing fruit
        children.append(kit.box("SaddleBlanket", (0.50 * s * bulk, 0.07 * s, 0.56 * s), (0.0, 1.30 * s, -0.10 * s), "OwnerAccent"))
        children.append(kit.box("HowdahDeck", (0.42 * s, 0.08 * s, 0.50 * s), (0.0, 1.36 * s, -0.12 * s), "Bark"))
        for index, (px, pz) in enumerate(((-0.18, -0.32), (0.18, -0.32), (0.18, 0.08), (-0.18, 0.08))):
            children.append(kit.box(f"HowdahPost{index + 1}", (0.055 * s, 0.36 * s, 0.055 * s), (px * s, 1.58 * s, pz * s), "Bark"))
        children.append(kit.box("HowdahRail", (0.42 * s, 0.05 * s, 0.05 * s), (0.0, 1.66 * s, -0.32 * s), "OwnerAccent"))
        children.append(kit.cyl("ArborTrunk", 5, 0.055 * s, 0.03 * s, 0.36 * s, (0.0, 1.66 * s, -0.12 * s), "Bark"))
        for index, (lx, ly, lz, scale) in enumerate(((0.0, 2.02, -0.12, 1.0), (-0.22, 1.94, -0.14, 0.8), (0.22, 1.94, -0.14, 0.8), (0.0, 1.92, 0.12, 0.75))):
            children.append(kit.octa(f"ArborLeaf{index + 1}", 0.22 * s * scale, (lx * s, ly * s, lz * s), "LeafLight" if index % 2 == 0 else "Leaf", scale=(1.3, 0.55, 1.25)))
        children.append(kit.octa("Glow", 0.085 * s, (0.0, 1.86 * s, -0.08 * s), "Glow", scale=(0.9, 1.5, 0.9)))
        for index, (gx, gz) in enumerate(((-0.26, 0.20), (0.26, 0.20), (0.0, 0.32))):
            children.append(kit.cyl(f"ShrinePodStem{index + 1}", 4, 0.022 * s, 0.018 * s, 0.20 * s, (gx * s, 1.30 * s, gz * s), "Stem"))
            children.append(kit.octa(f"ShrinePod{index + 1}", 0.075 * s, (gx * s, 1.50 * s, gz * s), "Glow" if index == 1 else "Cap", scale=(0.85, 1.25, 0.85)))
        kit.spin_node(children, 1.62 * s, [
            ("octa", "MammothSpore1", 0.055 * s, "Glow", 0.0, 0.74 * s, None, 0.0),
            ("octa", "MammothSpore2", 0.050 * s, "LeafLight", 1.257, 0.74 * s, None, 0.10 * s),
            ("octa", "MammothSpore3", 0.052 * s, "Glow", 2.513, 0.74 * s, None, -0.06 * s),
            ("octa", "MammothSpore4", 0.048 * s, "OwnerAccent", 3.770, 0.74 * s, None, 0.06 * s),
            ("octa", "MammothSpore5", 0.050 * s, "Glow", 5.027, 0.74 * s, None, 0.0),
        ])
        kit.spin_node(children, 1.56 * s, [
            ("octa", "MammothInner1", 0.045 * s, "OwnerAccent", 0.6, 0.42 * s, None, 0.08 * s),
            ("octa", "MammothInner2", 0.045 * s, "Glow", 2.694, 0.42 * s, None, -0.04 * s),
            ("octa", "MammothInner3", 0.045 * s, "LeafLight", 4.789, 0.42 * s, None, 0.02 * s),
        ], name="SpinInner")
    elif style == "wolf":
        kit.leg_sides(children, 0.42 * s, 0.22 * s * bulk, 0.40 * s, 0.13 * s * bulk, 0.15 * s, "Stem", 0.30 * s, -0.30 * s, foot_material="Bark", foot_h=0.065 * s)
        children.append(kit.box("Body", (0.42 * s * bulk, 0.32 * s, 0.84 * s), (0.0, 0.64 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("Chest", (0.46 * s * bulk, 0.38 * s, 0.34 * s), (0.0, 0.67 * s, 0.26 * s), "OwnerPrimary"))
        children.append(kit.box("Belly", (0.30 * s * bulk, 0.15 * s, 0.72 * s), (0.0, 0.50 * s, 0.0), "OwnerSecondary"))
        children.append(kit.octa("Haunch", 0.25 * s, (0.0, 0.68 * s, -0.32 * s), "OwnerSecondary", scale=(1.05, 0.85, 0.95)))
        # Spiky wolf mane and dorsal quills
        for index in range(5):
            z = (-0.30 + index * 0.16) * s
            height = (0.30 + (index % 2) * 0.08) * s
            children.append(kit.cyl(f"ManeQuill{index + 1}", 4, 0.065 * s, 0.0, height, (-0.11 * s if index % 2 == 0 else 0.0, 0.84 * s, z), "OwnerAccent" if index % 2 == 0 else "Bark", rot=rotation_axis("x", -0.35), scale=None))
        for index, (mf, mx) in enumerate(((-0.16, -0.17), (-0.02, 0.0), (0.12, 0.17))):
            children.append(kit.octa(f"ManeTuft{index + 1}", 0.13 * s, (mx * s, 0.86 * s, mf * s), "Leaf" if index % 2 == 0 else "LeafLight", scale=(0.9, 0.55, 1.25)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MossPatch{tag}", (0.05 * s, 0.14 * s, 0.30 * s), (side * 0.21 * s * bulk, 0.72 * s, -0.10 * s), "Leaf"))
        children.append(kit.octa("Head", 0.18 * s, (0.0, 0.74 * s, 0.50 * s), "Stem", scale=(1.0, 0.95, 1.15)))
        children.append(kit.box("Snout", (0.17 * s, 0.13 * s, 0.26 * s), (0.0, 0.68 * s, 0.70 * s), "OwnerSecondary"))
        children.append(kit.box("Jaw", (0.15 * s, 0.07 * s, 0.22 * s), (0.0, 0.60 * s, 0.68 * s), "Stem"))
        children.append(kit.octa("Nose", 0.045 * s, (0.0, 0.72 * s, 0.84 * s), "Bark"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.cyl(f"Fang{tag}", 4, 0.028 * s, 0.0, 0.11 * s, (side * 0.065 * s, 0.62 * s, 0.76 * s), "Teeth", rot=rotation_axis("x", math.pi)))
            children.append(kit.cyl(f"Ear{tag}", 4, 0.065 * s, 0.0, 0.22 * s, (side * 0.12 * s, 0.84 * s, 0.44 * s), "Bark", rot=rotation_axis("z", side * -0.25)))
            children.append(kit.octa(f"Eye{tag}", 0.038 * s, (side * 0.09 * s, 0.78 * s, 0.62 * s), "Glow"))
        children.append(kit.octa("BrowLeaf", 0.10 * s, (0.0, 0.90 * s, 0.52 * s), "LeafLight", scale=(1.1, 0.45, 0.8)))
        children.append(kit.box("Tail", (0.10 * s, 0.10 * s, 0.34 * s), (0.0, 0.72 * s, -0.54 * s), "Stem", rot=rotation_axis("x", -0.35)))
        children.append(kit.octa("TailTuft", 0.13 * s, (0.0, 0.82 * s, -0.74 * s), "LeafLight", scale=(0.8, 1.0, 1.2)))
        children.append(kit.octa("Glow", 0.075 * s, (0.0, 0.92 * s, -0.18 * s), "Glow", scale=(0.9, 1.35, 0.9)))
        children.append(kit.octa("BackMossGlow", 0.05 * s, (0.16 * s, 0.78 * s, -0.28 * s), "Glow"))
        kit.spin_node(children, 0.86 * s, [
            ("octa", "WolfSpore1", 0.04 * s, "Glow", 0.0, 0.46 * s, None, 0.0),
            ("octa", "WolfSpore2", 0.04 * s, "LeafLight", 2.094, 0.46 * s, None, 0.08 * s),
            ("octa", "WolfSpore3", 0.036 * s, "Glow", 4.189, 0.46 * s, None, -0.04 * s),
        ])
    elif style == "ox":
        kit.leg_sides(children, 0.44 * s, 0.22 * s * bulk, 0.42 * s, 0.15 * s * bulk, 0.17 * s * bulk, "Wood", 0.32 * s, -0.32 * s, foot_material="Lacquer", foot_h=0.08 * s)
        children.append(kit.box("Body", (0.50 * s * bulk, 0.42 * s * bulk, 0.96 * s), (0.0, 0.68 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("Belly", (0.38 * s * bulk, 0.20 * s, 0.82 * s), (0.0, 0.52 * s, 0.0), "OwnerSecondary"))
        children.append(kit.octa("ShoulderHump", 0.28 * s * bulk, (0.0, 0.91 * s, 0.20 * s), "OwnerSecondary", scale=(1.15, 0.65, 1.0)))
        children.append(kit.octa("Haunch", 0.24 * s, (0.0, 0.70 * s, -0.38 * s), "OwnerSecondary", scale=(1.05, 0.85, 0.8)))
        for index, (cx, cy, cz, rad, sc) in enumerate(((0.0, 1.06, 0.20, 0.13, 1.5), (-0.16, 0.98, -0.02, 0.09, 1.3), (0.14, 0.98, -0.10, 0.10, 1.4), (0.02, 0.96, -0.30, 0.08, 1.2), (-0.10, 0.94, 0.36, 0.07, 1.1))):
            children.append(kit.octa(f"BackCrystal{index + 1}", rad * s, (cx * s * bulk, cy * s, cz * s), "Jade" if index % 2 == 0 else "OwnerAccent", scale=(0.7, sc, 0.7)))
        children.append(kit.box("SaddleBlanket", (0.46 * s * bulk, 0.07 * s, 0.46 * s), (0.0, 0.94 * s, 0.0), "OwnerAccent"))
        children.append(kit.box("SaddlePackL", (0.15 * s, 0.22 * s, 0.30 * s), (-0.34 * s * bulk, 0.84 * s, -0.04 * s), "Wood"))
        children.append(kit.box("SaddlePackR", (0.15 * s, 0.22 * s, 0.30 * s), (0.34 * s * bulk, 0.84 * s, -0.04 * s), "Wood"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"SaddlePackBand{tag}", (0.17 * s, 0.055 * s, 0.32 * s), (side * 0.35 * s * bulk, 0.92 * s, -0.04 * s), "OwnerAccent"))
            children.append(kit.cyl(f"PackRoll{tag}", 5, 0.055 * s, 0.055 * s, 0.26 * s, (side * 0.35 * s * bulk, 1.00 * s, -0.18 * s), "OwnerSecondary", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("Head", 0.19 * s, (0.0, 0.84 * s, 0.58 * s), "OwnerPrimary", scale=(1.0, 0.95, 1.1)))
        children.append(kit.box("Snout", (0.20 * s, 0.16 * s, 0.22 * s), (0.0, 0.72 * s, 0.74 * s), "Porch"))
        children.append(kit.octa("Nose", 0.05 * s, (0.0, 0.76 * s, 0.86 * s), "Lacquer"))
        children.append(kit.cyl("NoseRing", 6, 0.075 * s, 0.075 * s, 0.025 * s, (0.0, 0.68 * s, 0.82 * s), "Metal", rot=rotation_axis("x", math.pi / 2)))
        for side, tag in ((-1, "L"), (1, "R")):
            bx, by, bz = side * 0.17 * s, 0.96 * s, 0.56 * s
            children.append(kit.cyl(f"HornBase{tag}", 5, 0.060 * s, 0.045 * s, 0.34 * s, (bx, by, bz), "Metal", rot=rotation_axis("z", side * -0.85)))
            children.append(kit.cyl(f"HornTip{tag}", 5, 0.045 * s, 0.0, 0.26 * s, (bx + side * 0.24 * s, by + 0.16 * s, bz), "Jade", rot=rotation_axis("z", side * -0.25)))
            children.append(kit.box(f"Ear{tag}", (0.14 * s, 0.07 * s, 0.10 * s), (side * 0.20 * s, 0.94 * s, 0.48 * s), "OwnerSecondary", rot=rotation_axis("z", side * 0.3)))
            children.append(kit.octa(f"Eye{tag}", 0.038 * s, (side * 0.095 * s, 0.88 * s, 0.72 * s), "Glow"))
        children.append(kit.cyl("Collar", 7, 0.24 * s, 0.22 * s, 0.07 * s, (0.0, 0.78 * s, 0.44 * s), "OwnerAccent", rot=rotation_axis("x", 0.45)))
        children.append(kit.cyl("CharmChain", 4, 0.018 * s, 0.015 * s, 0.16 * s, (0.0, 0.64 * s, 0.80 * s), "Metal"))
        children.append(kit.octa("Glow", 0.075 * s, (0.0, 0.56 * s, 0.82 * s), "Glow", scale=(0.85, 1.35, 0.85)))
        children.append(kit.box("Tail", (0.08 * s, 0.08 * s, 0.36 * s), (0.0, 0.72 * s, -0.54 * s), "Wood", rot=rotation_axis("x", -0.3)))
        children.append(kit.octa("TailTuft", 0.10 * s, (0.0, 0.82 * s, -0.74 * s), "Jade", scale=(0.75, 1.0, 1.3)))
        kit.spin_node(children, 1.06 * s, [
            ("octa", "JadeMote1", 0.045 * s, "Jade", 0.2, 0.56 * s, None, 0.0),
            ("octa", "JadeMote2", 0.042 * s, "OwnerAccent", 2.294, 0.56 * s, None, 0.08 * s),
            ("octa", "JadeMote3", 0.04 * s, "Glow", 4.389, 0.56 * s, None, -0.05 * s),
        ])
    else:
        kit.leg_sides(children, 0.42 * s, 0.22 * s * bulk, 0.40 * s, 0.13 * s * bulk, 0.15 * s, bone, 0.32 * s, -0.32 * s, foot_material=dark_bone, foot_h=0.07 * s)
        children.append(kit.box("Body", (0.42 * s * bulk, 0.34 * s * bulk, 0.86 * s), (0.0, 0.62 * s, 0.0), body_mat))
        children.append(kit.box("Belly", (0.32 * s * bulk, 0.16 * s, 0.72 * s), (0.0, 0.49 * s, 0.0), "OwnerSecondary"))
        children.append(kit.octa("BackRidge", 0.20 * s, (0.0, 0.82 * s, -0.02 * s), "OwnerSecondary", scale=(1.1, 0.55, 2.2)))
        children.append(kit.octa("Head", 0.18 * s, (0.0, 0.72 * s, 0.52 * s), head_mat, scale=(1.0, 0.95, 1.15)))
        children.append(kit.box("Muzzle", (0.18 * s, 0.14 * s, 0.20 * s), (0.0, 0.68 * s, 0.66 * s), "OwnerAccent"))
        children.append(kit.box("Tail", (0.10 * s, 0.10 * s, 0.36 * s), (0.0, 0.68 * s, -0.48 * s), "OwnerSecondary"))
        if flags.get("quills"):
            for i in range(4):
                angle = -0.45 + i * 0.3
                children.append(kit.cyl(f"Quill{i + 1}", 4, 0.09 * s, 0.0, 0.54 * s, ((i - 1.5) * 0.16 * s, 1.02 * s, -0.02), "OwnerAccent", rot=rotation_axis("z", angle)))
        if flags.get("horns"):
            children.append(kit.cyl("HornL", 5, 0.06 * s, 0.0, 0.36 * s, (-0.20 * s, 0.98 * s, 0.42 * s), "OwnerAccent", rot=rotation_axis("z", 0.35)))
            children.append(kit.cyl("HornR", 5, 0.06 * s, 0.0, 0.36 * s, (0.20 * s, 0.98 * s, 0.42 * s), "OwnerAccent", rot=rotation_axis("z", -0.35)))
        if flags.get("saddle"):
            children.append(kit.box("Saddle", (0.36 * s * bulk, 0.10 * s, 0.40 * s), (0.0, 0.84 * s, -0.04), "OwnerAccent"))
    root = g.add_node(local, children=children)
    return g.finish(root)


def build_beetle_variant(race, local, scale=1.0, cap=False, quills=False):
    kit = ModelKit(race)
    g = kit.g
    children = []
    s = scale
    shell_mat = "OwnerPrimary" if not cap else "Shell"
    # Three animated legs per side
    for side, name in ((-1, "LegL"), (1, "LegR")):
        node_children = []
        for tag, z in (("F", 0.26), ("M", 0.02), ("B", -0.24)):
            node_children.append(kit.box(f"{name}{tag}Leg", (0.07 * s, 0.26 * s, 0.085 * s), (side * 0.05 * s, -0.13 * s, z * s), "Stem", rot=rotation_axis("z", side * -0.45)))
            node_children.append(kit.octa(f"{name}{tag}Foot", 0.045 * s, (side * 0.115 * s, -0.24 * s, z * s), "Bark", scale=(1.0, 0.7, 1.2)))
        children.append(g.add_node(name, translation=(side * 0.17 * s, 0.32 * s, 0.0), children=node_children))
    children.append(kit.box("Underbelly", (0.38 * s, 0.20 * s, 0.68 * s), (0.0, 0.30 * s, 0.0), "Shell" if race == "choir" else "OwnerSecondary"))
    children.append(kit.octa("Shell", 0.42 * s, (0.0, 0.44 * s, 0.0), shell_mat, scale=(1.0, 0.68, 1.28)))
    children.append(kit.octa("ShellRidge", 0.30 * s, (0.0, 0.57 * s, -0.08 * s), "OwnerSecondary", scale=(0.9, 0.48, 1.2)))
    children.append(kit.box("ElytraLine", (0.04 * s, 0.045 * s, 0.68 * s), (0.0, 0.62 * s, -0.04 * s), "Bark" if race == "choir" else "Ink"))
    for side, tag in ((-1, "L"), (1, "R")):
        children.append(kit.octa(f"WingCase{tag}", 0.26 * s, (side * 0.16 * s, 0.48 * s, -0.12 * s), shell_mat, scale=(0.55, 0.5, 1.15)))
    children.append(kit.octa("Thorax", 0.20 * s, (0.0, 0.42 * s, 0.32 * s), "OwnerSecondary", scale=(1.05, 0.85, 0.9)))
    children.append(kit.octa("Head", 0.17 * s, (0.0, 0.36 * s, 0.52 * s), "Stem", scale=(0.95, 0.8, 0.95)))
    for side, tag in ((-1, "L"), (1, "R")):
        children.append(kit.cyl(f"Mandible{tag}", 4, 0.035 * s, 0.0, 0.16 * s, (side * 0.075 * s, 0.30 * s, 0.60 * s), "OwnerAccent", rot=rotation_axis("x", 1.5)))
        children.append(kit.cyl(f"Antenna{tag}", 4, 0.018 * s, 0.01 * s, 0.30 * s, (side * 0.10 * s, 0.44 * s, 0.50 * s), "Bark" if race == "choir" else "Ink", rot=rotation_axis("x", -0.55)))
        children.append(kit.octa(f"AntennaTip{tag}", 0.032 * s, (side * 0.12 * s, 0.62 * s, 0.68 * s), "Glow"))
        children.append(kit.octa(f"Eye{tag}", 0.032 * s, (side * 0.085 * s, 0.39 * s, 0.60 * s), "Glow"))
    # Horn/rear horn nub
    children.append(kit.cyl("Horn", 5, 0.065 * s, 0.03 * s, 0.28 * s, (0.0, 0.50 * s, 0.58 * s), "OwnerAccent", rot=rotation_axis("x", 0.95)))
    children.append(kit.octa("HornTip", 0.05 * s, (0.0, 0.72 * s, 0.78 * s), "OwnerAccent", scale=(0.7, 1.3, 0.7)))
    children.append(kit.cyl("NoseHorn", 4, 0.035 * s, 0.0, 0.14 * s, (0.0, 0.44 * s, 0.62 * s), "Teeth" if race == "choir" else "OwnerAccent", rot=rotation_axis("x", 0.45)))
    if quills:
        for i in range(7):
            t = i / 6.0
            qz = (-0.38 + t * 0.56) * s
            qx = (0.0 if i % 2 == 0 else 0.12) * s * (1 if i % 3 == 0 else -1)
            children.append(kit.cyl(
                f"Quill{i + 1}",
                4,
                (0.078 - t * 0.02) * s,
                0.0,
                (0.48 + (i % 2) * 0.10) * s,
                (qx, 0.78 * s, qz),
                "OwnerAccent" if i % 2 == 0 else "LeafLight",
                rot=rotation_axis("x", -0.42 - (i % 2) * 0.14),
            ))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.cyl(f"SideQuill{tag}", 4, 0.055 * s, 0.0, 0.38 * s, (side * 0.24 * s, 0.62 * s, -0.08 * s), "OwnerAccent", rot=rotation_axis("z", side * -0.85)))
        children.append(kit.octa("Glow", 0.08 * s, (0.0, 0.56 * s, -0.36 * s), "Glow", scale=(0.9, 1.25, 0.9)))
        kit.spin_node(children, 0.88 * s, [
            ("octa", "QuillSpore1", 0.04 * s, "Glow", 0.0, 0.48 * s, None, 0.0),
            ("octa", "QuillSpore2", 0.038 * s, "LeafLight", 2.094, 0.48 * s, None, 0.06 * s),
            ("octa", "QuillSpore3", 0.038 * s, "Glow", 4.189, 0.48 * s, None, -0.04 * s),
        ])
    if cap:
        children.append(kit.cyl("CapGills", 8, 0.28 * s, 0.22 * s, 0.06 * s, (0.0, 0.66 * s, 0.02 * s), "LeafLight"))
        children.append(kit.cyl("CapSkirt", 8, 0.40 * s, 0.29 * s, 0.08 * s, (0.0, 0.69 * s, 0.02 * s), "Cap"))
        children.append(kit.cyl("CapDome", 8, 0.46 * s, 0.24 * s, 0.20 * s, (0.0, 0.74 * s, 0.02 * s), "Cap"))
        children.append(kit.cyl("CapCrown", 7, 0.23 * s, 0.04 * s, 0.16 * s, (0.0, 0.93 * s, 0.02 * s), "Cap"))
        for index, (wx, wy, wz, rad) in enumerate(((-0.22, 0.86, 0.18, 0.055), (0.20, 0.90, 0.12, 0.06), (0.04, 0.94, -0.16, 0.05), (-0.12, 0.82, -0.22, 0.045), (0.28, 0.80, -0.06, 0.04))):
            children.append(kit.octa(f"CapSpot{index + 1}", rad * s, (wx * s, wy * s, wz * s), "LeafLight" if index % 2 == 0 else "OwnerAccent", scale=(1.0, 0.55, 1.0)))
        for index, (vx, vz) in enumerate(((-0.22, 0.10), (0.22, 0.10), (-0.14, -0.20), (0.14, -0.20))):
            children.append(kit.octa(f"SporeVent{index + 1}", 0.06 * s, (vx * s, 0.64 * s, vz * s), "Glow", scale=(0.9, 1.2, 0.9)))
        children.append(kit.octa("Glow", 0.11 * s, (0.0, 0.62 * s, -0.32 * s), "Glow", scale=(0.9, 1.3, 0.9)))
        children.append(kit.cyl("FuseA", 4, 0.022 * s, 0.012 * s, 0.20 * s, (0.08 * s, 1.06 * s, 0.02 * s), "Stem", rot=rotation_axis("z", -0.35)))
        children.append(kit.cyl("FuseB", 4, 0.022 * s, 0.012 * s, 0.16 * s, (-0.10 * s, 1.06 * s, -0.02 * s), "Stem", rot=rotation_axis("z", 0.4)))
        kit.spin_node(children, 1.02 * s, [
            ("octa", "BlastSpore1", 0.05 * s, "Glow", 0.0, 0.44 * s, None, 0.0),
            ("octa", "BlastSpore2", 0.045 * s, "LeafLight", 1.571, 0.44 * s, None, 0.08 * s),
            ("octa", "BlastSpore3", 0.05 * s, "Glow", 3.142, 0.44 * s, None, -0.03 * s),
            ("octa", "BlastSpore4", 0.045 * s, "OwnerAccent", 4.712, 0.44 * s, None, 0.05 * s),
        ])
    root = g.add_node(local, children=children)
    return g.finish(root)


def build_serpent_variant(race, local, scale=1.0):
    kit = ModelKit(race)
    g = kit.g
    children = []
    s = scale
    # Coiled body with S-curve along the forward (+Z) axis
    segments = 9
    for index in range(segments):
        t = index / (segments - 1.0)
        z = (-0.74 + t * 1.08) * s
        x = math.sin(t * math.pi * 2.0) * 0.16 * s
        y = (0.18 + 0.12 * math.sin(t * math.pi)) * s
        radius = (0.13 + 0.10 * math.sin(t * math.pi)) * s
        material = "OwnerPrimary" if index % 2 == 0 else "OwnerSecondary"
        children.append(kit.octa(f"Coil{index + 1}", radius, (x, y, z), material, scale=(0.92, 0.78, 1.28)))
        if index in (1, 3, 5, 7):
            children.append(kit.box(f"BellyPlate{index + 1}", (radius * 0.85, 0.045 * s, radius * 0.9), (x, y - radius * 0.62, z), "LeafLight" if race == "choir" else "OwnerAccent"))
        if index in (2, 4, 6):
            fin_h = (0.20 + 0.06 * math.sin(t * math.pi)) * s
            children.append(kit.octa(f"DorsalFin{index + 1}", 0.14 * s, (x, y + radius * 0.68, z), "OwnerAccent" if index % 4 == 2 else "LeafLight", scale=(0.55, 1.25, 1.35), rot=rotation_axis("x", -0.35)))
    # Neck, head, jaw, fangs and tendrils
    children.append(kit.octa("Neck", 0.19 * s, (0.0, 0.40 * s, 0.44 * s), "OwnerPrimary", scale=(0.95, 0.85, 1.15)))
    children.append(kit.octa("Head", 0.20 * s, (0.0, 0.44 * s, 0.62 * s), "OwnerPrimary", scale=(1.15, 0.8, 1.05)))
    children.append(kit.box("Snout", (0.17 * s, 0.09 * s, 0.22 * s), (0.0, 0.46 * s, 0.76 * s), "OwnerSecondary"))
    children.append(kit.box("Jaw", (0.16 * s, 0.08 * s, 0.20 * s), (0.0, 0.35 * s, 0.70 * s), "OwnerAccent"))
    for side, tag in ((-1, "L"), (1, "R")):
        children.append(kit.cyl(f"Fang{tag}", 4, 0.03 * s, 0.0, 0.13 * s, (side * 0.065 * s, 0.39 * s, 0.78 * s), "Teeth", rot=rotation_axis("x", math.pi)))
        children.append(kit.octa(f"Eye{tag}", 0.042 * s, (side * 0.10 * s, 0.52 * s, 0.67 * s), "Glow"))
        children.append(kit.cyl(f"Whisker{tag}", 4, 0.020 * s, 0.010 * s, 0.40 * s, (side * 0.10 * s, 0.40 * s, 0.74 * s), "LeafLight", rot=rotation_axis("z", side * 0.9), scale=None))
        children.append(kit.octa(f"GillFin{tag}", 0.14 * s, (side * 0.19 * s, 0.42 * s, 0.44 * s), "LeafLight", scale=(0.85, 0.65, 1.15), rot=rotation_axis("y", side * 0.25)))
        children.append(kit.octa(f"CrestLeaf{tag}", 0.085 * s, (side * 0.075 * s, 0.65 * s, 0.54 * s), "Leaf", scale=(0.55, 1.25, 0.8), rot=rotation_axis("z", side * -0.25)))
    children.append(kit.cyl("LureStalk", 4, 0.018 * s, 0.014 * s, 0.16 * s, (0.0, 0.60 * s, 0.62 * s), "Stem", rot=rotation_axis("x", 0.35)))
    children.append(kit.octa("Glow", 0.075 * s, (0.0, 0.75 * s, 0.68 * s), "Glow", scale=(0.9, 1.35, 0.9)))
    children.append(kit.box("CheekFrill", (0.24 * s, 0.06 * s, 0.10 * s), (0.0, 0.54 * s, 0.50 * s), "OwnerAccent"))
    # Tail fin and water/coil ring
    children.append(kit.cyl("TailTip", 5, 0.10 * s, 0.02 * s, 0.30 * s, (0.0, 0.22 * s, -0.76 * s), "OwnerPrimary", rot=rotation_axis("x", -1.9)))
    children.append(kit.octa("TailFinA", 0.16 * s, (-0.11 * s, 0.30 * s, -0.88 * s), "OwnerAccent", scale=(0.6, 1.0, 1.35), rot=rotation_axis("y", 0.45)))
    children.append(kit.octa("TailFinB", 0.16 * s, (0.11 * s, 0.30 * s, -0.88 * s), "LeafLight", scale=(0.6, 1.0, 1.35), rot=rotation_axis("y", -0.45)))
    children.append(kit.cyl("RippleRing", 10, 0.50 * s, 0.44 * s, 0.025 * s, (0.0, 0.0, 0.0), "OwnerSecondary"))
    children.append(kit.cyl("RippleInner", 8, 0.28 * s, 0.26 * s, 0.02 * s, (0.0, 0.02 * s, 0.05 * s), "OwnerAccent"))
    kit.spin_node(children, 0.56 * s, [
        ("octa", "TideMote1", 0.045 * s, "Glow", 0.0, 0.64 * s, None, 0.0),
        ("octa", "TideMote2", 0.042 * s, "LeafLight", 1.571, 0.64 * s, None, 0.08 * s),
        ("octa", "TideMote3", 0.045 * s, "Glow", 3.142, 0.64 * s, None, -0.05 * s),
        ("octa", "TideMote4", 0.040 * s, "OwnerAccent", 4.712, 0.64 * s, None, 0.04 * s),
    ])
    root = g.add_node(local, children=children)
    return g.finish(root)


def build_flyer_variant(race, local, scale=1.0, kind="glider", flags=None):
    kit = ModelKit(race)
    flags = flags or {}
    g = kit.g
    children = []
    s = scale
    if kind == "glider":
        # Earthans sky kite: bamboo frame, jade prow, battened sails and a spinning rotor.
        children.append(kit.box("Keel", (0.18 * s, 0.12 * s, 1.06 * s), (0.0, 0.0, 0.0), "OwnerPrimary"))
        children.append(kit.box("Belly", (0.14 * s, 0.06 * s, 0.84 * s), (0.0, -0.07 * s, -0.02 * s), "OwnerSecondary"))
        children.append(kit.octa("Prow", 0.13 * s, (0.0, 0.0, 0.58 * s), "Jade", scale=(0.8, 0.7, 1.35)))
        children.append(kit.box("KeelTrim", (0.20 * s, 0.055 * s, 0.20 * s), (0.0, 0.05 * s, 0.22 * s), "OwnerAccent"))
        children.append(kit.box("SparFront", (1.58 * s, 0.04 * s, 0.06 * s), (0.0, 0.07 * s, 0.06 * s), "Wood"))
        children.append(kit.box("SparRear", (1.12 * s, 0.035 * s, 0.05 * s), (0.0, 0.07 * s, -0.18 * s), "Wood"))
        children.append(kit.box("SpineSpar", (0.05 * s, 0.055 * s, 1.30 * s), (0.0, 0.085 * s, -0.04 * s), "Wood"))
        children.append(kit.box("Gondola", (0.22 * s, 0.14 * s, 0.30 * s), (0.0, -0.05 * s, 0.20 * s), "Porch"))
        children.append(kit.box("GondolaTrim", (0.25 * s, 0.045 * s, 0.32 * s), (0.0, 0.02 * s, 0.20 * s), "OwnerAccent"))
        children.append(kit.octa("Glow", 0.07 * s, (0.0, -0.10 * s, 0.31 * s), "Glow", scale=(0.85, 1.35, 0.85)))
        children.append(kit.box("TailPlane", (0.48 * s, 0.05 * s, 0.24 * s), (0.0, 0.03 * s, -0.58 * s), "OwnerAccent"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"TailFin{tag}", (0.055 * s, 0.22 * s, 0.30 * s), (side * 0.15 * s, 0.11 * s, -0.58 * s), "OwnerSecondary", rot=rotation_axis("z", side * 0.22)))
            children.append(kit.box(f"TailStreamer{tag}", (0.035 * s, 0.02 * s, 0.42 * s), (side * 0.11 * s, 0.02 * s, -0.80 * s), "OwnerAccent", rot=rotation_axis("y", side * 0.16)))
            children.append(kit.cyl(f"ControlLine{tag}", 4, 0.012 * s, 0.012 * s, 0.42 * s, (side * 0.20 * s, 0.05 * s, 0.10 * s), "Wood", rot=rotation_axis("z", side * -0.7)))
        kit.wing_pair(children, 1.60 * s, 0.48 * s, 0.07 * s, "OwnerSecondary", sweep=0.18, trim="Jade", feathers=4, feather_material="OwnerPrimary", thickness=0.04)
        spin_children = [
            kit.octa("RotorHub", 0.055 * s, (0.0, 0.0, 0.0), "OwnerAccent"),
        ]
        for index in range(4):
            angle = index * math.pi / 2.0
            spin_children.append(kit.box(
                f"RotorBlade{index + 1}",
                (0.44 * s, 0.022 * s, 0.065 * s),
                (0.0, 0.0, 0.0),
                "OwnerAccent",
                rot=rotation_axis("y", angle),
            ))
        children.append(kit.group("Spin", spin_children, pos=(0.0, 0.14 * s, -0.46 * s)))
    elif kind == "paper_glider":
        style = flags.get("style", "skyfold")
        if style == "palewing":
            # Unwritten palewing fighter: folded dart, twin wings, quill lance and orbiting pages.
            children.append(kit.box("Keel", (0.14 * s, 0.10 * s, 0.98 * s), (0.0, 0.0, 0.0), "OwnerPrimary"))
            children.append(kit.wedge("UpperFold", (0.24 * s, 0.12 * s, 0.56 * s), (0.0, 0.03 * s, -0.06 * s), "Parchment"))
            children.append(kit.box("InkSpine", (0.06 * s, 0.035 * s, 0.75 * s), (0.0, 0.085 * s, -0.04 * s), "Ink"))
            children.append(kit.box("BellyGlyph", (0.13 * s, 0.025 * s, 0.34 * s), (0.0, -0.06 * s, 0.08 * s), "Cyan"))
            children.append(kit.octa("Muzzle", 0.09 * s, (0.0, 0.01 * s, 0.62 * s), "Cyan", scale=(0.65, 0.5, 1.45)))
            children.append(kit.octa("Glow", 0.065 * s, (0.0, 0.09 * s, 0.10 * s), "Cyan", scale=(0.9, 0.85, 1.1)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"FeatherBlade{tag}", (0.06 * s, 0.045 * s, 0.48 * s), (side * 0.10 * s, -0.01 * s, 0.04 * s), "Ink", rot=rotation_axis("y", side * 0.12)))
                children.append(kit.box(f"TailFin{tag}", (0.07 * s, 0.24 * s, 0.30 * s), (side * 0.12 * s, 0.10 * s, -0.56 * s), "Parchment", rot=rotation_axis("z", side * 0.2)))
                children.append(kit.box(f"TailRibbon{tag}", (0.035 * s, 0.02 * s, 0.38 * s), (side * 0.08 * s, 0.02 * s, -0.76 * s), "OwnerAccent", rot=rotation_axis("y", side * 0.2)))
            kit.wing_pair(children, 1.28 * s, 0.42 * s, 0.02 * s, "Parchment", sweep=0.48, trim="Ink", feathers=4, feather_material="OwnerSecondary", thickness=0.035)
            kit.wing_pair(children, 0.76 * s, 0.28 * s, 0.12 * s, "OwnerAccent", sweep=0.30, trim="Ink", feathers=2, feather_material="Parchment", thickness=0.03, z=-0.10 * s, names=("WingL", "WingR"))
            kit.spin_node(children, 0.32 * s, [
                ("box", "PalewingPage1", (0.13 * s, 0.02 * s, 0.18 * s), "Parchment", 0.3, 0.44 * s, rotation_axis("y", 0.3)),
                ("box", "PalewingPage2", (0.12 * s, 0.02 * s, 0.17 * s), "Parchment", 2.4, 0.44 * s, rotation_axis("y", 2.4)),
                ("octa", "PalewingGlyph", 0.04 * s, "Cyan", 4.5, 0.44 * s, None, 0.04 * s),
            ])
        elif style == "treatise":
            # Unwritten treatise: capital book-ship with armored spine, quill lances and orbiting pages.
            children.append(kit.box("Keel", (0.54 * s, 0.14 * s, 1.34 * s), (0.0, -0.04 * s, -0.02 * s), "Ink"))
            children.append(kit.box("Hull", (0.66 * s, 0.34 * s, 1.62 * s), (0.0, 0.04 * s, 0.0), "OwnerPrimary"))
            children.append(kit.box("HullBand", (0.68 * s, 0.07 * s, 1.66 * s), (0.0, 0.13 * s, 0.0), "Parchment"))
            children.append(kit.octa("Prow", 0.26 * s, (0.0, 0.04 * s, 0.88 * s), "Parchment", scale=(0.95, 0.65, 1.4)))
            children.append(kit.box("Deck", (0.48 * s, 0.06 * s, 1.28 * s), (0.0, 0.23 * s, -0.02 * s), "Parchment"))
            children.append(kit.box("SpineTower", (0.22 * s, 0.36 * s, 0.36 * s), (0.0, 0.40 * s, -0.36 * s), "OwnerSecondary"))
            children.append(kit.box("SpineTowerBand", (0.24 * s, 0.06 * s, 0.38 * s), (0.0, 0.54 * s, -0.36 * s), "Cyan"))
            children.append(kit.octa("BridgeGlow", 0.07 * s, (0.0, 0.62 * s, -0.36 * s), "Cyan"))
            children.append(kit.cyl("Mast", 5, 0.028 * s, 0.022 * s, 0.70 * s, (0.0, 0.24 * s, 0.18 * s), "Ink"))
            children.append(kit.box("MastBanner", (0.30 * s, 0.22 * s, 0.03 * s), (0.18 * s, 0.83 * s, 0.18 * s), "Crimson"))
            children.append(kit.box("MastGlyph", (0.14 * s, 0.08 * s, 0.035 * s), (0.18 * s, 0.83 * s, 0.19 * s), "Cyan"))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"SideFin{tag}", (0.055 * s, 0.30 * s, 0.52 * s), (side * 0.36 * s, 0.02 * s, -0.40 * s), "OwnerSecondary", rot=rotation_axis("z", side * 0.16)))
                children.append(kit.cyl(f"QuillLance{tag}", 5, 0.035 * s, 0.012 * s, 0.72 * s, (side * 0.26 * s, 0.05 * s, 0.76 * s), "Parchment", rot=rotation_axis("x", math.pi / 2)))
                children.append(kit.octa(f"QuillLanceTip{tag}", 0.07 * s, (side * 0.26 * s, 0.05 * s, 1.10 * s), "Cyan", scale=(0.55, 0.55, 1.5)))
                children.append(kit.box(f"FolioRack{tag}", (0.13 * s, 0.18 * s, 0.44 * s), (side * 0.33 * s, 0.18 * s, -0.02 * s), "Ink"))
            children.append(kit.octa("Glow", 0.09 * s, (0.0, 0.16 * s, 0.84 * s), "Cyan", scale=(0.9, 0.8, 1.2)))
            children.append(kit.octa("Muzzle", 0.085 * s, (0.0, 0.06 * s, 1.08 * s), "Cyan", scale=(0.8, 0.8, 1.5)))
            kit.wing_pair(children, 1.58 * s, 0.46 * s, 0.03 * s, "Parchment", sweep=0.26, trim="Ink", feathers=5, feather_material="OwnerSecondary", thickness=0.04)
            kit.spin_node(children, 0.36 * s, [
                ("box", "TreatisePage1", (0.17 * s, 0.022 * s, 0.22 * s), "Parchment", 0.4, 0.54 * s, rotation_axis("y", 0.4)),
                ("box", "TreatisePage2", (0.16 * s, 0.022 * s, 0.21 * s), "Parchment", 2.5, 0.54 * s, rotation_axis("y", 2.5)),
                ("box", "TreatisePage3", (0.15 * s, 0.022 * s, 0.20 * s), "Parchment", 4.6, 0.54 * s, rotation_axis("y", 4.6)),
                ("octa", "TreatiseGlyph", 0.055 * s, "Cyan", 1.2, 0.50 * s, None, 0.05 * s),
            ])
        else:
            # Unwritten skyfold transport: layered paper hull, cargo folios, wide sails and orbiting notes.
            children.append(kit.box("Keel", (0.32 * s, 0.08 * s, 0.98 * s), (0.0, 0.0, 0.0), "Parchment"))
            children.append(kit.box("UpperFold", (0.26 * s, 0.065 * s, 0.74 * s), (0.0, 0.07 * s, -0.02 * s), "OwnerSecondary", rot=rotation_axis("x", -0.04)))
            children.append(kit.octa("Prow", 0.15 * s, (0.0, 0.0, 0.50 * s), "Parchment", scale=(1.0, 0.55, 1.4)))
            children.append(kit.box("BellyGlyph", (0.14 * s, 0.03 * s, 0.38 * s), (0.0, -0.055 * s, 0.08 * s), "Cyan"))
            children.append(kit.box("SpineBand", (0.07 * s, 0.045 * s, 0.66 * s), (0.0, 0.11 * s, -0.02 * s), "Ink"))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"CargoPannier{tag}", (0.16 * s, 0.22 * s, 0.36 * s), (side * 0.20 * s, -0.02 * s, -0.04 * s), "Parchment"))
                children.append(kit.box(f"CargoStrap{tag}", (0.18 * s, 0.06 * s, 0.38 * s), (side * 0.20 * s, 0.02 * s, -0.04 * s), "Ink"))
                children.append(kit.box(f"CargoGlyph{tag}", (0.03 * s, 0.10 * s, 0.18 * s), (side * 0.285 * s, -0.02 * s, -0.04 * s), "Cyan"))
                children.append(kit.box(f"TailFin{tag}", (0.055 * s, 0.25 * s, 0.32 * s), (side * 0.14 * s, 0.09 * s, -0.58 * s), "OwnerSecondary", rot=rotation_axis("z", side * 0.2)))
                children.append(kit.box(f"Skid{tag}", (0.06 * s, 0.05 * s, 0.60 * s), (side * 0.15 * s, -0.12 * s, -0.04 * s), "Ink"))
            children.append(kit.cyl("RolledScroll", 5, 0.06 * s, 0.06 * s, 0.42 * s, (0.0, 0.05 * s, -0.20 * s), "OwnerAccent", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.octa("Glow", 0.08 * s, (0.0, 0.12 * s, 0.14 * s), "Cyan", scale=(1.0, 0.75, 1.1)))
            kit.wing_pair(children, 1.50 * s, 0.58 * s, 0.04 * s, "Parchment", sweep=0.22, trim="Ink", feathers=5, feather_material="OwnerSecondary", thickness=0.045)
            spin_children = []
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.35
                spin_children.append(kit.box(
                    f"SkyfoldPage{index + 1}",
                    (0.16 * s, 0.024 * s, 0.21 * s),
                    (math.cos(angle) * 0.50 * s, (index % 2) * 0.08 * s, math.sin(angle) * 0.50 * s),
                    "Parchment",
                    rot=rotation_axis("y", angle),
                ))
                spin_children.append(kit.box(
                    f"SkyfoldNote{index + 1}",
                    (0.05 * s, 0.03 * s, 0.07 * s),
                    (math.cos(angle + 0.5) * 0.36 * s, 0.04 * s, math.sin(angle + 0.5) * 0.36 * s),
                    "Cyan",
                    rot=rotation_axis("y", angle),
                ))
            children.append(kit.group("Spin", spin_children, pos=(0.0, 0.34 * s, 0.0)))
    elif kind == "balloon":
        if race == "earthans":
            # Earthans sky lantern: ribbed pagoda envelope, basket, outrigger sails and lantern ring.
            children.append(kit.cyl("EnvelopeLower", 10, 0.26 * s, 0.44 * s, 0.34 * s, (0.0, 0.54 * s, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("EnvelopeMid", 10, 0.44 * s, 0.46 * s, 0.28 * s, (0.0, 0.88 * s, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("EnvelopeUpper", 10, 0.46 * s, 0.22 * s, 0.28 * s, (0.0, 1.16 * s, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("EnvelopeCrown", 8, 0.22 * s, 0.04 * s, 0.22 * s, (0.0, 1.44 * s, 0.0), "OwnerSecondary"))
            children.append(kit.octa("EnvelopeFinial", 0.085 * s, (0.0, 1.74 * s, 0.0), "Jade", scale=(0.75, 1.6, 0.75)))
            children.append(kit.cyl("BandLower", 10, 0.465 * s, 0.455 * s, 0.055 * s, (0.0, 0.865 * s, 0.0), "OwnerAccent"))
            children.append(kit.cyl("BandUpper", 10, 0.47 * s, 0.45 * s, 0.05 * s, (0.0, 1.16 * s, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("BandCrown", 8, 0.245 * s, 0.235 * s, 0.045 * s, (0.0, 1.435 * s, 0.0), "Jade"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                children.append(kit.box(
                    f"Rib{index + 1}",
                    (0.045 * s, 0.86 * s, 0.05 * s),
                    (math.cos(angle) * 0.42 * s, 0.97 * s, math.sin(angle) * 0.42 * s),
                    "OwnerSecondary",
                    rot=rotation_axis("y", -angle),
                ))
            children.append(kit.box("Basket", (0.34 * s, 0.22 * s, 0.34 * s), (0.0, 0.06 * s, 0.0), "Porch"))
            children.append(kit.box("BasketRimTop", (0.39 * s, 0.055 * s, 0.39 * s), (0.0, 0.18 * s, 0.0), "Wood"))
            children.append(kit.box("BasketRimBottom", (0.38 * s, 0.05 * s, 0.38 * s), (0.0, -0.01 * s, 0.0), "Wood"))
            children.append(kit.box("BasketPackA", (0.12 * s, 0.16 * s, 0.18 * s), (-0.22 * s, 0.06 * s, 0.02 * s), "OwnerSecondary"))
            children.append(kit.box("BasketPackB", (0.12 * s, 0.14 * s, 0.16 * s), (0.22 * s, 0.05 * s, -0.02 * s), "OwnerAccent"))
            for index, (rx, rz) in enumerate(((-0.16, -0.16), (0.16, -0.16), (0.16, 0.16), (-0.16, 0.16))):
                children.append(kit.cyl(f"Rope{index + 1}", 4, 0.014 * s, 0.014 * s, 0.34 * s, (rx * s, 0.18 * s, rz * s), "Wood"))
            children.append(kit.cyl("BurnerTube", 5, 0.045 * s, 0.045 * s, 0.34 * s, (0.0, 0.34 * s, 0.0), "Metal"))
            children.append(kit.octa("Glow", 0.095 * s, (0.0, 0.04 * s, 0.24 * s), "Glow", scale=(0.9, 1.35, 0.9)))
            children.append(kit.cyl("LanternChain", 4, 0.015 * s, 0.015 * s, 0.16 * s, (0.0, 0.16 * s, 0.24 * s), "Metal"))
            for index, (tx, tz) in enumerate(((-0.22, 0.0), (0.22, 0.0), (0.0, -0.22), (0.0, 0.22))):
                children.append(kit.octa(f"Tassel{index + 1}", 0.045 * s, (tx * s, -0.06 * s, tz * s), "OwnerAccent", scale=(0.65, 1.8, 0.65)))
            children.append(kit.box("RudderFin", (0.055 * s, 0.42 * s, 0.30 * s), (0.0, 0.78 * s, -0.44 * s), "Jade", rot=rotation_axis("x", -0.15)))
            kit.wing_pair(children, 1.0 * s, 0.36 * s, 0.40 * s, "OwnerSecondary", sweep=0.22, trim="Jade", feathers=2, feather_material="OwnerPrimary", thickness=0.04)
            kit.spin_node(children, 0.30 * s, [
                ("octa", "SkyLantern1", 0.045 * s, "Glow", 0.0, 0.48 * s, None, 0.0),
                ("octa", "SkyLantern2", 0.045 * s, "OwnerAccent", 1.571, 0.48 * s, None, 0.08 * s),
                ("octa", "SkyLantern3", 0.045 * s, "Glow", 3.142, 0.48 * s, None, 0.0),
                ("octa", "SkyLantern4", 0.045 * s, "OwnerAccent", 4.712, 0.48 * s, None, 0.08 * s),
            ])
        else:
            # Rorgh shepherd: porcelain reliquary skiff with halo bands, censers and sail wings.
            children.append(kit.cyl("ReliquaryLower", 8, 0.24 * s, 0.34 * s, 0.24 * s, (0.0, 0.48 * s, 0.0), "Porcelain"))
            children.append(kit.cyl("ReliquaryBody", 8, 0.34 * s, 0.30 * s, 0.42 * s, (0.0, 0.72 * s, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("ReliquaryDome", 8, 0.30 * s, 0.18 * s, 0.20 * s, (0.0, 1.14 * s, 0.0), "Porcelain"))
            children.append(kit.cyl("ReliquarySpire", 8, 0.18 * s, 0.04 * s, 0.20 * s, (0.0, 1.34 * s, 0.0), "Gold"))
            children.append(kit.octa("SpireFinial", 0.075 * s, (0.0, 1.58 * s, 0.0), "Gold", scale=(0.75, 1.6, 0.75)))
            children.append(kit.cyl("BandLow", 8, 0.355 * s, 0.345 * s, 0.055 * s, (0.0, 0.52 * s, 0.0), "Gold"))
            children.append(kit.cyl("BandHigh", 8, 0.315 * s, 0.305 * s, 0.055 * s, (0.0, 0.92 * s, 0.0), "Gold"))
            children.append(kit.cyl("HaloRing", 12, 0.56 * s, 0.56 * s, 0.035 * s, (0.0, 1.02 * s, 0.0), "Gold"))
            children.append(kit.cyl("HaloRingLow", 10, 0.44 * s, 0.44 * s, 0.03 * s, (0.0, 0.64 * s, 0.0), "OwnerAccent"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                children.append(kit.box(f"Rib{index + 1}", (0.05 * s, 0.80 * s, 0.055 * s), (math.cos(angle) * 0.31 * s, 0.90 * s, math.sin(angle) * 0.31 * s), "Gold", rot=rotation_axis("y", -angle)))
                children.append(kit.wedge(f"Fin{index + 1}", (0.06 * s, 0.20 * s, 0.30 * s), (math.cos(angle) * 0.40 * s, 0.84 * s, math.sin(angle) * 0.40 * s), "OwnerSecondary", rot=rotation_axis("y", -angle + (math.pi if index % 2 else 0))))
            children.append(kit.box("MaskPlate", (0.24 * s, 0.22 * s, 0.05 * s), (0.0, 0.86 * s, 0.31 * s), "Porcelain"))
            children.append(kit.box("MaskSlitC", (0.032 * s, 0.13 * s, 0.025 * s), (0.0, 0.87 * s, 0.34 * s), "DarkStone"))
            children.append(kit.box("MaskSlitL", (0.024 * s, 0.09 * s, 0.025 * s), (-0.07 * s, 0.86 * s, 0.335 * s), "DarkStone"))
            children.append(kit.box("MaskSlitR", (0.024 * s, 0.09 * s, 0.025 * s), (0.07 * s, 0.86 * s, 0.335 * s), "DarkStone"))
            children.append(kit.octa("Glow", 0.085 * s, (0.0, 0.72 * s, 0.34 * s), "Glow", scale=(0.9, 1.3, 0.9)))
            children.append(kit.box("Gondola", (0.34 * s, 0.20 * s, 0.46 * s), (0.0, 0.10 * s, 0.0), "OwnerPrimary"))
            children.append(kit.octa("GondolaProw", 0.17 * s, (0.0, 0.12 * s, 0.34 * s), "OwnerSecondary", scale=(0.8, 0.7, 1.3)))
            children.append(kit.box("GondolaRim", (0.38 * s, 0.05 * s, 0.50 * s), (0.0, 0.21 * s, 0.0), "Gold"))
            for index, (cx, cz) in enumerate(((-0.16, -0.18), (0.16, -0.18), (0.16, 0.18), (-0.16, 0.18))):
                children.append(kit.cyl(f"Cable{index + 1}", 4, 0.016 * s, 0.016 * s, 0.32 * s, (cx * s, 0.22 * s, cz * s), "Gold"))
            children.append(kit.cyl("CenserChainA", 4, 0.014 * s, 0.014 * s, 0.20 * s, (0.0, 0.00 * s, 0.30 * s), "Gold"))
            children.append(kit.cyl("CenserBowl", 6, 0.085 * s, 0.11 * s, 0.10 * s, (0.0, -0.12 * s, 0.30 * s), "Gold"))
            children.append(kit.octa("CenserGlow", 0.05 * s, (0.0, -0.14 * s, 0.30 * s), "Glow"))
            children.append(kit.cyl("CrookStaff", 5, 0.025 * s, 0.02 * s, 0.92 * s, (-0.20 * s, 0.18 * s, -0.20 * s), "Gold"))
            children.append(kit.box("CrookHook", (0.16 * s, 0.045 * s, 0.045 * s), (-0.13 * s, 1.12 * s, -0.20 * s), "Gold"))
            children.append(kit.octa("CrookTip", 0.055 * s, (-0.04 * s, 1.10 * s, -0.20 * s), "Gold"))
            children.append(kit.octa("GondolaLantern", 0.05 * s, (0.20 * s, 0.26 * s, 0.12 * s), "Glow"))
            kit.wing_pair(children, 1.08 * s, 0.38 * s, 0.40 * s, "OwnerSecondary", sweep=0.28, trim="Gold", feathers=3, feather_material="Porcelain", thickness=0.045)
            kit.spin_node(children, 1.04 * s, [
                ("octa", "ShepherdMote1", 0.05 * s, "Gold", 0.0, 0.70 * s, None, 0.0),
                ("octa", "ShepherdMote2", 0.05 * s, "OwnerAccent", 1.571, 0.70 * s, None, 0.06 * s),
                ("octa", "ShepherdMote3", 0.05 * s, "Glow", 3.142, 0.70 * s, None, -0.04 * s),
                ("octa", "ShepherdMote4", 0.05 * s, "Gold", 4.712, 0.70 * s, None, 0.04 * s),
            ])
            kit.spin_node(children, 0.90 * s, [
                ("octa", "ShepherdInner1", 0.04 * s, "Glow", 0.5, 0.36 * s, None, 0.10 * s),
                ("octa", "ShepherdInner2", 0.04 * s, "OwnerAccent", 2.594, 0.36 * s, None, -0.02 * s),
                ("octa", "ShepherdInner3", 0.04 * s, "Gold", 4.689, 0.36 * s, None, 0.06 * s),
            ], name="SpinInner")
    elif kind == "ship":
        # Earthans dragon junk capital ship.
        children.append(kit.box("Keel", (0.48 * s, 0.20 * s, 1.38 * s), (0.0, -0.16 * s, -0.02 * s), "Lacquer"))
        children.append(kit.box("Hull", (0.70 * s, 0.32 * s, 1.72 * s), (0.0, 0.02 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("HullStripe", (0.715 * s, 0.07 * s, 1.76 * s), (0.0, 0.10 * s, 0.0), "OwnerAccent"))
        children.append(kit.octa("Bow", 0.34 * s, (0.0, 0.02 * s, 0.94 * s), "OwnerSecondary", scale=(0.95, 0.72, 1.4)))
        children.append(kit.box("Stern", (0.62 * s, 0.36 * s, 0.28 * s), (0.0, 0.04 * s, -0.86 * s), "OwnerSecondary"))
        children.append(kit.box("Deck", (0.52 * s, 0.06 * s, 1.44 * s), (0.0, 0.20 * s, -0.02 * s), "Porch"))
        children.append(kit.box("DeckInlay", (0.14 * s, 0.025 * s, 1.10 * s), (0.0, 0.235 * s, -0.02 * s), "OwnerAccent"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Rail{tag}", (0.06 * s, 0.10 * s, 1.52 * s), (side * 0.345 * s, 0.22 * s, -0.02 * s), "Wood"))
            children.append(kit.cyl(f"OutriggerFloat{tag}", 6, 0.10 * s, 0.08 * s, 0.86 * s, (side * 0.52 * s, -0.10 * s, -0.04 * s), "Wood", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.box(f"OutriggerBeamA{tag}", (0.24 * s, 0.05 * s, 0.06 * s), (side * 0.43 * s, 0.02 * s, 0.28 * s), "OwnerAccent"))
            children.append(kit.box(f"OutriggerBeamB{tag}", (0.24 * s, 0.05 * s, 0.06 * s), (side * 0.43 * s, 0.02 * s, -0.34 * s), "OwnerAccent"))
            children.append(kit.box(f"SideFin{tag}", (0.055 * s, 0.26 * s, 0.40 * s), (side * 0.40 * s, -0.02 * s, -0.42 * s), "Jade", rot=rotation_axis("z", side * 0.15)))
        # Dragon figurehead
        children.append(kit.cyl("DragonNeck", 5, 0.11 * s, 0.08 * s, 0.42 * s, (0.0, 0.16 * s, 1.00 * s), "OwnerAccent", rot=rotation_axis("x", 0.85)))
        children.append(kit.box("DragonHead", (0.25 * s, 0.22 * s, 0.34 * s), (0.0, 0.42 * s, 1.22 * s), "OwnerPrimary"))
        children.append(kit.box("DragonSnout", (0.18 * s, 0.11 * s, 0.24 * s), (0.0, 0.36 * s, 1.40 * s), "OwnerSecondary"))
        children.append(kit.box("DragonJaw", (0.16 * s, 0.07 * s, 0.22 * s), (0.0, 0.27 * s, 1.36 * s), "OwnerAccent"))
        children.append(kit.box("DragonCrest", (0.06 * s, 0.20 * s, 0.30 * s), (0.0, 0.56 * s, 1.16 * s), "Jade"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.cyl(f"DragonHorn{tag}", 4, 0.05 * s, 0.0, 0.32 * s, (side * 0.10 * s, 0.52 * s, 1.12 * s), "Metal", rot=rotation_axis("x", -0.45), scale=None))
            children.append(kit.cyl(f"DragonWhisker{tag}", 4, 0.02 * s, 0.012 * s, 0.36 * s, (side * 0.10 * s, 0.34 * s, 1.44 * s), "Metal", rot=rotation_axis("z", side * 0.85)))
            children.append(kit.octa(f"DragonEye{tag}", 0.045 * s, (side * 0.115 * s, 0.46 * s, 1.34 * s), "Glow"))
            children.append(kit.octa(f"DragonFang{tag}", 0.04 * s, (side * 0.07 * s, 0.30 * s, 1.45 * s), "Porch", scale=(0.6, 1.4, 0.6)))
        # Foremast, mainmast, mizzen and battened junk sails
        mast_specs = [("Main", 0.0, -0.08, 1.85, 3, 0.96), ("Fore", 0.0, 0.56, 1.38, 2, 0.76), ("Mizzen", 0.0, -0.60, 1.14, 2, 0.60)]
        for mast_name, mx, mz, mh, panels, sw in mast_specs:
            children.append(kit.cyl(f"{mast_name}Mast", 6, 0.065 * s, 0.045 * s, mh * s, (mx * s, 0.20 * s, mz * s), "Wood"))
            children.append(kit.octa(f"{mast_name}MastCap", 0.07 * s, (mx * s, (0.20 + mh) * s, mz * s), "Metal"))
            for panel in range(panels):
                py = (0.76 + panel * 0.34) * s + (mh - 1.8) * 0.25 * s
                pw = sw * (1.0 - panel * 0.14) * s
                children.append(kit.box(f"{mast_name}Sail{panel + 1}", (pw, 0.28 * s, 0.045 * s), (mx * s, py, (mz + 0.10) * s), "OwnerSecondary"))
                children.append(kit.box(f"{mast_name}Batten{panel + 1}", (pw * 1.06, 0.05 * s, 0.06 * s), (mx * s, py + 0.15 * s, (mz + 0.10) * s), "OwnerAccent"))
        # Pagoda stern castle
        children.append(kit.box("CastleLower", (0.54 * s, 0.28 * s, 0.44 * s), (0.0, 0.36 * s, -0.64 * s), "OwnerPrimary"))
        children.append(kit.box("CastleRoofLower", (0.66 * s, 0.08 * s, 0.54 * s), (0.0, 0.54 * s, -0.64 * s), "Lacquer"))
        children.append(kit.box("CastleUpper", (0.40 * s, 0.24 * s, 0.32 * s), (0.0, 0.70 * s, -0.66 * s), "Porch"))
        children.append(kit.cyl("CastleRoof", 4, 0.40 * s, 0.0, 0.28 * s, (0.0, 0.82 * s, -0.66 * s), "Lacquer", rot=rotation_axis("y", math.pi / 4)))
        children.append(kit.octa("CastleFinial", 0.07 * s, (0.0, 1.14 * s, -0.66 * s), "Jade", scale=(0.75, 1.5, 0.75)))
        children.append(kit.box("CastleWindowA", (0.10 * s, 0.12 * s, 0.03 * s), (0.0, 0.40 * s, -0.42 * s), "Glow"))
        children.append(kit.box("CastleWindowB", (0.07 * s, 0.08 * s, 0.03 * s), (0.0, 0.70 * s, -0.50 * s), "Glow"))
        children.append(kit.cyl("BannerPole", 5, 0.02 * s, 0.024 * s, 0.86 * s, (0.0, 1.04 * s, -0.66 * s), "Wood"))
        children.append(kit.box("Banner", (0.28 * s, 0.18 * s, 0.03 * s), (0.14 * s, 1.76 * s, -0.66 * s), "OwnerAccent"))
        # Deck swivel cannon (Muzzle), cargo and lanterns
        children.append(kit.cyl("SwivelCannon", 6, 0.055 * s, 0.04 * s, 0.42 * s, (0.0, 0.32 * s, 0.66 * s), "Metal", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("Muzzle", 0.085 * s, (0.0, 0.32 * s, 1.08 * s), "Glow", scale=(0.8, 0.8, 1.4)))
        children.append(kit.cyl("CannonBallStack", 5, 0.04 * s, 0.04 * s, 0.10 * s, (0.20 * s, 0.24 * s, 0.54 * s), "Metal"))
        children.append(kit.box("DeckCrateA", (0.20 * s, 0.18 * s, 0.22 * s), (-0.22 * s, 0.32 * s, 0.30 * s), "Wood", rot=rotation_axis("y", 0.15)))
        children.append(kit.box("DeckCrateB", (0.16 * s, 0.14 * s, 0.18 * s), (0.22 * s, 0.30 * s, -0.30 * s), "Porch"))
        children.append(kit.cyl("DeckBarrel", 6, 0.09 * s, 0.09 * s, 0.20 * s, (-0.20 * s, 0.24 * s, -0.22 * s), "Wood"))
        children.append(kit.octa("Glow", 0.085 * s, (0.0, 0.64 * s, 0.84 * s), "Glow", scale=(0.9, 1.3, 0.9)))
        children.append(kit.cyl("BowLanternPole", 5, 0.02 * s, 0.02 * s, 0.40 * s, (0.0, 0.22 * s, 0.86 * s), "Wood"))
        children.append(kit.octa("SternLantern", 0.06 * s, (0.0, 1.02 * s, -0.46 * s), "Glow"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"HullLantern{tag}", 0.055 * s, (side * 0.34 * s, 0.38 * s, 0.52 * s), "Glow"))
        kit.wing_pair(children, 1.48 * s, 0.54 * s, 0.06 * s, "OwnerSecondary", sweep=0.35, trim="Jade", feathers=4, feather_material="Jade", thickness=0.05)
        kit.spin_node(children, 2.08 * s, [
            ("octa", "JunkLantern1", 0.05 * s, "Glow", 0.0, 0.34 * s, None, 0.0),
            ("octa", "JunkLantern2", 0.045 * s, "OwnerAccent", 1.571, 0.34 * s, None, 0.05 * s),
            ("octa", "JunkLantern3", 0.05 * s, "Glow", 3.142, 0.34 * s, None, 0.0),
            ("octa", "JunkLantern4", 0.045 * s, "Jade", 4.712, 0.34 * s, None, 0.05 * s),
        ])
        kit.spin_node(children, 2.0 * s, [
            ("octa", "JunkInner1", 0.035 * s, "OwnerAccent", 0.6, 0.18 * s, None, 0.04 * s),
            ("octa", "JunkInner2", 0.035 * s, "Glow", 2.694, 0.18 * s, None, 0.10 * s),
            ("octa", "JunkInner3", 0.035 * s, "Jade", 4.789, 0.18 * s, None, -0.02 * s),
        ], name="SpinInner")
    elif kind == "bird":
        # Choir storm owl: layered plumage, facial disc, ear tufts and talons.
        children.append(kit.octa("Body", 0.34 * s, (0.0, 0.0, 0.0), "OwnerPrimary", scale=(0.9, 1.0, 1.2)))
        children.append(kit.octa("ChestPlumage", 0.22 * s, (0.0, -0.02 * s, 0.18 * s), "LeafLight", scale=(0.9, 0.95, 0.65)))
        for index in range(3):
            children.append(kit.box(f"BreastFeather{index + 1}", (0.26 * s, 0.07 * s, 0.04 * s), (0.0, (-0.14 + index * 0.10) * s, (0.30 - index * 0.03) * s), "OwnerSecondary"))
        children.append(kit.octa("Head", 0.23 * s, (0.0, 0.30 * s, 0.20 * s), "OwnerPrimary", scale=(1.05, 0.95, 1.0)))
        children.append(kit.octa("BrowCrest", 0.12 * s, (0.0, 0.46 * s, 0.20 * s), "OwnerSecondary", scale=(1.2, 0.5, 0.9)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"FacialDisc{tag}", 0.14 * s, (side * 0.105 * s, 0.31 * s, 0.34 * s), "LeafLight", scale=(1.0, 1.05, 0.32)))
            children.append(kit.octa(f"Eye{tag}", 0.055 * s, (side * 0.09 * s, 0.33 * s, 0.40 * s), "OwnerAccent"))
            children.append(kit.octa(f"Pupil{tag}", 0.028 * s, (side * 0.09 * s, 0.33 * s, 0.435 * s), "Bark"))
            children.append(kit.box(f"BrowRidge{tag}", (0.18 * s, 0.045 * s, 0.07 * s), (side * 0.10 * s, 0.40 * s, 0.37 * s), "OwnerSecondary", rot=rotation_axis("z", side * -0.25)))
            children.append(kit.cyl(f"EarTuft{tag}", 4, 0.065 * s, 0.0, 0.24 * s, (side * 0.14 * s, 0.48 * s, 0.16 * s), "OwnerSecondary", rot=rotation_axis("z", side * -0.28)))
            children.append(kit.cyl(f"TalonLeg{tag}", 4, 0.045 * s, 0.035 * s, 0.22 * s, (side * 0.10 * s, -0.34 * s, 0.04 * s), "Bark", rot=rotation_axis("x", 0.2)))
            for claw in range(2):
                children.append(kit.box(f"Talon{tag}{claw + 1}", (0.04 * s, 0.04 * s, 0.12 * s), (side * (0.08 + claw * 0.04) * s, -0.36 * s, 0.16 * s), "OwnerAccent", rot=rotation_axis("y", side * (claw - 0.5) * 0.4)))
        children.append(kit.cyl("Beak", 4, 0.07 * s, 0.0, 0.20 * s, (0.0, 0.26 * s, 0.42 * s), "OwnerAccent", rot=rotation_axis("x", 1.25)))
        children.append(kit.box("BeakBase", (0.09 * s, 0.07 * s, 0.08 * s), (0.0, 0.31 * s, 0.42 * s), "OwnerAccent"))
        children.append(kit.octa("Glow", 0.055 * s, (0.0, 0.44 * s, 0.27 * s), "Glow", scale=(0.8, 1.3, 0.8)))
        # Tail fan
        for index, angle in enumerate((-0.35, -0.12, 0.12, 0.35)):
            children.append(kit.box(
                f"TailFeather{index + 1}",
                (0.10 * s, 0.045 * s, 0.44 * s),
                (math.sin(angle) * 0.14 * s, -0.04 * s, -0.42 * s),
                "OwnerSecondary" if index % 2 == 0 else "Leaf",
                rot=rotation_axis("y", angle),
            ))
        kit.wing_pair(children, 1.36 * s, 0.50 * s, 0.08 * s, "OwnerSecondary", sweep=0.28, trim="OwnerPrimary", feathers=5, feather_material="LeafLight", thickness=0.05)
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"ShoulderCovert{tag}", 0.12 * s, (side * 0.22 * s, 0.12 * s, 0.12 * s), "LeafLight", scale=(1.2, 0.45, 0.9)))
        kit.spin_node(children, 0.36 * s, [
            ("octa", "StormSpark1", 0.045 * s, "Glow", 0.0, 0.50 * s, None, 0.0),
            ("octa", "StormSpark2", 0.04 * s, "OwnerAccent", 1.571, 0.50 * s, None, 0.06 * s),
            ("octa", "StormSpark3", 0.045 * s, "Glow", 3.142, 0.50 * s, None, -0.04 * s),
            ("octa", "StormSpark4", 0.04 * s, "LeafLight", 4.712, 0.50 * s, None, 0.04 * s),
        ])
    elif kind == "seraph":
        # Rorgh seraph: porcelain winged choir-angel with paired wings, halo and spear.
        children.append(kit.cyl("RobeLower", 7, 0.26 * s, 0.15 * s, 0.52 * s, (0.0, -0.34 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("RobeUpper", 7, 0.29 * s, 0.20 * s, 0.28 * s, (0.0, -0.08 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("RobeHem", 7, 0.285 * s, 0.275 * s, 0.05 * s, (0.0, -0.34 * s, 0.0), "Gold"))
        children.append(kit.box("Tabard", (0.10 * s, 0.48 * s, 0.03 * s), (0.0, -0.08 * s, 0.20 * s), "Gold"))
        children.append(kit.box("WaistSash", (0.36 * s, 0.08 * s, 0.28 * s), (0.0, 0.04 * s, 0.0), "Gold"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"SashRibbon{tag}", (0.05 * s, 0.05 * s, 0.44 * s), (side * 0.10 * s, -0.18 * s, -0.30 * s), "OwnerAccent", rot=rotation_axis("x", 0.15)))
        children.append(kit.box("Torso", (0.34 * s, 0.46 * s, 0.24 * s), (0.0, 0.20 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("ChestPlate", (0.30 * s, 0.26 * s, 0.27 * s), (0.0, 0.28 * s, 0.01 * s), "Porcelain"))
        children.append(kit.octa("Glow", 0.10 * s, (0.0, 0.27 * s, 0.17 * s), "Glow", scale=(1.0, 1.15, 0.65)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Pauldron{tag}", (0.20 * s, 0.12 * s, 0.26 * s), (side * 0.27 * s, 0.42 * s, 0.0), "Porcelain", rot=rotation_axis("z", side * 0.16)))
            children.append(kit.box(f"PauldronTrim{tag}", (0.21 * s, 0.04 * s, 0.27 * s), (side * 0.28 * s, 0.48 * s, 0.0), "Gold", rot=rotation_axis("z", side * 0.16)))
            children.append(kit.box(f"Arm{tag}", (0.10 * s, 0.38 * s, 0.12 * s), (side * 0.30 * s, 0.18 * s, 0.04 * s), "Porcelain"))
            children.append(kit.octa(f"Hand{tag}", 0.06 * s, (side * 0.30 * s, -0.04 * s, 0.06 * s), "Porcelain"))
        children.append(kit.octa("Head", 0.16 * s, (0.0, 0.62 * s, 0.02 * s), "Porcelain", scale=(0.9, 1.1, 0.9)))
        children.append(kit.box("MaskSlitC", (0.032 * s, 0.15 * s, 0.02 * s), (0.0, 0.62 * s, 0.16 * s), "DarkStone"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MaskSlit{tag}", (0.024 * s, 0.10 * s, 0.02 * s), (side * 0.06 * s, 0.61 * s, 0.155 * s), "DarkStone"))
        children.append(kit.box("MaskBrow", (0.20 * s, 0.035 * s, 0.04 * s), (0.0, 0.71 * s, 0.135 * s), "Gold"))
        children.append(kit.cyl("Crown", 6, 0.12 * s, 0.03 * s, 0.22 * s, (0.0, 0.72 * s, 0.0), "Gold"))
        children.append(kit.octa("CrownJewel", 0.05 * s, (0.0, 0.97 * s, 0.0), "OwnerAccent"))
        children.append(kit.cyl("HaloRing", 10, 0.27 * s, 0.27 * s, 0.03 * s, (0.0, 0.64 * s, -0.08 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("HaloInner", 9, 0.18 * s, 0.18 * s, 0.025 * s, (0.0, 0.64 * s, -0.08 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        # Spear and off-hand blade
        children.append(kit.cyl("SpearShaft", 5, 0.026 * s, 0.022 * s, 1.28 * s, (0.34 * s, -0.30 * s, 0.10 * s), "Gold"))
        children.append(kit.box("SpearGuard", (0.16 * s, 0.05 * s, 0.08 * s), (0.34 * s, 0.98 * s, 0.10 * s), "OwnerAccent"))
        children.append(kit.box("SpearBlade", (0.075 * s, 0.36 * s, 0.13 * s), (0.34 * s, 1.18 * s, 0.10 * s), "Porcelain"))
        children.append(kit.octa("SpearTip", 0.085 * s, (0.34 * s, 1.40 * s, 0.10 * s), "Porcelain", scale=(0.5, 1.4, 0.75)))
        children.append(kit.box("OffBlade", (0.05 * s, 0.52 * s, 0.10 * s), (-0.34 * s, 0.10 * s, 0.14 * s), "OwnerAccent", rot=rotation_axis("x", 0.15)))
        children.append(kit.box("OffBladeInlay", (0.03 * s, 0.40 * s, 0.06 * s), (-0.34 * s, 0.10 * s, 0.18 * s), "Glow", rot=rotation_axis("x", 0.15)))
        kit.wing_pair(children, 1.55 * s, 0.56 * s, 0.38 * s, "Porcelain", sweep=0.38, trim="Gold", feathers=5, feather_material="OwnerSecondary", thickness=0.055)
        kit.wing_pair(children, 1.05 * s, 0.40 * s, 0.10 * s, "OwnerSecondary", sweep=0.30, trim="Gold", feathers=3, feather_material="Porcelain", thickness=0.045, z=-0.06 * s, names=("WingL", "WingR"))
        kit.spin_node(children, 0.52 * s, [
            ("octa", "SeraphHaloMote1", 0.05 * s, "Gold", 0.0, 0.52 * s, None, 0.0),
            ("octa", "SeraphHaloMote2", 0.045 * s, "OwnerAccent", 1.571, 0.52 * s, None, 0.06 * s),
            ("octa", "SeraphHaloMote3", 0.05 * s, "Gold", 3.142, 0.52 * s, None, -0.05 * s),
            ("octa", "SeraphHaloMote4", 0.045 * s, "OwnerAccent", 4.712, 0.52 * s, None, 0.04 * s),
        ])
        kit.spin_node(children, 0.40 * s, [
            ("octa", "SeraphInner1", 0.04 * s, "Glow", 0.5, 0.34 * s, None, 0.10 * s),
            ("octa", "SeraphInner2", 0.04 * s, "Gold", 2.594, 0.34 * s, None, 0.16 * s),
            ("octa", "SeraphInner3", 0.04 * s, "OwnerAccent", 4.689, 0.34 * s, None, 0.04 * s),
        ], name="SpinInner")
    elif kind == "manta":
        # Choir skyherd: broad manta ray with hanging supply pods and glow crown.
        children.append(kit.octa("Body", 0.48 * s, (0.0, 0.0, 0.0), "OwnerPrimary", scale=(1.0, 0.48, 1.25)))
        children.append(kit.octa("Underside", 0.34 * s, (0.0, -0.07 * s, 0.02 * s), "LeafLight", scale=(1.35, 0.22, 1.55)))
        children.append(kit.octa("Crown", 0.20 * s, (0.0, 0.18 * s, 0.28 * s), "Glow", scale=(1.2, 0.6, 1.0)))
        for index, (cx, cy, cz) in enumerate(((-0.16, 0.10, 0.34), (0.16, 0.10, 0.34), (0.0, 0.14, 0.44))):
            children.append(kit.octa(f"CrownSpot{index + 1}", 0.06 * s, (cx * s, cy * s, cz * s), "Glow" if index != 1 else "OwnerAccent", scale=(1.0, 0.6, 1.0)))
        children.append(kit.octa("Glow", 0.085 * s, (0.0, 0.17 * s, 0.02 * s), "Glow", scale=(1.0, 0.65, 1.1)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"CephalicFin{tag}", (0.10 * s, 0.08 * s, 0.36 * s), (side * 0.17 * s, 0.0, 0.34 * s), "LeafLight", rot=rotation_axis("y", side * 0.22)))
            children.append(kit.octa(f"Eye{tag}", 0.045 * s, (side * 0.20 * s, 0.05 * s, 0.30 * s), "OwnerAccent"))
            children.append(kit.octa(f"DorsalSpot{tag}", 0.075 * s, (side * 0.22 * s, 0.14 * s, 0.06 * s), "OwnerAccent", scale=(1.0, 0.5, 1.4)))
        # Long whip tail with stinger
        children.append(kit.cyl("TailBase", 5, 0.055 * s, 0.030 * s, 0.50 * s, (0.0, -0.02 * s, -0.58 * s), "Stem", rot=rotation_axis("x", -1.35)))
        children.append(kit.cyl("TailTip", 4, 0.030 * s, 0.0, 0.24 * s, (0.0, -0.02 * s, -1.06 * s), "OwnerAccent", rot=rotation_axis("x", -1.45)))
        children.append(kit.octa("TailFin", 0.12 * s, (0.0, 0.02 * s, -0.68 * s), "LeafLight", scale=(1.0, 0.35, 1.3)))
        # Saddle bundles and hanging supply pods (supply/scout identity)
        children.append(kit.box("SaddleCloth", (0.38 * s, 0.07 * s, 0.48 * s), (0.0, 0.16 * s, -0.04 * s), "OwnerAccent"))
        children.append(kit.box("CargoBundle", (0.22 * s, 0.14 * s, 0.26 * s), (0.0, 0.25 * s, -0.14 * s), "OwnerSecondary"))
        for index, (px, pz, mat) in enumerate(((-0.48, 0.02, "Cap"), (0.48, 0.02, "Cap"), (-0.78, -0.06, "LeafLight"), (0.78, -0.06, "LeafLight"))):
            children.append(kit.box(f"PodStrap{index + 1}", (0.025 * s, 0.28 * s, 0.025 * s), (px * s, -0.10 * s, pz * s), "Stem"))
            children.append(kit.octa(f"SupplyPod{index + 1}", 0.085 * s, (px * s, -0.28 * s, pz * s), mat, scale=(0.8, 1.35, 0.8)))
            children.append(kit.octa(f"PodGlow{index + 1}", 0.032 * s, (px * s, -0.30 * s, pz * s + 0.07 * s), "Glow"))
        kit.wing_pair(children, 1.95 * s, 0.72 * s, 0.0, "OwnerSecondary", sweep=0.42, trim="Leaf", feathers=5, feather_material="OwnerPrimary", thickness=0.055)
        kit.spin_node(children, 0.34 * s, [
            ("octa", "SkyherdSpore1", 0.05 * s, "Glow", 0.0, 0.80 * s, None, 0.0),
            ("octa", "SkyherdSpore2", 0.045 * s, "LeafLight", 1.571, 0.80 * s, None, 0.06 * s),
            ("octa", "SkyherdSpore3", 0.05 * s, "Glow", 3.142, 0.80 * s, None, -0.04 * s),
            ("octa", "SkyherdSpore4", 0.045 * s, "OwnerAccent", 4.712, 0.80 * s, None, 0.04 * s),
        ])
    elif kind == "swarm":
        # Choir hornet cloud: lead hornet with flapping wings plus orbiting escort hornets.
        children.append(kit.octa("LeadAbdomen", 0.20 * s, (0.0, 0.0, -0.10 * s), "OwnerPrimary", scale=(0.9, 0.8, 1.35)))
        children.append(kit.box("LeadStripeA", (0.19 * s, 0.18 * s, 0.055 * s), (0.0, 0.0, -0.18 * s), "OwnerAccent"))
        children.append(kit.box("LeadStripeB", (0.17 * s, 0.16 * s, 0.045 * s), (0.0, 0.0, -0.04 * s), "OwnerSecondary"))
        children.append(kit.octa("LeadThorax", 0.14 * s, (0.0, 0.02 * s, 0.14 * s), "OwnerSecondary", scale=(0.95, 0.85, 1.0)))
        children.append(kit.octa("LeadHead", 0.115 * s, (0.0, 0.03 * s, 0.29 * s), "Stem", scale=(0.95, 0.85, 0.95)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.cyl(f"LeadAntenna{tag}", 4, 0.016 * s, 0.008 * s, 0.22 * s, (side * 0.045 * s, 0.09 * s, 0.34 * s), "Bark", rot=rotation_axis("x", -0.75), scale=None))
            children.append(kit.octa(f"LeadEye{tag}", 0.032 * s, (side * 0.06 * s, 0.06 * s, 0.36 * s), "Glow"))
            children.append(kit.box(f"LeadLeg{tag}", (0.03 * s, 0.12 * s, 0.03 * s), (side * 0.09 * s, -0.10 * s, 0.12 * s), "Bark", rot=rotation_axis("z", side * 0.35)))
        children.append(kit.cyl("LeadStinger", 4, 0.048 * s, 0.0, 0.18 * s, (0.0, 0.0, -0.30 * s), "OwnerAccent", rot=rotation_axis("x", -1.57)))
        children.append(kit.octa("Glow", 0.075 * s, (0.0, 0.02 * s, -0.27 * s), "Glow", scale=(0.85, 1.1, 1.25)))
        kit.wing_pair(children, 1.02 * s, 0.30 * s, 0.10 * s, "OwnerSecondary", sweep=0.10, trim="LeafLight", thickness=0.035)
        escort_specs = [(0.0, 1.0, "Cap"), (1.571, 0.0, "OwnerPrimary"), (3.142, -1.0, "OwnerSecondary"), (4.712, 0.0, "OwnerAccent")]
        spin_children = []
        for index, (angle, yoff, mat) in enumerate(escort_specs):
            x, z = math.cos(angle) * 0.42 * s, math.sin(angle) * 0.42 * s
            y = yoff * 0.07 * s
            spin_children.append(kit.octa(f"Escort{index + 1}", 0.10 * s, (x, y, z), mat, scale=(0.85, 0.75, 1.3), rot=rotation_axis("y", -angle)))
            spin_children.append(kit.box(f"EscortWingA{index + 1}", (0.20 * s, 0.022 * s, 0.10 * s), (x + math.cos(angle + 1.57) * 0.09 * s, y + 0.07 * s, z + math.sin(angle + 1.57) * 0.09 * s), "LeafLight", rot=rotation_axis("y", -angle)))
            spin_children.append(kit.box(f"EscortWingB{index + 1}", (0.20 * s, 0.022 * s, 0.10 * s), (x - math.cos(angle + 1.57) * 0.09 * s, y + 0.07 * s, z - math.sin(angle + 1.57) * 0.09 * s), "LeafLight", rot=rotation_axis("y", -angle)))
            spin_children.append(kit.box(f"EscortStinger{index + 1}", (0.035 * s, 0.035 * s, 0.15 * s), (x - math.sin(angle) * 0.14 * s, y - 0.01 * s, z + math.cos(angle) * 0.14 * s), "OwnerAccent", rot=rotation_axis("y", -angle)))
        for index in range(4):
            angle = index * math.pi / 2.0 + 0.7
            spin_children.append(kit.octa(f"HornetMote{index + 1}", 0.04 * s, (math.cos(angle) * 0.28 * s, 0.06 * s, math.sin(angle) * 0.28 * s), "Glow" if index % 2 == 0 else "LeafLight"))
        children.append(kit.group("Spin", spin_children, pos=(0.0, 0.12 * s, 0.0)))
        kit.spin_node(children, 0.12 * s, [
            ("octa", "HornetInnerMote1", 0.032 * s, "Glow", 0.0, 0.16 * s, None, 0.10 * s),
            ("octa", "HornetInnerMote2", 0.032 * s, "OwnerAccent", 1.571, 0.16 * s, None, 0.14 * s),
            ("octa", "HornetInnerMote3", 0.032 * s, "Glow", 3.142, 0.16 * s, None, 0.10 * s),
            ("octa", "HornetInnerMote4", 0.032 * s, "LeafLight", 4.712, 0.16 * s, None, 0.14 * s),
        ], name="SpinInner")
    else:
        children.append(kit.octa("Body", 0.38 * s, (0.0, 0.0, 0.0), "OwnerPrimary", scale=(1.0, 0.7, 1.2)))
        children.append(kit.octa("Glow", 0.07 * s, (0.0, 0.12 * s, 0.10 * s), "Glow"))
        kit.wing_pair(children, 1.0 * s, 0.42 * s, 0.08 * s, "OwnerSecondary")
    if flags.get("sails_extra"):
        children.append(kit.box("FinTop", (0.06 * s, 0.48 * s, 0.42 * s), (0.0, 0.52 * s, -0.30 * s), "OwnerAccent"))
    root = g.add_node(local, children=children)
    return g.finish(root)

def build_hover_variant(race, local, scale=1.0, kind="platform"):
    kit = ModelKit(race)
    g = kit.g
    children = []
    s = scale
    if kind == "platform":
        # Rorgh chanter: hovering reliquary dais with singer, organ pipes and halo.
        children.append(kit.cyl("Disk", 10, 0.46 * s, 0.34 * s, 0.14 * s, (0.0, -0.05 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("Rim", 10, 0.51 * s, 0.46 * s, 0.065 * s, (0.0, -0.11 * s, 0.0), "Gold"))
        children.append(kit.cyl("DiskInlay", 10, 0.37 * s, 0.33 * s, 0.035 * s, (0.0, 0.09 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("ThrusterCore", 8, 0.28 * s, 0.18 * s, 0.07 * s, (0.0, -0.17 * s, 0.0), "Robe"))
        children.append(kit.octa("ThrusterGlow", 0.10 * s, (0.0, -0.19 * s, 0.0), "Glow", scale=(1.0, 0.45, 1.0)))
        for index in range(6):
            angle = index * math.pi / 3.0
            px, pz = math.cos(angle) * 0.43 * s, math.sin(angle) * 0.43 * s
            children.append(kit.box(f"RailPost{index + 1}", (0.04 * s, 0.20 * s, 0.04 * s), (px, 0.16 * s, pz), "Gold", rot=rotation_axis("y", -angle)))
            children.append(kit.octa(f"RailCap{index + 1}", 0.038 * s, (px, 0.28 * s, pz), "OwnerAccent"))
            children.append(kit.wedge(f"Fin{index + 1}", (0.055 * s, 0.15 * s, 0.16 * s), (math.cos(angle + 0.52) * 0.34 * s, -0.04 * s, math.sin(angle + 0.52) * 0.34 * s), "OwnerSecondary", rot=rotation_axis("y", -(angle + 0.52) + (math.pi if index % 2 else 0))))
        children.append(kit.cyl("RailRing", 10, 0.43 * s, 0.43 * s, 0.028 * s, (0.0, 0.24 * s, 0.0), "Gold"))
        # Singer figure
        children.append(kit.cyl("Robe", 7, 0.22 * s, 0.14 * s, 0.46 * s, (0.0, 0.10 * s, 0.0), "Porcelain"))
        children.append(kit.cyl("RobeHem", 7, 0.225 * s, 0.22 * s, 0.045 * s, (0.0, 0.105 * s, 0.0), "Gold"))
        children.append(kit.box("Mantle", (0.36 * s, 0.14 * s, 0.26 * s), (0.0, 0.58 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("Stole", (0.07 * s, 0.36 * s, 0.03 * s), (0.0, 0.36 * s, 0.16 * s), "OwnerAccent"))
        children.append(kit.octa("Head", 0.13 * s, (0.0, 0.78 * s, 0.0), "Porcelain", scale=(0.9, 1.1, 0.9)))
        children.append(kit.box("MaskSlitC", (0.03 * s, 0.135 * s, 0.02 * s), (0.0, 0.78 * s, 0.125 * s), "DarkStone"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MaskSlit{tag}", (0.022 * s, 0.09 * s, 0.02 * s), (side * 0.055 * s, 0.77 * s, 0.12 * s), "DarkStone"))
            children.append(kit.cyl(f"Arm{tag}", 5, 0.042 * s, 0.032 * s, 0.30 * s, (side * 0.22 * s, 0.64 * s, 0.02 * s), "Porcelain", rot=rotation_axis("z", side * -0.65)))
            children.append(kit.octa(f"Hand{tag}", 0.05 * s, (side * 0.32 * s, 0.56 * s, 0.12 * s), "Porcelain"))
        children.append(kit.cyl("Mitre", 6, 0.10 * s, 0.025 * s, 0.24 * s, (0.0, 0.88 * s, 0.0), "Gold"))
        children.append(kit.octa("MitreJewel", 0.05 * s, (0.0, 1.16 * s, 0.0), "OwnerAccent"))
        children.append(kit.cyl("HaloRing", 10, 0.26 * s, 0.26 * s, 0.03 * s, (0.0, 0.84 * s, -0.06 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("HaloInner", 10, 0.17 * s, 0.17 * s, 0.025 * s, (0.0, 0.84 * s, -0.06 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("Glow", 0.08 * s, (0.0, 0.84 * s, -0.06 * s), "Glow"))
        # Hymn tablet and voice projector (Muzzle)
        children.append(kit.box("TabletBack", (0.24 * s, 0.28 * s, 0.035 * s), (0.0, 0.58 * s, 0.21 * s), "Gold", rot=rotation_axis("x", -0.25)))
        children.append(kit.box("TabletFace", (0.19 * s, 0.23 * s, 0.02 * s), (0.0, 0.585 * s, 0.235 * s), "Glass", rot=rotation_axis("x", -0.25)))
        children.append(kit.octa("Muzzle", 0.07 * s, (0.0, 0.66 * s, 0.32 * s), "Glow", scale=(0.85, 0.9, 1.35)))
        # Organ pipes behind singer
        for index, (px, ph) in enumerate(((-0.20, 0.42), (-0.10, 0.62), (0.0, 0.78), (0.10, 0.60), (0.20, 0.40))):
            children.append(kit.cyl(f"Pipe{index + 1}", 6, 0.035 * s, 0.030 * s, ph * s, (px * s, 0.12 * s, -0.22 * s), "Gold" if index % 2 == 0 else "Porcelain"))
            children.append(kit.octa(f"PipeCap{index + 1}", 0.042 * s, (px * s, (0.12 + ph) * s + 0.02 * s, -0.22 * s), "OwnerAccent"))
        children.append(kit.box("PipeBase", (0.48 * s, 0.06 * s, 0.10 * s), (0.0, 0.16 * s, -0.22 * s), "OwnerSecondary"))
        kit.spin_node(children, 0.46 * s, [
            ("octa", "ChanterMote1", 0.05 * s, "Gold", 0.0, 0.58 * s, None, 0.0),
            ("octa", "ChanterMote2", 0.045 * s, "Glow", 1.571, 0.58 * s, None, 0.06 * s),
            ("octa", "ChanterMote3", 0.05 * s, "OwnerAccent", 3.142, 0.58 * s, None, 0.0),
            ("octa", "ChanterMote4", 0.045 * s, "Gold", 4.712, 0.58 * s, None, 0.06 * s),
        ])
        kit.spin_node(children, 0.38 * s, [
            ("octa", "ChanterInner1", 0.038 * s, "Glow", 0.5, 0.34 * s, None, 0.04 * s),
            ("octa", "ChanterInner2", 0.038 * s, "OwnerAccent", 2.594, 0.34 * s, None, 0.10 * s),
            ("octa", "ChanterInner3", 0.038 * s, "Gold", 4.689, 0.34 * s, None, -0.02 * s),
        ], name="SpinInner")
    elif kind == "eye":
        # Rorgh visitor: porcelain eye reliquary with iris, lid plates and orbiting lens shards.
        children.append(kit.octa("EyeBall", 0.28 * s, (0.0, 0.0, 0.0), "Porcelain", scale=(1.0, 1.0, 1.0)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"ShellPlate{tag}", (0.11 * s, 0.34 * s, 0.30 * s), (side * 0.25 * s, 0.0, 0.0), "OwnerPrimary", rot=rotation_axis("z", side * 0.15)))
            children.append(kit.box(f"SideSlit{tag}", (0.025 * s, 0.14 * s, 0.035 * s), (side * 0.27 * s, 0.02 * s, 0.15 * s), "DarkStone"))
            children.append(kit.box(f"ThrusterFin{tag}", (0.05 * s, 0.14 * s, 0.30 * s), (side * 0.18 * s, -0.26 * s, -0.08 * s), "Gold", rot=rotation_axis("z", side * 0.3)))
        children.append(kit.box("ShellTop", (0.34 * s, 0.10 * s, 0.30 * s), (0.0, 0.25 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("ShellBottom", (0.30 * s, 0.08 * s, 0.28 * s), (0.0, -0.25 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("TopSlitC", (0.03 * s, 0.035 * s, 0.14 * s), (0.0, 0.305 * s, 0.06 * s), "DarkStone"))
        children.append(kit.cyl("IrisRingOuter", 10, 0.20 * s, 0.18 * s, 0.09 * s, (0.0, 0.0, 0.18 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("IrisRingInner", 10, 0.17 * s, 0.14 * s, 0.06 * s, (0.0, 0.0, 0.24 * s), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("Glow", 0.14 * s, (0.0, 0.0, 0.23 * s), "Glow", scale=(1.0, 1.0, 0.55)))
        children.append(kit.octa("Pupil", 0.06 * s, (0.0, 0.0, 0.30 * s), "DarkStone", scale=(1.0, 1.0, 0.45)))
        children.append(kit.cyl("HaloBack", 10, 0.38 * s, 0.38 * s, 0.04 * s, (0.0, 0.0, -0.06 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("HaloFront", 10, 0.31 * s, 0.31 * s, 0.03 * s, (0.0, 0.0, 0.10 * s), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("Thruster", 8, 0.18 * s, 0.10 * s, 0.10 * s, (0.0, -0.38 * s, 0.0), "OwnerSecondary"))
        children.append(kit.octa("ThrusterGlow", 0.07 * s, (0.0, -0.42 * s, 0.0), "Glow", scale=(1.0, 0.5, 1.0)))
        children.append(kit.cyl("CrownSpike", 4, 0.04 * s, 0.0, 0.22 * s, (0.0, 0.34 * s, -0.04 * s), "Gold"))
        kit.spin_node(children, 0.0, [
            ("octa", "LensShard1", 0.06 * s, "Gold", 0.0, 0.48 * s, None, 0.04 * s),
            ("octa", "LensShard2", 0.06 * s, "OwnerAccent", 1.571, 0.48 * s, None, -0.08 * s),
            ("octa", "LensShard3", 0.06 * s, "Gold", 3.142, 0.48 * s, None, 0.06 * s),
            ("octa", "LensShard4", 0.06 * s, "OwnerAccent", 4.712, 0.48 * s, None, -0.04 * s),
        ])
        kit.spin_node(children, 0.0, [
            ("octa", "EyeInner1", 0.04 * s, "Glow", 0.5, 0.30 * s, None, 0.10 * s),
            ("octa", "EyeInner2", 0.04 * s, "Glow", 3.642, 0.30 * s, None, -0.10 * s),
        ], name="SpinInner")
    elif kind == "orb":
        # Rorgh herald: armored reliquary orb with gimbal rings, mask plates and tassels.
        children.append(kit.octa("Glow", 0.23 * s, (0.0, 0.0, 0.0), "Glow", scale=(1.0, 1.0, 1.0)))
        children.append(kit.cyl("CrownCap", 8, 0.17 * s, 0.08 * s, 0.18 * s, (0.0, 0.18 * s, 0.0), "Porcelain"))
        children.append(kit.cyl("LowerCap", 8, 0.08 * s, 0.18 * s, 0.16 * s, (0.0, -0.34 * s, 0.0), "Porcelain"))
        children.append(kit.octa("CrownFinial", 0.075 * s, (0.0, 0.43 * s, 0.0), "Gold", scale=(0.75, 1.5, 0.75)))
        for index in range(4):
            angle = index * math.pi / 2.0
            px, pz = math.cos(angle) * 0.22 * s, math.sin(angle) * 0.22 * s
            children.append(kit.box(f"ArmorPlate{index + 1}", (0.15 * s, 0.34 * s, 0.10 * s), (px, 0.0, pz), "OwnerPrimary", rot=rotation_axis("y", -angle)))
            children.append(kit.box(f"PlateSlit{index + 1}", (0.030 * s, 0.16 * s, 0.025 * s), (math.cos(angle) * 0.29 * s, 0.0, math.sin(angle) * 0.29 * s), "DarkStone", rot=rotation_axis("y", -angle)))
            children.append(kit.octa(f"PlateStud{index + 1}", 0.035 * s, (math.cos(angle) * 0.27 * s, 0.14 * s, math.sin(angle) * 0.27 * s), "Gold"))
        children.append(kit.cyl("GimbalRingA", 12, 0.45 * s, 0.45 * s, 0.04 * s, (0.0, 0.0, 0.0), "Gold"))
        children.append(kit.cyl("GimbalRingB", 12, 0.40 * s, 0.40 * s, 0.035 * s, (0.0, 0.0, 0.0), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("GimbalRingC", 12, 0.34 * s, 0.34 * s, 0.03 * s, (0.0, 0.0, 0.0), "Gold", rot=rotation_axis("z", math.pi / 2)))
        for index in range(4):
            angle = index * math.pi / 2.0 + math.pi / 4.0
            children.append(kit.box(f"Tassel{index + 1}", (0.04 * s, 0.26 * s, 0.04 * s), (math.cos(angle) * 0.18 * s, -0.44 * s, math.sin(angle) * 0.18 * s), "OwnerAccent"))
            children.append(kit.octa(f"TasselBead{index + 1}", 0.035 * s, (math.cos(angle) * 0.18 * s, -0.30 * s, math.sin(angle) * 0.18 * s), "Gold"))
        children.append(kit.octa("PendantLantern", 0.06 * s, (0.0, -0.50 * s, 0.0), "Glow"))
        kit.spin_node(children, 0.0, [
            ("box", "RingSegment1", (0.30 * s, 0.05 * s, 0.06 * s), "Gold", 0.0, 0.56 * s, rotation_axis("y", 0.0)),
            ("box", "RingSegment2", (0.30 * s, 0.05 * s, 0.06 * s), "Gold", 1.571, 0.56 * s, rotation_axis("y", 1.571)),
            ("box", "RingSegment3", (0.30 * s, 0.05 * s, 0.06 * s), "Gold", 3.142, 0.56 * s, rotation_axis("y", 3.142)),
            ("box", "RingSegment4", (0.30 * s, 0.05 * s, 0.06 * s), "Gold", 4.712, 0.56 * s, rotation_axis("y", 4.712)),
            ("octa", "OrbMote1", 0.045 * s, "Glow", 0.785, 0.58 * s, None, 0.06 * s),
            ("octa", "OrbMote2", 0.045 * s, "OwnerAccent", 2.356, 0.58 * s, None, -0.06 * s),
            ("octa", "OrbMote3", 0.045 * s, "Glow", 3.927, 0.58 * s, None, 0.06 * s),
            ("octa", "OrbMote4", 0.045 * s, "OwnerAccent", 5.498, 0.58 * s, None, -0.06 * s),
        ])
        kit.spin_node(children, 0.0, [
            ("octa", "OrbInner1", 0.04 * s, "Gold", 0.4, 0.30 * s, None, 0.08 * s),
            ("octa", "OrbInner2", 0.04 * s, "Glow", 2.494, 0.30 * s, None, -0.04 * s),
            ("octa", "OrbInner3", 0.04 * s, "OwnerAccent", 4.589, 0.30 * s, None, 0.06 * s),
            ("octa", "OrbInner4", 0.04 * s, "Gold", 6.683, 0.30 * s, None, -0.06 * s),
        ], name="SpinInner")
    elif kind == "hymn":
        # Rorgh hymn: hovering organ-cannon dais with angled golden barrels and halo rings.
        children.append(kit.cyl("Disk", 10, 0.54 * s, 0.42 * s, 0.16 * s, (0.0, -0.04 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("Rim", 10, 0.60 * s, 0.54 * s, 0.07 * s, (0.0, -0.11 * s, 0.0), "Gold"))
        children.append(kit.cyl("DiskInlay", 10, 0.44 * s, 0.40 * s, 0.04 * s, (0.0, 0.11 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("ThrusterCore", 8, 0.32 * s, 0.20 * s, 0.08 * s, (0.0, -0.18 * s, 0.0), "Robe"))
        children.append(kit.octa("ThrusterGlow", 0.11 * s, (0.0, -0.20 * s, 0.0), "Glow", scale=(1.0, 0.45, 1.0)))
        for index in range(6):
            angle = index * math.pi / 3.0
            px, pz = math.cos(angle) * 0.50 * s, math.sin(angle) * 0.50 * s
            children.append(kit.box(f"RailPost{index + 1}", (0.04 * s, 0.22 * s, 0.04 * s), (px, 0.18 * s, pz), "Gold", rot=rotation_axis("y", -angle)))
            children.append(kit.octa(f"RailCap{index + 1}", 0.04 * s, (px, 0.31 * s, pz), "OwnerAccent"))
        children.append(kit.cyl("RailRing", 10, 0.48 * s, 0.48 * s, 0.03 * s, (0.0, 0.27 * s, 0.0), "Gold"))
        for index, (px, ph) in enumerate(((-0.30, 0.62), (-0.15, 0.88), (0.0, 1.10), (0.15, 0.86), (0.30, 0.60))):
            children.append(kit.cyl(f"OrganPipe{index + 1}", 6, 0.055 * s, 0.04 * s, ph * s, (px * s, 0.16 * s, -0.16 * s), "Gold" if index % 2 == 0 else "Porcelain"))
            children.append(kit.octa(f"PipeCap{index + 1}", 0.06 * s, (px * s, (0.16 + ph) * s + 0.02 * s, -0.16 * s), "OwnerAccent", scale=(0.85, 1.2, 0.85)))
        children.append(kit.box("PipeBase", (0.72 * s, 0.08 * s, 0.14 * s), (0.0, 0.20 * s, -0.16 * s), "OwnerSecondary"))
        children.append(kit.box("CannonMount", (0.32 * s, 0.20 * s, 0.34 * s), (0.0, 0.28 * s, 0.18 * s), "Porcelain"))
        children.append(kit.cyl("CannonBarrel", 7, 0.13 * s, 0.085 * s, 0.78 * s, (0.0, 0.32 * s, 0.38 * s), "Gold", rot=rotation_axis("x", 0.95)))
        children.append(kit.cyl("CannonBand", 8, 0.15 * s, 0.13 * s, 0.07 * s, (0.0, 0.70 * s, 0.95 * s), "OwnerAccent", rot=rotation_axis("x", 0.95)))
        children.append(kit.octa("Muzzle", 0.10 * s, (0.0, 0.92 * s, 1.16 * s), "Glow", scale=(0.9, 0.9, 1.45)))
        children.append(kit.octa("Glow", 0.11 * s, (0.0, 0.44 * s, 0.06 * s), "Glow", scale=(1.0, 1.0, 0.8)))
        children.append(kit.cyl("HaloRing", 10, 0.36 * s, 0.36 * s, 0.035 * s, (0.0, 1.44 * s, -0.10 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("HaloCrest", 0.07 * s, (0.0, 1.44 * s, -0.10 * s), "Glow", scale=(0.85, 1.3, 0.85)))
        kit.spin_node(children, 0.46 * s, [
            ("octa", "HymnMote1", 0.055 * s, "Gold", 0.0, 0.62 * s, None, 0.0),
            ("octa", "HymnMote2", 0.05 * s, "Glow", 1.571, 0.62 * s, None, 0.06 * s),
            ("octa", "HymnMote3", 0.055 * s, "OwnerAccent", 3.142, 0.62 * s, None, 0.0),
            ("octa", "HymnMote4", 0.05 * s, "Gold", 4.712, 0.62 * s, None, 0.06 * s),
        ])
        kit.spin_node(children, 0.36 * s, [
            ("octa", "HymnInner1", 0.04 * s, "Glow", 0.5, 0.36 * s, None, 0.04 * s),
            ("octa", "HymnInner2", 0.04 * s, "OwnerAccent", 2.594, 0.36 * s, None, 0.10 * s),
            ("octa", "HymnInner3", 0.04 * s, "Gold", 4.689, 0.36 * s, None, -0.02 * s),
        ], name="SpinInner")
    elif kind == "page":
        # Unwritten marginal: floating open folio with quill, redaction ribbon and orbiting glyph shards.
        book_children = [
            kit.box("CoverL", (0.26 * s, 0.035 * s, 0.36 * s), (-0.13 * s, 0.0, 0.0), "Ink"),
            kit.box("CoverR", (0.26 * s, 0.035 * s, 0.36 * s), (0.13 * s, 0.0, 0.0), "Ink"),
            kit.box("PageL", (0.23 * s, 0.04 * s, 0.33 * s), (-0.125 * s, 0.035 * s, 0.0), "Parchment", rot=rotation_axis("z", -0.12)),
            kit.box("PageR", (0.23 * s, 0.04 * s, 0.33 * s), (0.125 * s, 0.035 * s, 0.0), "Parchment", rot=rotation_axis("z", 0.12)),
            kit.box("Spine", (0.05 * s, 0.055 * s, 0.37 * s), (0.0, 0.0, 0.0), "Crimson"),
            kit.box("InkLineL1", (0.12 * s, 0.012 * s, 0.022 * s), (-0.14 * s, 0.06 * s, 0.10 * s), "Ink"),
            kit.box("InkLineL2", (0.10 * s, 0.012 * s, 0.022 * s), (-0.14 * s, 0.06 * s, 0.02 * s), "Ink"),
            kit.box("InkLineR1", (0.12 * s, 0.012 * s, 0.022 * s), (0.14 * s, 0.06 * s, 0.10 * s), "Ink"),
            kit.box("GlyphR", (0.08 * s, 0.018 * s, 0.05 * s), (0.13 * s, 0.065 * s, -0.02 * s), "Cyan"),
            kit.box("Bookmark", (0.035 * s, 0.02 * s, 0.26 * s), (0.04 * s, 0.03 * s, 0.26 * s), "Crimson"),
            kit.box("CornerBracketL", (0.045 * s, 0.03 * s, 0.045 * s), (-0.25 * s, 0.01 * s, 0.16 * s), "Cyan"),
            kit.box("CornerBracketR", (0.045 * s, 0.03 * s, 0.045 * s), (0.25 * s, 0.01 * s, 0.16 * s), "Cyan"),
        ]
        children.append(kit.group("Book", book_children, pos=(0.0, 0.0, 0.0), rot=rotation_axis("x", 0.18)))
        children.append(kit.cyl("QuillShaft", 5, 0.018 * s, 0.012 * s, 0.48 * s, (0.04 * s, 0.03 * s, -0.06 * s), "Pale", rot=rotation_axis("x", -0.25)))
        children.append(kit.octa("QuillVane", 0.10 * s, (0.10 * s, 0.44 * s, 0.02 * s), "Parchment", scale=(0.45, 1.7, 0.8), rot=rotation_axis("z", -0.28)))
        children.append(kit.octa("Glow", 0.075 * s, (0.0, 0.16 * s, 0.02 * s), "Cyan", scale=(1.0, 0.65, 1.1)))
        children.append(kit.octa("Muzzle", 0.055 * s, (0.0, 0.045 * s, 0.36 * s), "Cyan", scale=(1.0, 0.7, 1.35)))
        children.append(kit.octa("GlyphDrift", 0.04 * s, (-0.16 * s, 0.14 * s, 0.08 * s), "Cyan"))
        kit.spin_node(children, 0.12 * s, [
            ("octa", "MarginShard1", 0.05 * s, "Cyan", 0.0, 0.44 * s, None, 0.0, rotation_axis("y", 0.4)),
            ("octa", "MarginShard2", 0.045 * s, "Parchment", 1.571, 0.44 * s, None, 0.06 * s),
            ("octa", "MarginShard3", 0.05 * s, "Cyan", 3.142, 0.44 * s, None, -0.04 * s),
            ("octa", "MarginShard4", 0.045 * s, "OwnerAccent", 4.712, 0.44 * s, None, 0.04 * s),
        ])
        kit.spin_node(children, 0.06 * s, [
            ("box", "InnerPage1", (0.11 * s, 0.018 * s, 0.15 * s), "Parchment", 0.5, 0.27 * s, rotation_axis("y", 0.5)),
            ("box", "InnerPage2", (0.10 * s, 0.018 * s, 0.14 * s), "Parchment", 3.642, 0.27 * s, rotation_axis("y", 3.642)),
        ], name="SpinInner")
    elif kind == "lens":
        # Unwritten surveyor: hovering brass-and-ink lens with tripod struts, chart fins and scan shards.
        children.append(kit.octa("LensBody", 0.26 * s, (0.0, 0.0, 0.0), "OwnerPrimary", scale=(1.15, 0.65, 1.15)))
        children.append(kit.box("TopFrame", (0.34 * s, 0.06 * s, 0.34 * s), (0.0, 0.15 * s, 0.0), "Ink"))
        children.append(kit.box("BottomFrame", (0.30 * s, 0.055 * s, 0.30 * s), (0.0, -0.15 * s, 0.0), "Ink"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"SideFrame{tag}", (0.055 * s, 0.30 * s, 0.055 * s), (side * 0.20 * s, 0.0, 0.16 * s), "Cyan"))
            children.append(kit.box(f"ChartFin{tag}", (0.05 * s, 0.22 * s, 0.32 * s), (side * 0.35 * s, 0.0, -0.04 * s), "Parchment", rot=rotation_axis("y", side * 0.18)))
            children.append(kit.box(f"FinGlyph{tag}", (0.03 * s, 0.10 * s, 0.16 * s), (side * 0.375 * s, 0.0, -0.04 * s), "Cyan", rot=rotation_axis("y", side * 0.18)))
        children.append(kit.cyl("LensBarrel", 10, 0.30 * s, 0.25 * s, 0.12 * s, (0.0, 0.0, 0.14 * s), "Ink", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("LensRingA", 10, 0.29 * s, 0.27 * s, 0.04 * s, (0.0, 0.0, 0.25 * s), "Cyan", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("LensRingB", 10, 0.25 * s, 0.21 * s, 0.06 * s, (0.0, 0.0, 0.27 * s), "Pale", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("Glow", 0.15 * s, (0.0, 0.0, 0.29 * s), "Cyan", scale=(1.0, 1.0, 0.45)))
        for index in range(4):
            angle = index * math.pi / 2.0 + math.pi / 4.0
            children.append(kit.box(f"LensHood{index + 1}", (0.11 * s, 0.045 * s, 0.18 * s), (math.cos(angle) * 0.29 * s, math.sin(angle) * 0.29 * s, 0.26 * s), "Pale", rot=rotation_axis("z", angle)))
        for index, angle in enumerate((0.4, 2.494, 4.589)):
            leg_x, leg_z = math.cos(angle) * 0.24 * s, math.sin(angle) * 0.24 * s
            children.append(kit.cyl(f"TripodLeg{index + 1}", 5, 0.025 * s, 0.018 * s, 0.34 * s, (leg_x, -0.38 * s, leg_z), "Ink", rot=rotation_axis("x", 0.32)))
            children.append(kit.octa(f"TripodFoot{index + 1}", 0.045 * s, (leg_x, -0.40 * s, leg_z + 0.10 * s), "Pale", scale=(1.0, 0.65, 1.2)))
        children.append(kit.cyl("HandleStem", 4, 0.022 * s, 0.018 * s, 0.18 * s, (0.0, 0.18 * s, -0.10 * s), "Ink"))
        children.append(kit.cyl("HandleRing", 8, 0.10 * s, 0.10 * s, 0.03 * s, (0.0, 0.38 * s, -0.10 * s), "Cyan", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("PlumbLine", 4, 0.012 * s, 0.012 * s, 0.24 * s, (0.0, -0.40 * s, 0.0), "Ink"))
        children.append(kit.octa("PlumbBob", 0.055 * s, (0.0, -0.66 * s, 0.0), "Cyan", scale=(0.8, 1.3, 0.8)))
        children.append(kit.octa("Muzzle", 0.06 * s, (0.0, 0.0, 0.35 * s), "Cyan", scale=(0.9, 0.9, 1.1)))
        kit.spin_node(children, 0.16 * s, [
            ("octa", "ScanBit1", 0.048 * s, "Cyan", 0.0, 0.46 * s, None, 0.0),
            ("octa", "ScanBit2", 0.045 * s, "Pale", 1.571, 0.46 * s, None, 0.06 * s),
            ("octa", "ScanBit3", 0.048 * s, "Cyan", 3.142, 0.46 * s, None, -0.04 * s),
            ("octa", "ScanBit4", 0.045 * s, "OwnerAccent", 4.712, 0.46 * s, None, 0.04 * s),
        ])
        kit.spin_node(children, 0.20 * s, [
            ("octa", "SurveyorInner1", 0.035 * s, "Cyan", 0.7, 0.27 * s, None, 0.0),
            ("octa", "SurveyorInner2", 0.035 * s, "Pale", 2.794, 0.27 * s, None, 0.06 * s),
            ("octa", "SurveyorInner3", 0.035 * s, "Cyan", 4.889, 0.27 * s, None, -0.04 * s),
        ], name="SpinInner")
    root = g.add_node(local, children=children)
    return g.finish(root)


def build_earthans_firecart(local, scale=1.02):
    kit = ModelKit("earthans")
    g = kit.g
    children = []
    s = scale
    wheel_specs = [(-0.34, 0.32, 0.16, "Front"), (0.34, 0.32, 0.16, "Front"), (-0.34, -0.30, 0.22, "Rear"), (0.34, -0.30, 0.22, "Rear")]
    for index, (wx, wz, rad, tag) in enumerate(wheel_specs):
        children.append(kit.cyl(f"Wheel{tag}{index % 2 + 1}", 8, rad * s, rad * s, 0.10 * s, (wx * s + 0.05 * s, (rad + 0.02) * s, wz * s), "Wood", rot=rotation_axis("z", math.pi / 2)))
        children.append(kit.cyl(f"WheelHub{tag}{index % 2 + 1}", 6, rad * 0.42 * s, rad * 0.42 * s, 0.12 * s, (wx * s + 0.04 * s, (rad + 0.02) * s, wz * s), "Metal", rot=rotation_axis("z", math.pi / 2)))
        children.append(kit.box(f"WheelSpokeA{index + 1}", (0.11 * s, 0.045 * s, rad * 1.75 * s), (wx * s, (rad + 0.02) * s, wz * s), "OwnerAccent"))
        children.append(kit.box(f"WheelSpokeB{index + 1}", (0.11 * s, rad * 1.75 * s, 0.045 * s), (wx * s, (rad + 0.02) * s, wz * s), "OwnerAccent"))
    children.append(kit.box("AxleFront", (0.84 * s, 0.055 * s, 0.055 * s), (0.0, 0.18 * s, 0.32 * s), "Metal"))
    children.append(kit.box("AxleRear", (0.84 * s, 0.06 * s, 0.06 * s), (0.0, 0.24 * s, -0.30 * s), "Metal"))
    children.append(kit.box("Chassis", (0.62 * s, 0.14 * s, 0.94 * s), (0.0, 0.40 * s, 0.0), "Wood"))
    for side, tag in ((-1, "L"), (1, "R")):
        children.append(kit.box(f"SideRail{tag}", (0.075 * s, 0.10 * s, 0.98 * s), (side * 0.34 * s, 0.46 * s, 0.0), "Lacquer"))
        children.append(kit.box(f"SideShield{tag}", (0.05 * s, 0.26 * s, 0.44 * s), (side * 0.38 * s, 0.48 * s, -0.04 * s), "OwnerSecondary"))
        children.append(kit.box(f"SideTrim{tag}", (0.055 * s, 0.055 * s, 0.46 * s), (side * 0.385 * s, 0.58 * s, -0.04 * s), "OwnerAccent"))
        children.append(kit.wedge(f"PlowBlade{tag}", (0.07 * s, 0.26 * s, 0.36 * s), (side * 0.30 * s, 0.24 * s, 0.46 * s), "Jade", rot=rotation_axis("y", side * 0.20)))
        children.append(kit.box(f"CanopyPost{tag}", (0.045 * s, 0.36 * s, 0.045 * s), (side * 0.24 * s, 0.82 * s, -0.44 * s), "Wood"))
        children.append(kit.box(f"CanopyPostFront{tag}", (0.045 * s, 0.36 * s, 0.045 * s), (side * 0.24 * s, 0.82 * s, 0.20 * s), "Wood"))
    children.append(kit.box("CanopyRail", (0.58 * s, 0.05 * s, 0.74 * s), (0.0, 1.02 * s, -0.12 * s), "OwnerSecondary"))
    children.append(kit.box("CanopyTrim", (0.62 * s, 0.035 * s, 0.78 * s), (0.0, 1.06 * s, -0.12 * s), "OwnerAccent"))
    for index, (ox, oz) in enumerate(((-0.30, 0.12), (0.30, 0.12), (-0.30, -0.36), (0.30, -0.36))):
        children.append(kit.octa(f"CanopyLeaf{index + 1}", 0.12 * s, (ox * s, 1.00 * s, oz * s), "Jade", scale=(1.25, 0.45, 1.1)))
    # Horizontal boiler tank with dome cap and bands
    children.append(kit.cyl("BoilerTank", 8, 0.20 * s, 0.20 * s, 0.52 * s, (0.0, 0.64 * s, -0.34 * s), "OwnerPrimary", rot=rotation_axis("x", math.pi / 2)))
    children.append(kit.octa("BoilerDome", 0.19 * s, (0.0, 0.64 * s, 0.18 * s), "OwnerPrimary", scale=(1.0, 1.0, 0.65)))
    for index, bz in enumerate((-0.20, 0.06)):
        children.append(kit.cyl(f"BoilerBand{index + 1}", 8, 0.215 * s, 0.215 * s, 0.05 * s, (0.0, 0.64 * s, bz * s), "Metal", rot=rotation_axis("x", math.pi / 2)))
    children.append(kit.cyl("BoilerBandFront", 8, 0.217 * s, 0.217 * s, 0.055 * s, (0.0, 0.64 * s, 0.12 * s), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
    children.append(kit.box("Firebox", (0.36 * s, 0.34 * s, 0.24 * s), (0.0, 0.56 * s, -0.46 * s), "Lacquer"))
    children.append(kit.box("FireboxGrate", (0.22 * s, 0.14 * s, 0.045 * s), (0.0, 0.54 * s, -0.585 * s), "Glow"))
    children.append(kit.box("FireboxBars", (0.24 * s, 0.025 * s, 0.05 * s), (0.0, 0.59 * s, -0.59 * s), "Metal"))
    children.append(kit.cyl("Chimney", 6, 0.055 * s, 0.04 * s, 0.46 * s, (0.0, 0.86 * s, -0.46 * s), "Metal"))
    children.append(kit.cyl("ChimneyCap", 6, 0.085 * s, 0.05 * s, 0.08 * s, (0.0, 1.30 * s, -0.46 * s), "OwnerAccent"))
    children.append(kit.octa("Glow", 0.085 * s, (0.0, 0.55 * s, -0.63 * s), "Glow", scale=(1.1, 1.0, 0.5)))
    # Dragon-mouth nozzle and flame heart (Muzzle)
    children.append(kit.box("NozzleNeck", (0.11 * s, 0.11 * s, 0.32 * s), (0.0, 0.68 * s, 0.32 * s), "OwnerSecondary"))
    children.append(kit.cyl("NozzleFlare", 6, 0.09 * s, 0.16 * s, 0.20 * s, (0.0, 0.68 * s, 0.48 * s), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
    children.append(kit.box("NozzleJawTop", (0.18 * s, 0.055 * s, 0.20 * s), (0.0, 0.78 * s, 0.62 * s), "OwnerPrimary"))
    children.append(kit.box("NozzleJawBottom", (0.16 * s, 0.05 * s, 0.18 * s), (0.0, 0.58 * s, 0.60 * s), "OwnerSecondary"))
    for side, tag in ((-1, "L"), (1, "R")):
        children.append(kit.cyl(f"NozzleHorn{tag}", 4, 0.038 * s, 0.0, 0.20 * s, (side * 0.10 * s, 0.80 * s, 0.54 * s), "Metal", rot=rotation_axis("z", side * -0.55)))
        children.append(kit.octa(f"NozzleFang{tag}", 0.035 * s, (side * 0.06 * s, 0.67 * s, 0.72 * s), "Porch", scale=(0.7, 1.3, 0.7)))
    children.append(kit.octa("Muzzle", 0.10 * s, (0.0, 0.68 * s, 0.78 * s), "Glow", scale=(0.9, 0.9, 1.4)))
    children.append(kit.cyl("ValveWheel", 6, 0.075 * s, 0.075 * s, 0.035 * s, (0.0, 0.50 * s, 0.30 * s), "Metal", rot=rotation_axis("z", math.pi / 2)))
    children.append(kit.cyl("Smokestack2", 5, 0.042 * s, 0.032 * s, 0.36 * s, (0.20 * s, 0.84 * s, -0.10 * s), "Metal"))
    # Fuel woodpile, bucket, banner and lantern
    for index, (lx, ly, lz) in enumerate(((-0.30, 0.50, -0.52), (-0.20, 0.50, -0.52), (-0.25, 0.62, -0.52))):
        children.append(kit.cyl(f"FuelLog{index + 1}", 5, 0.055 * s, 0.05 * s, 0.32 * s, (lx * s + 0.08 * s, ly * s, lz * s), "Wood", rot=rotation_axis("z", math.pi / 2)))
    children.append(kit.cyl("Bucket", 6, 0.075 * s, 0.065 * s, 0.14 * s, (0.36 * s, 0.44 * s, -0.34 * s), "Porch"))
    children.append(kit.cyl("BannerPole", 5, 0.022 * s, 0.028 * s, 1.24 * s, (-0.34 * s, 0.42 * s, -0.20 * s), "Wood"))
    children.append(kit.box("Banner", (0.30 * s, 0.20 * s, 0.03 * s), (-0.20 * s, 1.52 * s, -0.20 * s), "OwnerAccent"))
    children.append(kit.octa("BannerFinial", 0.055 * s, (-0.34 * s, 1.70 * s, -0.20 * s), "Metal", scale=(0.7, 1.5, 0.7)))
    children.append(kit.cyl("BellMount", 4, 0.015 * s, 0.015 * s, 0.10 * s, (0.24 * s, 0.94 * s, 0.20 * s), "Metal"))
    children.append(kit.octa("Bell", 0.05 * s, (0.24 * s, 0.94 * s, 0.20 * s), "Metal", scale=(0.8, 1.2, 0.8)))
    kit.spin_node(children, 0.78 * s, [
        ("octa", "Ember1", 0.045 * s, "Glow", 0.0, 0.34 * s, None, 0.0),
        ("octa", "Ember2", 0.040 * s, "OwnerAccent", 1.571, 0.34 * s, None, 0.08 * s),
        ("octa", "Ember3", 0.045 * s, "Glow", 3.142, 0.34 * s, None, -0.04 * s),
        ("octa", "Ember4", 0.040 * s, "OwnerAccent", 4.712, 0.34 * s, None, 0.06 * s),
    ])
    root = g.add_node(local, children=children)
    return g.finish(root)


def build_construct_variant(race, local, scale=1.0, heavy=False, tall=False, artillery=False, golem=False, caster=False, style=""):
    kit = ModelKit(race)
    g = kit.g
    children = []
    s = scale
    if artillery and race == "earthans":
        # Earthans dragon cannon: wheeled siege carriage with lacquered dragon-mouth barrel.
        for index, (wx, wz, rad) in enumerate(((-0.42, 0.34, 0.18), (0.42, 0.34, 0.18), (-0.42, -0.34, 0.22), (0.42, -0.34, 0.22))):
            children.append(kit.cyl(f"Wheel{index + 1}", 8, rad * s, rad * s, 0.11 * s, (wx * s + 0.055 * s, (rad + 0.02) * s, wz * s), "Wood", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.cyl(f"WheelHub{index + 1}", 6, rad * 0.42 * s, rad * 0.42 * s, 0.13 * s, (wx * s + 0.05 * s, (rad + 0.02) * s, wz * s), "Metal", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.box(f"WheelSpokeA{index + 1}", (0.12 * s, 0.05 * s, rad * 1.75 * s), (wx * s, (rad + 0.02) * s, wz * s), "OwnerAccent"))
            children.append(kit.box(f"WheelSpokeB{index + 1}", (0.12 * s, rad * 1.75 * s, 0.05 * s), (wx * s, (rad + 0.02) * s, wz * s), "OwnerAccent"))
        children.append(kit.box("AxleFront", (0.98 * s, 0.06 * s, 0.06 * s), (0.0, 0.20 * s, 0.34 * s), "Metal"))
        children.append(kit.box("AxleRear", (0.98 * s, 0.07 * s, 0.07 * s), (0.0, 0.24 * s, -0.34 * s), "Metal"))
        children.append(kit.box("Carriage", (0.72 * s, 0.20 * s, 0.86 * s), (0.0, 0.32 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("CarriageTop", (0.62 * s, 0.08 * s, 0.74 * s), (0.0, 0.46 * s, 0.02 * s), "OwnerSecondary"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"SideRail{tag}", (0.09 * s, 0.11 * s, 0.96 * s), (side * 0.40 * s, 0.36 * s, 0.0), "Wood"))
            children.append(kit.box(f"SideShield{tag}", (0.055 * s, 0.28 * s, 0.44 * s), (side * 0.43 * s, 0.44 * s, 0.04 * s), "OwnerSecondary"))
            children.append(kit.box(f"SideTrim{tag}", (0.06 * s, 0.05 * s, 0.46 * s), (side * 0.435 * s, 0.56 * s, 0.04 * s), "OwnerAccent"))
            children.append(kit.box(f"SideTrimLow{tag}", (0.06 * s, 0.05 * s, 0.46 * s), (side * 0.435 * s, 0.32 * s, 0.04 * s), "Jade"))
            children.append(kit.box(f"BarrelBrace{tag}", (0.07 * s, 0.58 * s, 0.08 * s), (side * 0.24 * s, 0.66 * s, 0.18 * s), "Wood", rot=rotation_axis("x", 0.70)))
        children.append(kit.box("Trail", (0.15 * s, 0.12 * s, 0.66 * s), (0.0, 0.22 * s, -0.62 * s), "Wood", rot=rotation_axis("x", -0.16)))
        children.append(kit.wedge("TrailSpade", (0.26 * s, 0.22 * s, 0.20 * s), (0.0, 0.10 * s, -0.90 * s), "Metal"))
        # Barrel axis angled up and forward
        angle = 0.78
        dir_y, dir_z = math.cos(angle), math.sin(angle)
        p0y, p0z = 0.62 * s, -0.10 * s
        length = 0.90 * s
        children.append(kit.cyl("Barrel", 7, 0.16 * s, 0.115 * s, length, (0.0, p0y, p0z), "OwnerSecondary", rot=rotation_axis("x", angle)))
        for index, t in enumerate((0.16, 0.44, 0.72)):
            frac = t
            by = p0y + dir_y * length * frac
            bz = p0z + dir_z * length * frac
            radius = (0.16 + (0.115 - 0.16) * frac) * s + 0.018 * s
            children.append(kit.cyl(f"BarrelBand{index + 1}", 8, radius, radius, 0.055 * s, (0.0, by, bz), "Metal" if index % 2 == 0 else "Jade", rot=rotation_axis("x", angle)))
        children.append(kit.octa("BreechKnob", 0.12 * s, (0.0, p0y - dir_y * 0.10 * s, p0z - dir_z * 0.10 * s), "Metal"))
        my = p0y + dir_y * length
        mz = p0z + dir_z * length
        # Dragon head group aligned along barrel
        head_children = [
            kit.cyl("HeadCollar", 8, 0.18 * s, 0.16 * s, 0.09 * s, (0.0, -0.02 * s, 0.0), "Jade"),
            kit.box("HeadCrest", (0.27 * s, 0.22 * s, 0.20 * s), (0.0, 0.10 * s, 0.02 * s), "OwnerPrimary"),
            kit.box("UpperSnout", (0.20 * s, 0.24 * s, 0.11 * s), (0.0, 0.26 * s, 0.07 * s), "OwnerSecondary"),
            kit.box("LowerJaw", (0.18 * s, 0.20 * s, 0.08 * s), (0.0, 0.16 * s, -0.07 * s), "OwnerAccent"),
            kit.box("JawHinge", (0.21 * s, 0.08 * s, 0.15 * s), (0.0, 0.06 * s, -0.05 * s), "Metal"),
            kit.octa("HeadCrestJade", 0.085 * s, (0.0, 0.14 * s, 0.14 * s), "Jade", scale=(0.6, 1.5, 0.8)),
        ]
        for side, tag in ((-1, "L"), (1, "R")):
            head_children.extend([
                kit.cyl(f"DragonHorn{tag}", 4, 0.055 * s, 0.0, 0.32 * s, (side * 0.13 * s, 0.05 * s, 0.13 * s), "Metal", rot=rotation_axis("x", -0.35)),
                kit.cyl(f"DragonWhisker{tag}", 4, 0.022 * s, 0.012 * s, 0.40 * s, (side * 0.12 * s, 0.28 * s, 0.04 * s), "OwnerAccent", rot=rotation_axis("z", side * 0.85)),
                kit.octa(f"DragonEye{tag}", 0.045 * s, (side * 0.115 * s, 0.17 * s, 0.105 * s), "Glow"),
                kit.octa(f"DragonFang{tag}", 0.04 * s, (side * 0.075 * s, 0.24 * s, 0.08 * s), "Porch", scale=(0.65, 1.3, 0.65)),
                kit.octa(f"DragonToothLow{tag}", 0.035 * s, (side * 0.07 * s, 0.20 * s, 0.02 * s), "Porch", scale=(0.65, 1.25, 0.65)),
            ])
        children.append(kit.group("DragonHead", head_children, pos=(0.0, my, mz), rot=rotation_axis("x", angle)))
        children.append(kit.octa("Muzzle", 0.10 * s, (0.0, my + dir_y * 0.42 * s - dir_z * 0.04 * s, mz + dir_z * 0.42 * s + dir_y * 0.04 * s), "Glow", scale=(0.95, 1.05, 0.95)))
        # Powder shells, rack, banner and glow rune
        children.append(kit.box("AmmoRack", (0.16 * s, 0.08 * s, 0.42 * s), (0.44 * s, 0.30 * s, -0.10 * s), "Wood"))
        for index in range(3):
            sz = (-0.26 + index * 0.14) * s
            children.append(kit.cyl(f"Shell{index + 1}", 5, 0.05 * s, 0.05 * s, 0.22 * s, (0.44 * s, 0.32 * s, sz), "Metal" if index % 2 == 0 else "Jade"))
            children.append(kit.octa(f"ShellTip{index + 1}", 0.045 * s, (0.44 * s, 0.56 * s, sz), "OwnerAccent"))
        children.append(kit.octa("Glow", 0.09 * s, (0.0, 0.62 * s, -0.28 * s), "Glow", scale=(0.9, 1.3, 0.9)))
        children.append(kit.cyl("BannerPole", 5, 0.022 * s, 0.028 * s, 1.10 * s, (-0.36 * s, 0.42 * s, -0.42 * s), "Wood"))
        children.append(kit.box("Banner", (0.28 * s, 0.20 * s, 0.03 * s), (-0.22 * s, 1.42 * s, -0.42 * s), "OwnerAccent"))
        children.append(kit.octa("BannerFinial", 0.055 * s, (-0.36 * s, 1.56 * s, -0.42 * s), "Jade", scale=(0.7, 1.5, 0.7)))
        children.append(kit.cyl("RamRod", 5, 0.018 * s, 0.018 * s, 0.64 * s, (0.36 * s, 0.44 * s, 0.24 * s), "Wood"))
        kit.spin_node(children, (p0y + dir_y * length * 0.45), [
            ("octa", "AimMote1", 0.045 * s, "Glow", 0.0, 0.44 * s, None, 0.0),
            ("octa", "AimMote2", 0.042 * s, "OwnerAccent", 1.571, 0.44 * s, None, 0.06 * s),
            ("octa", "AimMote3", 0.045 * s, "Glow", 3.142, 0.44 * s, None, -0.02 * s),
            ("octa", "AimMote4", 0.042 * s, "Jade", 4.712, 0.44 * s, None, 0.04 * s),
        ], x=0.0, z=(p0z + dir_z * length * 0.45))
        kit.spin_node(children, (p0y + dir_y * length * 0.45), [
            ("octa", "AimInner1", 0.035 * s, "OwnerAccent", 0.6, 0.28 * s, None, 0.04 * s),
            ("octa", "AimInner2", 0.035 * s, "Glow", 2.694, 0.28 * s, None, -0.04 * s),
            ("octa", "AimInner3", 0.035 * s, "Metal", 4.789, 0.28 * s, None, 0.02 * s),
        ], name="SpinInner", x=0.0, z=(p0z + dir_z * length * 0.45))
    elif artillery:
        # Unwritten revisionist: easel-framed quill howitzer with scroll rack and floating pages.
        children.append(kit.box("Plinth", (0.98 * s, 0.08 * s, 1.00 * s), (0.0, 0.04 * s, 0.0), "Ink"))
        children.append(kit.box("Base", (0.86 * s, 0.18 * s, 0.94 * s), (0.0, 0.17 * s, 0.0), "Stone"))
        children.append(kit.box("BaseTrim", (0.92 * s, 0.06 * s, 0.30 * s), (0.0, 0.15 * s, 0.36 * s), "Ink"))
        for side, tag in ((-1, "L"), (1, "R")):
            wx = side * 0.46 * s
            children.append(kit.cyl(f"Wheel{tag}", 8, 0.25 * s, 0.25 * s, 0.14 * s, (wx + 0.07 * s, 0.31 * s, -0.08 * s), "Ink", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.cyl(f"WheelHub{tag}", 6, 0.09 * s, 0.09 * s, 0.16 * s, (wx + 0.06 * s, 0.31 * s, -0.08 * s), "Cyan", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.box(f"WheelSpokeA{tag}", (0.15 * s, 0.05 * s, 0.42 * s), (wx, 0.31 * s, -0.08 * s), "Parchment"))
            children.append(kit.box(f"WheelSpokeB{tag}", (0.15 * s, 0.42 * s, 0.05 * s), (wx, 0.31 * s, -0.08 * s), "Parchment"))
            children.append(kit.box(f"EaselLeg{tag}", (0.085 * s, 0.76 * s, 0.10 * s), (side * 0.28 * s, 0.56 * s, -0.04 * s), "Ink", rot=rotation_axis("x", -0.18)))
            children.append(kit.box(f"EaselFoot{tag}", (0.10 * s, 0.09 * s, 0.42 * s), (side * 0.28 * s, 0.24 * s, -0.04 * s), "Stone"))
            children.append(kit.box(f"QuillVane{tag}", (0.10 * s, 0.46 * s, 0.07 * s), (side * 0.18 * s, 0.78 * s, -0.34 * s), "Parchment", rot=rotation_axis("z", side * 0.35)))
            children.append(kit.box(f"VaneGlyph{tag}", (0.035 * s, 0.28 * s, 0.08 * s), (side * 0.19 * s, 0.78 * s, -0.34 * s), "Cyan", rot=rotation_axis("z", side * 0.35)))
        children.append(kit.box("EaselCrossbar", (0.68 * s, 0.07 * s, 0.10 * s), (0.0, 0.56 * s, -0.16 * s), "Ink"))
        angle = 0.80
        dir_y, dir_z = math.cos(angle), math.sin(angle)
        p0y, p0z = 0.48 * s, -0.34 * s
        length = 1.02 * s
        children.append(kit.cyl("QuillBarrel", 7, 0.145 * s, 0.095 * s, length, (0.0, p0y, p0z), "Parchment", rot=rotation_axis("x", angle)))
        for index, frac in enumerate((0.16, 0.42, 0.68, 0.90)):
            by = p0y + dir_y * length * frac
            bz = p0z + dir_z * length * frac
            radius = (0.145 + (0.095 - 0.145) * frac) * s + 0.016 * s
            children.append(kit.cyl(f"BarrelBand{index + 1}", 8, radius, radius, 0.055 * s, (0.0, by, bz), "Cyan" if index % 2 == 0 else "Ink", rot=rotation_axis("x", angle)))
        children.append(kit.octa("BreechInkPot", 0.13 * s, (0.0, p0y - dir_y * 0.08 * s, p0z - dir_z * 0.08 * s), "Ink", scale=(1.0, 1.2, 1.0)))
        my = p0y + dir_y * length * 0.98
        mz = p0z + dir_z * length * 0.98
        nib_children = [
            kit.cyl("NibCollar", 8, 0.13 * s, 0.105 * s, 0.06 * s, (0.0, 0.0, 0.0), "Cyan"),
            kit.cyl("NibCone", 4, 0.10 * s, 0.0, 0.24 * s, (0.0, 0.04 * s, 0.0), "Parchment", rot=rotation_axis("y", math.pi / 4)),
            kit.box("NibSlit", (0.028 * s, 0.18 * s, 0.12 * s), (0.0, 0.12 * s, 0.09 * s), "Ink"),
        ]
        children.append(kit.group("NibHead", nib_children, pos=(0.0, my, mz), rot=rotation_axis("x", angle)))
        children.append(kit.octa("Muzzle", 0.085 * s, (0.0, my + dir_y * 0.30 * s, mz + dir_z * 0.30 * s), "Cyan", scale=(0.95, 1.25, 0.95)))
        # Scroll rack, ink vats and banner
        children.append(kit.box("ScrollRack", (0.48 * s, 0.16 * s, 0.24 * s), (0.0, 0.32 * s, -0.40 * s), "Ink"))
        for index, (sx, sh) in enumerate(((-0.15, 0.30), (0.0, 0.36), (0.15, 0.28))):
            children.append(kit.cyl(f"Scroll{index + 1}", 6, 0.045 * s, 0.045 * s, sh * s, (sx * s, 0.36 * s, -0.40 * s), "Parchment"))
            children.append(kit.box(f"ScrollSeal{index + 1}", (0.045 * s, 0.05 * s, 0.02 * s), (sx * s, (0.36 + sh * 0.7) * s, -0.285 * s), "Crimson"))
        children.append(kit.cyl("InkVat", 7, 0.15 * s, 0.12 * s, 0.26 * s, (-0.36 * s, 0.26 * s, 0.10 * s), "Ink"))
        children.append(kit.cyl("InkVatRim", 7, 0.16 * s, 0.155 * s, 0.04 * s, (-0.36 * s, 0.50 * s, 0.10 * s), "Cyan"))
        children.append(kit.octa("Glow", 0.10 * s, (-0.36 * s, 0.56 * s, 0.10 * s), "Cyan", scale=(0.95, 0.8, 0.95)))
        children.append(kit.cyl("BannerPole", 5, 0.022 * s, 0.026 * s, 1.10 * s, (0.38 * s, 0.42 * s, -0.36 * s), "Ink"))
        children.append(kit.box("Banner", (0.28 * s, 0.20 * s, 0.03 * s), (0.24 * s, 1.42 * s, -0.36 * s), "Crimson"))
        children.append(kit.box("BannerGlyph", (0.14 * s, 0.06 * s, 0.035 * s), (0.24 * s, 1.42 * s, -0.34 * s), "Cyan"))
        children.append(kit.box("Counterweight", (0.24 * s, 0.22 * s, 0.20 * s), (0.0, 0.34 * s, -0.66 * s), "Stone"))
        children.append(kit.cyl("GuideRodA", 5, 0.025 * s, 0.025 * s, 0.80 * s, (0.0, 0.34 * s, -0.10 * s), "Stone", rot=rotation_axis("x", 0.55)))
        spin_children = []
        for index in range(4):
            angle_c = index * math.pi / 2.0 + 0.3
            spin_children.append(kit.box(
                f"BarragePage{index + 1}",
                (0.20 * s, 0.022 * s, 0.26 * s),
                (math.cos(angle_c) * 0.55 * s, (index % 2) * 0.08 * s, math.sin(angle_c) * 0.55 * s),
                "Parchment",
                rot=rotation_axis("y", angle_c),
            ))
            spin_children.append(kit.box(
                f"BarrageGlyph{index + 1}",
                (0.06 * s, 0.03 * s, 0.08 * s),
                (math.cos(angle_c) * 0.42 * s, 0.04 * s, math.sin(angle_c) * 0.42 * s),
                "Cyan" if index % 2 == 0 else "Crimson",
                rot=rotation_axis("y", angle_c),
            ))
        children.append(kit.group("Spin", spin_children, pos=(0.0, 0.94 * s, 0.02 * s)))
        kit.spin_node(children, 0.90 * s, [
            ("octa", "BarrageInner1", 0.045 * s, "Crimson", 0.5, 0.32 * s, None, 0.04 * s),
            ("octa", "BarrageInner2", 0.045 * s, "Cyan", 2.594, 0.32 * s, None, -0.04 * s),
            ("octa", "BarrageInner3", 0.045 * s, "Parchment", 4.689, 0.32 * s, None, 0.04 * s),
        ], name="SpinInner", x=0.0, z=0.02 * s)
    elif golem:
        # Unwritten draft golem: towering manuscript-and-stone automaton with rune core and glyph pages.
        for side, name in ((-1, "LegL"), (1, "LegR")):
            node_children = [
                kit.box(f"{name}Thigh", (0.22 * s, 0.30 * s, 0.24 * s), (0.0, -0.15 * s, 0.0), "Stone"),
                kit.box(f"{name}ThighBand", (0.24 * s, 0.05 * s, 0.26 * s), (0.0, -0.10 * s, 0.0), "Cyan"),
                kit.box(f"{name}Shin", (0.20 * s, 0.32 * s, 0.22 * s), (0.0, -0.44 * s, 0.02 * s), "OwnerSecondary"),
                kit.box(f"{name}Page", (0.17 * s, 0.22 * s, 0.035 * s), (0.0, -0.42 * s, 0.14 * s), "Parchment"),
                kit.box(f"{name}Foot", (0.26 * s, 0.12 * s, 0.36 * s), (0.0, -0.58 * s, 0.06 * s), "Ink"),
                kit.box(f"{name}Toe", (0.20 * s, 0.08 * s, 0.12 * s), (0.0, -0.60 * s, 0.25 * s), "Parchment"),
            ]
            children.append(g.add_node(name, translation=(side * 0.22 * s, 0.64 * s, 0.0), children=node_children))
        children.append(kit.box("Pelvis", (0.48 * s, 0.22 * s, 0.32 * s), (0.0, 0.68 * s, 0.0), "Ink"))
        children.append(kit.box("Belt", (0.52 * s, 0.08 * s, 0.36 * s), (0.0, 0.78 * s, 0.0), "OwnerAccent"))
        children.append(kit.box("Torso", (0.72 * s, 0.62 * s, 0.44 * s), (0.0, 1.08 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("TorsoPlate", (0.56 * s, 0.46 * s, 0.08 * s), (0.0, 1.10 * s, 0.23 * s), "Parchment"))
        children.append(kit.box("PlateBorderTop", (0.60 * s, 0.05 * s, 0.09 * s), (0.0, 1.35 * s, 0.235 * s), "Ink"))
        children.append(kit.box("PlateBorderBottom", (0.60 * s, 0.05 * s, 0.09 * s), (0.0, 0.85 * s, 0.235 * s), "Ink"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"PlateBorder{tag}", (0.05 * s, 0.46 * s, 0.09 * s), (side * 0.28 * s, 1.10 * s, 0.235 * s), "Cyan"))
            for index in range(3):
                children.append(kit.box(f"RibSlab{tag}{index + 1}", (0.06 * s, 0.16 * s, 0.38 * s), (side * 0.37 * s, (0.94 + index * 0.16) * s, -0.02 * s), "Parchment" if index % 2 == 0 else "Stone"))
            children.append(kit.box(f"ChestBracket{tag}", (0.08 * s, 0.09 * s, 0.46 * s), (side * 0.34 * s, 1.38 * s, 0.0), "Cyan"))
        children.append(kit.box("ChestInlay", (0.20 * s, 0.06 * s, 0.03 * s), (0.0, 1.24 * s, 0.275 * s), "Ink"))
        children.append(kit.box("ChestInlayB", (0.14 * s, 0.05 * s, 0.03 * s), (0.0, 0.96 * s, 0.275 * s), "Crimson"))
        children.append(kit.octa("Glow", 0.14 * s, (0.0, 1.10 * s, 0.31 * s), "Cyan", scale=(1.0, 1.0, 0.5)))
        # Shoulders built like stacked tomes and huge asymmetric arms
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Pauldron{tag}", (0.32 * s, 0.22 * s, 0.42 * s), (side * 0.48 * s, 1.38 * s, 0.0), "OwnerSecondary"))
            children.append(kit.box(f"PauldronPage{tag}", (0.34 * s, 0.08 * s, 0.44 * s), (side * 0.48 * s, 1.43 * s, 0.0), "Parchment"))
            children.append(kit.box(f"PauldronBand{tag}", (0.345 * s, 0.055 * s, 0.45 * s), (side * 0.48 * s, 1.48 * s, 0.0), "Ink"))
            children.append(kit.box(f"PauldronBracket{tag}", (0.06 * s, 0.16 * s, 0.44 * s), (side * 0.65 * s, 1.42 * s, 0.0), "Cyan"))
            children.append(kit.box(f"UpperArm{tag}", (0.20 * s, 0.30 * s, 0.24 * s), (side * 0.48 * s, 1.18 * s, 0.0), "Ink"))
        # Right arm: huge striking fist wrapped in group named Muzzle for runtime attack recoil
        children.append(kit.box("RightForearm", (0.24 * s, 0.34 * s, 0.28 * s), (0.50 * s, 0.94 * s, 0.04 * s), "Stone"))
        children.append(kit.box("RightCuff", (0.26 * s, 0.08 * s, 0.30 * s), (0.50 * s, 0.80 * s, 0.04 * s), "Parchment"))
        children.append(kit.box("RightCuffBand", (0.27 * s, 0.04 * s, 0.31 * s), (0.50 * s, 0.76 * s, 0.04 * s), "Cyan"))
        fist_children = [
            kit.box("FistBlock", (0.30 * s, 0.26 * s, 0.30 * s), (0.0, 0.0, 0.0), "OwnerSecondary"),
            kit.box("FistKnuckleA", (0.08 * s, 0.12 * s, 0.10 * s), (-0.09 * s, 0.01 * s, 0.17 * s), "Stone"),
            kit.box("FistKnuckleB", (0.08 * s, 0.12 * s, 0.10 * s), (0.01 * s, 0.01 * s, 0.17 * s), "Stone"),
            kit.box("FistKnuckleC", (0.08 * s, 0.12 * s, 0.10 * s), (0.11 * s, 0.01 * s, 0.17 * s), "Stone"),
            kit.box("FistThumb", (0.09 * s, 0.14 * s, 0.12 * s), (-0.17 * s, -0.02 * s, 0.08 * s), "Ink"),
            kit.box("FistBand", (0.32 * s, 0.06 * s, 0.32 * s), (0.0, -0.09 * s, 0.0), "Cyan"),
        ]
        children.append(kit.group("Muzzle", fist_children, pos=(0.50 * s, 0.62 * s, 0.06 * s)))
        # Left arm: folio tower shield
        children.append(kit.box("LeftForearm", (0.24 * s, 0.34 * s, 0.28 * s), (-0.50 * s, 0.94 * s, 0.04 * s), "Stone"))
        children.append(kit.box("FolioShield", (0.34 * s, 0.54 * s, 0.10 * s), (-0.58 * s, 0.86 * s, 0.20 * s), "Parchment"))
        children.append(kit.box("ShieldSpine", (0.06 * s, 0.54 * s, 0.12 * s), (-0.58 * s, 0.86 * s, 0.205 * s), "Ink"))
        children.append(kit.box("ShieldBorderTop", (0.36 * s, 0.05 * s, 0.11 * s), (-0.58 * s, 1.12 * s, 0.20 * s), "Ink"))
        children.append(kit.box("ShieldBorderBottom", (0.36 * s, 0.05 * s, 0.11 * s), (-0.58 * s, 0.60 * s, 0.20 * s), "Ink"))
        children.append(kit.box("ShieldGlyphA", (0.10 * s, 0.10 * s, 0.04 * s), (-0.58 * s, 0.98 * s, 0.27 * s), "Cyan"))
        children.append(kit.box("ShieldGlyphB", (0.14 * s, 0.05 * s, 0.04 * s), (-0.58 * s, 0.78 * s, 0.27 * s), "Cyan"))
        # Head: blocky folio face with quill crest and caliper antennae
        children.append(kit.box("Neck", (0.24 * s, 0.12 * s, 0.24 * s), (0.0, 1.44 * s, 0.0), "Ink"))
        children.append(kit.box("HeadBlock", (0.28 * s, 0.26 * s, 0.26 * s), (0.0, 1.60 * s, 0.04 * s), "OwnerSecondary"))
        children.append(kit.box("FacePlate", (0.22 * s, 0.18 * s, 0.05 * s), (0.0, 1.60 * s, 0.18 * s), "Parchment"))
        children.append(kit.box("EyeL", (0.05 * s, 0.035 * s, 0.03 * s), (-0.06 * s, 1.64 * s, 0.21 * s), "Cyan"))
        children.append(kit.box("EyeR", (0.05 * s, 0.035 * s, 0.03 * s), (0.06 * s, 1.64 * s, 0.21 * s), "Cyan"))
        children.append(kit.box("MouthBar", (0.12 * s, 0.03 * s, 0.03 * s), (0.0, 1.54 * s, 0.21 * s), "Ink"))
        children.append(kit.cyl("QuillCrest", 5, 0.035 * s, 0.012 * s, 0.34 * s, (0.0, 1.72 * s, -0.02 * s), "Parchment", rot=rotation_axis("x", -0.20)))
        children.append(kit.octa("QuillCrestTip", 0.07 * s, (0.0, 2.06 * s, 0.05 * s), "Parchment", scale=(0.55, 1.5, 0.8), rot=rotation_axis("x", -0.20)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"CaliperAntenna{tag}", (0.035 * s, 0.30 * s, 0.035 * s), (side * 0.19 * s, 1.80 * s, 0.02 * s), "Cyan", rot=rotation_axis("z", side * -0.25)))
            children.append(kit.octa(f"CaliperTip{tag}", 0.04 * s, (side * 0.25 * s, 1.94 * s, 0.02 * s), "Cyan"))
        # Back scroll spires and frame ribs
        for index, (bx, bh) in enumerate(((-0.22, 0.62), (0.0, 0.86), (0.22, 0.56))):
            children.append(kit.cyl(f"BackScroll{index + 1}", 6, 0.07 * s, 0.055 * s, bh * s, (bx * s, 1.34 * s, -0.26 * s), "Parchment" if index != 1 else "OwnerSecondary"))
            children.append(kit.box(f"ScrollBand{index + 1}", (0.13 * s, 0.05 * s, 0.13 * s), (bx * s, (1.34 + bh * 0.6) * s, -0.26 * s), "Ink"))
            children.append(kit.octa(f"ScrollTip{index + 1}", 0.055 * s, (bx * s, (1.34 + bh) * s + 0.02 * s, -0.26 * s), "Cyan"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"BackFrame{tag}", (0.055 * s, 0.84 * s, 0.055 * s), (side * 0.28 * s, 1.28 * s, -0.32 * s), "Cyan"))
            children.append(kit.box(f"BackFrameFoot{tag}", (0.06 * s, 0.06 * s, 0.26 * s), (side * 0.28 * s, 0.86 * s, -0.24 * s), "Ink"))
        children.append(kit.box("BackFrameTop", (0.62 * s, 0.055 * s, 0.055 * s), (0.0, 1.72 * s, -0.32 * s), "Cyan"))
        spin_children = []
        for index in range(4):
            angle = index * math.pi / 2.0 + 0.25
            spin_children.append(kit.box(
                f"GlyphPage{index + 1}",
                (0.20 * s, 0.025 * s, 0.26 * s),
                (math.cos(angle) * 0.72 * s, (index % 2) * 0.10 * s, math.sin(angle) * 0.72 * s),
                "Parchment",
                rot=rotation_axis("y", angle),
            ))
            spin_children.append(kit.box(
                f"GlyphPageMark{index + 1}",
                (0.06 * s, 0.03 * s, 0.09 * s),
                (math.cos(angle) * 0.60 * s, 0.04 * s, math.sin(angle) * 0.60 * s),
                "Cyan",
                rot=rotation_axis("y", angle),
            ))
        children.append(kit.group("Spin", spin_children, pos=(0.0, 1.42 * s, 0.0)))
        kit.spin_node(children, 1.40 * s, [
            ("octa", "GolemInner1", 0.055 * s, "Cyan", 0.4, 0.44 * s, None, 0.04 * s),
            ("octa", "GolemInner2", 0.05 * s, "OwnerAccent", 2.494, 0.44 * s, None, 0.10 * s),
            ("octa", "GolemInner3", 0.055 * s, "Cyan", 4.589, 0.44 * s, None, -0.04 * s),
        ], name="SpinInner")
    elif tall:
        # Rorgh censer: tall masked walker swinging a golden thurible on chains.
        kit.leg_pair(children, 0.44 * s, 0.13 * s, 0.42 * s, 0.12 * s, 0.15 * s, "Robe")
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Foot{tag}", (0.17 * s, 0.10 * s, 0.25 * s), (side * 0.13 * s, 0.06 * s, 0.04 * s), "DarkStone"))
        children.append(kit.cyl("Robe", 8, 0.32 * s, 0.17 * s, 0.86 * s, (0.0, 0.42 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("OverRobe", 7, 0.30 * s, 0.20 * s, 0.34 * s, (0.0, 0.74 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("RobeHem", 8, 0.325 * s, 0.315 * s, 0.05 * s, (0.0, 0.42 * s, 0.0), "Gold"))
        children.append(kit.cyl("RobeBand", 8, 0.295 * s, 0.285 * s, 0.045 * s, (0.0, 0.82 * s, 0.0), "Gold"))
        children.append(kit.box("Stole", (0.09 * s, 0.60 * s, 0.03 * s), (0.0, 0.76 * s, 0.24 * s), "Gold"))
        children.append(kit.box("StoleInlay", (0.045 * s, 0.40 * s, 0.035 * s), (0.0, 0.76 * s, 0.26 * s), "DarkStone"))
        children.append(kit.box("Mantle", (0.38 * s, 0.16 * s, 0.28 * s), (0.0, 1.08 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("ChestPlate", (0.30 * s, 0.24 * s, 0.28 * s), (0.0, 1.04 * s, 0.02 * s), "Porcelain"))
        children.append(kit.octa("ChestEmber", 0.07 * s, (0.0, 1.04 * s, 0.17 * s), "Glow", scale=(0.9, 1.1, 0.6)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Pauldron{tag}", (0.20 * s, 0.12 * s, 0.26 * s), (side * 0.27 * s, 1.12 * s, 0.0), "Porcelain", rot=rotation_axis("z", side * 0.16)))
            children.append(kit.box(f"PauldronTrim{tag}", (0.21 * s, 0.04 * s, 0.27 * s), (side * 0.275 * s, 1.18 * s, 0.0), "Gold", rot=rotation_axis("z", side * 0.16)))
            children.append(kit.box(f"Arm{tag}", (0.10 * s, 0.36 * s, 0.12 * s), (side * 0.28 * s, 0.94 * s, 0.03 * s), "Porcelain"))
            children.append(kit.octa(f"Hand{tag}", 0.055 * s, (side * 0.28 * s, 0.76 * s, 0.08 * s), "Porcelain"))
        children.append(kit.octa("Head", 0.15 * s, (0.0, 1.34 * s, 0.0), "Porcelain", scale=(0.9, 1.1, 0.9)))
        children.append(kit.box("MaskSlitC", (0.032 * s, 0.14 * s, 0.02 * s), (0.0, 1.34 * s, 0.145 * s), "DarkStone"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MaskSlit{tag}", (0.024 * s, 0.095 * s, 0.02 * s), (side * 0.055 * s, 1.33 * s, 0.14 * s), "DarkStone"))
        children.append(kit.box("MaskBrow", (0.19 * s, 0.035 * s, 0.04 * s), (0.0, 1.43 * s, 0.12 * s), "Gold"))
        children.append(kit.cyl("Crown", 6, 0.12 * s, 0.025 * s, 0.26 * s, (0.0, 1.46 * s, 0.0), "Gold"))
        children.append(kit.octa("CrownJewel", 0.055 * s, (0.0, 1.74 * s, 0.0), "OwnerAccent"))
        children.append(kit.cyl("HaloRing", 10, 0.25 * s, 0.25 * s, 0.03 * s, (0.0, 1.38 * s, -0.07 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("HaloInner", 9, 0.165 * s, 0.165 * s, 0.025 * s, (0.0, 1.38 * s, -0.07 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        # Crook with suspended thurible at front
        children.append(kit.cyl("CrookStaff", 5, 0.032 * s, 0.026 * s, 0.92 * s, (0.30 * s, 1.04 * s, 0.04 * s), "Gold"))
        children.append(kit.cyl("CrookStaffSeg2", 5, 0.026 * s, 0.022 * s, 0.24 * s, (0.30 * s, 0.52 * s, 0.04 * s), "Gold"))
        children.append(kit.box("CrookArm", (0.045 * s, 0.045 * s, 0.42 * s), (0.30 * s, 1.96 * s, 0.22 * s), "Gold"))
        children.append(kit.octa("CrookJoint", 0.06 * s, (0.30 * s, 1.96 * s, 0.02 * s), "OwnerAccent"))
        for index, (cx, cz) in enumerate(((0.20, 0.36), (0.40, 0.36), (0.30, 0.26), (0.30, 0.46))):
            children.append(kit.box(f"CenserChain{index + 1}", (0.015 * s, 0.52 * s, 0.015 * s), (cx * s, 1.70 * s, cz * s), "Gold", rot=rotation_axis("z", (0.30 - cx) * 0.8)))
        children.append(kit.cyl("CenserBowl", 8, 0.19 * s, 0.10 * s, 0.18 * s, (0.30 * s, 1.26 * s, 0.36 * s), "Gold"))
        children.append(kit.cyl("CenserRim", 8, 0.205 * s, 0.195 * s, 0.045 * s, (0.30 * s, 1.42 * s, 0.36 * s), "OwnerAccent"))
        children.append(kit.cyl("CenserLid", 8, 0.115 * s, 0.045 * s, 0.12 * s, (0.30 * s, 1.46 * s, 0.36 * s), "Gold"))
        children.append(kit.octa("CenserFinial", 0.055 * s, (0.30 * s, 1.62 * s, 0.36 * s), "OwnerAccent"))
        for index in range(3):
            angle = index * 2.0 * math.pi / 3.0
            children.append(kit.cyl(f"CenserFoot{index + 1}", 4, 0.04 * s, 0.0, 0.12 * s, (0.30 * s + math.cos(angle) * 0.13 * s, 1.16 * s, 0.36 * s + math.sin(angle) * 0.13 * s), "Gold"))
        children.append(kit.octa("Glow", 0.12 * s, (0.30 * s, 1.36 * s, 0.36 * s), "Glow", scale=(0.9, 1.35, 0.9)))
        children.append(kit.octa("Muzzle", 0.10 * s, (0.30 * s, 1.68 * s, 0.36 * s), "Glow", scale=(0.9, 1.35, 0.9)))
        children.append(kit.box("BackReliquary", (0.28 * s, 0.48 * s, 0.12 * s), (0.0, 1.22 * s, -0.20 * s), "Porcelain"))
        children.append(kit.box("BackReliquaryTrim", (0.30 * s, 0.06 * s, 0.13 * s), (0.0, 1.42 * s, -0.20 * s), "Gold"))
        children.append(kit.box("BackReliquaryTrimLow", (0.30 * s, 0.06 * s, 0.13 * s), (0.0, 1.02 * s, -0.20 * s), "Gold"))
        children.append(kit.octa("BackRelicGlow", 0.07 * s, (0.0, 1.22 * s, -0.28 * s), "Glow"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"BaseLantern{tag}", 0.06 * s, (side * 0.40 * s, 0.34 * s, 0.22 * s), "Glow"))
            children.append(kit.cyl(f"LanternPost{tag}", 4, 0.018 * s, 0.018 * s, 0.34 * s, (side * 0.40 * s, 0.0, 0.22 * s), "Gold"))
        kit.spin_node(children, 1.44 * s, [
            ("octa", "CenserMote1", 0.05 * s, "Glow", 0.0, 0.30 * s, None, 0.0),
            ("octa", "CenserMote2", 0.045 * s, "OwnerAccent", 1.571, 0.30 * s, None, 0.10 * s),
            ("octa", "CenserMote3", 0.05 * s, "Gold", 3.142, 0.30 * s, None, 0.0),
            ("octa", "CenserMote4", 0.045 * s, "Glow", 4.712, 0.30 * s, None, 0.12 * s),
        ], x=0.30 * s, z=0.36 * s)
        kit.spin_node(children, 1.44 * s, [
            ("octa", "CenserInner1", 0.04 * s, "Gold", 0.5, 0.17 * s, None, 0.06 * s),
            ("octa", "CenserInner2", 0.04 * s, "Glow", 2.594, 0.17 * s, None, 0.14 * s),
            ("octa", "CenserInner3", 0.04 * s, "OwnerAccent", 4.689, 0.17 * s, None, 0.02 * s),
        ], name="SpinInner", x=0.30 * s, z=0.36 * s)
    elif heavy:
        # Rorgh weaver: four-armed porcelain loom automaton with warp threads and shuttles.
        for side, name in ((-1, "LegL"), (1, "LegR")):
            node_children = [
                kit.box(f"{name}Thigh", (0.18 * s, 0.34 * s, 0.22 * s), (0.0, -0.17 * s, 0.0), "OwnerSecondary"),
                kit.box(f"{name}Shin", (0.16 * s, 0.28 * s, 0.20 * s), (0.0, -0.44 * s, 0.02 * s), "Porcelain"),
                kit.octa(f"{name}Knee", 0.085 * s, (0.0, -0.32 * s, 0.11 * s), "Gold"),
                kit.box(f"{name}KneeBand", (0.18 * s, 0.05 * s, 0.22 * s), (0.0, -0.32 * s, 0.02 * s), "Gold"),
                kit.box(f"{name}Foot", (0.21 * s, 0.10 * s, 0.32 * s), (0.0, -0.55 * s, 0.06 * s), "Gold"),
            ]
            children.append(g.add_node(name, translation=(side * 0.20 * s, 0.60 * s, 0.0), children=node_children))
        children.append(kit.box("Pelvis", (0.46 * s, 0.20 * s, 0.30 * s), (0.0, 0.68 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("Waist", 7, 0.27 * s, 0.21 * s, 0.16 * s, (0.0, 0.76 * s, 0.0), "Gold"))
        children.append(kit.box("Torso", (0.56 * s, 0.48 * s, 0.36 * s), (0.0, 1.08 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("ChestPlate", (0.44 * s, 0.30 * s, 0.40 * s), (0.0, 1.10 * s, 0.02 * s), "Porcelain"))
        children.append(kit.box("ChestTrimTop", (0.46 * s, 0.05 * s, 0.41 * s), (0.0, 1.27 * s, 0.02 * s), "Gold"))
        children.append(kit.box("ChestTrimLow", (0.46 * s, 0.05 * s, 0.41 * s), (0.0, 0.92 * s, 0.02 * s), "Gold"))
        children.append(kit.octa("Glow", 0.12 * s, (0.0, 1.08 * s, 0.21 * s), "Glow", scale=(1.0, 1.15, 0.6)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Pauldron{tag}", (0.24 * s, 0.16 * s, 0.32 * s), (side * 0.36 * s, 1.28 * s, 0.0), "Porcelain", rot=rotation_axis("z", side * 0.14)))
            children.append(kit.box(f"PauldronTrim{tag}", (0.25 * s, 0.05 * s, 0.33 * s), (side * 0.37 * s, 1.35 * s, 0.0), "Gold", rot=rotation_axis("z", side * 0.14)))
            children.append(kit.octa(f"ShoulderSpike{tag}", 0.07 * s, (side * 0.48 * s, 1.36 * s, 0.0), "Gold", scale=(0.7, 1.4, 0.7)))
            children.append(kit.cyl(f"Spool{tag}", 6, 0.09 * s, 0.09 * s, 0.20 * s, (side * 0.42 * s, 1.42 * s, -0.08 * s), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl(f"SpoolFlange{tag}", 6, 0.11 * s, 0.11 * s, 0.035 * s, (side * 0.42 * s, 1.42 * s, -0.03 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.box(f"UpperArm{tag}", (0.15 * s, 0.30 * s, 0.18 * s), (side * 0.44 * s, 1.14 * s, 0.02 * s), "Porcelain"))
            children.append(kit.octa(f"Elbow{tag}", 0.075 * s, (side * 0.44 * s, 0.96 * s, 0.04 * s), "Gold"))
            children.append(kit.box(f"Forearm{tag}", (0.16 * s, 0.30 * s, 0.18 * s), (side * 0.44 * s, 0.82 * s, 0.06 * s), "OwnerSecondary"))
            children.append(kit.box(f"Gauntlet{tag}", (0.19 * s, 0.16 * s, 0.22 * s), (side * 0.44 * s, 0.62 * s, 0.08 * s), "Gold"))
            children.append(kit.box(f"ToolArm{tag}", (0.09 * s, 0.10 * s, 0.44 * s), (side * 0.30 * s, 1.02 * s, 0.24 * s), "Porcelain"))
            children.append(kit.octa(f"PincerA{tag}", 0.055 * s, (side * 0.35 * s, 1.02 * s, 0.48 * s), "Gold", scale=(0.6, 0.8, 1.5), rot=rotation_axis("y", side * 0.3)))
            children.append(kit.octa(f"PincerB{tag}", 0.055 * s, (side * 0.25 * s, 1.02 * s, 0.48 * s), "Gold", scale=(0.6, 0.8, 1.5), rot=rotation_axis("y", side * -0.3)))
        # Loom frame on back with warp threads and tapestry
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"LoomPost{tag}", (0.09 * s, 1.08 * s, 0.09 * s), (side * 0.27 * s, 1.00 * s, -0.27 * s), "Gold"))
            children.append(kit.octa(f"LoomPostCap{tag}", 0.055 * s, (side * 0.27 * s, 1.56 * s, -0.27 * s), "Gold"))
        for index, ly in enumerate((0.62, 1.00, 1.38)):
            children.append(kit.box(f"LoomBeam{index + 1}", (0.64 * s, 0.07 * s, 0.08 * s), (0.0, ly * s, -0.27 * s), "OwnerSecondary"))
        for index in range(5):
            tx = (-0.20 + index * 0.10) * s
            children.append(kit.box(f"WarpThread{index + 1}", (0.018 * s, 0.78 * s, 0.02 * s), (tx, 1.00 * s, -0.325 * s), "Glass"))
        children.append(kit.box("Tapestry", (0.46 * s, 0.46 * s, 0.04 * s), (0.0, 1.02 * s, -0.335 * s), "OwnerAccent"))
        children.append(kit.box("TapestryMarkA", (0.20 * s, 0.06 * s, 0.045 * s), (0.0, 1.12 * s, -0.35 * s), "Gold"))
        children.append(kit.box("TapestryMarkB", (0.10 * s, 0.10 * s, 0.045 * s), (0.0, 0.98 * s, -0.35 * s), "Porcelain"))
        children.append(kit.box("TapestryMarkC", (0.24 * s, 0.04 * s, 0.045 * s), (0.0, 0.86 * s, -0.35 * s), "Gold"))
        # Head and halo
        children.append(kit.octa("Head", 0.14 * s, (0.0, 1.46 * s, 0.02 * s), "Porcelain", scale=(0.9, 1.1, 0.9)))
        children.append(kit.box("MaskSlitC", (0.03 * s, 0.13 * s, 0.02 * s), (0.0, 1.46 * s, 0.15 * s), "DarkStone"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MaskSlit{tag}", (0.024 * s, 0.09 * s, 0.02 * s), (side * 0.05 * s, 1.45 * s, 0.145 * s), "DarkStone"))
        children.append(kit.box("MaskBrow", (0.18 * s, 0.035 * s, 0.04 * s), (0.0, 1.55 * s, 0.125 * s), "Gold"))
        children.append(kit.cyl("Crest", 5, 0.09 * s, 0.02 * s, 0.20 * s, (0.0, 1.58 * s, 0.0), "Gold"))
        children.append(kit.cyl("HaloRing", 10, 0.23 * s, 0.23 * s, 0.03 * s, (0.0, 1.50 * s, -0.06 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        kit.spin_node(children, 1.58 * s, [
            ("octa", "Shuttle1", 0.07 * s, "OwnerAccent", 0.0, 0.58 * s, (0.9, 0.5, 1.4)),
            ("octa", "Shuttle2", 0.07 * s, "Gold", 1.571, 0.58 * s, (0.9, 0.5, 1.4)),
            ("octa", "Shuttle3", 0.07 * s, "OwnerAccent", 3.142, 0.58 * s, (0.9, 0.5, 1.4)),
            ("octa", "Shuttle4", 0.07 * s, "Gold", 4.712, 0.58 * s, (0.9, 0.5, 1.4)),
        ])
        kit.spin_node(children, 1.50 * s, [
            ("octa", "WeaverInner1", 0.045 * s, "Glow", 0.5, 0.36 * s, None, 0.06 * s),
            ("octa", "WeaverInner2", 0.045 * s, "Gold", 2.594, 0.36 * s, None, -0.04 * s),
            ("octa", "WeaverInner3", 0.045 * s, "OwnerAccent", 4.689, 0.36 * s, None, 0.04 * s),
        ], name="SpinInner")
    elif caster and race == "earthans":
        # Earthans augur: robed diviner with astrolabe staff, charms and scroll case.
        kit.leg_pair(children, 0.44 * s, 0.12 * s, 0.40 * s, 0.11 * s, 0.14 * s, "Wood")
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Boot{tag}", (0.16 * s, 0.10 * s, 0.24 * s), (side * 0.12 * s, 0.06 * s, 0.04 * s), "Lacquer"))
        children.append(kit.cyl("Robe", 8, 0.30 * s, 0.16 * s, 0.62 * s, (0.0, 0.36 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("RobeHem", 8, 0.305 * s, 0.295 * s, 0.05 * s, (0.0, 0.36 * s, 0.0), "OwnerAccent"))
        children.append(kit.cyl("OverRobe", 7, 0.27 * s, 0.19 * s, 0.34 * s, (0.0, 0.64 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("Stole", (0.08 * s, 0.42 * s, 0.03 * s), (0.0, 0.62 * s, 0.20 * s), "OwnerAccent"))
        children.append(kit.box("StoleGlyph", (0.045 * s, 0.10 * s, 0.035 * s), (0.0, 0.68 * s, 0.215 * s), "Jade"))
        children.append(kit.box("Mantle", (0.40 * s, 0.14 * s, 0.28 * s), (0.0, 0.94 * s, 0.0), "OwnerSecondary"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Shoulder{tag}", (0.16 * s, 0.09 * s, 0.23 * s), (side * 0.27 * s, 0.93 * s, 0.0), "Porch", rot=rotation_axis("z", side * 0.18)))
            children.append(kit.cyl(f"Sleeve{tag}", 5, 0.055 * s, 0.045 * s, 0.34 * s, (side * 0.24 * s, 0.72 * s, 0.03 * s), "OwnerPrimary", rot=rotation_axis("z", side * -0.45)))
            children.append(kit.octa(f"Hand{tag}", 0.05 * s, (side * 0.31 * s, 0.62 * s, 0.10 * s), "Skin"))
        children.append(kit.octa("Head", 0.15 * s, (0.0, 1.06 * s, 0.0), "Skin", scale=(0.95, 1.05, 0.95)))
        children.append(kit.octa("Beard", 0.11 * s, (0.0, 0.98 * s, 0.12 * s), "Porch", scale=(0.85, 1.3, 0.55)))
        children.append(kit.box("Eyebrow", (0.20 * s, 0.035 * s, 0.045 * s), (0.0, 1.11 * s, 0.12 * s), "Porch"))
        children.append(kit.cyl("HatBrim", 8, 0.32 * s, 0.30 * s, 0.035 * s, (0.0, 1.14 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("HatCrown", 8, 0.20 * s, 0.10 * s, 0.20 * s, (0.0, 1.17 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("HatBand", 8, 0.205 * s, 0.185 * s, 0.045 * s, (0.0, 1.19 * s, 0.0), "OwnerAccent"))
        children.append(kit.octa("HatTalisman", 0.055 * s, (0.0, 1.22 * s, 0.19 * s), "Jade", scale=(0.9, 1.25, 0.5)))
        children.append(kit.octa("HatTop", 0.05 * s, (0.0, 1.40 * s, 0.0), "Metal"))
        children.append(kit.cyl("ScrollCase", 6, 0.09 * s, 0.09 * s, 0.42 * s, (0.0, 0.78 * s, -0.22 * s), "Wood", rot=rotation_axis("z", math.pi / 2)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.cyl(f"ScrollCaseEnd{tag}", 6, 0.10 * s, 0.10 * s, 0.04 * s, (side * 0.22 * s - 0.02 * s, 0.78 * s, -0.22 * s), "Metal", rot=rotation_axis("z", math.pi / 2)))
        # Astrolabe staff
        children.append(kit.cyl("Staff", 5, 0.03 * s, 0.026 * s, 1.42 * s, (0.34 * s, 0.14 * s, 0.10 * s), "Wood"))
        for index, sy in enumerate((0.46, 0.92, 1.26)):
            children.append(kit.cyl(f"StaffRing{index + 1}", 5, 0.045 * s, 0.045 * s, 0.05 * s, (0.34 * s, sy * s, 0.10 * s), "Metal"))
        children.append(kit.octa("Glow", 0.11 * s, (0.34 * s, 1.64 * s, 0.10 * s), "Glow", scale=(1.0, 1.2, 1.0)))
        children.append(kit.cyl("AstrolabeRingA", 10, 0.18 * s, 0.18 * s, 0.025 * s, (0.34 * s, 1.62 * s, 0.10 * s), "Metal", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("AstrolabeRingB", 10, 0.14 * s, 0.14 * s, 0.022 * s, (0.34 * s, 1.62 * s, 0.10 * s), "OwnerAccent", rot=rotation_axis("z", math.pi / 2)))
        children.append(kit.cyl("StaffCurl", 5, 0.03 * s, 0.018 * s, 0.26 * s, (0.26 * s, 1.48 * s, 0.10 * s), "Metal", rot=rotation_axis("z", 0.6)))
        children.append(kit.octa("StaffCharmL", 0.055 * s, (0.22 * s, 1.46 * s, 0.10 * s), "Jade", scale=(0.75, 1.3, 0.75)))
        children.append(kit.octa("StaffCharmR", 0.05 * s, (0.46 * s, 1.40 * s, 0.10 * s), "OwnerAccent", scale=(0.75, 1.3, 0.75)))
        children.append(kit.cyl("CharmChain", 4, 0.012 * s, 0.012 * s, 0.14 * s, (0.46 * s, 1.26 * s, 0.10 * s), "Metal"))
        children.append(kit.box("BeltTome", (0.16 * s, 0.20 * s, 0.08 * s), (-0.25 * s, 0.64 * s, 0.12 * s), "OwnerAccent", rot=rotation_axis("z", 0.15)))
        kit.spin_node(children, 1.60 * s, [
            ("octa", "AugurMote1", 0.05 * s, "Jade", 0.0, 0.42 * s, None, 0.0, rotation_axis("y", 0.4)),
            ("octa", "AugurMote2", 0.05 * s, "Glow", 1.571, 0.42 * s, None, 0.06 * s),
            ("octa", "AugurMote3", 0.05 * s, "OwnerAccent", 3.142, 0.42 * s, None, -0.04 * s),
            ("octa", "AugurMote4", 0.05 * s, "Jade", 4.712, 0.42 * s, None, 0.04 * s),
        ], x=0.0, z=0.10 * s)
        kit.spin_node(children, 1.60 * s, [
            ("octa", "AugurInner1", 0.038 * s, "Glow", 0.5, 0.26 * s, None, 0.04 * s),
            ("octa", "AugurInner2", 0.038 * s, "OwnerAccent", 2.594, 0.26 * s, None, 0.10 * s),
            ("octa", "AugurInner3", 0.038 * s, "Jade", 4.689, 0.26 * s, None, 0.0),
        ], name="SpinInner", x=0.0, z=0.10 * s)
    elif caster and race == "choir" and style == "spitter":
        # Choir spitter: squat bulbous plant with glowing sac and curved spitting tube.
        kit.leg_pair(children, 0.34 * s, 0.14 * s, 0.30 * s, 0.10 * s, 0.12 * s, "Stem")
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"RootFoot{tag}", (0.16 * s, 0.08 * s, 0.22 * s), (side * 0.14 * s, 0.05 * s, 0.04 * s), "Bark"))
        children.append(kit.octa("BulbBody", 0.32 * s, (0.0, 0.48 * s, 0.0), "OwnerPrimary", scale=(1.05, 0.95, 1.1)))
        children.append(kit.octa("Underbelly", 0.22 * s, (0.0, 0.36 * s, 0.04 * s), "OwnerSecondary", scale=(1.05, 0.7, 1.05)))
        for index, (sx, sy, sz, mat) in enumerate(((-0.16, 0.56, 0.16, "Leaf"), (0.16, 0.56, 0.16, "Leaf"), (0.0, 0.62, 0.20, "LeafLight"), (-0.20, 0.66, -0.04, "LeafLight"), (0.20, 0.66, -0.04, "Leaf"))):
            children.append(kit.octa(f"CollarLeaf{index + 1}", 0.13 * s, (sx * s, sy * s, sz * s), mat, scale=(1.25, 0.45, 1.0), rot=rotation_axis("z", (index - 2) * -0.2)))
        children.append(kit.octa("Glow", 0.17 * s, (0.0, 0.74 * s, -0.16 * s), "Glow", scale=(1.0, 1.15, 1.0)))
        for index, (gx, gz) in enumerate(((-0.18, -0.20), (0.18, -0.20), (0.0, -0.28), (-0.16, 0.02), (0.16, 0.02))):
            children.append(kit.octa(f"SacGlow{index + 1}", 0.06 * s, (gx * s, 0.60 * s, gz * s), "Glow", scale=(0.9, 1.15, 0.9)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"ShoulderCap{tag}", 0.11 * s, (side * 0.24 * s, 0.78 * s, -0.02 * s), "Cap", scale=(0.85, 1.2, 0.85)))
            children.append(kit.cyl(f"LittleArm{tag}", 5, 0.035 * s, 0.022 * s, 0.28 * s, (side * 0.20 * s, 0.44 * s, 0.16 * s), "Stem", rot=rotation_axis("z", side * -0.8)))
            children.append(kit.octa(f"Eye{tag}", 0.04 * s, (side * 0.07 * s, 0.60 * s, 0.22 * s), "Teeth"))
            children.append(kit.octa(f"CheekPod{tag}", 0.065 * s, (side * 0.16 * s, 0.50 * s, 0.16 * s), "Cap", scale=(0.9, 1.1, 0.9)))
        # Arched spitting neck
        base1 = (0.0, 0.56 * s, 0.12 * s)
        angle1 = 0.80
        len1 = 0.34 * s
        top1 = (0.0, base1[1] + math.cos(angle1) * len1, base1[2] + math.sin(angle1) * len1)
        angle2 = 1.0
        len2 = 0.30 * s
        top2 = (0.0, top1[1] + math.cos(angle2) * len2, top1[2] + math.sin(angle2) * len2)
        children.append(kit.cyl("SpoutNeck1", 6, 0.11 * s, 0.085 * s, len1, base1, "Stem", rot=rotation_axis("x", angle1)))
        children.append(kit.cyl("SpoutNeck2", 6, 0.085 * s, 0.07 * s, len2, top1, "Stem", rot=rotation_axis("x", angle2)))
        angle3 = 1.15
        children.append(kit.cyl("SpoutMouth", 6, 0.075 * s, 0.135 * s, 0.15 * s, top2, "Cap", rot=rotation_axis("x", angle3)))
        mx = 0.0
        my = top2[1] + math.cos(angle3) * 0.16 * s
        mz = top2[2] + math.sin(angle3) * 0.16 * s
        children.append(kit.octa("Muzzle", 0.095 * s, (mx, my, mz), "Glow", scale=(0.95, 0.95, 1.35)))
        for index in range(4):
            angle_p = index * math.pi / 2.0 + 0.4
            children.append(kit.octa(f"MouthPetal{index + 1}", 0.055 * s, (mx + math.cos(angle_p) * 0.11 * s, my + math.sin(angle_p) * 0.11 * s, mz - 0.05 * s), "Teeth", scale=(0.85, 0.85, 1.35)))
        for index, (tx, tz) in enumerate(((-0.28, 0.06), (0.28, 0.06), (0.0, -0.30))):
            children.append(kit.cyl(f"RootTendril{index + 1}", 4, 0.045 * s, 0.025 * s, 0.34 * s, (tx * s, 0.03 * s, tz * s), "Bark", rot=rotation_axis("z", tx * 1.1)))
        kit.spin_node(children, 0.86 * s, [
            ("octa", "SpitterSpore1", 0.05 * s, "Glow", 0.0, 0.44 * s, None, 0.0),
            ("octa", "SpitterSpore2", 0.045 * s, "LeafLight", 1.571, 0.44 * s, None, 0.06 * s),
            ("octa", "SpitterSpore3", 0.05 * s, "Glow", 3.142, 0.44 * s, None, -0.03 * s),
            ("octa", "SpitterSpore4", 0.045 * s, "Cap", 4.712, 0.44 * s, None, 0.05 * s),
        ])
    elif caster and race == "choir":
        # Choir chorister: mushroom-capped brood priest with censer bell and orbiting seeds.
        kit.leg_pair(children, 0.42 * s, 0.11 * s, 0.38 * s, 0.10 * s, 0.13 * s, "Stem")
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"RootFoot{tag}", (0.15 * s, 0.08 * s, 0.22 * s), (side * 0.11 * s, 0.04 * s, 0.04 * s), "Bark"))
        children.append(kit.cyl("Robe", 7, 0.29 * s, 0.18 * s, 0.54 * s, (0.0, 0.36 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("RobeTrim", 7, 0.295 * s, 0.28 * s, 0.05 * s, (0.0, 0.37 * s, 0.0), "OwnerAccent"))
        for index in range(4):
            angle = index * math.pi / 2.0 + 0.3
            children.append(kit.octa(f"SkirtFrond{index + 1}", 0.11 * s, (math.cos(angle) * 0.26 * s, 0.50 * s, math.sin(angle) * 0.26 * s), "LeafLight" if index % 2 == 0 else "Leaf", scale=(0.75, 1.35, 0.45), rot=rotation_axis("y", -angle)))
        children.append(kit.box("Chest", (0.34 * s, 0.18 * s, 0.24 * s), (0.0, 0.82 * s, 0.0), "OwnerSecondary"))
        children.append(kit.octa("Glow", 0.11 * s, (0.0, 0.80 * s, 0.15 * s), "Glow", scale=(1.05, 1.0, 0.75)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"BackFrond{tag}", 0.16 * s, (side * 0.15 * s, 0.96 * s, -0.19 * s), "LeafLight", scale=(0.55, 1.8, 0.45), rot=rotation_axis("z", side * 0.3)))
            children.append(kit.cyl(f"FrondStem{tag}", 4, 0.025 * s, 0.018 * s, 0.52 * s, (side * 0.14 * s, 0.58 * s, -0.20 * s), "Stem", rot=rotation_axis("z", side * 0.2)))
            children.append(kit.cyl(f"Arm{tag}", 5, 0.045 * s, 0.032 * s, 0.32 * s, (side * 0.22 * s, 0.76 * s, 0.04 * s), "Stem", rot=rotation_axis("z", side * -0.65)))
            children.append(kit.octa(f"Hand{tag}", 0.05 * s, (side * 0.30 * s, 0.64 * s, 0.12 * s), "OwnerAccent"))
            children.append(kit.octa(f"CapSpot{tag}", 0.05 * s, (side * 0.17 * s, 1.21 * s, 0.05 * s), "Glow", scale=(1.0, 0.6, 1.0)))
        children.append(kit.octa("Head", 0.14 * s, (0.0, 1.02 * s, 0.0), "Stem", scale=(0.95, 1.05, 0.95)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.octa(f"Eye{tag}", 0.032 * s, (side * 0.055 * s, 1.05 * s, 0.12 * s), "Teeth"))
        children.append(kit.cyl("CapGills", 8, 0.27 * s, 0.20 * s, 0.055 * s, (0.0, 1.08 * s, 0.0), "LeafLight"))
        children.append(kit.cyl("CapBrim", 8, 0.36 * s, 0.22 * s, 0.16 * s, (0.0, 1.12 * s, 0.0), "Cap"))
        children.append(kit.cyl("CapTop", 7, 0.22 * s, 0.06 * s, 0.13 * s, (0.0, 1.27 * s, 0.0), "Cap"))
        children.append(kit.octa("CapCrest", 0.07 * s, (0.0, 1.44 * s, 0.0), "OwnerAccent", scale=(0.8, 1.3, 0.8)))
        children.append(kit.octa("CapSpotC", 0.045 * s, (0.0, 1.28 * s, 0.17 * s), "Glow", scale=(1.0, 0.6, 1.0)))
        children.append(kit.octa("CapSpotBack", 0.04 * s, (0.0, 1.24 * s, -0.18 * s), "LeafLight", scale=(1.0, 0.6, 1.0)))
        # Hanging seed censer/bell held out in front
        children.append(kit.cyl("CenserRod", 4, 0.02 * s, 0.02 * s, 0.26 * s, (0.26 * s, 0.64 * s, 0.18 * s), "Stem", rot=rotation_axis("z", -0.55)))
        children.append(kit.cyl("CenserChain", 4, 0.014 * s, 0.014 * s, 0.20 * s, (0.34 * s, 0.44 * s, 0.20 * s), "Bark"))
        children.append(kit.cyl("CenserBell", 6, 0.10 * s, 0.055 * s, 0.14 * s, (0.34 * s, 0.30 * s, 0.20 * s), "Cap"))
        children.append(kit.octa("CenserGlow", 0.055 * s, (0.34 * s, 0.36 * s, 0.20 * s), "Glow"))
        children.append(kit.octa("Muzzle", 0.065 * s, (0.0, 0.78 * s, 0.34 * s), "Glow", scale=(0.95, 1.15, 0.9)))
        kit.spin_node(children, 1.16 * s, [
            ("octa", "ChoristerSeed1", 0.055 * s, "OwnerAccent", 0.0, 0.48 * s, None, 0.0),
            ("octa", "ChoristerSeed2", 0.05 * s, "Glow", 1.571, 0.48 * s, None, 0.06 * s),
            ("octa", "ChoristerSeed3", 0.055 * s, "LeafLight", 3.142, 0.48 * s, None, -0.04 * s),
            ("octa", "ChoristerSeed4", 0.05 * s, "Glow", 4.712, 0.48 * s, None, 0.04 * s),
        ])
    elif caster and race == "rorgh":
        # Rorgh cantor: mitred singer with halo, organ-pipe backpiece and hymn tablet.
        kit.leg_pair(children, 0.44 * s, 0.12 * s, 0.40 * s, 0.11 * s, 0.14 * s, "Robe")
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Foot{tag}", (0.16 * s, 0.10 * s, 0.24 * s), (side * 0.12 * s, 0.06 * s, 0.04 * s), "DarkStone"))
        children.append(kit.cyl("Robe", 8, 0.30 * s, 0.16 * s, 0.58 * s, (0.0, 0.38 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("OverRobe", 7, 0.33 * s, 0.22 * s, 0.34 * s, (0.0, 0.62 * s, 0.0), "OwnerSecondary"))
        children.append(kit.cyl("RobeHem", 8, 0.305 * s, 0.295 * s, 0.05 * s, (0.0, 0.38 * s, 0.0), "Gold"))
        children.append(kit.cyl("RobeBand", 8, 0.325 * s, 0.315 * s, 0.045 * s, (0.0, 0.60 * s, 0.0), "Gold"))
        children.append(kit.box("Stole", (0.09 * s, 0.52 * s, 0.03 * s), (0.0, 0.66 * s, 0.20 * s), "Gold"))
        for index in range(3):
            children.append(kit.box(f"StoleRune{index + 1}", (0.045 * s, 0.045 * s, 0.035 * s), (0.0, (0.48 + index * 0.16) * s, 0.215 * s), "DarkStone"))
        children.append(kit.box("ChestPlate", (0.32 * s, 0.22 * s, 0.28 * s), (0.0, 0.94 * s, 0.02 * s), "Porcelain"))
        children.append(kit.octa("Glow", 0.10 * s, (0.0, 0.94 * s, 0.17 * s), "Glow", scale=(1.0, 1.15, 0.6)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Pauldron{tag}", (0.20 * s, 0.12 * s, 0.26 * s), (side * 0.27 * s, 1.00 * s, 0.0), "Porcelain", rot=rotation_axis("z", side * 0.16)))
            children.append(kit.box(f"PauldronTrim{tag}", (0.21 * s, 0.04 * s, 0.27 * s), (side * 0.275 * s, 1.06 * s, 0.0), "Gold", rot=rotation_axis("z", side * 0.16)))
            children.append(kit.cyl(f"Arm{tag}", 5, 0.05 * s, 0.038 * s, 0.34 * s, (side * 0.28 * s, 0.96 * s, 0.03 * s), "Porcelain", rot=rotation_axis("z", side * -0.35)))
            children.append(kit.octa(f"Hand{tag}", 0.055 * s, (side * 0.34 * s, 0.80 * s, 0.10 * s), "Porcelain"))
        children.append(kit.box("TabletBack", (0.24 * s, 0.28 * s, 0.035 * s), (0.0, 0.76 * s, 0.22 * s), "Gold", rot=rotation_axis("x", -0.22)))
        children.append(kit.box("TabletFace", (0.19 * s, 0.23 * s, 0.02 * s), (0.0, 0.765 * s, 0.245 * s), "Glass", rot=rotation_axis("x", -0.22)))
        children.append(kit.box("TabletRune", (0.08 * s, 0.06 * s, 0.025 * s), (0.0, 0.77 * s, 0.26 * s), "Gold", rot=rotation_axis("x", -0.22)))
        children.append(kit.octa("Head", 0.15 * s, (0.0, 1.18 * s, 0.0), "Porcelain", scale=(0.9, 1.1, 0.9)))
        children.append(kit.box("MaskSlitC", (0.032 * s, 0.14 * s, 0.02 * s), (0.0, 1.18 * s, 0.145 * s), "DarkStone"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"MaskSlit{tag}", (0.024 * s, 0.095 * s, 0.02 * s), (side * 0.055 * s, 1.17 * s, 0.14 * s), "DarkStone"))
        children.append(kit.box("MaskBrow", (0.19 * s, 0.035 * s, 0.04 * s), (0.0, 1.27 * s, 0.12 * s), "Gold"))
        children.append(kit.cyl("Mitre", 6, 0.13 * s, 0.04 * s, 0.28 * s, (0.0, 1.30 * s, 0.0), "Gold"))
        children.append(kit.octa("MitreCrest", 0.06 * s, (0.0, 1.61 * s, 0.0), "OwnerAccent", scale=(0.8, 1.4, 0.8)))
        children.append(kit.cyl("HaloRing", 10, 0.26 * s, 0.26 * s, 0.03 * s, (0.0, 1.22 * s, -0.07 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.cyl("HaloInner", 9, 0.17 * s, 0.17 * s, 0.025 * s, (0.0, 1.22 * s, -0.07 * s), "Gold", rot=rotation_axis("x", math.pi / 2)))
        children.append(kit.octa("Muzzle", 0.075 * s, (0.0, 1.12 * s, 0.32 * s), "Glow", scale=(0.9, 1.15, 1.25)))
        # Organ pipes behind
        for index, (px, ph) in enumerate(((-0.24, 0.56), (-0.12, 0.76), (0.0, 0.90), (0.12, 0.72), (0.24, 0.52))):
            children.append(kit.cyl(f"OrganPipe{index + 1}", 6, 0.038 * s, 0.033 * s, ph * s, (px * s, 0.64 * s, -0.25 * s), "Gold" if index % 2 == 0 else "Porcelain"))
            children.append(kit.octa(f"OrganCap{index + 1}", 0.045 * s, (px * s, (0.64 + ph) * s + 0.02 * s, -0.25 * s), "OwnerAccent"))
            children.append(kit.box(f"OrganMouth{index + 1}", (0.055 * s, 0.055 * s, 0.02 * s), (px * s, (0.64 + 0.14) * s, -0.21 * s), "DarkStone"))
        children.append(kit.box("OrganBase", (0.56 * s, 0.08 * s, 0.12 * s), (0.0, 0.66 * s, -0.25 * s), "OwnerSecondary"))
        spin_children = []
        for index in range(4):
            angle = index * math.pi / 2.0 + 0.3
            spin_children.append(kit.box(
                f"HymnTablet{index + 1}",
                (0.16 * s, 0.22 * s, 0.03 * s),
                (math.cos(angle) * 0.52 * s, (index % 2) * 0.06 * s, math.sin(angle) * 0.52 * s),
                "Porcelain",
                rot=rotation_axis("y", angle),
            ))
            spin_children.append(kit.box(
                f"HymnGlyph{index + 1}",
                (0.08 * s, 0.04 * s, 0.035 * s),
                (math.cos(angle) * 0.52 * s, (index % 2) * 0.06 * s + 0.04 * s, math.sin(angle) * 0.52 * s),
                "Gold",
                rot=rotation_axis("y", angle),
            ))
        children.append(kit.group("Spin", spin_children, pos=(0.0, 1.36 * s, 0.0)))
        kit.spin_node(children, 1.36 * s, [
            ("octa", "CantorInner1", 0.04 * s, "Glow", 0.5, 0.34 * s, None, 0.08 * s),
            ("octa", "CantorInner2", 0.04 * s, "OwnerAccent", 2.594, 0.34 * s, None, -0.04 * s),
            ("octa", "CantorInner3", 0.04 * s, "Gold", 4.689, 0.34 * s, None, 0.04 * s),
        ], name="SpinInner")
    elif caster and race == "unwritten":
        # Unwritten redactor: hooded censor with redaction mask, giant quill and orbiting pages.
        kit.leg_pair(children, 0.44 * s, 0.11 * s, 0.40 * s, 0.10 * s, 0.13 * s, "Ink")
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"Foot{tag}", (0.16 * s, 0.09 * s, 0.24 * s), (side * 0.11 * s, 0.05 * s, 0.04 * s), "Pale"))
        children.append(kit.cyl("Robe", 8, 0.32 * s, 0.16 * s, 0.74 * s, (0.0, 0.34 * s, 0.0), "OwnerPrimary"))
        children.append(kit.cyl("RobeHem", 8, 0.325 * s, 0.315 * s, 0.05 * s, (0.0, 0.34 * s, 0.0), "Crimson"))
        children.append(kit.cyl("OverRobe", 7, 0.35 * s, 0.21 * s, 0.36 * s, (0.0, 0.64 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("RedactionSash", (0.42 * s, 0.07 * s, 0.30 * s), (0.0, 0.86 * s, 0.0), "Crimson", rot=rotation_axis("z", 0.25)))
        children.append(kit.box("Stole", (0.10 * s, 0.50 * s, 0.03 * s), (-0.12 * s, 0.64 * s, 0.19 * s), "Crimson"))
        children.append(kit.box("StoleGlyph", (0.05 * s, 0.12 * s, 0.035 * s), (-0.12 * s, 0.78 * s, 0.205 * s), "Cyan"))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"ShoulderPage{tag}", (0.16 * s, 0.045 * s, 0.22 * s), (side * 0.30 * s, 0.98 * s, 0.0), "Parchment", rot=rotation_axis("z", side * 0.22)))
            children.append(kit.cyl(f"Sleeve{tag}", 5, 0.06 * s, 0.05 * s, 0.35 * s, (side * 0.26 * s, 0.72 * s, 0.03 * s), "Ink", rot=rotation_axis("z", side * -0.45)))
            children.append(kit.octa(f"Cuff{tag}", 0.075 * s, (side * 0.33 * s, 0.56 * s, 0.08 * s), "OwnerAccent"))
            children.append(kit.octa(f"Hand{tag}", 0.05 * s, (side * 0.35 * s, 0.52 * s, 0.11 * s), "Pale"))
        children.append(kit.box("Mantle", (0.40 * s, 0.12 * s, 0.28 * s), (0.0, 0.92 * s, 0.0), "Ink"))
        children.append(kit.octa("Head", 0.145 * s, (0.0, 1.14 * s, 0.02 * s), "Parchment", scale=(0.95, 1.05, 0.95)))
        children.append(kit.box("RedactEyeBar", (0.21 * s, 0.05 * s, 0.035 * s), (0.0, 1.19 * s, 0.14 * s), "Crimson"))
        children.append(kit.box("RedactMouthBar", (0.15 * s, 0.04 * s, 0.035 * s), (0.0, 1.10 * s, 0.14 * s), "Crimson"))
        children.append(kit.box("RedactLine", (0.025 * s, 0.16 * s, 0.035 * s), (0.0, 1.14 * s, 0.14 * s), "Crimson"))
        children.append(kit.cyl("Hood", 6, 0.21 * s, 0.05 * s, 0.38 * s, (0.0, 1.20 * s, -0.10 * s), "Ink", rot=rotation_axis("x", -0.22)))
        for side, tag in ((-1, "L"), (1, "R")):
            children.append(kit.box(f"HoodSide{tag}", (0.06 * s, 0.36 * s, 0.20 * s), (side * 0.17 * s, 1.16 * s, -0.02 * s), "Ink"))
        children.append(kit.cyl("HoodRing", 6, 0.165 * s, 0.155 * s, 0.045 * s, (0.0, 1.24 * s, 0.0), "OwnerSecondary"))
        # Floating tome and glow heart at left hand
        children.append(kit.box("FloatingTomeCover", (0.24 * s, 0.28 * s, 0.055 * s), (-0.34 * s, 0.86 * s, 0.12 * s), "Ink", rot=rotation_axis("z", 0.2)))
        children.append(kit.box("FloatingTomePages", (0.20 * s, 0.24 * s, 0.065 * s), (-0.33 * s, 0.87 * s, 0.12 * s), "Parchment", rot=rotation_axis("z", 0.2)))
        children.append(kit.octa("Glow", 0.075 * s, (-0.31 * s, 1.02 * s, 0.13 * s), "Cyan", scale=(1.0, 1.2, 0.8)))
        # Giant quill pen staff with nib (Muzzle)
        children.append(kit.cyl("QuillShaft", 5, 0.03 * s, 0.022 * s, 1.48 * s, (0.36 * s, 0.18 * s, 0.10 * s), "Pale"))
        for index, sy in enumerate((0.36, 0.72, 1.10)):
            children.append(kit.cyl(f"QuillBand{index + 1}", 5, 0.04 * s, 0.04 * s, 0.045 * s, (0.36 * s, sy * s, 0.10 * s), "Ink"))
        children.append(kit.octa("FeatherVaneA", 0.17 * s, (0.33 * s, 1.36 * s, 0.09 * s), "Parchment", scale=(0.45, 1.9, 0.85), rot=rotation_axis("z", 0.16)))
        children.append(kit.octa("FeatherVaneB", 0.12 * s, (0.39 * s, 1.24 * s, 0.09 * s), "OwnerAccent", scale=(0.42, 1.6, 0.75), rot=rotation_axis("z", 0.26)))
        children.append(kit.box("FeatherQuillLine", (0.025 * s, 0.42 * s, 0.03 * s), (0.32 * s, 1.36 * s, 0.10 * s), "Crimson", rot=rotation_axis("z", 0.16)))
        children.append(kit.cyl("NibCone", 4, 0.075 * s, 0.0, 0.22 * s, (0.36 * s, 1.64 * s, 0.10 * s), "Ink"))
        children.append(kit.octa("Muzzle", 0.07 * s, (0.36 * s, 1.92 * s, 0.10 * s), "Cyan", scale=(0.9, 1.25, 0.9)))
        children.append(kit.cyl("BackScroll", 5, 0.055 * s, 0.055 * s, 0.44 * s, (-0.02 * s, 0.80 * s, -0.24 * s), "Parchment", rot=rotation_axis("z", math.pi / 2 + 0.2)))
        spin_children = []
        for index in range(4):
            angle = index * math.pi / 2.0 + 0.3
            spin_children.append(kit.box(
                f"RedactPage{index + 1}",
                (0.18 * s, 0.024 * s, 0.24 * s),
                (math.cos(angle) * 0.56 * s, (index % 2) * 0.08 * s, math.sin(angle) * 0.56 * s),
                "Parchment",
                rot=rotation_axis("y", angle),
            ))
            spin_children.append(kit.box(
                f"RedactGlyph{index + 1}",
                (0.055 * s, 0.03 * s, 0.08 * s),
                (math.cos(angle) * 0.42 * s, 0.05 * s, math.sin(angle) * 0.42 * s),
                "Crimson" if index % 2 == 0 else "Cyan",
                rot=rotation_axis("y", angle),
            ))
        children.append(kit.group("Spin", spin_children, pos=(0.0, 1.38 * s, 0.0)))
        kit.spin_node(children, 1.34 * s, [
            ("octa", "RedactorInner1", 0.045 * s, "Cyan", 0.5, 0.34 * s, None, 0.04 * s),
            ("octa", "RedactorInner2", 0.045 * s, "Crimson", 2.594, 0.34 * s, None, 0.10 * s),
            ("octa", "RedactorInner3", 0.045 * s, "Parchment", 4.689, 0.34 * s, None, -0.04 * s),
        ], name="SpinInner")
    else:
        bulk = 1.25 if heavy or golem else 1.0
        mat_bone = {"earthans": "Wood", "choir": "Stem", "rorgh": "Porcelain", "unwritten": "Ink"}[race]
        kit.leg_pair(children, 0.44 * s, 0.20 * s * bulk, 0.44 * s, 0.15 * s * bulk, 0.18 * s * bulk, mat_bone)
        children.append(kit.box("Torso", (0.54 * s * bulk, 0.60 * s, 0.34 * s * bulk), (0.0, 0.74 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("Plate", (0.44 * s * bulk, 0.24 * s, 0.38 * s * bulk), (0.0, 0.88 * s, 0.02), "OwnerSecondary"))
        children.append(kit.octa("Head", 0.17 * s, (0.0, 1.16 * s, 0.0), "Porcelain" if race == "rorgh" else ("Parchment" if race == "unwritten" else "Metal"), scale=(1.0, 0.95, 1.0)))
        children.append(kit.box("ShoulderL", (0.24 * s * bulk, 0.24 * s, 0.28 * s * bulk), (-0.40 * s * bulk, 0.98 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("ShoulderR", (0.24 * s * bulk, 0.24 * s, 0.28 * s * bulk), (0.40 * s * bulk, 0.98 * s, 0.0), "OwnerSecondary"))
        children.append(kit.box("ArmL", (0.14 * s * bulk, 0.46 * s, 0.16 * s * bulk), (-0.46 * s * bulk, 0.72 * s, 0.0), "OwnerPrimary"))
        children.append(kit.box("ArmR", (0.14 * s * bulk, 0.46 * s, 0.16 * s * bulk), (0.46 * s * bulk, 0.72 * s, 0.0), "OwnerPrimary"))
        if race == "rorgh":
            children.append(kit.cyl("Halo", 9, 0.24 * s, 0.24 * s, 0.035 * s, (0.0, 1.40 * s, -0.04), "Gold", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.octa("Glow", 0.11 * s, (0.0, 0.88 * s, 0.22 * s * bulk), "Glow"))
        elif race == "choir":
            children.append(kit.octa("ShoulderBloom", 0.14 * s, (-0.42 * s * bulk, 1.12 * s, 0.0), "Glow", scale=(1.3, 0.6, 1.1)))
        elif race == "unwritten":
            children.append(kit.box("FrameGlyph", (0.26 * s, 0.26 * s, 0.05 * s), (0.0, 0.82 * s, 0.20 * s * bulk), "Cyan"))
            children.append(kit.box("Tome", (0.18 * s, 0.24 * s, 0.28 * s), (-0.55 * s * bulk, 0.70 * s, 0.08), "Parchment"))
        else:
            children.append(kit.box("Pack", (0.30 * s, 0.34 * s, 0.16 * s), (0.0, 0.80 * s, -0.24 * s * bulk), "Wood"))
            children.append(kit.octa("Lamp", 0.09 * s, (0.0, 1.36 * s, 0.26 * s), "Glow"))
    root = g.add_node(local, children=children)
    return g.finish(root)

def orbit_octas(prefix, count, radius, size, materials, phase=0.0, y_offsets=None):
    specs = []
    for index in range(count):
        angle = phase + index * 2.0 * math.pi / count
        material = materials[index % len(materials)]
        y_off = y_offsets[index % len(y_offsets)] if y_offsets else 0.0
        specs.append(("octa", f"{prefix}{index + 1}", size, material, angle, radius, None, y_off))
    return specs


def orbit_boxes(prefix, count, radius, size, materials, phase=0.0, y_offsets=None):
    specs = []
    for index in range(count):
        angle = phase + index * 2.0 * math.pi / count
        material = materials[index % len(materials)]
        y_off = y_offsets[index % len(y_offsets)] if y_offsets else 0.0
        specs.append(("box", f"{prefix}{index + 1}", size, material, angle, radius, rotation_axis("y", angle), y_off))
    return specs


def build_building_variant(race, local, radius, role):
    kit = ModelKit(race)
    g = kit.g
    children = []
    r = max(0.5, float(radius))
    spin_specs = []
    if race == "earthans":
        if local == "drill_hall":
            children.append(kit.box("Foundation", (r * 2.04, 0.16, r * 2.04), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Courtyard", (r * 1.78, 0.10, r * 1.78), (0.0, 0.21, 0.0), "Porch"))
            children.append(kit.box("Hall", (r * 1.24, 0.54, r * 1.14), (-r * 0.16, 0.52, -r * 0.12), "Porch"))
            children.append(kit.box("HallBase", (r * 1.30, 0.12, r * 1.20), (-r * 0.16, 0.31, -r * 0.12), "Stone"))
            children.append(kit.box("Wing", (r * 0.46, 0.34, r * 0.72), (r * 0.48, 0.43, -r * 0.34), "OwnerSecondary"))
            children.append(kit.box("WingRoof", (r * 0.56, 0.08, r * 0.82), (r * 0.48, 0.64, -r * 0.34), "Lacquer"))
            children.append(kit.box("WingTrim", (r * 0.60, 0.04, r * 0.86), (r * 0.48, 0.70, -r * 0.34), "Jade"))
            children.append(kit.box("DoorFrame", (r * 0.34, 0.38, 0.06), (-r * 0.16, 0.42, r * 0.46), "Lacquer"))
            children.append(kit.box("DoorGlow", (r * 0.18, 0.24, 0.03), (-r * 0.16, 0.40, r * 0.50), "OwnerAccent"))
            children.append(kit.box("FrontStepA", (r * 0.78, 0.09, r * 0.28), (-r * 0.16, 0.14, r * 0.78), "Porch"))
            children.append(kit.box("FrontStepB", (r * 1.0, 0.07, r * 0.22), (-r * 0.16, 0.07, r * 0.96), "Stone"))
            children.append(kit.box("Roof", (r * 1.50, 0.14, r * 1.38), (-r * 0.16, 0.86, -r * 0.12), "Lacquer"))
            children.append(kit.box("RoofEaveF", (r * 1.58, 0.06, r * 0.16), (-r * 0.16, 0.82, r * 0.52), "OwnerAccent"))
            children.append(kit.box("RoofEaveB", (r * 1.58, 0.06, r * 0.16), (-r * 0.16, 0.82, -r * 0.76), "OwnerAccent"))
            children.append(kit.cyl("UpperRoof", 4, r * 0.74, 0.0, r * 0.42, (-r * 0.16, 0.92, -r * 0.12), "Lacquer", rot=rotation_axis("y", math.pi / 4)))
            children.append(kit.cyl("RoofCollar", 4, r * 0.34, r * 0.30, 0.08, (-r * 0.16, 1.16, -r * 0.12), "Jade", rot=rotation_axis("y", math.pi / 4)))
            children.append(kit.box("RoofRidge", (r * 0.12, 0.08, r * 0.86), (-r * 0.16, 0.95, -r * 0.12), "OwnerSecondary"))
            # Training yard: dummy, weapon rack and drum
            children.append(kit.box("Yard", (r * 0.64, 0.06, r * 0.62), (r * 0.56, 0.29, r * 0.42), "Wood"))
            children.append(kit.cyl("DummyPost", 5, r * 0.04, r * 0.045, r * 0.52, (r * 0.62, 0.32, r * 0.44), "Wood"))
            children.append(kit.box("DummyArms", (r * 0.36, 0.055, 0.06), (r * 0.62, 0.32 + r * 0.38, r * 0.44), "OwnerAccent"))
            children.append(kit.octa("DummyHead", r * 0.09, (r * 0.62, 0.32 + r * 0.56, r * 0.44), "Porch"))
            children.append(kit.cyl("DummyCap", 6, r * 0.11, r * 0.03, 0.08, (r * 0.62, 0.32 + r * 0.62, r * 0.44), "Lacquer"))
            children.append(kit.box("RackPosts", (r * 0.30, 0.05, 0.05), (r * 0.40, 0.32 + r * 0.22, r * 0.70), "Wood"))
            for index, sx in enumerate((r * 0.30, r * 0.50)):
                children.append(kit.cyl(f"RackSpear{index + 1}", 4, r * 0.018, r * 0.018, r * 0.46, (sx, 0.32, r * 0.70), "Metal"))
                children.append(kit.octa(f"RackTip{index + 1}", r * 0.035, (sx, 0.32 + r * 0.48, r * 0.70), "OwnerAccent", scale=(0.6, 1.5, 0.6)))
            children.append(kit.cyl("Drum", 10, r * 0.16, r * 0.16, 0.10, (-r * 0.70, 0.50, r * 0.58), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("DrumRim", 10, r * 0.175, r * 0.175, 0.06, (-r * 0.70, 0.50, r * 0.55), "Wood", rot=rotation_axis("x", math.pi / 2)))
            for index, (px, pz, h) in enumerate(((-r * 0.86, r * 0.42, 0.52), (-r * 0.54, r * 0.42, 0.52))):
                children.append(kit.box(f"DrumPost{index + 1}", (0.05, h * r, 0.05), (px, 0.28 + h * r * 0.5, pz), "Wood"))
            children.append(kit.box("DrumRoof", (r * 0.46, 0.06, r * 0.30), (-r * 0.70, 0.28 + 0.52 * r + 0.04, r * 0.42), "Lacquer"))
            # Banner poles and lanterns
            for index, (bx, bz) in enumerate(((-r * 0.74, -r * 0.52), (r * 0.62, -r * 0.54))):
                children.append(kit.cyl(f"BannerPole{index + 1}", 5, 0.03, 0.038, r * 1.38, (bx, 0.30, bz), "Wood"))
                children.append(kit.box(f"Banner{index + 1}", (r * 0.30, r * 0.24, 0.035), (bx + r * 0.18, 0.30 + r * 1.10, bz), "OwnerAccent"))
                children.append(kit.octa(f"BannerFinial{index + 1}", r * 0.06, (bx, 0.30 + r * 1.42, bz), "Jade", scale=(0.7, 1.5, 0.7)))
            for index, (lx, lz) in enumerate(((r * 0.86, r * 0.68), (-r * 0.86, r * 0.86), (r * 0.86, -r * 0.86))):
                children.append(kit.cyl(f"LanternPost{index + 1}", 4, 0.025, 0.03, r * 0.52, (lx, 0.26, lz), "Wood"))
                children.append(kit.octa(f"Lantern{index + 1}", r * 0.075, (lx, 0.26 + r * 0.60, lz), "Glow"))
            children.append(kit.octa("Glow", r * 0.11, (-r * 0.16, 0.28 + r * 1.24, -r * 0.12), "Glow", scale=(0.85, 1.3, 0.85)))
            spin_specs = orbit_octas("Sigil", 4, r * 0.72, r * 0.055, ["Glow", "OwnerAccent"], 0.2, [0.0, 0.08 * r])
            kit.spin_node(children, 0.30 + r * 1.36, spin_specs)
            kit.spin_node(children, 0.30 + r * 1.36, orbit_octas("InnerSigil", 3, r * 0.36, r * 0.045, ["OwnerAccent", "Jade"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "sky_dock":
            children.append(kit.box("Base", (r * 1.92, 0.16, r * 1.92), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.cyl("Deck", 8, r * 0.94, r * 0.86, 0.16, (0.0, 0.26, 0.0), "Wood"))
            children.append(kit.cyl("DeckInlay", 8, r * 0.72, r * 0.66, 0.035, (0.0, 0.42, 0.0), "OwnerSecondary"))
            for index in range(6):
                angle = index * math.pi / 3.0
                px, pz = math.cos(angle) * r * 0.78, math.sin(angle) * r * 0.78
                children.append(kit.cyl(f"Support{index + 1}", 5, 0.05 * r, 0.06 * r, 0.28, (px, 0.0, pz), "Wood"))
            children.append(kit.box("RampA", (r * 0.42, 0.08, r * 0.34), (r * 0.0, 0.16, r * 1.02), "Porch"))
            children.append(kit.box("RampB", (r * 0.50, 0.06, r * 0.24), (r * 0.0, 0.07, r * 1.16), "Stone"))
            # Pagoda control tower
            children.append(kit.box("TowerBase", (r * 0.50, 0.26, r * 0.50), (-r * 0.56, 0.55, -r * 0.48), "Stone"))
            children.append(kit.box("Tower", (r * 0.42, r * 1.14, r * 0.42), (-r * 0.56, 0.34 + r * 0.60, -r * 0.48), "Porch"))
            children.append(kit.box("TowerWindow", (r * 0.16, r * 0.20, 0.03), (-r * 0.56, 0.38 + r * 0.92, -r * 0.265), "Glow"))
            children.append(kit.box("TowerTrim", (r * 0.46, 0.06, r * 0.46), (-r * 0.56, 0.34 + r * 1.20, -r * 0.48), "OwnerAccent"))
            children.append(kit.box("TowerRoofLow", (r * 0.62, 0.10, r * 0.62), (-r * 0.56, 0.34 + r * 1.30, -r * 0.48), "Lacquer"))
            children.append(kit.cyl("TowerRoof", 4, r * 0.44, 0.0, r * 0.32, (-r * 0.56, 0.34 + r * 1.36, -r * 0.48), "Lacquer", rot=rotation_axis("y", math.pi / 4)))
            children.append(kit.cyl("TowerRoofCollar", 4, r * 0.17, r * 0.14, 0.05, (-r * 0.56, 0.34 + r * 1.54, -r * 0.48), "Jade", rot=rotation_axis("y", math.pi / 4)))
            # Crane
            children.append(kit.cyl("CranePost", 5, 0.05 * r, 0.07 * r, r * 1.24, (r * 0.52, 0.40, -r * 0.56), "Wood"))
            children.append(kit.box("CraneArm", (r * 1.28, 0.09, 0.09), (r * 0.12, 0.40 + r * 1.20, -r * 0.56), "Wood", rot=rotation_axis("z", 0.10)))
            children.append(kit.box("CraneBrace", (r * 0.50, 0.06, 0.06), (r * 0.62, 0.40 + r * 1.02, -r * 0.56), "Wood", rot=rotation_axis("z", -0.55)))
            children.append(kit.cyl("CranePulley", 6, r * 0.07, r * 0.07, 0.06, (r * 0.66, 0.40 + r * 1.24, -r * 0.56), "Metal", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("CraneRope", 4, 0.018, 0.018, r * 0.52, (r * 0.66, 0.40 + r * 0.70, -r * 0.56), "Porch"))
            children.append(kit.box("CraneHook", (r * 0.08, r * 0.06, r * 0.10), (r * 0.66, 0.40 + r * 0.68, -r * 0.50), "Metal"))
            children.append(kit.box("CraneCrate", (r * 0.30, r * 0.24, r * 0.30), (r * 0.66, 0.40 + r * 0.50, -r * 0.56), "Wood"))
            children.append(kit.box("CraneCrateBand", (r * 0.32, 0.045, r * 0.32), (r * 0.66, 0.40 + r * 0.56, -r * 0.56), "OwnerAccent"))
            # Mooring mast, ring, bollards, cargo
            children.append(kit.cyl("MooringMast", 5, 0.05 * r, 0.04 * r, r * 1.22, (r * 0.10, 0.42, r * 0.24), "Wood"))
            children.append(kit.cyl("MooringRing", 10, r * 0.30, r * 0.26, 0.055, (r * 0.10, 0.42 + r * 1.06, r * 0.24), "OwnerAccent"))
            children.append(kit.octa("MastFinial", r * 0.075, (r * 0.10, 0.46 + r * 1.26, r * 0.24), "Jade", scale=(0.75, 1.5, 0.75)))
            for index, (bx, bz) in enumerate(((r * 0.46, r * 0.42), (-r * 0.30, r * 0.56), (r * 0.52, r * 0.02), (-r * 0.04, -r * 0.18))):
                children.append(kit.cyl(f"Bollard{index + 1}", 5, 0.045 * r, 0.055 * r, r * 0.18, (bx, 0.42, bz), "Wood"))
                children.append(kit.octa(f"BollardCap{index + 1}", 0.06 * r, (bx, 0.42 + r * 0.20, bz), "Metal"))
                children.append(kit.box(f"MooringRope{index + 1}", (r * 0.18, 0.03, 0.03), (bx * 0.86, 0.46, bz * 0.86), "Porch"))
            children.append(kit.box("DockCrate", (r * 0.24, 0.20 * r, r * 0.24), (r * 0.46, 0.44 + 0.10 * r, r * 0.30), "OwnerSecondary", rot=rotation_axis("y", 0.2)))
            children.append(kit.cyl("DockBarrel", 6, 0.09 * r, 0.09 * r, 0.20 * r, (r * 0.34, 0.42, -r * 0.28), "Wood"))
            for index, (fx, fz) in enumerate(((-r * 0.82, r * 0.72), (r * 0.78, r * 0.62))):
                children.append(kit.cyl(f"FlagPole{index + 1}", 4, 0.022, 0.028, r * 1.10, (fx, 0.42, fz), "Wood"))
                children.append(kit.box(f"Flag{index + 1}", (r * 0.28, r * 0.18, 0.03), (fx + r * 0.16, 0.42 + r * 0.94, fz), "OwnerAccent" if index == 0 else "Jade"))
            for index, (lx, lz) in enumerate(((r * 0.30, r * 0.62), (-r * 0.70, r * 0.56), (r * 0.64, -r * 0.30))):
                children.append(kit.cyl(f"LanternPole{index + 1}", 4, 0.02, 0.025, r * 0.44, (lx, 0.42, lz), "Wood"))
                children.append(kit.octa(f"Lantern{index + 1}", r * 0.07, (lx, 0.42 + r * 0.50, lz), "Glow"))
            children.append(kit.octa("Glow", r * 0.095, (-r * 0.56, 0.34 + r * 1.64, -r * 0.48), "Glow", scale=(0.85, 1.35, 0.85)))
            spin_specs = orbit_octas("Orb", 4, r * 0.58, r * 0.055, ["Glow", "OwnerAccent"], 0.0, [0.0, 0.06 * r])
            kit.spin_node(children, 0.34 + r * 1.44, spin_specs)
            kit.spin_node(children, 0.34 + r * 1.44, orbit_octas("InnerOrb", 3, r * 0.30, r * 0.042, ["Jade", "Glow"], 0.6, [0.0, 0.04 * r]), name="SpinInner")
        elif local == "supply_depot":
            children.append(kit.box("Base", (r * 1.9, 0.14, r * 1.9), (0.0, 0.07, 0.0), "Stone"))
            children.append(kit.box("Pallet", (r * 1.66, 0.07, r * 1.66), (0.0, 0.175, 0.0), "Wood"))
            children.append(kit.box("PalletTrim", (r * 1.72, 0.035, r * 1.72), (0.0, 0.21, 0.0), "Lacquer"))
            for index, (px, pz) in enumerate(((-r * 0.66, -r * 0.66), (r * 0.66, -r * 0.66), (r * 0.66, r * 0.66), (-r * 0.66, r * 0.66))):
                children.append(kit.box(f"CanopyPost{index + 1}", (r * 0.09, r * 0.92, r * 0.09), (px, 0.22 + r * 0.46, pz), "Wood"))
                children.append(kit.box(f"CanopyBrace{index + 1}", (r * 0.22, 0.05, r * 0.06), (px - (r * 0.08 if px > 0 else -r * 0.08), 0.22 + r * 0.80, pz), "OwnerSecondary", rot=rotation_axis("z", 0.55 if px > 0 else -0.55)))
            children.append(kit.box("Canopy", (r * 1.78, 0.09, r * 1.78), (0.0, 0.22 + r * 0.96, 0.0), "OwnerSecondary"))
            children.append(kit.box("CanopyTrim", (r * 1.86, 0.045, r * 1.86), (0.0, 0.22 + r * 1.02, 0.0), "OwnerAccent"))
            children.append(kit.cyl("CanopyCap", 4, r * 0.86, 0.0, r * 0.22, (0.0, 0.26 + r * 1.04, 0.0), "Lacquer", rot=rotation_axis("y", math.pi / 4)))
            children.append(kit.octa("CanopyFinial", r * 0.07, (0.0, 0.28 + r * 1.26, 0.0), "Jade", scale=(0.75, 1.5, 0.75)))
            crate_specs = [
                (-0.42, 0.22, 0.44, 0.40, 0.44, "Wood", 0.10, "OwnerAccent"),
                (0.30, 0.10, 0.40, 0.34, 0.40, "Porch", -0.06, "OwnerAccent"),
                (-0.10, -0.38, 0.50, 0.50, 0.46, "Wood", 0.04, "Jade"),
                (0.48, -0.28, 0.34, 0.28, 0.36, "OwnerSecondary", 0.14, "OwnerAccent"),
                (-0.34, 0.22, 0.36, 0.28, 0.36, "Porch", -0.18, "OwnerAccent"),
            ]
            for index, (sx, sz, w, h, d, mat, ry, band) in enumerate(crate_specs):
                base_y = 0.22 + (0.30 * r if index == 4 else 0.0)
                children.append(kit.box(f"Crate{index + 1}", (r * w, r * h, r * d), (sx * r, base_y + r * h * 0.5, sz * r), mat, rot=rotation_axis("y", ry)))
                children.append(kit.box(f"CrateBand{index + 1}", (r * (w + 0.035), 0.055, r * (d + 0.035)), (sx * r, base_y + r * h * 0.78, sz * r), band, rot=rotation_axis("y", ry)))
            for index, (cx, cz) in enumerate(((r * 0.52, r * 0.48), (r * 0.36, r * 0.62))):
                children.append(kit.cyl(f"Cask{index + 1}", 8, r * 0.19, r * 0.19, r * 0.32, (cx, 0.22, cz), "Wood"))
                children.append(kit.cyl(f"CaskHoopA{index + 1}", 8, r * 0.20, r * 0.20, 0.035, (cx, 0.30, cz), "OwnerSecondary"))
                children.append(kit.cyl(f"CaskHoopB{index + 1}", 8, r * 0.20, r * 0.20, 0.035, (cx, 0.44, cz), "OwnerSecondary"))
            children.append(kit.octa("SackA", r * 0.16, (-r * 0.56, 0.40, -r * 0.42), "Porch", scale=(1.0, 1.25, 0.9)))
            children.append(kit.octa("SackB", r * 0.13, (-r * 0.48, 0.38, -r * 0.62), "OwnerSecondary", scale=(0.9, 1.15, 1.0)))
            # Hand cart
            children.append(kit.box("CartBed", (r * 0.36, 0.07, r * 0.46), (r * 0.52, 0.38, -r * 0.08), "Wood"))
            children.append(kit.box("CartHandle", (0.04, 0.04, r * 0.34), (r * 0.52, 0.44, r * 0.30), "Wood", rot=rotation_axis("x", -0.25)))
            for side in (-1, 1):
                children.append(kit.cyl(f"CartWheel{side}", 6, r * 0.13, r * 0.13, 0.05, (r * 0.52 + side * r * 0.19 + 0.025, 0.36, -r * 0.08), "Lacquer", rot=rotation_axis("z", math.pi / 2)))
            # Hoist post and hanging load
            children.append(kit.cyl("HoistPost", 5, 0.045, 0.055, r * 1.16, (-r * 0.56, 0.22, -r * 0.30), "Wood"))
            children.append(kit.box("HoistArm", (r * 0.62, 0.06, 0.06), (-r * 0.28, 0.22 + r * 1.10, -r * 0.30), "Wood"))
            children.append(kit.cyl("HoistRope", 4, 0.014, 0.014, r * 0.44, (-r * 0.02, 0.22 + r * 0.68, -r * 0.30), "Porch"))
            children.append(kit.box("HoistLoad", (r * 0.24, r * 0.22, r * 0.24), (-r * 0.02, 0.22 + r * 0.58, -r * 0.30), "Porch", rot=rotation_axis("y", 0.25)))
            children.append(kit.box("HoistBand", (r * 0.26, 0.045, r * 0.26), (-r * 0.02, 0.22 + r * 0.64, -r * 0.30), "OwnerAccent"))
            children.append(kit.cyl("BannerPole", 5, 0.022, 0.028, r * 1.04, (r * 0.78, 0.22, -r * 0.64), "Wood"))
            children.append(kit.box("Banner", (r * 0.28, r * 0.20, 0.03), (r * 0.92, 0.22 + r * 0.84, -r * 0.64), "OwnerAccent"))
            children.append(kit.cyl("GlowChain", 4, 0.014, 0.014, r * 0.16, (0.0, 0.22 + r * 0.82, r * 0.72), "Metal"))
            children.append(kit.octa("Glow", r * 0.095, (0.0, 0.22 + r * 0.68, r * 0.72), "Glow", scale=(0.85, 1.35, 0.85)))
            spin_specs = orbit_octas("SupplyMote", 4, r * 0.56, r * 0.05, ["Glow", "OwnerAccent"], 0.2, [0.0, 0.06 * r])
            kit.spin_node(children, 0.26 + r * 1.34, spin_specs)
            kit.spin_node(children, 0.26 + r * 1.34, orbit_octas("InnerMote", 3, r * 0.30, r * 0.04, ["Jade", "OwnerAccent"], 0.8, [0.0, 0.04 * r]), name="SpinInner")
        elif local == "lantern_kiln":
            children.append(kit.cyl("KilnBase", 8, r * 0.94, r * 0.82, 0.20, (0.0, 0.0, 0.0), "Stone"))
            children.append(kit.cyl("KilnBaseTrim", 8, r * 0.90, r * 0.88, 0.065, (0.0, 0.18, 0.0), "Porch"))
            children.append(kit.cyl("KilnBody", 8, r * 0.68, r * 0.50, r * 1.06, (0.0, 0.24, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("KilnBandLow", 8, r * 0.665, r * 0.65, 0.075, (0.0, 0.24 + r * 0.28, 0.0), "Porch"))
            children.append(kit.cyl("KilnBandHigh", 8, r * 0.56, r * 0.545, 0.075, (0.0, 0.24 + r * 0.70, 0.0), "OwnerSecondary"))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"MouthPillar{tag}", (r * 0.10, r * 0.36, r * 0.12), (side * r * 0.27, 0.28 + r * 0.18, r * 0.46), "Lacquer"))
            children.append(kit.box("MouthTop", (r * 0.64, r * 0.12, r * 0.12), (0.0, 0.28 + r * 0.36, r * 0.46), "Lacquer"))
            children.append(kit.box("MouthDark", (r * 0.42, r * 0.28, 0.05), (0.0, 0.28 + r * 0.14, r * 0.48), "Lacquer"))
            children.append(kit.octa("Glow", r * 0.18, (0.0, 0.30 + r * 0.15, r * 0.52), "Glow", scale=(0.95, 1.1, 0.65)))
            children.append(kit.cyl("Crown", 7, r * 0.25, r * 0.10, r * 0.50, (0.0, 0.24 + r * 1.06, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("CrownRing", 7, r * 0.275, r * 0.265, 0.06, (0.0, 0.24 + r * 1.28, 0.0), "OwnerAccent"))
            children.append(kit.cyl("CrownCap", 7, r * 0.13, r * 0.04, 0.10, (0.0, 0.24 + r * 1.56, 0.0), "Lacquer"))
            children.append(kit.cyl("ChimneySide", 5, r * 0.055, r * 0.04, r * 0.56, (r * 0.28, 0.24 + r * 0.80, -r * 0.14), "Lacquer"))
            children.append(kit.cyl("ChimneySideCap", 5, r * 0.085, r * 0.05, 0.07, (r * 0.28, 0.24 + r * 1.36, -r * 0.14), "OwnerAccent"))
            # Drying racks with hanging lanterns
            for rack_index, (rx, rz, ry) in enumerate(((-r * 0.78, r * 0.18, 0.25), (r * 0.78, -r * 0.06, -0.25))):
                children.append(kit.cyl(f"RackPostA{rack_index + 1}", 4, 0.03, 0.035, r * 0.92, (rx, 0.20, rz - r * 0.22), "Wood"))
                children.append(kit.cyl(f"RackPostB{rack_index + 1}", 4, 0.03, 0.035, r * 0.92, (rx, 0.20, rz + r * 0.22), "Wood"))
                children.append(kit.box(f"RackBar{rack_index + 1}", (0.045, 0.045, r * 0.62), (rx, 0.20 + r * 0.90, rz), "Wood", rot=rotation_axis("y", ry)))
                for lantern_index, lz in enumerate((-0.16, 0.0, 0.16)):
                    children.append(kit.box(f"LanternCord{rack_index + 1}{lantern_index + 1}", (0.015, r * 0.14, 0.015), (rx + lz * r * math.sin(ry), 0.20 + r * 0.80, rz + lz * r * math.cos(ry)), "Porch"))
                    children.append(kit.octa(f"RackLantern{rack_index + 1}{lantern_index + 1}", r * 0.085, (rx + lz * r * math.sin(ry), 0.20 + r * 0.68, rz + lz * r * math.cos(ry)), "Glow" if lantern_index != 1 else "OwnerAccent", scale=(0.8, 1.25, 0.8)))
            # Clay pots and woodpile
            for index, (px, pz, mat) in enumerate(((r * 0.50, r * 0.50, "Porch"), (r * 0.64, r * 0.38, "OwnerSecondary"), (-r * 0.38, r * 0.66, "Porch"))):
                children.append(kit.cyl(f"ClayPot{index + 1}", 6, r * 0.10, r * 0.075, r * 0.18, (px, 0.20, pz), mat))
                children.append(kit.cyl(f"ClayPotRim{index + 1}", 6, r * 0.09, r * 0.105, 0.035, (px, 0.20 + r * 0.18, pz), "Lacquer"))
            for index, (lx, ly, lz) in enumerate(((-r * 0.46, 0.20, -r * 0.58), (-r * 0.34, 0.20, -r * 0.60), (-r * 0.40, 0.30 + 0.05 * r, -r * 0.59))):
                children.append(kit.cyl(f"Firewood{index + 1}", 5, r * 0.07, r * 0.065, r * 0.34, (lx + r * 0.17, ly, lz), "Wood", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.cyl("KilnBannerPole", 5, 0.022, 0.028, r * 1.02, (r * 0.62, 0.24, -r * 0.62), "Wood"))
            children.append(kit.box("KilnBanner", (r * 0.28, r * 0.20, 0.03), (r * 0.76, 0.24 + r * 0.82, -r * 0.62), "OwnerAccent"))
            spin_specs = orbit_octas("Ember", 4, r * 0.50, r * 0.05, ["Glow", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.26 + r * 1.36, spin_specs)
            kit.spin_node(children, 0.26 + r * 1.36, orbit_octas("InnerEmber", 3, r * 0.28, r * 0.038, ["OwnerAccent", "Glow"], 0.5, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "standards_hall":
            children.append(kit.box("Base", (r * 2.06, 0.15, r * 2.06), (0.0, 0.075, 0.0), "Stone"))
            children.append(kit.box("Terrace", (r * 1.78, 0.14, r * 1.78), (0.0, 0.21, 0.0), "Porch"))
            children.append(kit.box("TerraceTrim", (r * 1.86, 0.045, r * 1.86), (0.0, 0.29, 0.0), "Jade"))
            children.append(kit.box("FrontStairA", (r * 0.78, 0.09, r * 0.28), (0.0, 0.12, r * 0.96), "Porch"))
            children.append(kit.box("FrontStairB", (r * 1.0, 0.07, r * 0.22), (0.0, 0.06, r * 1.13), "Stone"))
            for index in range(6):
                angle = index * math.pi / 3.0 + math.pi / 6.0
                px, pz = math.cos(angle) * r * 0.72, math.sin(angle) * r * 0.72
                children.append(kit.cyl(f"ColumnBase{index + 1}", 6, r * 0.105, r * 0.09, 0.07, (px, 0.28, pz), "Stone"))
                children.append(kit.cyl(f"Column{index + 1}", 6, r * 0.075, r * 0.065, r * 1.12, (px, 0.34, pz), "Porch"))
                children.append(kit.cyl(f"ColumnCap{index + 1}", 6, r * 0.115, r * 0.10, 0.075, (px, 0.34 + r * 1.12, pz), "OwnerAccent"))
            children.append(kit.box("RoofBeam", (r * 1.74, 0.12, r * 1.74), (0.0, 0.42 + r * 1.14, 0.0), "OwnerSecondary"))
            children.append(kit.box("RoofBeamTrim", (r * 1.88, 0.055, r * 1.88), (0.0, 0.44 + r * 1.22, 0.0), "OwnerAccent"))
            children.append(kit.cyl("RoofPyramid", 4, r * 0.94, 0.0, r * 0.48, (0.0, 0.46 + r * 1.24, 0.0), "Lacquer", rot=rotation_axis("y", math.pi / 4)))
            children.append(kit.cyl("RoofCollar", 4, r * 0.32, r * 0.24, 0.08, (0.0, 0.46 + r * 1.66, 0.0), "Jade", rot=rotation_axis("y", math.pi / 4)))
            for index, (cx, cz) in enumerate(((-r * 0.86, -r * 0.86), (r * 0.86, -r * 0.86), (r * 0.86, r * 0.86), (-r * 0.86, r * 0.86))):
                children.append(kit.octa(f"RoofFinial{index + 1}", r * 0.075, (cx, 0.44 + r * 1.28, cz), "Jade", scale=(0.75, 1.5, 0.75), rot=rotation_axis("y", math.pi / 4)))
            # Central grand standard
            top = 0.30 + r * 2.36
            children.append(kit.cyl("StandardPole", 6, r * 0.045, r * 0.065, r * 2.42, (0.0, 0.28, 0.0), "Wood"))
            children.append(kit.box("StandardCrossbar", (r * 0.92, 0.06, 0.06), (r * 0.20, top - r * 0.10, 0.0), "Metal"))
            children.append(kit.box("StandardBanner", (r * 0.62, r * 0.50, 0.04), (r * 0.32, top - r * 0.38, 0.0), "OwnerAccent"))
            children.append(kit.box("StandardBannerTrim", (r * 0.68, 0.055, 0.05), (r * 0.32, top - r * 0.14, 0.0), "Jade"))
            children.append(kit.octa("StandardEmblem", r * 0.13, (r * 0.32, top - r * 0.38, 0.035), "OwnerPrimary", scale=(1.0, 1.0, 0.3)))
            children.append(kit.box("StandardPennant", (r * 0.34, r * 0.22, 0.035), (r * 0.20, top - r * 0.80, 0.0), "OwnerSecondary"))
            children.append(kit.box("StandardTasselA", (0.04, r * 0.20, 0.04), (r * 0.66, top - r * 0.52, 0.03), "Metal"))
            children.append(kit.box("StandardTasselB", (0.04, r * 0.16, 0.04), (r * 0.66, top - r * 0.78, 0.03), "OwnerSecondary"))
            children.append(kit.cyl("StandardHalo", 10, r * 0.22, r * 0.22, 0.035, (0.0, top - r * 0.02, 0.0), "Jade"))
            children.append(kit.octa("Glow", r * 0.11, (0.0, top + r * 0.12, 0.0), "Glow", scale=(0.9, 1.35, 0.9)))
            children.append(kit.octa("StandardCrown", r * 0.075, (0.0, top + r * 0.26, 0.0), "OwnerAccent", scale=(0.7, 1.4, 0.7)))
            # Flanking standards, braziers and shields
            for index, (fx, fz) in enumerate(((-r * 0.72, r * 0.58), (r * 0.72, r * 0.58), (-r * 0.72, -r * 0.64), (r * 0.72, -r * 0.64))):
                children.append(kit.cyl(f"SideStandard{index + 1}", 4, 0.03, 0.038, r * 1.44, (fx, 0.28, fz), "Wood"))
                children.append(kit.box(f"SideBanner{index + 1}", (r * 0.26, r * 0.22, 0.03), (fx + (r * 0.15 if fx < 0 else -r * 0.15), 0.28 + r * 1.20, fz), "OwnerAccent" if index % 2 == 0 else "OwnerSecondary"))
                children.append(kit.octa(f"SideFinial{index + 1}", r * 0.05, (fx, 0.28 + r * 1.50, fz), "Metal", scale=(0.7, 1.4, 0.7)))
            for index, (bx, bz) in enumerate(((-r * 0.58, r * 0.82), (r * 0.58, r * 0.82))):
                children.append(kit.cyl(f"BrazierPost{index + 1}", 5, 0.05, 0.07, r * 0.50, (bx, 0.28, bz), "Wood"))
                children.append(kit.cyl(f"BrazierBowl{index + 1}", 8, r * 0.16, r * 0.10, 0.10, (bx, 0.28 + r * 0.50, bz), "Metal"))
                children.append(kit.octa(f"BrazierFlame{index + 1}", r * 0.10, (bx, 0.38 + r * 0.54, bz), "Glow", scale=(0.85, 1.35, 0.85)))
            for index, (sx, sz) in enumerate(((-r * 0.44, r * 0.72), (r * 0.44, r * 0.72))):
                children.append(kit.box(f"DrillShield{index + 1}", (r * 0.26, r * 0.34, 0.05), (sx, 0.34 + r * 0.12, sz), "OwnerSecondary", rot=rotation_axis("x", -0.2)))
                children.append(kit.octa(f"ShieldBoss{index + 1}", r * 0.06, (sx, 0.34 + r * 0.12, sz + 0.04), "Metal"))
            spin_specs = orbit_octas("Sigil", 4, r * 0.54, r * 0.055, ["Glow", "OwnerAccent"], 0.2, [0.0, 0.06 * r])
            kit.spin_node(children, 0.34 + r * 1.94, spin_specs)
            kit.spin_node(children, 0.34 + r * 1.94, orbit_octas("InnerSigil", 3, r * 0.30, r * 0.042, ["Jade", "OwnerAccent"], 0.8, [0.0, 0.04 * r]), name="SpinInner")
        elif local == "censorate":
            children.append(kit.box("Base", (r * 2.04, 0.16, r * 2.04), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Plinth", (r * 1.80, 0.14, r * 1.80), (0.0, 0.23, 0.0), "Porch"))
            children.append(kit.box("Hall", (r * 1.30, 0.46, r * 1.16), (0.0, 0.50, 0.0), "OwnerSecondary"))
            children.append(kit.box("HallFront", (r * 0.72, 0.34, r * 0.10), (0.0, 0.48, r * 0.60), "Lacquer"))
            children.append(kit.box("HallDoor", (r * 0.34, 0.24, 0.05), (0.0, 0.46, r * 0.66), "OwnerAccent"))
            children.append(kit.box("RoofLow", (r * 1.68, 0.12, r * 1.48), (0.0, 0.82, 0.0), "Lacquer"))
            children.append(kit.box("RoofMid", (r * 1.34, 0.10, r * 1.16), (0.0, 0.96, 0.0), "Porch"))
            children.append(kit.box("RoofRidge", (r * 0.92, 0.08, r * 0.74), (0.0, 1.08, 0.0), "Lacquer"))
            children.append(kit.box("TowerBase", (r * 0.46, 0.24, r * 0.46), (r * 0.56, 0.34, -r * 0.52), "Stone"))
            children.append(kit.box("Tower", (r * 0.36, r * 1.66, r * 0.36), (r * 0.56, 0.48 + r * 0.83, -r * 0.52), "OwnerPrimary"))
            children.append(kit.box("TowerBandLow", (r * 0.40, 0.06, r * 0.40), (r * 0.56, 0.72, -r * 0.52), "Jade"))
            children.append(kit.box("TowerBandHigh", (r * 0.40, 0.06, r * 0.40), (r * 0.56, 0.48 + r * 1.34, -r * 0.52), "OwnerAccent"))
            children.append(kit.box("TowerDeck", (r * 0.54, 0.09, r * 0.54), (r * 0.56, 0.48 + r * 1.72, -r * 0.52), "Lacquer"))
            children.append(kit.box("TowerRoof", (r * 0.62, 0.09, r * 0.62), (r * 0.56, 0.56 + r * 1.82, -r * 0.52), "Jade"))
            children.append(kit.cyl("Spyglass", 6, 0.045, 0.06, r * 0.84, (r * 0.40, 0.62 + r * 1.92, -r * 0.42), "Metal", rot=rotation_axis("y", 0.5)))
            children.append(kit.octa("SpyglassLens", r * 0.07, (r * 0.66, 0.78 + r * 1.92, -r * 0.14), "Glow", scale=(0.85, 1.25, 0.85)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.cyl(f"BannerPole{tag}", 5, 0.022, 0.03, r * 1.42, (side * r * 0.78, 0.26, r * 0.46), "Wood"))
                children.append(kit.box(f"Banner{tag}", (r * 0.28, r * 0.30, 0.03), (side * r * 0.78 + r * 0.14, 0.26 + r * 1.18, r * 0.46), "OwnerAccent" if side < 0 else "OwnerSecondary"))
                children.append(kit.octa(f"BannerFinial{tag}", r * 0.05, (side * r * 0.78, 0.26 + r * 1.46, r * 0.46), "Metal", scale=(0.7, 1.4, 0.7)))
                children.append(kit.cyl(f"Brazier{tag}", 5, 0.045, 0.06, r * 0.42, (side * r * 0.58, 0.26, r * 0.82), "Wood"))
                children.append(kit.octa(f"BrazierFlame{tag}", r * 0.095, (side * r * 0.58, 0.36 + r * 0.46, r * 0.82), "Glow", scale=(0.85, 1.35, 0.85)))
            for index, (sx, sz) in enumerate(((-r * 0.84, -r * 0.30), (-r * 0.84, r * 0.20))):
                children.append(kit.box(f"ArchiveShelf{index + 1}", (r * 0.22, r * 0.50, r * 0.38), (sx, 0.46, sz), "Wood"))
                children.append(kit.box(f"ArchiveScroll{index + 1}", (r * 0.25, r * 0.10, r * 0.32), (sx, 0.64, sz), "Porch"))
            spin_specs = orbit_octas("CaseMote", 4, r * 0.66, r * 0.05, ["Glow", "Jade", "OwnerAccent"], 0.2, [0.0, 0.06 * r])
            kit.spin_node(children, 0.60 + r * 2.03, spin_specs)
            kit.spin_node(children, 0.58 + r * 1.98, orbit_octas("InnerCaseMote", 3, r * 0.34, r * 0.04, ["OwnerAccent", "Jade"], 0.7, [0.0, 0.04 * r]), name="SpinInner")
        elif local == "signal_bastion":
            children.append(kit.box("Base", (r * 2.00, 0.16, r * 2.00), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Plinth", (r * 1.78, 0.12, r * 1.78), (0.0, 0.22, 0.0), "Porch"))
            children.append(kit.box("PlinthTrim", (r * 1.84, 0.045, r * 1.84), (0.0, 0.29, 0.0), "Jade"))
            children.append(kit.box("WatchHall", (r * 1.06, 0.44, r * 1.00), (-r * 0.18, 0.52, -r * 0.10), "OwnerSecondary"))
            children.append(kit.box("WatchRoof", (r * 1.28, 0.12, r * 1.18), (-r * 0.18, 0.80, -r * 0.10), "Lacquer"))
            children.append(kit.box("WatchRoofTrim", (r * 1.34, 0.05, r * 1.24), (-r * 0.18, 0.88, -r * 0.10), "Jade"))
            children.append(kit.box("DoorGlow", (r * 0.20, 0.24, 0.04), (-r * 0.18, 0.44, r * 0.42), "OwnerAccent"))
            for index, (px, pz) in enumerate(((r * 0.58, -r * 0.54), (r * 0.58, r * 0.54), (-r * 0.72, r * 0.62))):
                children.append(kit.cyl(f"SignalMast{index + 1}", 6, r * 0.055, r * 0.035, r * 1.70, (px, 0.28, pz), "Metal"))
                children.append(kit.box(f"SignalArm{index + 1}", (r * 0.34, 0.045, 0.05), (px + r * 0.14, 0.30 + r * 1.30, pz), "OwnerAccent"))
                children.append(kit.octa(f"SignalLamp{index + 1}", r * 0.085, (px + r * 0.30, 0.30 + r * 1.30, pz), "Glow" if index == 0 else "OwnerAccent", scale=(0.85, 1.3, 0.85)))
            children.append(kit.cyl("DishPost", 5, r * 0.06, 0.045, r * 0.74, (-r * 0.72, 0.28, -r * 0.62), "Wood"))
            children.append(kit.cyl("SignalDish", 10, r * 0.32, r * 0.10, 0.10, (-r * 0.72, 0.28 + r * 0.72, -r * 0.62), "OwnerPrimary", rot=rotation_axis("x", -0.45)))
            children.append(kit.octa("DishGlow", r * 0.09, (-r * 0.72, 0.36 + r * 0.82, -r * 0.50), "Glow"))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.cyl(f"BannerPole{tag}", 5, 0.02, 0.028, r * 1.36, (side * r * 0.86, 0.26, r * 0.50), "Wood"))
                children.append(kit.box(f"Banner{tag}", (r * 0.26, r * 0.26, 0.03), (side * r * 0.86 + r * 0.13, 0.26 + r * 1.14, r * 0.50), "OwnerAccent"))
            for index, (bx, bz) in enumerate(((r * 0.82, -r * 0.86), (-r * 0.86, -r * 0.78))):
                children.append(kit.cyl(f"BrazierPost{index + 1}", 4, 0.025, 0.03, r * 0.42, (bx, 0.26, bz), "Wood"))
                children.append(kit.octa(f"BrazierFlame{index + 1}", r * 0.085, (bx, 0.26 + r * 0.48, bz), "Glow", scale=(0.85, 1.35, 0.85)))
            spin_specs = orbit_octas("SignalMote", 4, r * 0.56, r * 0.055, ["Glow", "Jade", "OwnerAccent"], 0.2, [0.0, 0.08 * r])
            kit.spin_node(children, 0.30 + r * 1.62, spin_specs)
            kit.spin_node(children, 0.28 + r * 1.54, orbit_octas("InnerSignalMote", 3, r * 0.32, r * 0.042, ["OwnerAccent", "Jade"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
    elif race == "choir":
        if local == "brood_grove":
            children.append(kit.cyl("RootBase", 8, r * 1.04, r * 0.76, 0.24, (0.0, 0.0, 0.0), "Bark"))
            for index in range(5):
                angle = index * 2.0 * math.pi / 5.0 + 0.3
                px, pz = math.cos(angle) * r * 0.76, math.sin(angle) * r * 0.76
                children.append(kit.box(f"ButtressRoot{index + 1}", (r * 0.20, r * 0.24, r * 0.86), (px, 0.12, pz), "Bark", rot=rotation_axis("y", -angle + math.pi / 2)))
                children.append(kit.octa(f"RootMoss{index + 1}", r * 0.11, (math.cos(angle) * r * 0.92, 0.22, math.sin(angle) * r * 0.92), "Leaf" if index % 2 == 0 else "LeafLight", scale=(1.2, 0.45, 1.1)))
            children.append(kit.cyl("Trunk", 8, r * 0.50, r * 0.36, r * 0.86, (0.0, 0.20, 0.0), "Bark"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.35
                children.append(kit.box(f"BarkPlate{index + 1}", (r * 0.09, r * 0.72, r * 0.10), (math.cos(angle) * r * 0.42, 0.24 + r * 0.34, math.sin(angle) * r * 0.42), "Bark", rot=rotation_axis("y", -angle)))
            children.append(kit.octa("HiveHeart", r * 0.42, (0.0, 0.98 * r, 0.0), "OwnerPrimary", scale=(1.0, 1.15, 1.0)))
            children.append(kit.cyl("HiveMid", 8, r * 0.46, r * 0.32, r * 0.52, (0.0, 1.32 * r, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("HiveBandA", 8, r * 0.475, r * 0.465, 0.06, (0.0, 1.38 * r, 0.0), "Bark"))
            children.append(kit.cyl("HiveBandB", 8, r * 0.39, r * 0.38, 0.055, (0.0, 1.70 * r, 0.0), "LeafLight"))
            children.append(kit.cyl("HiveCrown", 7, r * 0.22, r * 0.10, r * 0.32, (0.0, 1.84 * r, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("HiveVent", 6, r * 0.10, r * 0.05, r * 0.20, (0.0, 2.14 * r, 0.0), "Bark"))
            children.append(kit.octa("VentCap", r * 0.12, (0.0, 2.36 * r, 0.0), "Cap", scale=(1.2, 0.5, 1.2)))
            # Brood pods around the hive with glowing vents
            pod_specs = [(0.0, 0.70, 0.54, 0.24, "LeafLight"), (1.05, 0.62, 0.62, 0.21, "LeafLight"), (2.1, 0.72, 0.50, 0.23, "LeafLight"), (3.14, 0.66, 0.60, 0.22, "LeafLight"), (4.19, 0.70, 0.52, 0.24, "LeafLight"), (5.24, 0.64, 0.58, 0.20, "LeafLight")]
            for index, (angle, py, prad, pod_r, _) in enumerate(pod_specs):
                angle_p = angle + 0.45
                px, pz = math.cos(angle_p) * r * prad, math.sin(angle_p) * r * prad
                children.append(kit.octa(f"BroodPod{index + 1}", r * pod_r, (px, py * r, pz), "OwnerPrimary" if index % 2 == 0 else "OwnerSecondary", scale=(0.85, 1.35, 0.85)))
                children.append(kit.octa(f"PodGlow{index + 1}", r * 0.09, (math.cos(angle_p) * r * (prad + 0.13), py * r + 0.02, math.sin(angle_p) * r * (prad + 0.13)), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.8, 1.15, 0.6)))
                children.append(kit.cyl(f"PodCap{index + 1}", 6, r * 0.09, r * 0.03, r * 0.10, (px, (py + 0.23) * r, pz), "Cap"))
            children.append(kit.octa("Glow", r * 0.12, (0.0, 1.06 * r, r * 0.46), "Glow", scale=(0.95, 1.35, 0.75)))
            # Branches and layered leaf canopy
            for index in range(3):
                angle = index * 2.0 * math.pi / 3.0 + 0.6
                px, pz = math.cos(angle), math.sin(angle)
                children.append(kit.cyl(f"Branch{index + 1}", 5, r * 0.10, r * 0.05, r * 0.86, (px * r * 0.34, 1.44 * r, pz * r * 0.34), "Bark", rot=rotation_axis("z", math.cos(angle) * 0.5)))
                children.append(kit.octa(f"BranchLeaf{index + 1}", r * 0.28, (px * r * 0.86, 2.06 * r, pz * r * 0.86), "LeafLight" if index % 2 == 0 else "Leaf", scale=(1.35, 0.55, 1.35)))
                children.append(kit.octa(f"HangingPod{index + 1}", r * 0.11, (px * r * 0.86, 1.66 * r, pz * r * 0.86), "Glow", scale=(0.8, 1.45, 0.8)))
                children.append(kit.cyl(f"HangingVine{index + 1}", 4, 0.022, 0.018, r * 0.34, (px * r * 0.86, 1.80 * r, pz * r * 0.86), "Leaf"))
            children.append(kit.cyl("CanopyLower", 8, r * 0.86, r * 0.36, 0.30, (0.0, 1.92 * r, 0.0), "Leaf"))
            children.append(kit.cyl("CanopyUpper", 7, r * 0.44, 0.0, r * 0.38, (0.0, 2.18 * r, 0.0), "LeafLight"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.2
                children.append(kit.octa(f"CanopyTuft{index + 1}", r * 0.20, (math.cos(angle) * r * 0.58, 2.02 * r, math.sin(angle) * r * 0.58), "LeafLight" if index % 2 == 0 else "OwnerSecondary", scale=(1.25, 0.55, 1.15)))
            for index in range(3):
                angle = index * math.pi * 2.0 / 3.0 + 0.5
                px, pz = math.cos(angle) * r * 0.82, math.sin(angle) * r * 0.82
                children.append(kit.cyl(f"MushroomStem{index + 1}", 5, 0.04, 0.03, 0.15 * r, (px, 0.20, pz), "Stem"))
                children.append(kit.octa(f"MushroomCap{index + 1}", r * 0.10, (px, 0.20 + 0.16 * r, pz), "Cap" if index != 1 else "Glow", scale=(1.2, 0.5, 1.2)))
            spin_specs = orbit_octas("Spore", 5, r * 0.74, r * 0.055, ["Glow", "LeafLight", "OwnerAccent"], 0.0, [0.0, 0.08 * r, -0.04 * r])
            kit.spin_node(children, 1.90 * r, spin_specs)
            kit.spin_node(children, 1.84 * r, orbit_octas("InnerSpore", 3, r * 0.40, r * 0.042, ["OwnerAccent", "Glow"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "seedpod":
            children.append(kit.cyl("StemBase", 7, r * 0.78, r * 0.62, 0.14, (0.0, 0.0, 0.0), "Stem"))
            for index in range(3):
                angle = index * 2.0 * math.pi / 3.0 + 0.4
                px, pz = math.cos(angle), math.sin(angle)
                children.append(kit.cyl(f"Tendril{index + 1}", 4, r * 0.055, r * 0.032, r * 0.72, (px * r * 0.42, 0.10, pz * r * 0.42), "Stem", rot=rotation_axis("z", -px * 0.55), scale=None))
                children.append(kit.octa(f"TendrilLeaf{index + 1}", r * 0.14, (px * r * 0.74, 0.72 * r, pz * r * 0.74), "LeafLight" if index % 2 == 0 else "Leaf", scale=(1.25, 0.45, 0.95), rot=rotation_axis("y", -angle)))
                children.append(kit.box(f"RootClaw{index + 1}", (r * 0.22, 0.10, r * 0.34), (px * r * 0.62, 0.07, pz * r * 0.62), "Bark", rot=rotation_axis("y", -angle)))
            pod_specs = [(0.0, 0.02, 0.94, "OwnerPrimary", True), (-0.36, 0.22, 0.86, "OwnerSecondary", False), (0.36, 0.14, 0.80, "OwnerPrimary", False), (0.04, -0.34, 1.04, "OwnerSecondary", False), (0.28, -0.28, 0.66, "OwnerPrimary", False)]
            for index, (sx, sz, sc, mat, central) in enumerate(pod_specs):
                base_y = 0.20 + r * 0.52 * sc
                rad = r * 0.44 * sc
                children.append(kit.octa(f"Pod{index + 1}", rad, (sx * r, base_y, sz * r), mat, scale=(0.86, 1.38, 0.86)))
                children.append(kit.cyl(f"PodCap{index + 1}", 7, r * 0.22 * sc, r * 0.06 * sc, r * 0.18 * sc, (sx * r, 0.20 + r * 0.94 * sc, sz * r), "Cap"))
                children.append(kit.cyl(f"PodGill{index + 1}", 7, r * 0.25 * sc, r * 0.23 * sc, 0.04, (sx * r, 0.20 + r * 0.88 * sc, sz * r), "LeafLight"))
                children.append(kit.octa(f"PodLeaf{index + 1}", r * 0.19 * sc, (sx * r + r * 0.12, base_y - r * 0.10, sz * r + r * 0.10), "Leaf" if index % 2 == 0 else "LeafLight", scale=(1.2, 0.45, 0.85), rot=rotation_axis("y", 0.5 + index)))
                if central:
                    children.append(kit.octa("Glow", r * 0.13, (0.0, 0.22 + r * 0.42, r * 0.32), "Glow", scale=(0.85, 1.4, 0.7)))
                else:
                    children.append(kit.octa(f"SeedGlow{index + 1}", r * 0.07, (sx * r, base_y + r * 0.20, sz * r), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.8, 1.2, 0.8)))
            for index, (fx, fz, fh) in enumerate(((-r * 0.44, r * 0.28, 0.46), (r * 0.40, -r * 0.34, 0.52), (r * 0.10, r * 0.56, 0.36))):
                children.append(kit.cyl(f"BloomStem{index + 1}", 4, r * 0.03, r * 0.022, fh * r, (fx, 0.12, fz), "Stem"))
                children.append(kit.octa(f"Bloom{index + 1}", r * 0.10, (fx, 0.12 + fh * r, fz), "OwnerAccent" if index % 2 == 0 else "LeafLight", scale=(1.35, 0.45, 1.0)))
            for index, (px, pz) in enumerate(((r * 0.56, r * 0.48), (-r * 0.48, -r * 0.44))):
                children.append(kit.octa(f"Pebble{index + 1}", r * 0.09, (px, 0.08, pz), "Shell", scale=(1.25, 0.65, 1.0)))
            spin_specs = orbit_octas("Mote", 4, r * 0.68, r * 0.048, ["Glow", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.28 + r * 1.12, spin_specs)
            kit.spin_node(children, 0.28 + r * 1.02, orbit_octas("InnerMote", 3, r * 0.38, r * 0.038, ["LeafLight", "Glow"], 0.7, [0.0, 0.04 * r]), name="SpinInner")
        elif local == "sunwell_bloom":
            children.append(kit.cyl("Basin", 9, r * 0.96, r * 0.80, 0.24, (0.0, 0.0, 0.0), "Bark"))
            children.append(kit.cyl("BasinRim", 9, r * 0.96, r * 0.92, 0.07, (0.0, 0.20, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("BasinTrim", 9, r * 0.84, r * 0.82, 0.045, (0.0, 0.27, 0.0), "LeafLight"))
            children.append(kit.cyl("Pool", 9, r * 0.64, r * 0.60, 0.055, (0.0, 0.22, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("PoolRipple", 9, r * 0.40, r * 0.36, 0.035, (0.0, 0.26, 0.0), "OwnerAccent"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.4
                children.append(kit.box(f"RootRib{index + 1}", (r * 0.20, 0.14, r * 0.42), (math.cos(angle) * r * 0.84, 0.09, math.sin(angle) * r * 0.84), "Bark", rot=rotation_axis("y", -angle)))
            # Layered petals
            for index in range(8):
                angle = index * math.pi / 4.0
                children.append(kit.octa(f"Petal{index + 1}", r * 0.24, (math.cos(angle) * r * 0.38, 0.42 + r * 0.04, math.sin(angle) * r * 0.38), "OwnerPrimary", scale=(1.55, 0.42, 0.85), rot=rotation_axis("y", -angle)))
            for index in range(6):
                angle = index * math.pi / 3.0 + math.pi / 6.0
                children.append(kit.octa(f"PetalMid{index + 1}", r * 0.17, (math.cos(angle) * r * 0.24, 0.50 + r * 0.04, math.sin(angle) * r * 0.24), "OwnerSecondary", scale=(1.35, 0.42, 0.78), rot=rotation_axis("y", -angle)))
            for index in range(4):
                angle = index * math.pi / 2.0
                children.append(kit.octa(f"PetalInner{index + 1}", r * 0.11, (math.cos(angle) * r * 0.13, 0.58 + r * 0.02, math.sin(angle) * r * 0.13), "LeafLight", scale=(0.8, 1.45, 0.65), rot=rotation_axis("y", -angle)))
            children.append(kit.cyl("Stem", 6, r * 0.10, r * 0.07, r * 0.50, (0.0, 0.24, 0.0), "Stem"))
            children.append(kit.octa("Glow", r * 0.20, (0.0, 0.24 + r * 0.62, 0.0), "Glow", scale=(1.0, 1.2, 1.0)))
            for index in range(6):
                angle = index * math.pi / 3.0
                children.append(kit.octa(f"SunRay{index + 1}", r * 0.055, (math.cos(angle) * r * 0.28, 0.24 + r * 0.62 + math.sin(angle) * r * 0.28, 0.0), "OwnerAccent", scale=(1.0, 1.0, 0.45)))
            for index, (px, pz) in enumerate(((r * 0.46, r * 0.28), (-r * 0.46, r * 0.26), (r * 0.04, -r * 0.52))):
                children.append(kit.octa(f"LilyPad{index + 1}", r * 0.16, (px, 0.27, pz), "Leaf", scale=(1.25, 0.25, 1.0), rot=rotation_axis("y", index * 0.7)))
                children.append(kit.octa(f"Bud{index + 1}", r * 0.07, (px * 0.78, 0.27 + r * 0.15, pz * 0.78), "OwnerAccent" if index % 2 == 0 else "OwnerPrimary", scale=(0.8, 1.35, 0.8)))
            for index, (vx, vz) in enumerate(((r * 0.66, -r * 0.44), (-r * 0.70, -r * 0.34))):
                children.append(kit.cyl(f"Vine{index + 1}", 4, r * 0.03, r * 0.022, r * 0.46, (vx, 0.22, vz), "Stem", rot=rotation_axis("z", 0.35 if index == 0 else -0.35)))
                children.append(kit.octa(f"VineLeaf{index + 1}", r * 0.10, (vx + (r * 0.14 if index == 0 else -r * 0.14), 0.22 + r * 0.46, vz), "LeafLight", scale=(1.2, 0.45, 0.9)))
            spin_specs = orbit_octas("Pollen", 5, r * 0.58, r * 0.05, ["Glow", "OwnerAccent", "LeafLight"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.30 + r * 0.96, spin_specs)
            kit.spin_node(children, 0.30 + r * 0.90, orbit_octas("InnerPollen", 3, r * 0.34, r * 0.04, ["OwnerAccent", "Glow"], 0.8, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "hearttree":
            children.append(kit.cyl("RootBase", 9, r * 1.02, r * 0.76, 0.28, (0.0, 0.0, 0.0), "Bark"))
            for index in range(5):
                angle = index * 2.0 * math.pi / 5.0 + 0.2
                children.append(kit.box(f"ButtressRoot{index + 1}", (r * 0.22, r * 0.26, r * 0.92), (math.cos(angle) * r * 0.80, 0.13, math.sin(angle) * r * 0.80), "Bark", rot=rotation_axis("y", -angle + math.pi / 2)))
            children.append(kit.cyl("Trunk", 8, r * 0.42, r * 0.26, r * 1.42, (0.0, 0.24, 0.0), "Bark"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.3
                children.append(kit.box(f"BarkRidge{index + 1}", (r * 0.10, r * 1.16, r * 0.10), (math.cos(angle) * r * 0.34, 0.24 + r * 0.64, math.sin(angle) * r * 0.34), "Bark", rot=rotation_axis("y", -angle)))
            # Heart knot with bark petals framing the glow
            children.append(kit.octa("HeartKnot", r * 0.24, (0.0, 0.84, r * 0.34), "Bark", scale=(1.15, 1.25, 0.65)))
            children.append(kit.octa("Glow", r * 0.17, (0.0, 0.84, r * 0.44), "Glow", scale=(1.0, 1.28, 0.65)))
            for index, (hx, hy) in enumerate(((-0.22, 0.84), (0.22, 0.84), (0.0, 1.06), (0.0, 0.62))):
                children.append(kit.octa(f"HeartRib{index + 1}", r * 0.10, (hx * r, hy, r * 0.46), "OwnerSecondary", scale=(0.85, 1.35, 0.55)))
            children.append(kit.cyl("CanopyLower", 9, r * 0.94, r * 0.46, 0.34, (0.0, 0.24 + r * 1.38, 0.0), "Leaf"))
            children.append(kit.cyl("CanopyMid", 8, r * 0.72, r * 0.32, 0.32, (0.0, 0.24 + r * 1.70, 0.0), "LeafLight"))
            children.append(kit.cyl("CanopyTop", 7, r * 0.44, 0.0, 0.40, (0.0, 0.24 + r * 2.00, 0.0), "Leaf"))
            for index in range(5):
                angle = index * 2.0 * math.pi / 5.0 + 0.25
                children.append(kit.octa(f"CanopyCluster{index + 1}", r * 0.24, (math.cos(angle) * r * 0.62, 0.24 + r * 1.76, math.sin(angle) * r * 0.62), "LeafLight" if index % 2 == 0 else "OwnerSecondary", scale=(1.3, 0.55, 1.25)))
            for index in range(4):
                angle = index * 2.0 * math.pi / 4.0 + 0.5
                px, pz = math.cos(angle), math.sin(angle)
                children.append(kit.cyl(f"Branch{index + 1}", 5, r * 0.085, r * 0.04, r * 0.80, (px * r * 0.42, 0.24 + r * 0.90, pz * r * 0.42), "Bark", rot=rotation_axis("z", math.cos(angle) * 0.45)))
                children.append(kit.octa(f"BranchLeaf{index + 1}", r * 0.23, (px * r * 0.94, 0.24 + r * 1.58, pz * r * 0.94), "LeafLight" if index % 2 == 0 else "OwnerSecondary", scale=(1.35, 0.55, 1.35)))
                children.append(kit.octa(f"HeartPod{index + 1}", r * 0.10, (px * r * 0.92, 0.24 + r * 1.18, pz * r * 0.92), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.8, 1.5, 0.8)))
                children.append(kit.cyl(f"PodVine{index + 1}", 4, r * 0.02, r * 0.016, r * 0.36, (px * r * 0.92, 0.24 + r * 1.22, pz * r * 0.92), "Leaf"))
            children.append(kit.octa("HeartBloom", r * 0.20, (0.0, 0.24 + r * 2.44, 0.0), "OwnerAccent", scale=(1.0, 1.25, 1.0)))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.4
                px, pz = math.cos(angle) * r * 0.86, math.sin(angle) * r * 0.86
                children.append(kit.cyl(f"MushroomStem{index + 1}", 5, 0.04, 0.03, 0.14 * r, (px, 0.20, pz), "Stem"))
                children.append(kit.octa(f"MushroomCap{index + 1}", r * 0.10, (px, 0.20 + 0.15 * r, pz), "Glow" if index % 2 == 0 else "Cap", scale=(1.2, 0.5, 1.2)))
            for index, (sx, sz) in enumerate(((-r * 0.72, r * 0.58), (r * 0.74, r * 0.54), (r * 0.58, -r * 0.66))):
                children.append(kit.box(f"MossStone{index + 1}", (r * 0.20, r * 0.30, r * 0.16), (sx, 0.15, sz), "Shell", rot=rotation_axis("y", index * 0.5)))
                children.append(kit.octa(f"MossCap{index + 1}", r * 0.11, (sx, 0.34, sz), "Leaf", scale=(1.2, 0.45, 1.0)))
            spin_specs = orbit_octas("Spore", 5, r * 0.86, r * 0.05, ["Glow", "LeafLight", "OwnerAccent"], 0.0, [0.0, 0.08 * r])
            kit.spin_node(children, 0.24 + r * 1.86, spin_specs)
            kit.spin_node(children, 0.24 + r * 1.80, orbit_octas("InnerSpore", 3, r * 0.44, r * 0.04, ["OwnerAccent", "Glow"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "cloud_roost":
            children.append(kit.cyl("RoostBase", 8, r * 0.94, r * 0.68, 0.22, (0.0, 0.0, 0.0), "Bark"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.4
                children.append(kit.box(f"Root{index + 1}", (r * 0.20, r * 0.22, r * 0.82), (math.cos(angle) * r * 0.72, 0.11, math.sin(angle) * r * 0.72), "Bark", rot=rotation_axis("y", -angle + math.pi / 2)))
            perch_specs = [(0.0, 1.52, "Leaf"), (1.571, 1.74, "LeafLight"), (3.142, 1.58, "Leaf"), (4.712, 1.68, "LeafLight")]
            for index, (angle, ph, leaf_mat) in enumerate(perch_specs):
                px, pz = math.cos(angle) * r * 0.54, math.sin(angle) * r * 0.54
                children.append(kit.cyl(f"Perch{index + 1}", 5, r * 0.085, r * 0.055, r * ph, (px, 0.18, pz), "Bark", rot=rotation_axis("z", math.cos(angle) * 0.10)))
                top_y = 0.18 + r * ph
                children.append(kit.cyl(f"Nest{index + 1}", 7, r * 0.26, r * 0.20, 0.10, (px, top_y - 0.02 * r, pz), "OwnerSecondary"))
                children.append(kit.cyl(f"NestRim{index + 1}", 7, r * 0.28, r * 0.27, 0.04, (px, top_y + 0.07 * r, pz), "Bark"))
                for egg_index, (ex, ez, mat) in enumerate(((-0.07, 0.04, "Teeth"), (0.08, -0.03, "Glow" if index == 1 else "OwnerAccent"))):
                    children.append(kit.octa(f"NestEgg{index + 1}_{egg_index + 1}", r * 0.085, (px + ex * r, top_y + 0.13 * r, pz + ez * r), mat, scale=(0.85, 1.25, 0.85)))
                children.append(kit.octa(f"PerchLeaf{index + 1}", r * 0.20, (px * 1.20, top_y - r * 0.30, pz * 1.20), leaf_mat, scale=(1.3, 0.5, 1.2)))
                children.append(kit.octa(f"PerchBloom{index + 1}", r * 0.055, (px * 1.22, top_y - r * 0.06, pz * 1.22), "Glow"))
            # Central great trunk and layered canopy
            children.append(kit.cyl("GreatTrunk", 7, r * 0.24, r * 0.14, r * 1.94, (0.0, 0.18, 0.0), "Bark"))
            children.append(kit.cyl("CanopyLower", 9, r * 0.88, r * 0.42, 0.30, (0.0, 0.18 + r * 1.24, 0.0), "Leaf"))
            children.append(kit.cyl("CanopyMid", 8, r * 0.62, r * 0.28, 0.30, (0.0, 0.18 + r * 1.56, 0.0), "LeafLight"))
            children.append(kit.cyl("CanopyTop", 7, r * 0.36, 0.0, r * 0.36, (0.0, 0.18 + r * 1.86, 0.0), "OwnerSecondary"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.3
                children.append(kit.octa(f"CanopyCluster{index + 1}", r * 0.22, (math.cos(angle) * r * 0.60, 0.18 + r * 1.60, math.sin(angle) * r * 0.60), "LeafLight" if index % 2 == 0 else "Leaf", scale=(1.3, 0.55, 1.25)))
                children.append(kit.octa(f"CanopyPod{index + 1}", r * 0.095, (math.cos(angle) * r * 0.72, 0.18 + r * 1.22, math.sin(angle) * r * 0.72), "Glow", scale=(0.8, 1.5, 0.8)))
                children.append(kit.cyl(f"CanopyPodCord{index + 1}", 4, 0.016, 0.016, r * 0.20, (math.cos(angle) * r * 0.72, 0.18 + r * 1.26, math.sin(angle) * r * 0.72), "Leaf"))
            # Wind chimes and feather banners
            for index, (cx, cz) in enumerate(((r * 0.24, r * 0.30), (-r * 0.30, r * 0.18))):
                children.append(kit.cyl(f"ChimeTop{index + 1}", 4, 0.012, 0.012, r * 0.22, (cx, 0.18 + r * 1.18, cz), "Bark"))
                for chime in range(2):
                    children.append(kit.cyl(f"Chime{index + 1}{chime + 1}", 4, 0.018, 0.014, r * (0.26 - chime * 0.08), (cx + (chime - 0.5) * 0.07 * r, 0.18 + r * (0.90 - chime * 0.04), cz), "Shell"))
            for index, (bx, bz, ry) in enumerate(((r * 0.78, -r * 0.32, 0.3), (-r * 0.74, -r * 0.40, -0.4))):
                children.append(kit.cyl(f"FeatherPole{index + 1}", 4, 0.025, 0.035, r * 1.50, (bx, 0.18, bz), "Bark"))
                children.append(kit.octa(f"FeatherBanner{index + 1}", r * 0.20, (bx + r * 0.10, 0.18 + r * 1.24, bz), "LeafLight" if index == 0 else "OwnerAccent", scale=(0.55, 1.7, 0.85), rot=rotation_axis("z", -0.25 if index == 0 else 0.25)))
            for index, (cx, cz) in enumerate(((r * 0.74, r * 0.52), (-r * 0.68, r * 0.64), (r * 0.66, -r * 0.66))):
                children.append(kit.octa(f"CloudPuff{index + 1}", r * 0.20, (cx, 0.18, cz), "LeafLight" if index % 2 == 0 else "OwnerPrimary", scale=(1.8, 0.5, 1.3)))
            children.append(kit.octa("Glow", r * 0.09, (0.0, 0.18 + r * 2.30, 0.0), "Glow", scale=(0.85, 1.4, 0.85)))
            children.append(kit.octa("RoostBloom", r * 0.12, (0.0, 0.18 + r * 2.16, 0.0), "OwnerAccent", scale=(1.25, 0.45, 1.25)))
            spin_specs = orbit_boxes("Feather", 4, r * 0.78, (r * 0.16, 0.035, r * 0.22), ["Glow", "LeafLight", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            # Feather motes use octas for cheaper silhouette
            spin_specs = orbit_octas("FeatherMote", 4, r * 0.78, r * 0.05, ["Glow", "LeafLight", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.18 + r * 1.96, spin_specs)
            kit.spin_node(children, 0.18 + r * 1.90, orbit_octas("InnerFeather", 3, r * 0.42, r * 0.04, ["OwnerAccent", "LeafLight"], 0.6, [0.0, 0.04 * r]), name="SpinInner")
        elif local == "elder_glade":
            children.append(kit.cyl("RootBase", 9, r * 1.02, r * 0.78, 0.28, (0.0, 0.0, 0.0), "Bark"))
            for index in range(5):
                angle = index * 2.0 * math.pi / 5.0 + 0.25
                children.append(kit.box(f"ButtressRoot{index + 1}", (r * 0.22, r * 0.26, r * 0.94), (math.cos(angle) * r * 0.82, 0.13, math.sin(angle) * r * 0.82), "Bark", rot=rotation_axis("y", -angle + math.pi / 2)))
            grove_specs = [(-0.54, -0.20, 0.82, "Leaf"), (0.52, 0.12, 0.78, "OwnerPrimary"), (0.0, -0.56, 0.86, "LeafLight")]
            for index, (sx, sz, sc, mat) in enumerate(grove_specs):
                children.append(kit.octa(f"GroveRoot{index + 1}", r * 0.20, (sx * r, 0.12, sz * r), "Bark", scale=(1.2, 0.45, 1.2)))
                children.append(kit.cyl(f"GroveTrunk{index + 1}", 7, r * 0.25 * sc, r * 0.15 * sc, r * 1.32 * sc, (sx * r, 0.24, sz * r), "Bark"))
                children.append(kit.cyl(f"GroveCanopy{index + 1}", 8, r * 0.64 * sc, r * 0.24 * sc, 0.28, (sx * r, 0.24 + r * 1.32 * sc, sz * r), mat))
                children.append(kit.octa(f"GroveBloom{index + 1}", r * 0.11, (sx * r, 0.34 + r * 1.56 * sc, sz * r), "Glow", scale=(0.85, 1.35, 0.85)))
                children.append(kit.octa(f"GroveLeaf{index + 1}", r * 0.18, (sx * r + r * 0.20, 0.24 + r * 1.30 * sc, sz * r + r * 0.10), "LeafLight" if index % 2 == 0 else "Leaf", scale=(1.3, 0.45, 1.0)))
            children.append(kit.cyl("GreatTrunk", 9, r * 0.58, r * 0.34, r * 1.95, (0.0, 0.22, 0.0), "Bark"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.3
                children.append(kit.box(f"BarkRidge{index + 1}", (r * 0.11, r * 1.56, r * 0.11), (math.cos(angle) * r * 0.46, 0.22 + r * 0.90, math.sin(angle) * r * 0.46), "Bark", rot=rotation_axis("y", -angle)))
            children.append(kit.cyl("GreatCanopyLow", 10, r * 0.98, r * 0.44, 0.38, (0.0, 0.22 + r * 1.90, 0.0), "LeafLight"))
            children.append(kit.cyl("GreatCanopyMid", 8, r * 0.70, r * 0.28, 0.32, (0.0, 0.22 + r * 2.20, 0.0), "Leaf"))
            children.append(kit.cyl("GreatCanopyTop", 7, r * 0.42, 0.0, r * 0.38, (0.0, 0.22 + r * 2.46, 0.0), "OwnerSecondary"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.35
                children.append(kit.octa(f"GreatLeafCluster{index + 1}", r * 0.25, (math.cos(angle) * r * 0.66, 0.22 + r * 2.10, math.sin(angle) * r * 0.66), "OwnerPrimary" if index % 2 == 0 else "LeafLight", scale=(1.3, 0.55, 1.25)))
                children.append(kit.octa(f"GladePod{index + 1}", r * 0.10, (math.cos(angle) * r * 0.84, 0.22 + r * 1.58, math.sin(angle) * r * 0.84), "Glow", scale=(0.8, 1.5, 0.8)))
            children.append(kit.octa("Glow", r * 0.20, (0.0, 0.22 + r * 2.74, 0.0), "Glow", scale=(1.0, 1.2, 1.0)))
            children.append(kit.octa("GladeHeart", r * 0.13, (0.0, 0.22 + r * 2.62, 0.0), "OwnerAccent", scale=(1.25, 0.5, 1.25)))
            # Root arch at front
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.cyl(f"ArchRoot{tag}", 5, r * 0.12, r * 0.08, r * 0.92, (side * r * 0.44, 0.20, r * 0.56), "Bark", rot=rotation_axis("z", side * 0.22)))
                children.append(kit.octa(f"ArchLeaf{tag}", r * 0.14, (side * r * 0.64, 0.20 + r * 0.86, r * 0.56), "LeafLight", scale=(1.25, 0.45, 0.95)))
            children.append(kit.box("ArchLintel", (r * 1.18, 0.16, r * 0.18), (0.0, 0.20 + r * 0.94, r * 0.56), "Bark"))
            children.append(kit.octa("ArchBloom", r * 0.11, (0.0, 0.20 + r * 1.06, r * 0.56), "OwnerAccent", scale=(1.2, 0.5, 1.0)))
            for index, (mx, mz) in enumerate(((r * 0.68, r * 0.54), (-r * 0.70, r * 0.44), (r * 0.54, -r * 0.72), (-r * 0.62, -r * 0.62))):
                children.append(kit.box(f"StandingStone{index + 1}", (r * 0.16, r * 0.34, r * 0.14), (mx, 0.20, mz), "Shell", rot=rotation_axis("y", index * 0.4)))
                children.append(kit.octa(f"StoneGlow{index + 1}", r * 0.055, (mx, 0.20 + r * 0.40, mz), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.8, 1.3, 0.8)))
                children.append(kit.octa(f"StoneMoss{index + 1}", r * 0.11, (mx, 0.20 + r * 0.22, mz), "Leaf", scale=(1.1, 0.4, 0.9)))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.8
                px, pz = math.cos(angle) * r * 0.82, math.sin(angle) * r * 0.82
                children.append(kit.cyl(f"MushroomStem{index + 1}", 5, 0.04, 0.03, 0.15 * r, (px, 0.20, pz), "Stem"))
                children.append(kit.octa(f"MushroomCap{index + 1}", r * 0.10, (px, 0.20 + 0.15 * r, pz), "Cap" if index % 2 == 0 else "Glow", scale=(1.2, 0.5, 1.2)))
            spin_specs = orbit_octas("GladeMote", 5, r * 0.90, r * 0.055, ["Glow", "LeafLight", "OwnerAccent"], 0.0, [0.0, 0.08 * r])
            kit.spin_node(children, 0.22 + r * 2.24, spin_specs)
            kit.spin_node(children, 0.22 + r * 2.18, orbit_octas("InnerGladeMote", 3, r * 0.48, r * 0.042, ["OwnerAccent", "Glow"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "spore_spire":
            children.append(kit.cyl("RootBase", 9, r * 1.00, r * 0.78, 0.24, (0.0, 0.0, 0.0), "Bark"))
            for index in range(5):
                angle = index * 2.0 * math.pi / 5.0 + 0.3
                children.append(kit.octa(f"RootPod{index + 1}", r * 0.17, (math.cos(angle) * r * 0.86, 0.18, math.sin(angle) * r * 0.86), "Bark", scale=(1.25, 0.55, 1.0)))
            children.append(kit.cyl("SpireStem", 8, r * 0.46, r * 0.28, r * 1.84, (0.0, 0.20, 0.0), "Stem"))
            children.append(kit.cyl("SpireBandLow", 8, r * 0.50, r * 0.46, 0.09, (0.0, 0.50, 0.0), "Bark"))
            children.append(kit.cyl("SpireBandMid", 8, r * 0.40, r * 0.37, 0.075, (0.0, 0.20 + r * 0.92, 0.0), "LeafLight"))
            children.append(kit.cyl("SpireCapLow", 9, r * 0.88, r * 0.52, 0.28, (0.0, 0.20 + r * 1.60, 0.0), "Cap"))
            children.append(kit.cyl("SpireCapRim", 9, r * 0.90, r * 0.86, 0.055, (0.0, 0.20 + r * 1.56, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("SpireCapHigh", 8, r * 0.52, r * 0.10, 0.30, (0.0, 0.20 + r * 1.86, 0.0), "OwnerPrimary"))
            children.append(kit.octa("Glow", r * 0.20, (0.0, 0.20 + r * 1.72, r * 0.18), "Glow", scale=(0.95, 1.3, 0.7)))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.35
                px, pz = math.cos(angle) * r * 0.78, math.sin(angle) * r * 0.78
                children.append(kit.cyl(f"SideStalk{index + 1}", 5, r * 0.07, r * 0.045, r * 0.92, (px, 0.20, pz), "Stem"))
                children.append(kit.cyl(f"SideCap{index + 1}", 7, r * 0.28, r * 0.10, 0.15, (px, 0.20 + r * 0.92, pz), "Cap" if index % 2 == 0 else "OwnerSecondary"))
                children.append(kit.octa(f"SideGlow{index + 1}", r * 0.09, (px, 0.30 + r * 0.96, pz), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.85, 1.25, 0.85)))
            for index, (mx, mz) in enumerate(((r * 0.62, r * 0.58), (-r * 0.66, r * 0.48), (r * 0.44, -r * 0.68), (-r * 0.50, -r * 0.62))):
                children.append(kit.cyl(f"MushroomStem{index + 1}", 4, 0.035, 0.026, r * 0.22, (mx, 0.18, mz), "Stem"))
                children.append(kit.octa(f"MushroomCap{index + 1}", r * 0.11, (mx, 0.18 + r * 0.24, mz), "Glow" if index % 2 == 0 else "LeafLight", scale=(1.2, 0.5, 1.2)))
            spin_specs = orbit_octas("SporeMote", 6, r * 0.86, r * 0.052, ["Glow", "LeafLight", "OwnerAccent"], 0.0, [0.0, 0.08 * r])
            kit.spin_node(children, 0.20 + r * 1.94, spin_specs)
            kit.spin_node(children, 0.20 + r * 1.84, orbit_octas("InnerSporeMote", 3, r * 0.42, r * 0.04, ["OwnerAccent", "Glow"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
    elif race == "rorgh":
        if local == "chorus_hall":
            children.append(kit.cyl("StepLow", 8, r * 1.02, r * 0.96, 0.15, (0.0, 0.0, 0.0), "DarkStone"))
            children.append(kit.cyl("StepMid", 8, r * 0.92, r * 0.86, 0.14, (0.0, 0.15, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("StepHigh", 8, r * 0.82, r * 0.76, 0.15, (0.0, 0.29, 0.0), "OwnerPrimary"))
            children.append(kit.box("FrontPorch", (r * 0.52, 0.10, r * 0.34), (0.0, 0.13, r * 0.84), "OwnerSecondary"))
            children.append(kit.box("FrontStep", (r * 0.64, 0.07, r * 0.22), (0.0, 0.06, r * 1.02), "DarkStone"))
            for index in range(6):
                angle = index * math.pi / 3.0
                px, pz = math.cos(angle) * r * 0.67, math.sin(angle) * r * 0.67
                children.append(kit.cyl(f"ColumnBase{index + 1}", 6, r * 0.105, r * 0.09, 0.075, (px, 0.44, pz), "Gold"))
                children.append(kit.cyl(f"Column{index + 1}", 6, r * 0.078, r * 0.065, r * 0.96, (px, 0.51, pz), "Porcelain"))
                children.append(kit.box(f"ColumnCap{index + 1}", (r * 0.20, 0.075, r * 0.20), (px, 0.44 + r * 0.99, pz), "Gold", rot=rotation_axis("y", -angle)))
            children.append(kit.cyl("InnerDrum", 6, r * 0.54, r * 0.54, r * 0.48, (0.0, 0.44, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("InnerDrumTrim", 6, r * 0.56, r * 0.555, 0.06, (0.0, 0.44 + r * 0.44, 0.0), "Gold"))
            children.append(kit.cyl("Entablature", 8, r * 0.82, r * 0.80, 0.11, (0.0, 0.44 + r * 0.96, 0.0), "DarkStone"))
            children.append(kit.cyl("Frieze", 8, r * 0.78, r * 0.76, 0.075, (0.0, 0.44 + r * 1.06, 0.0), "Gold"))
            children.append(kit.cyl("RoofLower", 8, r * 0.76, r * 0.60, r * 0.18, (0.0, 0.44 + r * 1.12, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("RoofBand", 8, r * 0.62, r * 0.60, 0.055, (0.0, 0.44 + r * 1.29, 0.0), "Gold"))
            children.append(kit.cyl("Dome", 8, r * 0.58, r * 0.26, r * 0.22, (0.0, 0.44 + r * 1.34, 0.0), "Porcelain"))
            children.append(kit.cyl("DomeOculus", 6, r * 0.23, r * 0.19, 0.065, (0.0, 0.44 + r * 1.55, 0.0), "Gold"))
            children.append(kit.octa("Glow", r * 0.16, (0.0, 0.44 + r * 1.66, 0.0), "Glow", scale=(1.0, 1.35, 1.0)))
            children.append(kit.cyl("Spire", 6, r * 0.075, r * 0.025, r * 0.34, (0.0, 0.44 + r * 1.74, 0.0), "Gold"))
            children.append(kit.octa("SpireFinial", r * 0.06, (0.0, 0.44 + r * 2.10, 0.0), "OwnerAccent", scale=(0.75, 1.5, 0.75)))
            children.append(kit.cyl("HaloRing", 8, r * 0.34, r * 0.34, 0.035, (0.0, 0.44 + r * 1.60, 0.0), "Gold"))
            # Choir organ pipes at the rear
            children.append(kit.box("PipeBase", (r * 1.06, 0.08, r * 0.20), (0.0, 0.44 + r * 0.58, -r * 0.68), "DarkStone"))
            pipe_specs = [(-0.44, 1.20), (-0.22, 1.52), (0.0, 1.82), (0.22, 1.50), (0.44, 1.18)]
            for index, (px, ph) in enumerate(pipe_specs):
                children.append(kit.cyl(f"Pipe{index + 1}", 6, r * 0.062, r * 0.052, r * ph, (px * r, 0.44 + r * 0.62, -r * 0.68), "Gold" if index % 2 == 0 else "Porcelain"))
                children.append(kit.octa(f"PipeCap{index + 1}", r * 0.07, (px * r, 0.44 + r * (0.62 + ph) + 0.025, -r * 0.68), "OwnerAccent"))
                children.append(kit.box(f"PipeMouth{index + 1}", (r * 0.07, r * 0.07, 0.03), (px * r, 0.44 + r * 0.86, -r * 0.61), "DarkStone"))
            for index, (lx, lz) in enumerate(((-r * 0.62, r * 0.34), (r * 0.62, r * 0.34))):
                children.append(kit.cyl(f"LampChain{index + 1}", 4, 0.014, 0.014, r * 0.18, (lx, 0.44 + r * 1.20, lz), "Gold"))
                children.append(kit.octa(f"Lamp{index + 1}", r * 0.075, (lx, 0.44 + r * 1.08, lz), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.85, 1.3, 0.85)))
            for index, (sx, sz) in enumerate(((-r * 0.72, r * 0.20), (r * 0.72, r * 0.20))):
                children.append(kit.box(f"ReliefPanel{index + 1}", (r * 0.045, r * 0.62, r * 0.30), (sx, 0.44 + r * 0.48, sz), "Porcelain"))
                children.append(kit.box(f"ReliefGlyph{index + 1}", (r * 0.055, r * 0.26, r * 0.08), (sx, 0.44 + r * 0.50, sz), "Gold"))
            # Dais lectern at front
            children.append(kit.cyl("Dais", 6, r * 0.20, r * 0.16, 0.10, (0.0, 0.44, r * 0.44), "Porcelain"))
            children.append(kit.box("Lectern", (r * 0.24, 0.18, r * 0.18), (0.0, 0.44 + r * 0.18, r * 0.44), "Gold", rot=rotation_axis("x", -0.2)))
            children.append(kit.box("LecternPage", (r * 0.17, 0.03, r * 0.12), (0.0, 0.44 + r * 0.24, r * 0.47), "Glass", rot=rotation_axis("x", -0.2)))
            spin_specs = orbit_octas("ChorusMote", 4, r * 0.58, r * 0.055, ["Glow", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.44 + r * 1.98, spin_specs)
            kit.spin_node(children, 0.44 + r * 1.92, orbit_octas("InnerChorusMote", 4, r * 0.34, r * 0.042, ["Gold", "Glow"], 0.5, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "relay":
            children.append(kit.cyl("StepLow", 8, r * 0.94, r * 0.88, 0.10, (0.0, 0.0, 0.0), "DarkStone"))
            children.append(kit.cyl("StepMid", 8, r * 0.80, r * 0.74, 0.09, (0.0, 0.10, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("StepHigh", 8, r * 0.66, r * 0.60, 0.09, (0.0, 0.19, 0.0), "Porcelain"))
            children.append(kit.cyl("Pylon", 8, r * 0.28, r * 0.15, r * 1.40, (0.0, 0.28, 0.0), "OwnerPrimary"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                px, pz = math.cos(angle) * r * 0.50, math.sin(angle) * r * 0.50
                children.append(kit.box(f"Buttress{index + 1}", (r * 0.09, r * 0.96, r * 0.09), (px, 0.16 + r * 0.48, pz), "Porcelain", rot=rotation_axis("y", -angle)))
                children.append(kit.box(f"ButtressFoot{index + 1}", (r * 0.18, 0.09, r * 0.18), (px, 0.14, pz), "Gold", rot=rotation_axis("y", -angle)))
                children.append(kit.octa(f"ButtressFinial{index + 1}", r * 0.055, (px, 0.16 + r * 0.98, pz), "Gold", scale=(0.75, 1.4, 0.75)))
            for index, (by, rad) in enumerate(((0.50, 0.31), (0.86, 0.27), (1.24, 0.22), (1.62, 0.17))):
                children.append(kit.cyl(f"GoldBand{index + 1}", 8, r * rad, r * (rad - 0.012), 0.065, (0.0, r * by, 0.0), "Gold" if index % 2 == 0 else "OwnerAccent"))
            orb_y = 0.28 + r * 1.58
            children.append(kit.cyl("HaloRing", 10, r * 0.56, r * 0.56, 0.04, (0.0, 0.28 + r * 1.28, 0.0), "Gold"))
            children.append(kit.cyl("HaloRingLow", 10, r * 0.42, r * 0.42, 0.032, (0.0, 0.28 + r * 0.96, 0.0), "OwnerAccent"))
            children.append(kit.octa("Glow", r * 0.22, (0.0, orb_y, 0.0), "Glow", scale=(1.0, 1.22, 1.0)))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                px, pz = math.cos(angle) * r * 0.24, math.sin(angle) * r * 0.24
                children.append(kit.box(f"CageRod{index + 1}", (0.028, r * 0.46, 0.028), (px, orb_y - r * 0.23, pz), "Gold"))
            children.append(kit.cyl("OrbSeat", 8, r * 0.27, r * 0.22, 0.06, (0.0, orb_y - r * 0.26, 0.0), "Gold"))
            children.append(kit.cyl("OrbCap", 8, r * 0.20, r * 0.12, 0.06, (0.0, orb_y + r * 0.22, 0.0), "Gold"))
            children.append(kit.cyl("Spire", 5, r * 0.05, r * 0.02, r * 0.42, (0.0, orb_y + r * 0.30, 0.0), "Porcelain"))
            children.append(kit.octa("SpireFinial", r * 0.07, (0.0, orb_y + r * 0.74, 0.0), "OwnerAccent", scale=(0.7, 1.5, 0.7)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"AntennaArm{tag}", (r * 0.30, 0.045, 0.045), (side * r * 0.34, orb_y + r * 0.10, 0.0), "Gold", rot=rotation_axis("z", side * -0.35)))
                children.append(kit.octa(f"AntennaTip{tag}", r * 0.055, (side * r * 0.50, orb_y + r * 0.20, 0.0), "Glow"))
            for index, (nx, nz) in enumerate(((r * 0.42, r * 0.30), (-r * 0.42, r * 0.30), (r * 0.30, -r * 0.40), (-r * 0.30, -r * 0.40))):
                children.append(kit.cyl(f"RelayPost{index + 1}", 4, 0.03 * r, 0.04 * r, r * 0.38, (nx, 0.10, nz), "Porcelain"))
                children.append(kit.octa(f"RelayNode{index + 1}", r * 0.065, (nx, 0.10 + r * 0.40, nz), "Glow" if index % 2 == 0 else "OwnerAccent"))
            spin_specs = orbit_octas("BeamNub", 4, r * 0.44, r * 0.05, ["Gold", "Glow"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, orb_y, spin_specs)
            kit.spin_node(children, orb_y, orbit_octas("BeamInner", 3, r * 0.28, r * 0.038, ["OwnerAccent", "Glow"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "chorus_lens":
            children.append(kit.cyl("BaseLow", 10, r * 0.98, r * 0.90, 0.13, (0.0, 0.0, 0.0), "DarkStone"))
            children.append(kit.cyl("BaseMid", 10, r * 0.82, r * 0.74, 0.12, (0.0, 0.13, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("BaseTop", 10, r * 0.64, r * 0.58, 0.10, (0.0, 0.25, 0.0), "Porcelain"))
            children.append(kit.cyl("Cradle", 7, r * 0.46, r * 0.34, r * 0.44, (0.0, 0.30, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("CradleBand", 8, r * 0.49, r * 0.47, 0.065, (0.0, 0.30 + r * 0.40, 0.0), "Gold"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                px, pz = math.cos(angle) * r * 0.44, math.sin(angle) * r * 0.44
                children.append(kit.box(f"CradleFin{index + 1}", (r * 0.11, r * 0.58, r * 0.20), (px, 0.26 + r * 0.29, pz), "Porcelain", rot=rotation_axis("y", -angle)))
                children.append(kit.box(f"FinTrim{index + 1}", (r * 0.12, 0.05, r * 0.21), (px, 0.26 + r * 0.56, pz), "Gold", rot=rotation_axis("y", -angle)))
            lens_y = 0.30 + r * 0.70
            lens_z = r * 0.10
            children.append(kit.cyl("LensOuterRing", 10, r * 0.58, r * 0.46, 0.12, (0.0, lens_y, lens_z), "Gold", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("LensInnerRing", 10, r * 0.42, r * 0.34, 0.085, (0.0, lens_y, lens_z + r * 0.03), "Porcelain", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("LensFaceRing", 10, r * 0.34, r * 0.30, 0.055, (0.0, lens_y, lens_z + r * 0.07), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.octa("Glow", r * 0.28, (0.0, lens_y, lens_z + r * 0.12), "Glow", scale=(1.0, 1.0, 0.45)))
            for index in range(6):
                angle = index * math.pi / 3.0
                px, py = math.cos(angle) * r * 0.64, lens_y + math.sin(angle) * r * 0.64
                children.append(kit.box(f"LensHood{index + 1}", (r * 0.16, 0.055, r * 0.20), (px, py, lens_z + r * 0.02), "Porcelain", rot=rotation_axis("z", angle)))
                children.append(kit.octa(f"HoodTrim{index + 1}", r * 0.045, (math.cos(angle) * r * 0.74, lens_y + math.sin(angle) * r * 0.74, lens_z + r * 0.02), "Gold"))
            for side, tag in ((-1, "L"), (1, "R")):
                sx = side * r * 0.66
                children.append(kit.box(f"SideArm{tag}", (r * 0.30, 0.06, 0.07), (side * r * 0.52, lens_y - r * 0.20, 0.0), "Gold"))
                children.append(kit.cyl(f"SideLens{tag}", 8, r * 0.20, r * 0.15, 0.08, (sx, lens_y - r * 0.20, lens_z * 0.4), "Porcelain", rot=rotation_axis("x", math.pi / 2)))
                children.append(kit.cyl(f"SideLensRim{tag}", 8, r * 0.22, r * 0.20, 0.055, (sx, lens_y - r * 0.20, lens_z * 0.4 + 0.035), "Gold", rot=rotation_axis("x", math.pi / 2)))
                children.append(kit.octa(f"SideLensGlow{tag}", r * 0.10, (sx, lens_y - r * 0.20, lens_z * 0.4 + 0.09), "Glow", scale=(1.0, 1.0, 0.5)))
                children.append(kit.box(f"BraceLow{tag}", (0.07, r * 0.48, 0.07), (side * r * 0.34, 0.30 + r * 0.26, -0.06 * r), "OwnerSecondary", rot=rotation_axis("z", side * -0.35)))
            for index, (px, ph) in enumerate(((-0.44, 1.12), (-0.20, 1.48), (0.20, 1.40), (0.44, 1.06))):
                children.append(kit.cyl(f"RearRod{index + 1}", 5, r * 0.05, r * 0.04, r * ph, (px * r, 0.30, -r * 0.42), "Gold" if index % 2 == 0 else "Porcelain"))
                children.append(kit.octa(f"RearRodCap{index + 1}", r * 0.06, (px * r, 0.30 + r * ph + 0.02, -r * 0.42), "OwnerAccent"))
            children.append(kit.box("MirrorPanel", (r * 0.72, r * 0.34, 0.06), (0.0, 0.30 + r * 0.34, -r * 0.46), "DarkStone"))
            for index, (lx, lz) in enumerate(((r * 0.74, r * 0.30), (-r * 0.74, r * 0.30), (r * 0.58, -r * 0.48), (-r * 0.58, -r * 0.48))):
                children.append(kit.cyl(f"LanternPost{index + 1}", 4, 0.025, 0.03, r * 0.38, (lx, 0.13, lz), "Porcelain"))
                children.append(kit.octa(f"Lantern{index + 1}", r * 0.065, (lx, 0.13 + r * 0.40, lz), "Glow" if index % 2 == 0 else "OwnerAccent"))
            spin_specs = orbit_octas("LightMote", 4, r * 0.58, r * 0.055, ["Glow", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, lens_y + r * 0.30, spin_specs)
            kit.spin_node(children, lens_y + r * 0.24, orbit_octas("InnerLightMote", 3, r * 0.34, r * 0.04, ["Gold", "Glow"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "sanctum":
            children.append(kit.cyl("StepLow", 10, r * 1.02, r * 0.96, 0.16, (0.0, 0.0, 0.0), "DarkStone"))
            children.append(kit.cyl("StepMid", 10, r * 0.90, r * 0.84, 0.14, (0.0, 0.16, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("StepHigh", 10, r * 0.78, r * 0.72, 0.16, (0.0, 0.30, 0.0), "OwnerPrimary"))
            children.append(kit.box("FrontStairA", (r * 0.46, 0.09, r * 0.26), (0.0, 0.12, r * 0.86), "Porcelain"))
            children.append(kit.box("FrontStairB", (r * 0.58, 0.07, r * 0.20), (0.0, 0.06, r * 1.00), "DarkStone"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                px, pz = math.cos(angle) * r * 0.60, math.sin(angle) * r * 0.60
                children.append(kit.cyl(f"SanctumColumnBase{index + 1}", 6, r * 0.10, r * 0.085, 0.075, (px, 0.46, pz), "Gold"))
                children.append(kit.cyl(f"SanctumColumn{index + 1}", 6, r * 0.075, r * 0.062, r * 1.08, (px, 0.53, pz), "Porcelain"))
                children.append(kit.box(f"SanctumColumnCap{index + 1}", (r * 0.19, 0.075, r * 0.19), (px, 0.46 + r * 1.10, pz), "Gold", rot=rotation_axis("y", -angle)))
                children.append(kit.octa(f"ColumnLamp{index + 1}", r * 0.075, (px, 0.46 + r * 1.22, pz), "Glow", scale=(0.85, 1.3, 0.85)))
            for index in range(4):
                angle = index * math.pi / 2.0
                px, pz = math.cos(angle) * r * 0.86, math.sin(angle) * r * 0.86
                children.append(kit.cyl(f"OuterPost{index + 1}", 5, r * 0.055, r * 0.045, r * 1.12, (px, 0.30, pz), "Porcelain"))
                children.append(kit.cyl(f"OuterPostBase{index + 1}", 6, r * 0.10, r * 0.08, 0.075, (px, 0.30, pz), "Gold"))
                children.append(kit.octa(f"OuterLamp{index + 1}", r * 0.085, (px, 0.30 + r * 1.18, pz), "Glow" if index % 2 == 0 else "OwnerAccent", scale=(0.85, 1.3, 0.85)))
            children.append(kit.cyl("InnerTower", 7, r * 0.38, r * 0.26, r * 1.52, (0.0, 0.46, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("TowerBandA", 8, r * 0.37, r * 0.35, 0.06, (0.0, 0.46 + r * 0.52, 0.0), "Gold"))
            children.append(kit.cyl("TowerBandB", 8, r * 0.31, r * 0.295, 0.055, (0.0, 0.46 + r * 1.08, 0.0), "Gold"))
            children.append(kit.cyl("Balcony", 8, r * 0.44, r * 0.36, 0.085, (0.0, 0.46 + r * 0.80, 0.0), "Gold"))
            children.append(kit.cyl("CrownRing", 9, r * 0.60, r * 0.54, 0.09, (0.0, 0.46 + r * 1.50, 0.0), "Gold"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.4
                children.append(kit.box(f"FlyingArch{index + 1}", (r * 0.56, 0.07, 0.08), (math.cos(angle) * r * 0.52, 0.46 + r * 1.30, math.sin(angle) * r * 0.52), "Porcelain", rot=rotation_axis("y", -angle)))
            children.append(kit.cyl("LanternTower", 8, r * 0.34, r * 0.16, 0.34, (0.0, 0.46 + r * 1.54, 0.0), "Porcelain"))
            children.append(kit.cyl("LanternCageTop", 8, r * 0.20, r * 0.30, 0.08, (0.0, 0.46 + r * 1.88, 0.0), "Gold"))
            children.append(kit.octa("Glow", r * 0.20, (0.0, 0.46 + r * 1.72, 0.0), "Glow", scale=(1.0, 1.3, 1.0)))
            children.append(kit.cyl("Spire", 6, r * 0.075, r * 0.025, r * 0.36, (0.0, 0.46 + r * 1.94, 0.0), "Gold"))
            children.append(kit.octa("SpireFinial", r * 0.065, (0.0, 0.46 + r * 2.32, 0.0), "OwnerAccent", scale=(0.75, 1.5, 0.75)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"Banner{tag}", (r * 0.09, r * 0.52, 0.03), (side * r * 0.42, 0.46 + r * 1.20, r * 0.42), "OwnerAccent"))
                children.append(kit.box(f"BannerTrim{tag}", (r * 0.11, 0.05, 0.035), (side * r * 0.42, 0.46 + r * 1.44, r * 0.42), "Gold"))
            children.append(kit.cyl("HaloRing", 10, r * 0.36, r * 0.36, 0.035, (0.0, 0.46 + r * 1.76, 0.0), "Gold"))
            spin_specs = orbit_octas("Sigil", 4, r * 0.58, r * 0.055, ["Gold", "OwnerAccent", "Glow"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.46 + r * 2.06, spin_specs)
            kit.spin_node(children, 0.46 + r * 2.00, orbit_octas("InnerSigil", 4, r * 0.34, r * 0.042, ["Glow", "Gold"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "procession_gate":
            children.append(kit.box("StepLow", (r * 2.04, 0.14, r * 0.88), (0.0, 0.07, 0.0), "DarkStone"))
            children.append(kit.box("StepMid", (r * 1.86, 0.13, r * 0.74), (0.0, 0.20, 0.0), "OwnerSecondary"))
            children.append(kit.box("StepHigh", (r * 1.66, 0.12, r * 0.62), (0.0, 0.32, 0.0), "OwnerPrimary"))
            children.append(kit.box("FrontRampA", (r * 0.90, 0.09, r * 0.26), (0.0, 0.11, r * 0.58), "Porcelain"))
            children.append(kit.box("FrontRampB", (r * 1.06, 0.07, r * 0.20), (0.0, 0.055, r * 0.74), "DarkStone"))
            pillar_top = 0.46 + r * 1.68
            for side, tag in ((-1, "L"), (1, "R")):
                px = side * r * 0.60
                children.append(kit.box(f"PillarBase{tag}", (r * 0.36, 0.16, r * 0.40), (px, 0.46, 0.0), "OwnerSecondary"))
                children.append(kit.box(f"Pillar{tag}", (r * 0.26, r * 1.68, r * 0.30), (px, 0.46 + r * 0.84, 0.0), "Porcelain"))
                children.append(kit.box(f"PillarBandLow{tag}", (r * 0.285, 0.07, r * 0.325), (px, 0.46 + r * 0.48, 0.0), "Gold"))
                children.append(kit.box(f"PillarBandHigh{tag}", (r * 0.285, 0.07, r * 0.325), (px, 0.46 + r * 1.30, 0.0), "Gold"))
                children.append(kit.box(f"PillarCap{tag}", (r * 0.36, 0.14, r * 0.40), (px, pillar_top, 0.0), "Gold"))
                children.append(kit.box(f"PillarCrest{tag}", (r * 0.16, r * 0.34, r * 0.16), (px, pillar_top + r * 0.26, 0.0), "Porcelain"))
                children.append(kit.octa(f"PillarFinial{tag}", r * 0.085, (px, pillar_top + r * 0.50, 0.0), "Gold", scale=(0.75, 1.5, 0.75)))
                children.append(kit.box(f"MaskPlate{tag}", (r * 0.19, r * 0.24, 0.05), (px, 0.46 + r * 0.92, r * 0.17), "Porcelain"))
                children.append(kit.box(f"MaskSlit{tag}", (r * 0.032, r * 0.14, 0.025), (px, 0.46 + r * 0.92, r * 0.20), "DarkStone"))
                # Outer smaller pillars
                ox = side * r * 0.98
                children.append(kit.box(f"OuterBase{tag}", (r * 0.26, 0.13, r * 0.30), (ox, 0.40, 0.0), "OwnerSecondary"))
                children.append(kit.box(f"OuterPillar{tag}", (r * 0.18, r * 1.04, r * 0.22), (ox, 0.46 + r * 0.52, 0.0), "Porcelain"))
                children.append(kit.box(f"OuterCap{tag}", (r * 0.26, 0.10, r * 0.30), (ox, 0.46 + r * 1.08, 0.0), "Gold"))
                children.append(kit.cyl(f"OuterSpire{tag}", 4, r * 0.10, 0.0, r * 0.34, (ox, 0.46 + r * 1.12, 0.0), "Gold"))
                children.append(kit.octa(f"OuterFinial{tag}", r * 0.06, (ox, 0.46 + r * 1.50, 0.0), "OwnerAccent", scale=(0.7, 1.45, 0.7)))
                children.append(kit.box(f"SideScreen{tag}", (r * 0.34, r * 0.42, 0.06), (side * r * 0.80, 0.46 + r * 0.52, 0.0), "OwnerAccent"))
                children.append(kit.box(f"SideScreenTrim{tag}", (r * 0.38, 0.05, 0.065), (side * r * 0.80, 0.46 + r * 0.72, 0.0), "Gold"))
                children.append(kit.box(f"GateBanner{tag}", (r * 0.14, r * 0.62, 0.035), (side * r * 0.40, pillar_top - r * 0.42, r * 0.20), "OwnerAccent"))
                children.append(kit.box(f"GateBannerTrim{tag}", (r * 0.16, 0.06, 0.04), (side * r * 0.40, pillar_top - r * 0.14, r * 0.20), "Gold"))
                children.append(kit.cyl(f"GateLanternChain{tag}", 4, 0.014, 0.014, r * 0.22, (side * r * 0.74, pillar_top - r * 0.12, r * 0.16), "Gold"))
                children.append(kit.octa(f"GateLantern{tag}", r * 0.08, (side * r * 0.74, pillar_top - r * 0.28, r * 0.16), "Glow", scale=(0.85, 1.35, 0.85)))
            children.append(kit.box("Lintel", (r * 1.62, 0.20, r * 0.34), (0.0, pillar_top - r * 0.04, 0.0), "OwnerPrimary"))
            children.append(kit.box("LintelGold", (r * 1.66, 0.06, r * 0.36), (0.0, pillar_top + r * 0.08, 0.0), "Gold"))
            children.append(kit.box("UpperLintel", (r * 1.20, 0.14, r * 0.28), (0.0, pillar_top + r * 0.18, 0.0), "Porcelain"))
            children.append(kit.octa("LintelCrest", r * 0.11, (0.0, pillar_top + r * 0.34, 0.0), "Gold", scale=(1.3, 0.7, 0.65)))
            for index, mx in enumerate((-r * 0.42, 0.0, r * 0.42)):
                children.append(kit.box(f"Merlon{index + 1}", (r * 0.14, r * 0.16, r * 0.20), (mx, pillar_top + r * 0.30, 0.0), "Porcelain"))
            portal_y = 0.46 + r * 0.88
            children.append(kit.octa("Glow", r * 0.44, (0.0, portal_y, 0.0), "Glow", scale=(0.95, 1.35, 0.22)))
            children.append(kit.cyl("PortalRingOuter", 10, r * 0.60, r * 0.54, 0.08, (0.0, portal_y, r * 0.02), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("PortalRingInner", 10, r * 0.40, r * 0.36, 0.055, (0.0, portal_y, r * 0.06), "Gold", rot=rotation_axis("x", math.pi / 2)))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                children.append(kit.box(f"PortalRay{index + 1}", (r * 0.24, 0.04, 0.05), (math.cos(angle) * r * 0.34, portal_y + math.sin(angle) * r * 0.34, r * 0.03), "Gold", rot=rotation_axis("z", angle)))
            children.append(kit.box("GateThreshold", (r * 0.78, 0.06, r * 0.22), (0.0, 0.42, r * 0.24), "DarkStone"))
            spin_specs = orbit_octas("GateMote", 4, r * 0.56, r * 0.055, ["Glow", "Gold", "OwnerAccent"], 0.4, [0.0, 0.07 * r])
            kit.spin_node(children, pillar_top + r * 0.34, spin_specs)
            kit.spin_node(children, pillar_top + r * 0.26, orbit_octas("InnerGateMote", 3, r * 0.32, r * 0.042, ["Gold", "Glow"], 0.8, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "radiance_spire":
            children.append(kit.cyl("StepLow", 8, r * 1.04, r * 0.96, 0.14, (0.0, 0.0, 0.0), "DarkStone"))
            children.append(kit.cyl("StepMid", 8, r * 0.90, r * 0.82, 0.14, (0.0, 0.14, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("StepHigh", 8, r * 0.76, r * 0.68, 0.16, (0.0, 0.28, 0.0), "OwnerPrimary"))
            for index in range(8):
                angle = index * math.pi / 4.0 + math.pi / 8.0
                px, pz = math.cos(angle) * r * 0.66, math.sin(angle) * r * 0.66
                children.append(kit.cyl(f"ColumnBase{index + 1}", 6, r * 0.085, r * 0.07, 0.07, (px, 0.28, pz), "Gold"))
                children.append(kit.cyl(f"Column{index + 1}", 6, r * 0.06, r * 0.05, r * 1.02, (px, 0.35, pz), "Porcelain"))
                children.append(kit.cyl(f"ColumnCap{index + 1}", 6, r * 0.09, r * 0.08, 0.07, (px, 0.35 + r * 1.02, pz), "Gold"))
                children.append(kit.octa(f"ColumnStar{index + 1}", r * 0.055, (px, 0.47 + r * 1.02, pz), "Glow", scale=(0.8, 1.35, 0.8)))
            children.append(kit.cyl("UpperRing", 10, r * 0.78, r * 0.74, 0.10, (0.0, 0.38 + r * 1.12, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("UpperRingTrim", 10, r * 0.82, r * 0.80, 0.05, (0.0, 0.40 + r * 1.22, 0.0), "Gold"))
            children.append(kit.cyl("CoreBase", 10, r * 0.44, r * 0.34, 0.26, (0.0, 0.42, 0.0), "DarkStone"))
            children.append(kit.cyl("CoreShaft", 8, r * 0.30, r * 0.18, r * 1.78, (0.0, 0.68, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("CoreBandLow", 8, r * 0.31, r * 0.30, 0.06, (0.0, 0.94, 0.0), "Gold"))
            children.append(kit.cyl("CoreBandHigh", 8, r * 0.22, r * 0.21, 0.06, (0.0, 0.68 + r * 1.28, 0.0), "Gold"))
            for index, (px, ph) in enumerate(((-0.34, 0.62), (-0.18, 0.88), (0.0, 1.08), (0.18, 0.86), (0.34, 0.60))):
                children.append(kit.cyl(f"OrganPipe{index + 1}", 6, r * 0.05, r * 0.038, ph * r * 0.86, (px * r, 0.68 + r * 1.38, -r * 0.16), "Gold" if index % 2 == 0 else "Porcelain"))
                children.append(kit.octa(f"PipeCap{index + 1}", r * 0.055, (px * r, 0.68 + r * (1.38 + ph * 0.86) + 0.03, -r * 0.16), "OwnerAccent", scale=(0.85, 1.25, 0.85)))
            children.append(kit.box("CannonMount", (r * 0.34, r * 0.24, r * 0.40), (0.0, 0.60, r * 0.30), "Porcelain"))
            children.append(kit.cyl("CannonBarrel", 7, r * 0.13, r * 0.08, r * 0.76, (0.0, 0.64, r * 0.46), "Gold", rot=rotation_axis("x", 0.92)))
            children.append(kit.octa("Muzzle", r * 0.105, (0.0, r * 0.94, r * 1.06), "Glow", scale=(0.9, 0.9, 1.45)))
            children.append(kit.cyl("CrownDome", 8, r * 0.24, r * 0.10, 0.24, (0.0, 0.68 + r * 1.78, 0.0), "Porcelain"))
            children.append(kit.cyl("CrownSpire", 5, r * 0.10, 0.0, r * 0.62, (0.0, 0.92 + r * 1.78, 0.0), "Gold"))
            children.append(kit.octa("CrownStar", r * 0.085, (0.0, 1.54 + r * 1.78, 0.0), "OwnerAccent", scale=(0.75, 1.5, 0.75)))
            children.append(kit.cyl("HaloRing", 12, r * 0.56, r * 0.56, 0.04, (0.0, 0.68 + r * 1.64, 0.0), "Gold"))
            children.append(kit.cyl("HaloRingTilted", 12, r * 0.46, r * 0.46, 0.035, (0.0, 0.68 + r * 1.64, 0.0), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.octa("Glow", r * 0.16, (0.0, 0.68 + r * 1.64, 0.0), "Glow", scale=(0.9, 1.4, 0.9)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.cyl(f"BannerPole{tag}", 5, 0.02, 0.028, r * 1.44, (side * r * 0.86, 0.26, r * 0.58), "Gold"))
                children.append(kit.box(f"Banner{tag}", (r * 0.26, r * 0.28, 0.03), (side * r * 0.86 + r * 0.13, 0.26 + r * 1.18, r * 0.58), "OwnerAccent"))
                children.append(kit.box(f"BannerTrim{tag}", (r * 0.28, 0.045, r * 0.035), (side * r * 0.86 + r * 0.13, 0.26 + r * 1.32, r * 0.58), "Gold"))
            spin_specs = orbit_octas("SpireMote", 5, r * 0.72, r * 0.055, ["Glow", "Gold", "OwnerAccent"], 0.3, [0.0, 0.07 * r])
            kit.spin_node(children, 0.66 + r * 1.60, spin_specs)
            kit.spin_node(children, 0.64 + r * 1.54, orbit_octas("InnerSpireMote", 3, r * 0.38, r * 0.042, ["Gold", "Glow"], 0.8, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "nexus_beacon":
            children.append(kit.cyl("StepLow", 10, r * 1.02, r * 0.96, 0.14, (0.0, 0.0, 0.0), "DarkStone"))
            children.append(kit.cyl("StepMid", 10, r * 0.88, r * 0.82, 0.13, (0.0, 0.14, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("StepHigh", 10, r * 0.74, r * 0.68, 0.14, (0.0, 0.27, 0.0), "OwnerPrimary"))
            children.append(kit.box("FrontStairA", (r * 0.44, 0.08, r * 0.24), (0.0, 0.11, r * 0.86), "Porcelain"))
            children.append(kit.box("FrontStairB", (r * 0.56, 0.06, r * 0.18), (0.0, 0.05, r * 1.02), "DarkStone"))
            for index in range(4):
                angle = index * math.pi / 2.0 + math.pi / 4.0
                px, pz = math.cos(angle) * r * 0.56, math.sin(angle) * r * 0.56
                children.append(kit.cyl(f"BeaconPylonBase{index + 1}", 6, r * 0.10, r * 0.08, 0.07, (px, 0.41, pz), "Gold"))
                children.append(kit.box(f"BeaconPylon{index + 1}", (r * 0.13, r * 1.24, r * 0.13), (px, 0.48 + r * 0.62, pz), "Porcelain"))
                children.append(kit.octa(f"PylonCrystal{index + 1}", r * 0.10, (px, 0.56 + r * 1.34, pz), "Gold" if index % 2 == 0 else "Glow", scale=(0.75, 1.5, 0.75)))
            children.append(kit.cyl("CorePillar", 8, r * 0.38, r * 0.22, r * 1.54, (0.0, 0.40, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("CoreBandLow", 8, r * 0.40, r * 0.38, 0.06, (0.0, 0.40 + r * 0.36, 0.0), "Gold"))
            children.append(kit.cyl("CoreBandHigh", 8, r * 0.30, r * 0.28, 0.055, (0.0, 0.40 + r * 1.14, 0.0), "Gold"))
            children.append(kit.octa("BeaconCrystal", r * 0.26, (0.0, 0.40 + r * 1.92, 0.0), "Glow", scale=(0.8, 1.5, 0.8)))
            children.append(kit.octa("CrystalCrown", r * 0.13, (0.0, 0.40 + r * 2.34, 0.0), "OwnerAccent", scale=(0.7, 1.4, 0.7)))
            children.append(kit.cyl("HaloLower", 12, r * 0.66, r * 0.66, 0.035, (0.0, 0.40 + r * 1.48, 0.0), "Gold"))
            children.append(kit.cyl("HaloTilted", 12, r * 0.50, r * 0.50, 0.03, (0.0, 0.40 + r * 1.82, 0.0), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.cyl(f"BannerPole{tag}", 5, 0.02, 0.028, r * 1.44, (side * r * 0.84, 0.26, r * 0.58), "Gold"))
                children.append(kit.box(f"Banner{tag}", (r * 0.24, r * 0.26, 0.03), (side * r * 0.84 + r * 0.12, 0.26 + r * 1.16, r * 0.58), "OwnerAccent"))
            spin_specs = orbit_octas("BeaconMote", 5, r * 0.70, r * 0.055, ["Glow", "Gold", "OwnerAccent"], 0.35, [0.0, 0.07 * r])
            kit.spin_node(children, 0.52 + r * 1.74, spin_specs)
            kit.spin_node(children, 0.48 + r * 1.66, orbit_octas("InnerBeaconMote", 3, r * 0.36, r * 0.04, ["Gold", "Glow"], 0.8, [0.0, 0.05 * r]), name="SpinInner")
    else:
        if local == "drafting_hall":
            children.append(kit.box("Base", (r * 2.04, 0.16, r * 2.04), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Plinth", (r * 1.86, 0.12, r * 1.86), (0.0, 0.22, 0.0), "Ink"))
            children.append(kit.box("Hall", (r * 1.44, 0.48, r * 1.36), (0.0, 0.52, 0.0), "OwnerSecondary"))
            children.append(kit.box("HallBand", (r * 1.48, 0.07, r * 1.40), (0.0, 0.70, 0.0), "Parchment"))
            children.append(kit.box("FrontStairA", (r * 0.72, 0.09, r * 0.26), (0.0, 0.14, r * 0.98), "Parchment"))
            children.append(kit.box("FrontStairB", (r * 0.90, 0.07, r * 0.20), (0.0, 0.07, r * 1.14), "Stone"))
            for index, (px, pz) in enumerate(((-r * 0.82, -r * 0.74), (r * 0.82, -r * 0.74), (r * 0.82, r * 0.74), (-r * 0.82, r * 0.74))):
                children.append(kit.box(f"FramePost{index + 1}", (r * 0.075, r * 1.56, r * 0.075), (px, 0.26 + r * 0.78, pz), "Ink"))
                children.append(kit.box(f"FrameGlow{index + 1}", (r * 0.03, r * 1.20, r * 0.03), (px, 0.36 + r * 0.60, pz + (r * 0.045 if pz > 0 else -r * 0.045)), "Cyan"))
                children.append(kit.octa(f"FrameFinial{index + 1}", r * 0.065, (px, 0.26 + r * 1.62, pz), "Cyan", scale=(0.8, 1.3, 0.8)))
            children.append(kit.box("FrameTopX", (r * 1.72, 0.075, 0.075), (0.0, 0.26 + r * 1.56, -r * 0.74), "Cyan"))
            children.append(kit.box("FrameTopZ", (0.075, 0.075, r * 1.56), (-r * 0.82, 0.26 + r * 1.56, 0.0), "Ink"))
            children.append(kit.box("FrameTopZ2", (0.075, 0.075, r * 1.56), (r * 0.82, 0.26 + r * 1.56, 0.0), "Ink"))
            # Drafting desk slab, blueprint, ink glyphs and tools
            children.append(kit.box("DeskFrame", (r * 1.74, 0.12, r * 1.58), (0.0, 0.86, 0.0), "Ink", rot=rotation_axis("x", -0.12)))
            children.append(kit.box("DeskSlab", (r * 1.84, 0.10, r * 1.68), (0.0, 0.94, 0.0), "Parchment", rot=rotation_axis("x", -0.12)))
            children.append(kit.box("Blueprint", (r * 1.06, 0.035, r * 0.80), (0.0, 1.00, r * 0.10), "OwnerPrimary", rot=rotation_axis("x", -0.12)))
            children.append(kit.box("BlueprintGlyphA", (r * 0.42, 0.045, r * 0.12), (0.0, 1.035, r * 0.22), "Cyan", rot=rotation_axis("x", -0.12)))
            children.append(kit.box("BlueprintGlyphB", (r * 0.20, 0.045, r * 0.20), (r * 0.20, 1.055, r * 0.02), "Cyan", rot=rotation_axis("x", -0.12)))
            children.append(kit.box("BlueprintGlyphC", (r * 0.16, 0.045, r * 0.24), (-r * 0.26, 1.03, r * 0.0), "Crimson", rot=rotation_axis("x", -0.12)))
            children.append(kit.cyl("RolledPlanA", 5, r * 0.06, r * 0.06, r * 1.10, (-r * 0.24, 1.00, -r * 0.62), "Parchment", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.box("RolledPlanBandA", (0.05, r * 0.14, r * 0.14), (-r * 0.20, 1.00, -r * 0.62), "Ink"))
            children.append(kit.cyl("RolledPlanB", 5, r * 0.05, r * 0.05, r * 0.82, (r * 0.20, 0.98, r * 0.66), "OwnerAccent", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.cyl("InkPool", 7, r * 0.20, r * 0.16, 0.09, (r * 0.62, 0.46, r * 0.50), "Ink"))
            children.append(kit.cyl("InkPoolRim", 7, r * 0.23, r * 0.21, 0.045, (r * 0.62, 0.54, r * 0.50), "Cyan"))
            for index, (qx, qz) in enumerate(((r * 0.66, -r * 0.46), (-r * 0.66, -r * 0.42))):
                children.append(kit.cyl(f"QuillStand{index + 1}", 5, 0.03, 0.022, r * 1.10, (qx, 0.26, qz), "Ink", rot=rotation_axis("x", -0.16)))
                children.append(kit.octa(f"QuillTip{index + 1}", r * 0.11, (qx, 0.30 + r * 1.12, qz - r * 0.08), "Cyan" if index == 0 else "OwnerAccent", scale=(0.55, 1.5, 0.7), rot=rotation_axis("x", -0.3)))
            children.append(kit.cyl("CompassPivot", 5, 0.025, 0.025, r * 0.30, (-r * 0.58, 0.90, r * 0.42), "Ink"))
            children.append(kit.box("CompassArmA", (r * 0.44, 0.04, 0.04), (-r * 0.48, 1.16, r * 0.42), "Parchment", rot=rotation_axis("z", 0.35)))
            children.append(kit.box("CompassArmB", (r * 0.40, 0.04, 0.04), (-r * 0.46, 1.14, r * 0.46), "Ink", rot=rotation_axis("z", -0.3)))
            children.append(kit.octa("Glow", r * 0.12, (0.0, 1.00 + r * 0.34, 0.0), "Cyan", scale=(1.1, 0.75, 1.1)))
            # Side book carts and shelf
            for side, tag in ((-1, "L"), (1, "R")):
                for layer in range(3):
                    children.append(kit.box(f"BookStack{tag}{layer + 1}", (r * 0.34, r * 0.13, r * 0.44), (side * r * 0.92, 0.28 + r * 0.15 + layer * r * 0.14, r * 0.18), "Parchment" if layer % 2 == 0 else "OwnerAccent", rot=rotation_axis("y", side * 0.12 * (layer + 1))))
            children.append(kit.box("ShelfFrame", (r * 0.12, r * 0.66, r * 0.78), (-r * 1.0, 0.30 + r * 0.34, -r * 0.34), "Ink"))
            spin_specs = orbit_boxes("FloatingNote", 5, r * 0.70, (r * 0.20, 0.03, r * 0.26), ["Parchment", "Parchment", "OwnerAccent"], 0.3, [0.0, 0.07 * r])
            kit.spin_node(children, 0.34 + r * 1.36, spin_specs)
            kit.spin_node(children, 0.34 + r * 1.30, orbit_octas("InnerGlyph", 4, r * 0.38, r * 0.042, ["Cyan", "Parchment"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "folio_cache":
            children.append(kit.box("Base", (r * 1.92, 0.16, r * 1.92), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Plinth", (r * 1.76, 0.12, r * 1.76), (0.0, 0.22, 0.0), "OwnerSecondary"))
            children.append(kit.box("PlinthTrim", (r * 1.82, 0.045, r * 1.82), (0.0, 0.29, 0.0), "Ink"))
            stack_specs = [
                (0.0, -0.06, 0.66, 1.44, "Parchment", 0.0),
                (-0.42, 0.26, 0.50, 1.04, "OwnerSecondary", 0.16),
                (0.42, 0.16, 0.48, 0.90, "Parchment", -0.14),
                (0.04, -0.42, 0.54, 1.12, "Parchment", 0.10),
                (0.40, -0.34, 0.42, 0.68, "OwnerAccent", -0.20),
            ]
            for stack_index, (sx, sz, sw, sh, mat, ry) in enumerate(stack_specs):
                layers = 4 if stack_index < 4 else 3
                base_y = 0.28
                layer_h = r * sh / layers
                for layer in range(layers):
                    layer_mat = mat if layer % 2 == 0 else ("Ink" if layer == 1 else "OwnerSecondary")
                    children.append(kit.box(
                        f"FolioStack{stack_index + 1}_{layer + 1}",
                        (r * sw * (1.0 - layer * 0.05), layer_h * 0.84, r * sw * 0.92),
                        (sx * r, base_y + layer_h * (layer + 0.5), sz * r),
                        layer_mat if layer != 1 else ("Parchment" if stack_index % 2 == 0 else "Ink"),
                        rot=rotation_axis("y", ry + layer * 0.06),
                    ))
                children.append(kit.box(
                    f"StackBand{stack_index + 1}",
                    (r * sw * 1.05, 0.055, r * sw * 0.98),
                    (sx * r, base_y + r * sh * 0.66, sz * r),
                    "Ink" if stack_index % 2 == 0 else "Cyan",
                    rot=rotation_axis("y", ry),
                ))
                children.append(kit.box(
                    f"StackTop{stack_index + 1}",
                    (r * sw * 0.86, 0.035, r * sw * 0.76),
                    (sx * r, base_y + r * sh + 0.02, sz * r),
                    "Parchment",
                    rot=rotation_axis("x", 0.10),
                ))
            # Leaning giant folio and open tome lectern
            children.append(kit.box("LeaningFolio", (r * 0.56, r * 1.18, r * 0.12), (r * 0.62, 0.34 + r * 0.56, -r * 0.02), "Ink", rot=rotation_axis("z", -0.26)))
            children.append(kit.box("LeaningFolioPages", (r * 0.50, r * 1.08, r * 0.13), (r * 0.62, 0.34 + r * 0.56, -r * 0.02), "Parchment", rot=rotation_axis("z", -0.26)))
            children.append(kit.box("LeaningFolioGlyph", (r * 0.10, r * 0.42, r * 0.14), (r * 0.62, 0.34 + r * 0.56, -r * 0.02), "Cyan", rot=rotation_axis("z", -0.26)))
            children.append(kit.box("LecternBase", (r * 0.40, 0.26, r * 0.34), (-r * 0.18, 0.42, r * 0.50), "Ink"))
            children.append(kit.box("OpenTomeL", (r * 0.23, 0.055, r * 0.30), (-r * 0.28, 0.58, r * 0.50), "Parchment", rot=rotation_axis("z", 0.14)))
            children.append(kit.box("OpenTomeR", (r * 0.23, 0.055, r * 0.30), (-r * 0.06, 0.58, r * 0.50), "Parchment", rot=rotation_axis("z", -0.14)))
            children.append(kit.box("OpenTomeSpine", (r * 0.045, 0.07, r * 0.32), (-r * 0.17, 0.56, r * 0.50), "Ink"))
            children.append(kit.box("OpenTomeGlyph", (r * 0.10, 0.065, r * 0.10), (-r * 0.06, 0.59, r * 0.50), "Cyan"))
            # Scroll rack, ink pots, bookmark ribbons
            children.append(kit.box("ScrollRack", (r * 0.48, 0.08, r * 0.18), (-r * 0.46, 0.36, -r * 0.46), "Ink"))
            for index, (sx, sh, mat) in enumerate(((-0.54, 0.74, "Parchment"), (-0.38, 0.90, "OwnerAccent"), (-0.22, 0.64, "Parchment"))):
                children.append(kit.cyl(f"Scroll{index + 1}", 6, r * 0.065, r * 0.065, r * sh, (sx * r, 0.34, -r * 0.46), mat))
                children.append(kit.box(f"ScrollSeal{index + 1}", (r * 0.08, r * 0.10, 0.03), (sx * r, 0.34 + r * sh * 0.74, -r * 0.45), "Crimson" if index != 1 else "Ink"))
            for index, (px, pz) in enumerate(((r * 0.44, r * 0.54), (r * 0.58, r * 0.40))):
                children.append(kit.cyl(f"InkPot{index + 1}", 6, r * 0.13, r * 0.10, r * 0.20, (px, 0.28, pz), "Ink"))
                children.append(kit.cyl(f"InkPotRim{index + 1}", 6, r * 0.135, r * 0.125, 0.04, (px, 0.28 + r * 0.20, pz), "Cyan"))
            for index, (bx, bz) in enumerate(((-r * 0.44, r * 0.32), (r * 0.18, -r * 0.56), (r * 0.52, r * 0.16))):
                children.append(kit.box(f"Bookmark{index + 1}", (r * 0.055, r * 0.34, 0.04), (bx, 0.42, bz), "Crimson" if index % 2 == 0 else "OwnerAccent"))
            for index, (px, pz) in enumerate(((-r * 0.86, -r * 0.78), (r * 0.86, -r * 0.78), (r * 0.86, r * 0.78), (-r * 0.86, r * 0.78))):
                children.append(kit.box(f"FramePost{index + 1}", (r * 0.065, r * 1.66, r * 0.065), (px, 0.26 + r * 0.83, pz), "Ink"))
                children.append(kit.box(f"FrameGlow{index + 1}", (r * 0.028, r * 1.20, r * 0.028), (px, 0.40 + r * 0.60, pz + (r * 0.04 if pz > 0 else -r * 0.04)), "Cyan"))
            children.append(kit.box("FrameTopX", (r * 1.80, 0.065, 0.065), (0.0, 0.26 + r * 1.66, -r * 0.78), "Cyan"))
            children.append(kit.box("FrameTopZ", (0.065, 0.065, r * 1.64), (-r * 0.86, 0.26 + r * 1.66, 0.0), "Ink"))
            children.append(kit.octa("Glow", r * 0.11, (-r * 0.17, 0.58 + r * 0.28, r * 0.50), "Cyan", scale=(1.0, 1.2, 0.8)))
            spin_specs = orbit_boxes("LoosePage", 5, r * 0.68, (r * 0.21, 0.03, r * 0.27), ["Parchment", "Parchment", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.28 + r * 1.24, spin_specs)
            kit.spin_node(children, 0.28 + r * 1.18, orbit_octas("InnerLooseGlyph", 4, r * 0.38, r * 0.042, ["Cyan", "Crimson"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "margin_siphon":
            children.append(kit.cyl("Base", 8, r * 0.96, r * 0.80, 0.22, (0.0, 0.0, 0.0), "Stone"))
            children.append(kit.cyl("BaseBand", 8, r * 0.93, r * 0.91, 0.06, (0.0, 0.18, 0.0), "Ink"))
            children.append(kit.cyl("Funnel", 8, r * 0.68, r * 0.30, r * 0.82, (0.0, 0.22, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("FunnelBand", 8, r * 0.69, r * 0.67, 0.06, (0.0, 0.22, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("FunnelRim", 8, r * 0.38, r * 0.36, 0.06, (0.0, 0.22 + r * 0.44, 0.0), "Cyan"))
            children.append(kit.cyl("InkPool", 8, r * 0.44, r * 0.42, 0.055, (0.0, 0.22 + r * 0.82, 0.0), "Ink"))
            vial_y = 0.28 + r * 0.96
            children.append(kit.octa("Glow", r * 0.19, (0.0, vial_y, 0.0), "Cyan", scale=(0.85, 1.45, 0.85)))
            for index in range(3):
                angle = index * 2.0 * math.pi / 3.0
                px, pz = math.cos(angle) * r * 0.18, math.sin(angle) * r * 0.18
                children.append(kit.box(f"VialRod{index + 1}", (r * 0.035, r * 0.52, r * 0.035), (px, vial_y - r * 0.26, pz), "Pale"))
            children.append(kit.cyl("VialCap", 6, r * 0.17, r * 0.14, 0.06, (0.0, vial_y + r * 0.28, 0.0), "Ink"))
            children.append(kit.cyl("VialBase", 6, r * 0.14, r * 0.18, 0.06, (0.0, vial_y - r * 0.32, 0.0), "Ink"))
            # Siphon pipes and spout
            pipe_x, pipe_z = r * 0.58, r * 0.18
            children.append(kit.cyl("SiphonPipe", 5, r * 0.06, r * 0.045, r * 1.18, (pipe_x, 0.20, pipe_z), "Ink"))
            children.append(kit.cyl("SiphonElbow", 6, r * 0.10, r * 0.085, 0.09, (pipe_x, 0.20 + r * 1.18, pipe_z), "Cyan"))
            children.append(kit.cyl("SiphonArm", 5, r * 0.045, r * 0.032, r * 0.70, (pipe_x, 0.20 + r * 1.24, pipe_z), "Ink", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.cyl("SiphonNozzle", 5, r * 0.045, r * 0.03, 0.14 * r, (pipe_x - r * 0.68, 0.20 + r * 1.10, pipe_z), "Cyan"))
            children.append(kit.octa("SiphonDrop", r * 0.055, (pipe_x - r * 0.68, 0.20 + r * 1.02, pipe_z), "Cyan", scale=(0.75, 1.4, 0.75)))
            children.append(kit.cyl("SiphonValve", 6, r * 0.075, r * 0.075, 0.045, (pipe_x, 0.20 + r * 0.62, pipe_z + r * 0.02), "Pale", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.box("ValveHandle", (r * 0.28, 0.04, 0.04), (pipe_x, 0.20 + r * 0.62, pipe_z + r * 0.06), "OwnerAccent"))
            children.append(kit.cyl("SiphonPipeB", 5, r * 0.045, r * 0.035, r * 0.86, (-r * 0.54, 0.20, -r * 0.16), "Ink"))
            children.append(kit.cyl("SiphonElbowB", 6, r * 0.08, r * 0.065, 0.075, (-r * 0.54, 0.20 + r * 0.86, -r * 0.16), "OwnerAccent"))
            # Side ink vats and frame posts
            for index, (vx, vz) in enumerate(((-r * 0.62, r * 0.46), (r * 0.42, r * 0.56))):
                children.append(kit.cyl(f"InkVat{index + 1}", 7, r * 0.19, r * 0.15, r * 0.30, (vx, 0.20, vz), "Ink"))
                children.append(kit.cyl(f"InkVatRim{index + 1}", 7, r * 0.20, r * 0.19, 0.045, (vx, 0.20 + r * 0.30, vz), "Cyan" if index == 0 else "OwnerAccent"))
            for index, (fx, fz) in enumerate(((-r * 0.82, -r * 0.74), (r * 0.82, -r * 0.74), (r * 0.82, r * 0.74), (-r * 0.82, r * 0.74))):
                children.append(kit.box(f"FramePost{index + 1}", (r * 0.065, r * 1.66, r * 0.065), (fx, 0.24 + r * 0.83, fz), "Ink"))
                children.append(kit.box(f"FrameGlow{index + 1}", (r * 0.028, r * 1.16, r * 0.028), (fx, 0.38 + r * 0.58, fz + (r * 0.04 if fz > 0 else -r * 0.04)), "Cyan"))
                children.append(kit.octa(f"FrameTip{index + 1}", r * 0.055, (fx, 0.24 + r * 1.70, fz), "Cyan", scale=(0.8, 1.3, 0.8)))
            children.append(kit.box("FrameTopX", (r * 1.72, 0.065, 0.065), (0.0, 0.24 + r * 1.66, -r * 0.74), "Cyan"))
            children.append(kit.box("FrameTopZ", (0.065, 0.065, r * 1.55), (-r * 0.82, 0.24 + r * 1.66, 0.0), "Ink"))
            # Pinned notes
            for index, (nx, nz, ry) in enumerate(((r * 0.26, -r * 0.56, 0.2), (-r * 0.34, -r * 0.50, -0.15), (r * 0.60, -r * 0.28, 0.4))):
                children.append(kit.box(f"PinnedNote{index + 1}", (r * 0.20, 0.03, r * 0.26), (nx, 0.44 + r * 0.34, nz), "Parchment", rot=rotation_axis("y", ry)))
                children.append(kit.box(f"PinnedNoteGlyph{index + 1}", (r * 0.10, 0.035, r * 0.05), (nx, 0.44 + r * 0.36, nz), "Cyan", rot=rotation_axis("y", ry)))
            spin_specs = orbit_octas("MarginMote", 4, r * 0.60, r * 0.05, ["Cyan", "OwnerAccent"], 0.0, [0.0, 0.07 * r])
            kit.spin_node(children, 0.30 + r * 1.44, spin_specs)
            kit.spin_node(children, 0.32 + r * 1.02, orbit_octas("InnerMarginMote", 3, r * 0.34, r * 0.04, ["Pale", "Cyan"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "observatory":
            children.append(kit.cyl("StepLow", 8, r * 1.06, r * 0.98, 0.14, (0.0, 0.0, 0.0), "Stone"))
            children.append(kit.cyl("StepMid", 8, r * 0.92, r * 0.86, 0.14, (0.0, 0.14, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("StepHigh", 8, r * 0.78, r * 0.74, 0.12, (0.0, 0.28, 0.0), "OwnerPrimary"))
            children.append(kit.box("FrontStairA", (r * 0.48, 0.09, r * 0.26), (0.0, 0.11, r * 0.86), "Parchment"))
            children.append(kit.box("FrontStairB", (r * 0.62, 0.07, r * 0.20), (0.0, 0.055, r * 1.02), "Stone"))
            children.append(kit.cyl("Tower", 8, r * 0.56, r * 0.44, r * 1.68, (0.0, 0.40, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("TowerBaseBand", 8, r * 0.59, r * 0.57, 0.075, (0.0, 0.40, 0.0), "Ink"))
            children.append(kit.cyl("TowerMidBand", 8, r * 0.525, r * 0.505, 0.065, (0.0, 0.40 + r * 0.86, 0.0), "Cyan"))
            children.append(kit.cyl("TowerUpperBand", 8, r * 0.47, r * 0.45, 0.06, (0.0, 0.40 + r * 1.42, 0.0), "Ink"))
            for index, angle in enumerate((0.55, math.pi - 0.55)):
                px, pz = math.cos(angle) * r * 0.49, math.sin(angle) * r * 0.49
                children.append(kit.box(f"TowerRib{index + 1}", (r * 0.10, r * 1.42, r * 0.13), (px, 0.40 + r * 0.71, pz), "Stone" if index % 2 == 0 else "Parchment", rot=rotation_axis("y", -angle)))
                children.append(kit.box(f"TowerRibCap{index + 1}", (r * 0.14, 0.08, r * 0.16), (px, 0.40 + r * 1.44, pz), "Cyan", rot=rotation_axis("y", -angle)))
            # Door and slim windows
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"DoorJamb{tag}", (r * 0.10, r * 0.44, 0.10), (side * r * 0.16, 0.40 + r * 0.22, r * 0.475), "Ink"))
            children.append(kit.box("DoorLintel", (r * 0.42, 0.10, 0.11), (0.0, 0.40 + r * 0.44, r * 0.475), "Ink"))
            children.append(kit.box("DoorGlyph", (r * 0.16, r * 0.24, 0.04), (0.0, 0.40 + r * 0.16, r * 0.505), "Cyan"))
            for index, (wx, wz, wy) in enumerate(((r * 0.30, r * 0.36, 0.86), (-r * 0.30, r * 0.36, 0.86))):
                children.append(kit.box(f"TowerWindow{index + 1}", (r * 0.09, r * 0.20, 0.04), (wx, 0.40 + r * wy, wz), "Cyan"))
            # Balcony, railing and corbels
            balcony_y = 0.40 + r * 1.74
            children.append(kit.cyl("Balcony", 8, r * 0.76, r * 0.70, 0.10, (0.0, balcony_y, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("BalconyRailRing", 8, r * 0.74, r * 0.74, 0.035, (0.0, balcony_y + r * 0.22, 0.0), "Ink"))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.3
                px, pz = math.cos(angle) * r * 0.72, math.sin(angle) * r * 0.72
                children.append(kit.box(f"RailPost{index + 1}", (0.045 * r, r * 0.22, 0.045 * r), (px, balcony_y + 0.10, pz), "Ink", rot=rotation_axis("y", -angle)))
                children.append(kit.octa(f"RailTip{index + 1}", r * 0.035, (px, balcony_y + r * 0.26, pz), "Cyan"))
            for index, angle in enumerate((0.6, math.pi - 0.6)):
                children.append(kit.box(f"Corbel{index + 1}", (r * 0.10, r * 0.26, r * 0.16), (math.cos(angle) * r * 0.56, balcony_y - r * 0.12, math.sin(angle) * r * 0.56), "Stone", rot=rotation_axis("y", -angle)))
            # Dome and observation slit
            dome_base = balcony_y + 0.10
            children.append(kit.cyl("DomeDrum", 8, r * 0.58, r * 0.56, 0.16, (0.0, dome_base, 0.0), "Parchment"))
            children.append(kit.cyl("DomeLower", 8, r * 0.56, r * 0.42, 0.22, (0.0, dome_base + 0.16, 0.0), "OwnerSecondary"))
            children.append(kit.cyl("DomeUpper", 8, r * 0.42, r * 0.20, 0.18, (0.0, dome_base + 0.38, 0.0), "Parchment"))
            children.append(kit.cyl("DomeCap", 6, r * 0.20, r * 0.05, 0.14, (0.0, dome_base + 0.56, 0.0), "Ink"))
            children.append(kit.box("SlitShadow", (r * 0.16, r * 0.34, 0.05), (0.0, dome_base + 0.30, r * 0.46), "Ink", rot=rotation_axis("x", -0.35)))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"SlitRail{tag}", (r * 0.045, r * 0.40, 0.06), (side * r * 0.12, dome_base + 0.32, r * 0.46), "Cyan", rot=rotation_axis("x", -0.35)))
            children.append(kit.cyl("Spire", 5, r * 0.035, r * 0.015, r * 0.34, (0.0, dome_base + 0.68, 0.0), "Cyan"))
            children.append(kit.octa("SpireStar", r * 0.07, (0.0, dome_base + 1.04, 0.0), "Cyan", scale=(0.8, 1.4, 0.8)))
            # Armillary rings
            children.append(kit.cyl("ArmillaryHoriz", 8, r * 0.64, r * 0.64, 0.035, (0.0, dome_base + 0.16, 0.0), "Cyan"))
            children.append(kit.cyl("ArmillaryVert", 8, r * 0.58, r * 0.58, 0.035, (0.0, dome_base + 0.24, 0.0), "OwnerAccent", rot=rotation_axis("x", math.pi / 2)))
            # Main telescope on the balcony
            scope_pos = (r * 0.06, balcony_y + r * 0.22, 0.02)
            scope_angle = 0.85
            scope_children = [
                kit.cyl("ScopeBreech", 8, r * 0.17, r * 0.14, r * 0.24, (0.0, -r * 0.58, 0.0), "OwnerSecondary"),
                kit.cyl("ScopeBarrel", 8, r * 0.14, r * 0.105, r * 1.02, (0.0, -r * 0.36, 0.0), "Ink"),
                kit.cyl("ScopeBandA", 8, r * 0.145, r * 0.135, r * 0.085, (0.0, -r * 0.10, 0.0), "Cyan"),
                kit.cyl("ScopeBandB", 8, r * 0.13, r * 0.12, r * 0.075, (0.0, r * 0.22, 0.0), "Pale"),
                kit.cyl("ScopeHood", 8, r * 0.16, r * 0.14, r * 0.16, (0.0, r * 0.55, 0.0), "Ink"),
                kit.cyl("ScopeLensRing", 8, r * 0.15, r * 0.135, r * 0.055, (0.0, r * 0.68, 0.0), "Cyan"),
                kit.octa("ScopeFocus", r * 0.07, (r * 0.16, -r * 0.44, 0.0), "Pale"),
                kit.octa("Glow", r * 0.115, (0.0, r * 0.76, 0.0), "Cyan", scale=(1.0, 1.15, 1.0)),
            ]
            children.append(kit.group("Telescope", scope_children, pos=scope_pos, rot=rotation_axis("x", scope_angle)))
            # Yoke mount and counterweight
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"YokeArm{tag}", (r * 0.075, r * 0.42, r * 0.14), (scope_pos[0] + side * r * 0.22, balcony_y + 0.06, 0.0), "Ink"))
                children.append(kit.octa(f"YokePivot{tag}", r * 0.075, (scope_pos[0] + side * r * 0.22, scope_pos[1], 0.02), "Cyan"))
            children.append(kit.cyl("YokeAxle", 6, r * 0.06, r * 0.06, r * 0.50, (scope_pos[0] - r * 0.22, scope_pos[1], 0.02), "OwnerAccent", rot=rotation_axis("z", math.pi / 2)))
            children.append(kit.box("Counterweight", (r * 0.20, 0.16, r * 0.18), (scope_pos[0], balcony_y - 0.02, -r * 0.48), "Ink"))
            # Secondary scope
            children.append(kit.cyl("AuxScope", 6, r * 0.075, r * 0.055, r * 0.72, (-r * 0.34, balcony_y + r * 0.16, r * 0.06), "Ink", rot=rotation_axis("x", 0.78)))
            # Lamps and chart easel around tower
            for index, (lx, lz) in enumerate(((r * 0.74, r * 0.54), (-r * 0.74, r * 0.54))):
                children.append(kit.cyl(f"LampPost{index + 1}", 4, 0.03, 0.04, r * 0.52, (lx, 0.24, lz), "Ink"))
                children.append(kit.octa(f"Lamp{index + 1}", r * 0.075, (lx, 0.24 + r * 0.58, lz), "Cyan" if index % 2 == 0 else "OwnerAccent", scale=(0.85, 1.3, 0.85)))
            for index, (cx, cz, ry) in enumerate(((r * 0.84, r * 0.10, 0.4),)):
                children.append(kit.cyl(f"ChartStand{index + 1}", 4, 0.025, 0.03, r * 0.60, (cx, 0.24, cz), "Ink"))
                children.append(kit.box(f"ChartSheet{index + 1}", (r * 0.30, r * 0.38, 0.03), (cx, 0.24 + r * 0.62, cz), "Parchment", rot=rotation_axis("y", ry)))
                children.append(kit.box(f"ChartGlyph{index + 1}", (r * 0.16, r * 0.10, 0.035), (cx, 0.24 + r * 0.68, cz), "Cyan", rot=rotation_axis("y", ry)))
            spin_specs = orbit_boxes("StarChart", 3, r * 0.88, (r * 0.22, 0.03, r * 0.28), ["Parchment", "Parchment", "OwnerAccent"], 0.2, [0.0, 0.08 * r])
            spin_specs += orbit_octas("StarMote", 1, r * 0.88, r * 0.055, ["Cyan"], 0.2 + math.pi * 0.75, [0.04 * r])
            kit.spin_node(children, dome_base + 0.44, spin_specs)
            kit.spin_node(children, dome_base + 0.30, orbit_octas("InnerStar", 3, r * 0.46, r * 0.045, ["Cyan", "Pale"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "cathedral":
            children.append(kit.box("Base", (r * 2.0, 0.14, r * 2.24), (0.0, 0.07, 0.0), "Stone"))
            children.append(kit.box("BaseStep", (r * 1.82, 0.12, r * 2.04), (0.0, 0.20, 0.0), "OwnerSecondary"))
            children.append(kit.box("FrontStairA", (r * 0.86, 0.10, r * 0.30), (0.0, 0.15, r * 1.16), "Parchment"))
            children.append(kit.box("FrontStairB", (r * 1.06, 0.08, r * 0.22), (0.0, 0.07, r * 1.34), "Stone"))
            # Nave, side aisles and buttresses
            children.append(kit.box("Nave", (r * 1.20, 0.76, r * 1.64), (0.0, 0.66, -r * 0.02), "OwnerSecondary"))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"Aisle{tag}", (r * 0.36, 0.46, r * 1.42), (side * r * 0.74, 0.51, -r * 0.02), "OwnerPrimary"))
                children.append(kit.box(f"AisleRoof{tag}", (r * 0.42, 0.08, r * 1.48), (side * r * 0.74, 0.77, -r * 0.02), "Ink"))
                for z_index, zf in enumerate((-0.44, 0.44)):
                    bz = zf * r
                    children.append(kit.box(f"Buttress{tag}{z_index + 1}", (r * 0.12, r * 0.74, r * 0.16), (side * r * 0.94, 0.26 + r * 0.37, bz), "Parchment" if z_index % 2 == 0 else "Stone"))
                    children.append(kit.octa(f"ButtressCap{tag}{z_index + 1}", r * 0.075, (side * r * 0.94, 0.26 + r * 0.78, bz), "Ink", scale=(0.75, 1.4, 0.75)))
                    children.append(kit.box(f"FlyingArch{tag}{z_index + 1}", (r * 0.44, 0.075, 0.09), (side * r * 0.76, 0.82, bz), "Parchment", rot=rotation_axis("z", side * 0.28)))
                    children.append(kit.box(f"ClerestoryWin{tag}{z_index + 1}", (r * 0.035, r * 0.24, r * 0.20), (side * r * 0.61, 0.92, bz), "Cyan"))
            # Roof with ridge ribs
            children.append(kit.box("NaveRoof", (r * 1.34, 0.13, r * 1.80), (0.0, 1.10, -r * 0.02), "Ink"))
            children.append(kit.box("RoofRidge", (r * 0.12, 0.08, r * 1.82), (0.0, 1.20, -r * 0.02), "Pale"))
            for index, zf in enumerate((-0.56, 0.0, 0.56)):
                children.append(kit.box(f"RoofRib{index + 1}", (r * 1.38, 0.055, 0.10), (0.0, 1.18, zf * r), "Parchment"))
            # Apse
            children.append(kit.cyl("Apse", 8, r * 0.48, r * 0.40, r * 0.70, (0.0, 0.26, -r * 1.00), "OwnerSecondary"))
            children.append(kit.cyl("ApseRoof", 8, r * 0.50, 0.0, r * 0.40, (0.0, 0.26 + r * 0.70, -r * 1.00), "Ink"))
            children.append(kit.octa("ApseStar", r * 0.075, (0.0, 0.26 + r * 1.12, -r * 1.00), "Cyan", scale=(0.8, 1.4, 0.8)))
            children.append(kit.cyl("ApseWindow", 6, r * 0.12, r * 0.12, 0.045, (0.0, 0.26 + r * 0.34, -r * 1.38), "Cyan", rot=rotation_axis("x", math.pi / 2)))
            # Front facade, rose window and portal
            facade_z = r * 0.86
            children.append(kit.box("Facade", (r * 0.88, r * 1.02, r * 0.16), (0.0, 0.80, facade_z), "Parchment"))
            children.append(kit.box("FacadePediment", (r * 0.98, 0.12, r * 0.20), (0.0, 0.80 + r * 0.54, facade_z), "Ink"))
            children.append(kit.octa("PedimentStar", r * 0.075, (0.0, 0.80 + r * 0.66, facade_z), "Cyan", scale=(0.8, 1.4, 0.8)))
            rose_y = 0.80 + r * 0.24
            children.append(kit.cyl("RoseFrameOuter", 10, r * 0.34, r * 0.34, 0.075, (0.0, rose_y, facade_z + r * 0.08), "Ink", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.cyl("RoseFrameInner", 10, r * 0.27, r * 0.27, 0.06, (0.0, rose_y, facade_z + r * 0.11), "Pale", rot=rotation_axis("x", math.pi / 2)))
            children.append(kit.octa("Glow", r * 0.23, (0.0, rose_y, facade_z + r * 0.16), "Cyan", scale=(1.0, 1.0, 0.32)))
            for index, angle in enumerate((0.0, math.pi / 2.0)):
                children.append(kit.box(f"RoseSpoke{index + 1}", (r * 0.035, r * 0.50, 0.045), (0.0, rose_y, facade_z + r * 0.15), "Ink", rot=rotation_axis("z", angle)))
            portal_y = 0.62
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.box(f"PortalJamb{tag}", (r * 0.10, r * 0.64, r * 0.12), (side * r * 0.24, portal_y, facade_z + r * 0.02), "Ink"))
                children.append(kit.box(f"PortalPage{tag}", (r * 0.16, r * 0.48, 0.05), (side * r * 0.12, portal_y, facade_z + r * 0.09), "Parchment", rot=rotation_axis("z", side * -0.08)))
                children.append(kit.box(f"PortalGlyph{tag}", (r * 0.06, r * 0.10, 0.055), (side * r * 0.12, portal_y + r * 0.05, facade_z + r * 0.10), "Cyan", rot=rotation_axis("z", side * -0.08)))
                children.append(kit.box(f"PortalBanner{tag}", (r * 0.15, r * 0.50, 0.035), (side * r * 0.46, 0.90, facade_z + r * 0.10), "Parchment"))
                children.append(kit.box(f"PortalBannerGlyph{tag}", (r * 0.07, r * 0.22, 0.04), (side * r * 0.46, 0.94, facade_z + r * 0.11), "Crimson" if side < 0 else "Cyan"))
            children.append(kit.box("PortalLintel", (r * 0.62, 0.12, r * 0.14), (0.0, portal_y + r * 0.34, facade_z + r * 0.02), "Ink"))
            # Twin front towers with ink spires
            for side, tag in ((-1, "L"), (1, "R")):
                tx = side * r * 0.62
                tz = r * 0.88
                tower_top = 0.42 + r * 1.54
                children.append(kit.box(f"TowerBase{tag}", (r * 0.46, 0.18, r * 0.46), (tx, 0.35, tz), "Stone"))
                children.append(kit.box(f"Tower{tag}", (r * 0.36, r * 1.54, r * 0.36), (tx, 0.42 + r * 0.77, tz), "OwnerPrimary"))
                children.append(kit.box(f"TowerBandLow{tag}", (r * 0.385, 0.07, r * 0.385), (tx, 0.42 + r * 0.52, tz), "Parchment"))
                children.append(kit.box(f"TowerBandHigh{tag}", (r * 0.385, 0.07, r * 0.385), (tx, 0.42 + r * 1.16, tz), "Ink"))
                children.append(kit.box(f"TowerLouver{tag}", (r * 0.14, r * 0.26, 0.045), (tx, 0.42 + r * 1.02, tz + r * 0.18), "Ink"))
                children.append(kit.box(f"TowerSlit{tag}", (r * 0.045, r * 0.18, 0.055), (tx, 0.42 + r * 1.04, tz + r * 0.185), "Cyan"))
                children.append(kit.box(f"TowerCrown{tag}", (r * 0.44, 0.12, r * 0.44), (tx, tower_top, tz), "Ink"))
                children.append(kit.cyl(f"TowerSpire{tag}", 4, r * 0.31, 0.0, r * 0.62, (tx, tower_top + 0.06, tz), "Ink", rot=rotation_axis("y", math.pi / 4)))
                children.append(kit.octa(f"TowerStar{tag}", r * 0.085, (tx, tower_top + 0.06 + r * 0.66, tz), "Cyan", scale=(0.75, 1.45, 0.75)))
            # Roof quill finial, forecourt font and lantern posts
            children.append(kit.cyl("RoofQuill", 5, r * 0.045, r * 0.018, r * 0.68, (0.0, 1.18, r * 0.34), "Parchment", rot=rotation_axis("x", 0.18)))
            children.append(kit.octa("RoofQuillTip", r * 0.11, (0.0, 1.18 + r * 0.68, r * 0.46), "Parchment", scale=(0.55, 1.55, 0.7), rot=rotation_axis("x", 0.18)))
            for index, (fx, fz) in enumerate(((r * 0.78, r * 1.14), (-r * 0.78, r * 1.14))):
                children.append(kit.cyl(f"FontPost{index + 1}", 5, 0.035, 0.045, r * 0.44, (fx, 0.22, fz), "Ink"))
                children.append(kit.cyl(f"FontBowl{index + 1}", 7, r * 0.16, r * 0.10, 0.12, (fx, 0.22 + r * 0.44, fz), "Stone"))
                children.append(kit.cyl(f"FontPool{index + 1}", 7, r * 0.13, r * 0.12, 0.035, (fx, 0.22 + r * 0.54, fz), "Ink"))
                children.append(kit.octa(f"FontGlow{index + 1}", r * 0.06, (fx, 0.22 + r * 0.62, fz), "Cyan", scale=(0.8, 1.35, 0.8)))
            for index, (lx, lz) in enumerate(((r * 0.94, r * 1.06), (-r * 0.94, r * 1.06))):
                children.append(kit.cyl(f"ForecourtPost{index + 1}", 4, 0.03, 0.04, r * 0.86, (lx, 0.22, lz), "Ink"))
                children.append(kit.octa(f"ForecourtLamp{index + 1}", r * 0.075, (lx, 0.22 + r * 0.94, lz), "Cyan" if index == 0 else "OwnerAccent", scale=(0.85, 1.3, 0.85)))
            children.append(kit.cyl("RearQuill", 5, r * 0.035, r * 0.015, r * 0.44, (r * 0.16, 1.14, -r * 0.54), "Ink", rot=rotation_axis("x", -0.25)))
            children.append(kit.octa("RearQuillTip", r * 0.08, (r * 0.16, 1.14 + r * 0.44, -r * 0.54 - r * 0.11), "Cyan", scale=(0.6, 1.5, 0.75)))
            spin_specs = orbit_boxes("HymnPage", 4, r * 0.80, (r * 0.20, 0.03, r * 0.26), ["Parchment", "Parchment", "OwnerAccent"], 0.25, [0.0, 0.08 * r])
            kit.spin_node(children, 1.28 + r * 0.30, spin_specs)
            kit.spin_node(children, 1.18 + r * 0.24, orbit_octas("InnerHymnGlyph", 4, r * 0.46, r * 0.042, ["Cyan", "Crimson"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "palimpsest_hall":
            children.append(kit.box("Base", (r * 2.02, 0.16, r * 2.02), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Plinth", (r * 1.84, 0.12, r * 1.84), (0.0, 0.22, 0.0), "Ink"))
            children.append(kit.box("Hall", (r * 1.40, 0.52, r * 1.28), (0.0, 0.54, 0.0), "OwnerSecondary"))
            children.append(kit.box("HallBand", (r * 1.44, 0.07, r * 1.32), (0.0, 0.74, 0.0), "Parchment"))
            children.append(kit.box("Roof", (r * 1.56, 0.12, r * 1.42), (0.0, 0.86, 0.0), "Ink"))
            children.append(kit.box("RoofRidge", (r * 0.14, 0.07, r * 1.44), (0.0, 0.95, 0.0), "Pale"))
            children.append(kit.box("FrontStair", (r * 0.82, 0.08, r * 0.24), (0.0, 0.12, r * 0.98), "Parchment"))
            for index, (px, pz) in enumerate(((-r * 0.78, -r * 0.72), (r * 0.78, -r * 0.72), (r * 0.78, r * 0.66), (-r * 0.78, r * 0.66))):
                children.append(kit.box(f"FramePost{index + 1}", (r * 0.085, r * 1.62, r * 0.085), (px, 0.26 + r * 0.81, pz), "Ink"))
                children.append(kit.box(f"FrameGlow{index + 1}", (r * 0.032, r * 1.22, r * 0.032), (px, 0.34 + r * 0.62, pz + (r * 0.05 if pz > 0 else -r * 0.05)), "Cyan"))
                children.append(kit.octa(f"FrameFinial{index + 1}", r * 0.065, (px, 0.26 + r * 1.66, pz), "Cyan", scale=(0.8, 1.35, 0.8)))
            children.append(kit.box("FrameBeamX", (r * 1.68, 0.08, 0.08), (0.0, 0.26 + r * 1.62, -r * 0.72), "Cyan"))
            children.append(kit.box("FrameBeamXFront", (r * 1.68, 0.08, 0.08), (0.0, 0.26 + r * 1.62, r * 0.66), "Ink"))
            children.append(kit.box("FrameBeamZ", (0.08, 0.08, r * 1.50), (-r * 0.78, 0.26 + r * 1.62, 0.0), "Ink"))
            children.append(kit.box("FrameBeamZ2", (0.08, 0.08, r * 1.50), (r * 0.78, 0.26 + r * 1.62, 0.0), "Cyan"))
            children.append(kit.box("SlabFrame", (r * 1.24, 0.12, r * 1.02), (0.0, 0.82, 0.0), "Ink", rot=rotation_axis("x", -0.08)))
            children.append(kit.box("Slab", (r * 1.12, 0.08, r * 0.90), (0.0, 0.90, 0.0), "Parchment", rot=rotation_axis("x", -0.08)))
            for index, (lx, lz, lw) in enumerate(((-r * 0.18, r * 0.24, 0.58), (-r * 0.20, r * 0.06, 0.48), (-r * 0.12, -r * 0.14, 0.62))):
                children.append(kit.box(f"SlabLine{index + 1}", (r * lw, 0.035, r * 0.07), (r * lx, 0.955 + index * 0.008, r * lz), "Ink"))
            children.append(kit.box("SlabRedline", (r * 0.68, 0.04, r * 0.07), (r * 0.10, 0.985, r * 0.05), "Crimson", rot=rotation_axis("y", 0.10)))
            children.append(kit.box("SlabGlyph", (r * 0.26, 0.045, r * 0.20), (r * 0.34, 0.97, -r * 0.22), "Cyan"))
            for side, tag in ((-1, "L"), (1, "R")):
                children.append(kit.cyl(f"PressScrew{tag}", 6, r * 0.075, r * 0.055, r * 0.70, (side * r * 0.48, 0.26 + r * 0.70, -r * 0.20), "Ink", rot=rotation_axis("z", side * 0.12)))
                children.append(kit.cyl(f"PressWheel{tag}", 8, r * 0.22, r * 0.22, 0.06, (side * r * 0.52, 0.36 + r * 1.36, -r * 0.20), "Pale", rot=rotation_axis("x", math.pi / 2)))
                children.append(kit.octa(f"PressWheelHub{tag}", r * 0.075, (side * r * 0.52, 0.36 + r * 1.36, -r * 0.20), "Cyan"))
                children.append(kit.box(f"PressBed{tag}", (r * 0.46, 0.12, r * 0.56), (side * r * 0.48, 0.34, -r * 0.20), "OwnerPrimary"))
                children.append(kit.box(f"PressBedTrim{tag}", (r * 0.50, 0.045, r * 0.60), (side * r * 0.48, 0.42, -r * 0.20), "Cyan"))
                children.append(kit.cyl(f"QuillStand{tag}", 5, 0.032, 0.022, r * 1.04, (side * r * 0.88, 0.26, r * 0.36), "Ink"))
                children.append(kit.octa(f"QuillTip{tag}", r * 0.10, (side * r * 0.88, 0.30 + r * 1.06, r * 0.36), "Crimson" if side < 0 else "Cyan", scale=(0.55, 1.55, 0.75)))
                children.append(kit.cyl(f"InkFont{tag}", 7, r * 0.19, r * 0.15, 0.10, (side * r * 0.58, 0.36, r * 0.62), "Ink"))
                children.append(kit.cyl(f"InkFontRim{tag}", 7, r * 0.21, r * 0.20, 0.04, (side * r * 0.58, 0.46, r * 0.62), "Cyan"))
                children.append(kit.octa(f"InkFontGlow{tag}", r * 0.06, (side * r * 0.58, 0.52, r * 0.62), "Cyan", scale=(0.85, 1.3, 0.85)))
            for index, (sx, sz, sy) in enumerate(((r * 0.96, -r * 0.34, 0.34), (r * 0.96, -r * 0.34, 0.48), (-r * 0.98, r * 0.30, 0.34))):
                children.append(kit.box(f"FolioStack{index + 1}", (r * 0.28, 0.11, r * 0.40), (sx, sy, sz), "Parchment" if index % 2 == 0 else "OwnerAccent", rot=rotation_axis("y", 0.12 * index)))
            spin_specs = orbit_boxes("SlabPage", 4, r * 0.82, (r * 0.22, 0.03, r * 0.28), ["Parchment", "Parchment", "OwnerAccent"], 0.2, [0.0, 0.08 * r])
            spin_specs += orbit_octas("SlabMote", 2, r * 0.82, r * 0.05, ["Cyan", "Crimson"], 0.9, [0.04 * r, 0.10 * r])
            kit.spin_node(children, 0.86 + r * 1.36, spin_specs)
            kit.spin_node(children, 0.78 + r * 1.28, orbit_octas("InnerSlabGlyph", 4, r * 0.40, r * 0.042, ["Cyan", "Pale"], 0.6, [0.0, 0.05 * r]), name="SpinInner")
        elif local == "margin_spire":
            children.append(kit.box("Base", (r * 2.00, 0.16, r * 2.00), (0.0, 0.08, 0.0), "Stone"))
            children.append(kit.box("Plinth", (r * 1.82, 0.12, r * 1.82), (0.0, 0.22, 0.0), "Ink"))
            children.append(kit.box("PlinthTrim", (r * 1.88, 0.045, r * 1.88), (0.0, 0.29, 0.0), "Parchment"))
            children.append(kit.box("SpireBase", (r * 1.10, 0.32, r * 1.10), (0.0, 0.46, 0.0), "OwnerSecondary"))
            children.append(kit.box("SpireBaseBand", (r * 1.16, 0.06, r * 1.16), (0.0, 0.64, 0.0), "Ink"))
            children.append(kit.cyl("SpireShaft", 6, r * 0.46, r * 0.22, r * 1.66, (0.0, 0.68, 0.0), "OwnerPrimary"))
            children.append(kit.cyl("SpireBandLow", 6, r * 0.49, r * 0.46, 0.055, (0.0, 0.68 + r * 0.34, 0.0), "Cyan"))
            children.append(kit.cyl("SpireBandHigh", 6, r * 0.36, r * 0.33, 0.05, (0.0, 0.68 + r * 1.16, 0.0), "Ink"))
            children.append(kit.octa("MarginCrystal", r * 0.20, (0.0, 0.68 + r * 1.80, 0.0), "Cyan", scale=(0.78, 1.45, 0.78)))
            children.append(kit.octa("MarginCrown", r * 0.105, (0.0, 0.68 + r * 2.16, 0.0), "Pale", scale=(0.7, 1.4, 0.7)))
            for index in range(4):
                angle = index * math.pi / 2.0 + 0.4
                px, pz = math.cos(angle) * r * 0.80, math.sin(angle) * r * 0.80
                children.append(kit.box(f"MarginPost{index + 1}", (r * 0.07, r * 1.22, r * 0.07), (px, 0.28 + r * 0.61, pz), "Ink"))
                children.append(kit.box(f"MarginGlow{index + 1}", (r * 0.025, r * 0.92, r * 0.025), (px, 0.34 + r * 0.46, pz + (r * 0.045 if pz > 0 else -r * 0.045)), "Cyan"))
                children.append(kit.octa(f"MarginFinial{index + 1}", r * 0.06, (px, 0.28 + r * 1.26, pz), "Cyan" if index % 2 == 0 else "OwnerAccent", scale=(0.8, 1.35, 0.8)))
            for index in range(3):
                angle = index * 2.0 * math.pi / 3.0 + 0.6
                nx, nz = math.cos(angle) * r * 0.66, math.sin(angle) * r * 0.66
                children.append(kit.box(f"SuspendedPage{index + 1}", (r * 0.26, 0.03, r * 0.32), (nx, 0.56 + r * 0.82, nz), "Parchment", rot=rotation_axis("y", angle)))
                children.append(kit.box(f"PageGlyph{index + 1}", (r * 0.12, 0.035, r * 0.06), (nx, 0.58 + r * 0.82, nz), "Cyan", rot=rotation_axis("y", angle)))
            for index, (lx, lz) in enumerate(((-r * 0.86, r * 0.62), (r * 0.86, r * 0.62))):
                children.append(kit.cyl(f"LampPost{index + 1}", 4, 0.025, 0.03, r * 0.52, (lx, 0.30, lz), "Ink"))
                children.append(kit.octa(f"LampGlow{index + 1}", r * 0.075, (lx, 0.30 + r * 0.56, lz), "Cyan" if index == 0 else "OwnerAccent", scale=(0.85, 1.3, 0.85)))
            spin_specs = orbit_octas("MarginMote", 5, r * 0.80, r * 0.05, ["Cyan", "Parchment", "OwnerAccent"], 0.25, [0.0, 0.07 * r])
            kit.spin_node(children, 0.68 + r * 1.48, spin_specs)
            kit.spin_node(children, 0.64 + r * 1.38, orbit_octas("InnerMarginGlyph", 3, r * 0.42, r * 0.042, ["Pale", "Cyan"], 0.7, [0.0, 0.05 * r]), name="SpinInner")
    root = g.add_node("VibecraftModel", children=children)
    return g.finish(root)


def build_generic_unit(unit_id, unit_def, race):
    local = unit_def["name"].replace(" ", "")
    scale = min(1.55, max(0.72, 0.62 + float(unit_def.get("radius", 0.25)) * 2.4 + (0.16 if unit_def.get("supply", 1) >= 4 else 0.0)))
    if unit_id == "earthans.banner_guard":
        return build_humanoid_variant("earthans", local, 1.04, {"bulk": 1.18, "banner": True, "shield": True, "hat": True})
    if unit_id == "earthans.repeater_crossbow":
        return build_humanoid_variant("earthans", local, 0.94, {"bulk": 0.9, "crossbow": True, "hat": True, "backpack": True})
    if unit_id == "earthans.augur":
        return build_construct_variant("earthans", local, 0.98, caster=True)
    if unit_id == "earthans.firecart":
        return build_earthans_firecart(local, 1.02)
    if unit_id == "earthans.dragon_cannon":
        return build_construct_variant("earthans", local, 1.08, heavy=True, artillery=True)
    if unit_id == "earthans.sky_lantern":
        return build_flyer_variant("earthans", local, 1.08, "balloon")
    if unit_id == "earthans.jade_ox":
        return build_quadruped_variant("earthans", local, 1.18, 1.25, {"horns": True, "saddle": True, "style": "ox"})
    if unit_id == "earthans.sky_kite":
        return build_flyer_variant("earthans", local, 1.05, "glider")
    if unit_id == "earthans.dragon_junk":
        return build_flyer_variant("earthans", local, 1.25, "ship", {"sails_extra": True})
    if unit_id == "earthans.censor":
        return build_humanoid_variant("earthans", local, 0.96, {"bulk": 0.86, "hat": True, "backpack": True, "censor_rifle": True})
    if unit_id == "choir.wolfpack":
        return build_quadruped_variant("choir", local, 0.92, 1.0, {"horns": False, "style": "wolf"})
    if unit_id == "choir.quillback":
        return build_beetle_variant("choir", local, 1.12, cap=False, quills=True)
    if unit_id == "choir.scythe_mantis":
        return build_humanoid_variant("choir", local, 1.12, {"bulk": 0.85, "mantis_arms": True, "hat": True, "skirt": True})
    if unit_id == "choir.tide_serpent":
        return build_serpent_variant("choir", local, 1.08)
    if unit_id == "choir.skyherd":
        return build_flyer_variant("choir", local, 1.12, "manta")
    if unit_id == "choir.spitter":
        return build_construct_variant("choir", local, 0.92, caster=True, style="spitter")
    if unit_id == "choir.blastcap_beetle":
        return build_beetle_variant("choir", local, 1.06, cap=True, quills=False)
    if unit_id == "choir.rootweaver":
        return build_humanoid_variant("choir", local, 1.02, {"bulk": 0.95, "staff": True, "hat": True, "robe": True})
    if unit_id == "choir.storm_owl":
        return build_flyer_variant("choir", local, 1.04, "bird")
    if unit_id == "choir.chorister":
        return build_construct_variant("choir", local, 0.98, caster=True, style="chorister")
    if unit_id == "choir.hornet_cloud":
        return build_flyer_variant("choir", local, 1.0, "swarm")
    if unit_id == "choir.mammoth":
        return build_quadruped_variant("choir", local, 1.30, 1.4, {"trunk": True, "horns": True, "style": "mammoth"})
    if unit_id == "rorgh.willbearer":
        return build_humanoid_variant("rorgh", local, 1.06, {"bulk": 1.15, "shield": True, "blade": True, "hat": True})
    if unit_id == "rorgh.chanter":
        return build_hover_variant("rorgh", local, 1.02, "platform")
    if unit_id == "rorgh.weaver":
        return build_construct_variant("rorgh", local, 1.12, heavy=True)
    if unit_id == "rorgh.visitor":
        return build_hover_variant("rorgh", local, 0.95, "eye")
    if unit_id == "rorgh.shepherd":
        return build_flyer_variant("rorgh", local, 1.08, "balloon")
    if unit_id == "rorgh.cantor":
        return build_construct_variant("rorgh", local, 1.0, caster=True)
    if unit_id == "rorgh.censer":
        return build_construct_variant("rorgh", local, 1.05, tall=True)
    if unit_id == "rorgh.herald":
        return build_hover_variant("rorgh", local, 1.02, "orb")
    if unit_id == "rorgh.seraph":
        return build_flyer_variant("rorgh", local, 1.12, "seraph")
    if unit_id == "rorgh.hymn":
        return build_hover_variant("rorgh", local, 1.12, "hymn")
    if unit_id == "unwritten.skirmisher":
        return build_humanoid_variant("unwritten", local, 0.94, {"bulk": 0.85, "blade": True, "page_pairs": True, "hat": True})
    if unit_id == "unwritten.eraser":
        return build_humanoid_variant("unwritten", local, 0.98, {"bulk": 1.05, "eraser_block": True, "hat": True})
    if unit_id == "unwritten.marginal":
        return build_hover_variant("unwritten", local, 0.92, "page")
    if unit_id == "unwritten.revisionist":
        return build_construct_variant("unwritten", local, 1.05, artillery=True)
    if unit_id == "unwritten.skyfold":
        return build_flyer_variant("unwritten", local, 1.12, "paper_glider", {"style": "skyfold"})
    if unit_id == "unwritten.surveyor":
        return build_hover_variant("unwritten", local, 0.95, "lens")
    if unit_id == "unwritten.redactor":
        return build_construct_variant("unwritten", local, 1.0, caster=True)
    if unit_id == "unwritten.draft_golem":
        return build_construct_variant("unwritten", local, 1.16, golem=True)
    if unit_id == "unwritten.palewing":
        return build_flyer_variant("unwritten", local, 1.04, "paper_glider", {"style": "palewing"})
    if unit_id == "unwritten.treatise":
        return build_flyer_variant("unwritten", local, 1.30, "paper_glider", {"style": "treatise"})
    return build_generic_fallback(race, local, scale)


def build_generic_fallback(race, local, scale):
    kit = ModelKit(race)
    children = []
    kit.leg_pair(children, 0.42 * scale, 0.16 * scale, 0.36 * scale, 0.12 * scale, 0.14 * scale, "OwnerSecondary")
    children.append(kit.box("Body", (0.46 * scale, 0.48 * scale, 0.34 * scale), (0.0, 0.66 * scale, 0.0), "OwnerPrimary"))
    children.append(kit.octa("Head", 0.17 * scale, (0.0, 1.02 * scale, 0.0), "OwnerAccent"))
    root = kit.g.add_node(local, children=children)
    return kit.g.finish(root)


# ---------------------------------------------------------------------------
# PNG portrait medallions
# ---------------------------------------------------------------------------

W, H = 96, 96


def blend(pixels, x, y, color, alpha=1.0):
    if x < 0 or y < 0 or x >= W or y >= H:
        return
    idx = (y * W + x) * 4
    sr, sg, sb, sa = pixels[idx:idx + 4]
    cr, cg, cb = color[0], color[1], color[2]
    out_a = alpha + (sa / 255.0) * (1.0 - alpha)
    if out_a <= 0:
        return
    for i, (s, c) in enumerate(((sr, cr), (sg, cg), (sb, cb))):
        value = (c * alpha + s * (sa / 255.0) * (1.0 - alpha)) / out_a
        pixels[idx + i] = max(0, min(255, int(round(value))))
    pixels[idx + 3] = max(0, min(255, int(round(out_a * 255))))


def fill_rect(pixels, x0, y0, x1, y1, color, alpha=1.0):
    for y in range(max(0, y0), min(H, y1)):
        for x in range(max(0, x0), min(W, x1)):
            blend(pixels, x, y, color, alpha)


def fill_circle(pixels, cx, cy, r, color, alpha=1.0, feather=1.0):
    for y in range(max(0, int(cy - r - 1)), min(H, int(cy + r + 2))):
        for x in range(max(0, int(cx - r - 1)), min(W, int(cx + r + 2))):
            d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            if d <= r + feather:
                a = alpha if feather <= 0 else alpha * max(0.0, min(1.0, (r + feather - d) / (2 * feather)))
                blend(pixels, x, y, color, a)


def stroke_circle(pixels, cx, cy, r, thickness, color, alpha=1.0):
    for y in range(max(0, int(cy - r - 2)), min(H, int(cy + r + 3))):
        for x in range(max(0, int(cx - r - 2)), min(W, int(cx + r + 3))):
            d = abs(math.hypot(x + 0.5 - cx, y + 0.5 - cy) - r)
            if d <= thickness / 2.0:
                blend(pixels, x, y, color, alpha * (1.0 - d / max(0.01, thickness / 2.0)))


def draw_line(pixels, x0, y0, x1, y1, color, thickness=1, alpha=1.0):
    steps = max(1, int(max(abs(x1 - x0), abs(y1 - y0)) * 1.5))
    for i in range(steps + 1):
        t = i / steps
        x = x0 + (x1 - x0) * t
        y = y0 + (y1 - y0) * t
        fill_circle(pixels, x, y, max(0.5, thickness / 2.0), color, alpha, 0.35)


def fill_triangle(pixels, p0, p1, p2, color, alpha=1.0):
    min_x = max(0, int(min(p0[0], p1[0], p2[0])) - 1)
    max_x = min(W - 1, int(max(p0[0], p1[0], p2[0])) + 1)
    min_y = max(0, int(min(p0[1], p1[1], p2[1])) - 1)
    max_y = min(H - 1, int(max(p0[1], p1[1], p2[1])) + 1)
    def sign(a, b, c):
        return (a[0] - c[0]) * (b[1] - c[1]) - (b[0] - c[0]) * (a[1] - c[1])
    area = sign(p0, p1, p2)
    if abs(area) < 0.0001:
        return
    for y in range(min_y, max_y + 1):
        for x in range(min_x, max_x + 1):
            p = (x + 0.5, y + 0.5)
            d1 = sign(p, p0, p1) / area
            d2 = sign(p, p1, p2) / area
            d3 = sign(p, p2, p0) / area
            if d1 >= -0.02 and d2 >= -0.02 and d3 >= -0.02:
                blend(pixels, x, y, color, alpha)


def new_canvas(top, bottom):
    pixels = bytearray(W * H * 4)
    for y in range(H):
        t = y / (H - 1)
        color = tuple(top[i] * (1 - t) + bottom[i] * t for i in range(3))
        for x in range(W):
            idx = (y * W + x) * 4
            pixels[idx:idx + 4] = bytes((int(color[0]), int(color[1]), int(color[2]), 255))
    return pixels


def frame(pixels, color, accent):
    stroke_circle(pixels, W / 2, H / 2, 44.0, 2.2, color, 0.95)
    stroke_circle(pixels, W / 2, H / 2, 40.5, 1.0, accent, 0.75)


def portrait_earthans():
    px = new_canvas((22, 34, 56), (10, 16, 27))
    gold, cream, rust = (236, 197, 110), (247, 235, 205), (196, 92, 58)
    fill_circle(px, 48, 35, 18, gold, 0.9)
    fill_circle(px, 48, 35, 12, cream, 0.65)
    for i in range(6):
        angle = math.pi + i * math.pi / 5
        fill_triangle(px, (48, 42), (48 + math.cos(angle) * 26, 42 + math.sin(angle) * 20), (48 + math.cos(angle + 0.12) * 26, 42 + math.sin(angle + 0.12) * 20), gold, 0.55)
    # pagoda skyline
    for level, width in ((72, 52), (62, 42), (53, 30)):
        fill_triangle(px, (48 - width / 2, level), (48 + width / 2, level), (48, level - 15), rust, 0.95)
        fill_rect(px, int(48 - width / 3), level, int(48 + width / 3), level + 6, (31, 43, 61), 0.98)
    fill_rect(px, 44, 46, 52, 86, cream, 0.85)
    fill_rect(px, 46, 49, 50, 54, rust, 0.9)
    draw_line(px, 22, 26, 22, 70, rust, 2.0, 0.85)
    draw_line(px, 74, 26, 74, 70, rust, 2.0, 0.85)
    frame(px, gold, cream)
    return px


def portrait_choir():
    px = new_canvas((18, 50, 43), (7, 20, 22))
    leaf, glow, pale = (84, 174, 106), (170, 236, 150), (224, 245, 208)
    # canopy branches and leaves
    draw_line(px, 48, 84, 48, 38, (110, 78, 52), 3.0, 0.95)
    for side in (-1, 1):
        for step, (y, dx) in enumerate(((64, 20), (50, 25), (38, 18))):
            x = 48 + side * dx
            draw_line(px, 48, y + 14, x, y, (110, 78, 52), 1.8, 0.9)
            fill_circle(px, x, y - 2, 11 - step, leaf, 0.92)
            fill_circle(px, x + side * 5, y - 8, 6, glow, 0.62)
    fill_circle(px, 48, 30, 15, leaf, 0.95)
    fill_circle(px, 48, 27, 9, glow, 0.8)
    fill_circle(px, 48, 27, 4.5, pale, 1.0)
    for i in range(10):
        angle = i * 2.4
        fill_circle(px, 48 + math.cos(angle) * (20 + (i % 3) * 4), 48 + math.sin(angle) * (16 + (i % 2) * 5), 1.4, pale, 0.75)
    frame(px, glow, pale)
    return px


def portrait_rorgh():
    px = new_canvas((18, 20, 28), (4, 5, 8))
    ivory, gold, shadow = (242, 233, 212), (218, 179, 95), (17, 18, 24)
    # lattice threads
    nodes = [(20, 24), (76, 24), (14, 58), (82, 58), (48, 82)]
    for i in range(len(nodes)):
        for j in range(i + 1, len(nodes)):
            if (i + j) % 2 == 0:
                draw_line(px, nodes[i][0], nodes[i][1], nodes[j][0], nodes[j][1], gold, 0.8, 0.55)
    for x, y in nodes:
        fill_circle(px, x, y, 3.0, gold, 0.95)
    # porcelain mask
    for y in range(26, 76):
        t = (y - 51) / 25.0
        half = 23.0 * math.sqrt(max(0.0, 1.0 - t * t))
        for x in range(int(48 - half), int(48 + half) + 1):
            shade = 0.85 + 0.15 * math.cos((x - 48) / 28.0)
            blend(px, x, y, (ivory[0] * shade, ivory[1] * shade, ivory[2] * shade), 0.98)
    stroke_circle(px, 48, 50, 24.0, 1.4, shadow, 0.8)
    # three perspective slits
    for offset, h in ((0, 26), (-11, 18), (11, 18)):
        draw_line(px, 48 + offset, 39, 48 + offset, 39 + h, shadow, 2.0, 0.95)
        fill_circle(px, 48 + offset, 39 + h, 1.8, gold, 0.95)
    fill_circle(px, 48, 68, 3.4, shadow, 0.9)
    stroke_circle(px, 48, 50, 30.0, 1.8, gold, 0.9)
    frame(px, gold, ivory)
    return px


def portrait_unwritten():
    px = new_canvas((224, 213, 187), (164, 146, 118))
    ink, cyan, pale = (27, 36, 52), (92, 196, 221), (247, 239, 217)
    # torn page bands
    for i in range(8):
        y = 18 + i * 9
        fill_rect(px, 16 + (i % 2) * 3, y, 80 - (i % 3) * 4, y + 2, ink, 0.14)
    # broken possibility ring
    for start, end in ((-2.7, -0.45), (0.35, 2.55)):
        steps = 60
        for i in range(steps + 1):
            angle = start + (end - start) * i / steps
            fill_circle(px, 48 + math.cos(angle) * 29, 45 + math.sin(angle) * 26, 2.2, cyan, 0.92)
    stroke_circle(px, 48, 45, 21.0, 1.2, ink, 0.7)
    # quill
    draw_line(px, 27, 74, 66, 23, ink, 1.8, 0.95)
    for i in range(6):
        t = i / 5.0
        x0, y0 = 34 + t * 27, 64 - t * 33
        fill_triangle(px, (x0, y0), (x0 + 12 - i, y0 - 2), (x0 + 5, y0 - 10), cyan if i % 2 == 0 else ink, 0.65)
    fill_circle(px, 27, 74, 3.0, cyan, 0.95)
    # ink drops
    for x, y, r in ((68, 62, 2.3), (60, 72, 1.6), (74, 50, 1.4)):
        fill_circle(px, x, y, r, ink, 0.8)
    frame(px, ink, cyan)
    return px


def portrait_curator():
    px = new_canvas((27, 26, 58), (7, 8, 18))
    gold, pale, violet = (228, 194, 112), (240, 232, 205), (154, 132, 246)
    for r, width in ((34, 2.0), (26, 1.4), (18, 2.6)):
        stroke_circle(px, 48, 48, r, width, gold, 0.85)
    for i in range(12):
        angle = i * math.pi / 6
        x0, y0 = 48 + math.cos(angle) * 34, 48 + math.sin(angle) * 34
        x1, y1 = 48 + math.cos(angle) * 40, 48 + math.sin(angle) * 40
        draw_line(px, x0, y0, x1, y1, gold, 1.4, 0.8)
    # central eye
    fill_circle(px, 48, 48, 15, pale, 0.95)
    fill_circle(px, 48, 48, 10, violet, 0.95)
    fill_circle(px, 48, 48, 5, (12, 12, 24), 1.0)
    fill_circle(px, 45, 45, 2.1, pale, 0.9)
    for i in range(8):
        angle = i * math.pi / 4 + 0.25
        fill_circle(px, 48 + math.cos(angle) * 39, 48 + math.sin(angle) * 39, 1.2, pale, 0.7)
    frame(px, gold, violet)
    return px


def encode_png(pixels):
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)
    raw = bytearray()
    for y in range(H):
        raw.append(0)
        raw.extend(pixels[y * W * 4:(y + 1) * W * 4])
    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack(">IIBBBBB", W, H, 8, 6, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
        + chunk(b"IEND", b"")
    )


# ---------------------------------------------------------------------------
# WAV audio
# ---------------------------------------------------------------------------

RATE = 22050

def wave_to_pcm(samples):
    frames = bytearray()
    for sample in samples:
        clipped = max(-1.0, min(1.0, sample))
        frames.extend(struct.pack("<h", int(round(clipped * 32767.0))))
    return bytes(frames)


def write_wav(path, samples):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(RATE)
        handle.writeframes(wave_to_pcm(samples))


def tone(seconds, start_hz, end_hz, amp, decay=4.0):
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        u = t / seconds
        hz = start_hz + (end_hz - start_hz) * u
        env = min(1.0, t / 0.006) * math.exp(-decay * u)
        out.append(math.sin(2 * math.pi * hz * t) * env * amp)
    return out


def chime(seconds, hz1, hz2, amp):
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        u = t / seconds
        env = min(1.0, t / 0.005) * math.exp(-3.6 * u)
        out.append((math.sin(2 * math.pi * hz1 * t) * 0.62 + math.sin(2 * math.pi * hz2 * t) * 0.38) * env * amp)
    return out


def buzz(seconds, hz, amp):
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        u = t / seconds
        env = min(1.0, t / 0.004) * (1.0 - u)
        wavev = math.sin(2 * math.pi * hz * t) + 0.4 * math.sin(2 * math.pi * hz * 1.5 * t)
        out.append(wavev * env * amp * 0.65)
    return out


def thud(seconds, start_hz, end_hz, amp):
    count = int(seconds * RATE)
    state = 7331
    filtered = 0.0
    out = []
    for i in range(count):
        t = i / RATE
        u = t / seconds
        state = (state * 1103515245 + 12345) & 0x7fffffff
        raw = (state / 0x7fffffff) * 2.0 - 1.0
        filtered += (raw - filtered) * 0.08
        hz = start_hz + (end_hz - start_hz) * u
        env = min(1.0, t / 0.004) * math.exp(-5.0 * u)
        out.append((math.sin(2 * math.pi * hz * t) * 0.68 + filtered * 0.55) * env * amp)
    return out


def horn(seconds, start_hz, end_hz, amp):
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        hz = start_hz if t < seconds * 0.35 else end_hz
        env = min(1.0, t / 0.035) * min(1.0, (seconds - t) / 0.18)
        wavev = (
            math.sin(2 * math.pi * hz * t) * 0.62
            + math.sin(2 * math.pi * hz * 2 * t) * 0.24
            + math.sin(2 * math.pi * hz * 3 * t) * 0.10
        )
        out.append(wavev * env * amp)
    return out


def shimmer(seconds, start_hz, end_hz, amp):
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        u = t / seconds
        hz = start_hz + (end_hz - start_hz) * u * u
        wobble = 0.75 + 0.25 * math.sin(2 * math.pi * 9.0 * t)
        env = min(1.0, t / 0.02) * math.exp(-2.6 * u)
        wavev = math.sin(2 * math.pi * hz * t) + 0.35 * math.sin(2 * math.pi * hz * 1.5 * t)
        out.append(wavev * wobble * env * amp * 0.6)
    return out


def arpeggio(seconds, notes, amp):
    count = int(seconds * RATE)
    out = [0.0] * count
    note_len = seconds / len(notes)
    for n, hz in enumerate(notes):
        start = int(n * note_len * RATE)
        end = min(count, int((n + 1) * note_len * RATE + RATE * 0.18))
        for i in range(start, end):
            t = (i - start) / RATE
            u = (i - start) / max(1, end - start)
            env = min(1.0, t / 0.012) * math.exp(-2.6 * u)
            out[i] += (math.sin(2 * math.pi * hz * t) * 0.68 + math.sin(2 * math.pi * hz * 2 * t) * 0.22) * env * amp
    return out


def music_loop(seconds, battle):
    count = int(seconds * RATE)
    out = [0.0] * count
    # All frequencies are integer Hz, so every partial completes an integer number
    # of cycles across the loop and the join is click-free.
    drones = (110, 165, 220, 275, 330) if not battle else (98, 147, 196, 247, 294)
    notes = (220, 277, 330, 440, 392, 330) if not battle else (147, 196, 247, 294, 392, 294)
    for i in range(count):
        t = i / RATE
        u = t / seconds
        swell = 0.55 + 0.25 * math.sin(2 * math.pi * t / seconds)
        if battle:
            pulse = 0.65 + 0.35 * (0.5 + 0.5 * math.sin(2 * math.pi * 2.0 * t))
        else:
            pulse = 0.7 + 0.15 * math.sin(2 * math.pi * t / seconds)
        value = 0.0
        for d, hz in enumerate(drones):
            value += math.sin(2 * math.pi * hz * t + d * 0.7) * (0.11 if d else 0.16)
        value *= swell * pulse
        # Soft arpeggio every two seconds
        note_index = int(t // 2.0) % len(notes)
        note_t = t % 2.0
        env = min(1.0, note_t / 0.04) * math.exp(-1.8 * note_t)
        hz = notes[note_index]
        value += (math.sin(2 * math.pi * hz * t) * 0.5 + math.sin(2 * math.pi * hz * 2 * t) * 0.16) * env * (0.14 if not battle else 0.18)
        if battle:
            # gentle deterministic percussion pulse on half-second boundaries
            beat = t % 0.5
            env_b = min(1.0, beat / 0.005) * math.exp(-14.0 * beat)
            value += math.sin(2 * math.pi * 62 * t) * env_b * 0.14
        out[i] = value
    return out


def noise_sweep(seconds, start_hz, end_hz, amp, seed=9173):
    count = int(seconds * RATE)
    state = seed
    filtered = 0.0
    out = []
    for i in range(count):
        t = i / RATE
        u = t / seconds
        state = (state * 1103515245 + 12345) & 0x7fffffff
        raw = (state / 0x7fffffff) * 2.0 - 1.0
        filtered += (raw - filtered) * 0.14
        hz = start_hz + (end_hz - start_hz) * u
        env = min(1.0, t / 0.008) * math.exp(-3.2 * u)
        wavev = math.sin(2 * math.pi * hz * t) * 0.55 + filtered * 0.38 + math.sin(2 * math.pi * hz * 2.0 * t) * 0.14
        out.append(wavev * env * amp)
    return out


def theme_loop(seconds, drones, notes, style):
    count = int(seconds * RATE)
    out = [0.0] * count
    note_len = float(seconds) / len(notes)
    for i in range(count):
        t = i / RATE
        swell = 0.55 + 0.25 * math.sin(2 * math.pi * t / seconds)
        if style == "battle":
            pulse = 0.65 + 0.35 * (0.5 + 0.5 * math.sin(2 * math.pi * 2.0 * t))
        elif style == "bright":
            pulse = 0.72 + 0.22 * math.sin(2 * math.pi * 3.0 * t)
        elif style == "ambient":
            pulse = 0.78 + 0.12 * math.sin(2 * math.pi * 0.5 * t)
        else:
            pulse = 0.7 + 0.18 * math.sin(2 * math.pi * t / seconds)
        value = 0.0
        for d, hz in enumerate(drones):
            value += math.sin(2 * math.pi * hz * t + d * 0.7) * (0.11 if d else 0.16)
        value *= swell * pulse
        note_index = int(t // note_len) % len(notes)
        note_t = t % note_len
        env = min(1.0, note_t / 0.04) * math.exp(-1.8 * note_t)
        hz = notes[note_index]
        melody_gain = 0.12 if style == "ambient" else 0.17
        value += (math.sin(2 * math.pi * hz * t) * 0.5 + math.sin(2 * math.pi * hz * 2 * t) * 0.16) * env * melody_gain
        if style == "battle":
            beat = t % 0.5
            env_b = min(1.0, beat / 0.005) * math.exp(-14.0 * beat)
            value += math.sin(2 * math.pi * 62 * t) * env_b * 0.14
        elif style == "bright":
            beat = t % 1.0
            env_b = min(1.0, beat / 0.004) * math.exp(-8.0 * beat)
            value += math.sin(2 * math.pi * 1046 * t) * env_b * 0.04
        elif style == "ambient":
            swell2 = 0.72 + 0.28 * math.sin(2 * math.pi * 0.25 * t)
            value *= swell2
        else:
            beat = t % 2.0
            env_b = min(1.0, beat / 0.08) * math.exp(-3.5 * beat)
            value += math.sin(2 * math.pi * 82 * t) * env_b * 0.07
        out[i] = value
    return out


def build_audio(data_root: Path):
    sfx = {
        "click": tone(0.055, 1180, 880, 0.34, decay=5.0),
        "select": tone(0.085, 640, 1080, 0.3, decay=4.0),
        "confirm": chime(0.18, 520, 780, 0.32),
        "error": buzz(0.16, 130, 0.28),
        "build": thud(0.26, 150, 65, 0.42),
        "research": chime(0.28, 880, 1320, 0.28),
        "trained": chime(0.16, 620, 930, 0.26),
        "standard": horn(0.62, 196, 294, 0.36),
        "ability": shimmer(0.42, 420, 1260, 0.3),
        "victory": arpeggio(0.95, [392, 523.25, 659.25, 783.99], 0.28),
        "defeat": arpeggio(0.95, [392, 329.63, 261.63, 196], 0.28),
        "alert": tone(0.22, 740, 560, 0.34, decay=2.2),
        "ping": chime(0.24, 1040, 1560, 0.30),
        "camera": tone(0.12, 420, 620, 0.22, decay=4.0),
        "order_move": chime(0.10, 480, 620, 0.22),
        "order_attack": tone(0.12, 560, 320, 0.28, decay=3.5),
        "gather": thud(0.16, 110, 70, 0.28),
        "under_attack": horn(0.42, 330, 440, 0.30),
        "upgrade": arpeggio(0.50, [523.25, 659.25, 783.99], 0.24),
        "dialog": chime(0.14, 740, 980, 0.20),
        "ui_open": tone(0.10, 420, 720, 0.22, decay=3.0),
        "ui_close": tone(0.10, 720, 420, 0.22, decay=3.0),
        "morph": shimmer(0.36, 260, 720, 0.26),
        "warp": shimmer(0.50, 520, 1660, 0.30),
        "revision": shimmer(0.55, 980, 380, 0.26),
        "emp": noise_sweep(0.26, 180, 62, 0.34),
    }
    entries = []
    for name in sorted(sfx):
        samples = sfx[name]
        path = data_root / "assets" / "audio" / "sfx" / f"{name}.wav"
        write_wav(path, samples)
        raw = path.read_bytes()
        entries.append({
            "id": name,
            "kind": "sfx",
            "file": f"audio/sfx/{name}.wav",
            "durationSeconds": round(len(samples) / RATE, 4),
            "sampleRate": RATE,
            "channels": 1,
            "bits": 16,
            "loop": False,
            "sha256": sha256_bytes(raw),
        })
    music = {
        "menu_theme": music_loop(6.0, battle=False),
        "battle_theme": music_loop(6.0, battle=True),
        "ambient_hearthline": music_loop(8.0, battle=False),
        "campaign_theme": theme_loop(8.0, (82, 123, 164, 246, 328), (196, 247, 294, 392), "campaign"),
        "victory_theme": theme_loop(6.0, (131, 196, 262, 330, 392), (262, 330, 392, 523, 392, 330), "bright"),
        "ambient_ember": theme_loop(8.0, (73, 110, 147, 220, 294), (147, 220, 196, 147), "ambient"),
        "ambient_margin": theme_loop(8.0, (98, 147, 196, 294, 392), (392, 494, 587, 494), "ambient"),
    }
    for name in sorted(music):
        samples = music[name]
        path = data_root / "assets" / "audio" / "music" / f"{name}.wav"
        write_wav(path, samples)
        raw = path.read_bytes()
        entries.append({
            "id": name,
            "kind": "music",
            "file": f"audio/music/{name}.wav",
            "durationSeconds": round(len(samples) / RATE, 4),
            "sampleRate": RATE,
            "channels": 1,
            "bits": 16,
            "loop": True,
            "sha256": sha256_bytes(raw),
        })
    return entries


PORTRAITS = [
    ("earthans", "earthans", ["Chancellor Wen Sora", "General Han Rui", "Archivist Ye"], portrait_earthans),
    ("choir", "choir", ["Sable-of-Nine-Flights", "Mother Thistle", "the Understory"], portrait_choir),
    ("rorgh", "rorgh", ["the First Voice", "Cantor Ilun", "the Overchorus"], portrait_rorgh),
    ("unwritten", "unwritten", ["Quill", "the Redactor", "the Draughtsman"], portrait_unwritten),
    ("curator", "curator", ["the Curator", "Curator"], portrait_curator),
]


def build_portraits(data_root: Path):
    entries = []
    for portrait_id, race, speakers, painter in PORTRAITS:
        raw = encode_png(painter())
        path = data_root / "assets" / "portraits" / f"{portrait_id}.png"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(raw)
        entries.append({
            "id": portrait_id,
            "race": race,
            "file": f"portraits/{portrait_id}.png",
            "width": W,
            "height": H,
            "speakers": speakers,
            "sha256": sha256_bytes(raw),
        })
    return entries


def build_models(data_root: Path):
    entries = []
    roster = json.loads((data_root / "races" / "poc_rosters.json").read_text(encoding="utf-8"))
    match = json.loads((data_root / "match" / "poc_match.json").read_text(encoding="utf-8"))
    unit_index = {}
    for race in roster["races"]:
        for unit in race["units"]:
            unit_index[unit["id"]] = unit
    building_index = {building["id"]: building for building in match["buildings"]}

    generated = [
        ("resource", None, "loam_bed", build_loam_bed, "Loam Bed resource node"),
        ("resource", None, "hearthwell", build_hearthwell, "Hearthwell Lumen resource node"),
        ("unit", "earthans.artisan", "units/earthans_artisan", build_earthans_artisan, "Earthans worker"),
        ("unit", "choir.forager", "units/choir_forager", build_choir_forager, "Choir worker"),
        ("unit", "rorgh.pilgrim", "units/rorgh_pilgrim", build_rorgh_pilgrim, "Rorgh worker"),
        ("unit", "unwritten.draughtsman", "units/unwritten_draughtsman", build_unwritten_draughtsman, "Unwritten worker"),
        ("building", "earthans.chancery", "buildings/earthans_chancery", build_earthans_chancery, "Earthans headquarters"),
        ("building", "choir.hearthroot", "buildings/choir_hearthroot", build_choir_hearthroot, "Choir headquarters"),
        ("building", "rorgh.reliquary", "buildings/rorgh_reliquary", build_rorgh_reliquary, "Rorgh headquarters"),
        ("building", "unwritten.scriptorium", "buildings/unwritten_scriptorium", build_unwritten_scriptorium, "Unwritten headquarters"),
    ]
    generated_groups = [(kind, game_id, model_id, builder, purpose) for kind, game_id, model_id, builder, purpose in generated]
    special_units = {
        "earthans.artisan", "choir.forager", "rorgh.pilgrim", "unwritten.draughtsman"
    }
    special_buildings = {
        "earthans.chancery", "choir.hearthroot", "rorgh.reliquary", "unwritten.scriptorium"
    }
    for race in roster["races"]:
        for unit in race["units"]:
            if unit["id"] in special_units:
                continue
            sanitized = unit["id"].replace(".", "_")
            generated_groups.append((
                "unit",
                unit["id"],
                f"units/{sanitized}",
                (lambda u=unit, r=race["id"]: build_generic_unit(u["id"], u, r)),
                f"{race['name']} {unit['name']}",
            ))
    for building in match["buildings"]:
        if building["id"] in special_buildings:
            continue
        sanitized = building["id"].replace(".", "_")
        generated_groups.append((
            "building",
            building["id"],
            f"buildings/{sanitized}",
            (lambda b=building: build_building_variant(b["race"], b["id"].split(".", 1)[1], b["radius"], b["role"])),
            f"{b['name'] if False else building['name']} ({building['role']})",
        ))

    for kind, game_id, model_id, builder, purpose in generated_groups:
        if kind == "unit" and game_id not in unit_index:
            raise SystemExit(f"missing unit definition for imported model: {game_id}")
        if kind == "building" and game_id not in building_index:
            raise SystemExit(f"missing building definition for imported model: {game_id}")
        text = builder()
        text = apply_animations_to_gltf_text(text)
        raw = text.encode("utf-8")
        path = data_root / "assets" / "models" / f"{model_id}.gltf"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(raw)
        doc = json.loads(text)
        accessors = doc["accessors"]
        triangles = 0
        for mesh in doc["meshes"]:
            for primitive in mesh["primitives"]:
                indices_accessor = accessors[primitive["indices"]]
                triangles += indices_accessor["count"] // 3
        entries.append({
            "id": model_id.replace("/", "_"),
            "kind": kind,
            "gameId": game_id,
            "file": f"models/{model_id}.gltf",
            "purpose": purpose,
            "gltfVersion": doc["asset"]["version"],
            "nodes": len(doc["nodes"]),
            "meshes": len(doc["meshes"]),
            "materials": len(doc["materials"]),
            "triangles": triangles,
            "animations": len(CLIP_NAMES),
            "animationClips": list(CLIP_NAMES),
            "sha256": sha256_bytes(raw),
        })
    return entries


def main():
    parser = argparse.ArgumentParser(description="Generate Vibecraft original glTF/portrait/audio assets.")
    parser.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / "data"), help="Data root (default: ../data)")
    args = parser.parse_args()
    data_root = Path(args.data).resolve()
    models = build_models(data_root)
    portraits = build_portraits(data_root)
    audio = build_audio(data_root)
    manifest = {
        "schemaVersion": 1,
        "license": LICENSE,
        "author": AUTHOR,
        "generator": GENERATOR,
        "note": "Original deterministic asset pack generated by Vibecraft contributors from source code; no third-party assets.",
        "models": models,
        "portraits": portraits,
        "audio": audio,
    }
    manifest_path = data_root / "assets" / "manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(
        f"generated original assets: models={len(models)} portraits={len(portraits)} audio={len(audio)} "
        f"manifest={manifest_path} sha256={sha256_bytes(manifest_path.read_bytes())}"
    )


if __name__ == "__main__":
    main()
