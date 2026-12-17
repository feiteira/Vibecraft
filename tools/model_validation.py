#!/usr/bin/env python3
"""Deterministic glTF/GLB analyzer and spec validator for Vibecraft 3D assets.

Dependencies: Python stdlib only (deterministic math, no external libraries).
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
import math
import struct
import sys
import urllib.parse
from pathlib import Path

GLB_MAGIC = b"glTF"
CHUNK_JSON = 0x4E4F534A
CHUNK_BIN = 0x004E4942
MAX_TRIANGLES = 10000
REQUIRED_CLIPS = ("idle", "move", "attack", "cast", "death")

COMPONENT_SIZES = {
    5120: 1,  # BYTE
    5121: 1,  # UNSIGNED_BYTE
    5122: 2,  # SHORT
    5123: 2,  # UNSIGNED_SHORT
    5125: 4,  # UNSIGNED_INT
    5126: 4,  # FLOAT
}

TYPE_COMPONENTS = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
    "MAT2": 4,
    "MAT3": 9,
    "MAT4": 16,
}


class ModelParseError(ValueError):
    """Raised when a glTF/GLB file is structurally malformed."""


def _require(condition: bool, message: str) -> None:
    if not condition:
        raise ModelParseError(message)


def parse_glb(data: bytes):
    """Parse a GLB container into (json_document, bin_chunk_or_None)."""
    _require(len(data) >= 20, "GLB file is too small (< 20 bytes).")
    magic, version, length = struct.unpack_from("<4sII", data, 0)
    _require(magic == GLB_MAGIC, "GLB magic must be 'glTF'.")
    _require(version == 2, f"GLB version must be 2 (found {version}).")
    _require(length == len(data), f"GLB header length {length} does not match file length {len(data)}.")
    offset = 12
    chunks: list[tuple[int, bytes]] = []
    while offset < len(data):
        _require(offset + 8 <= len(data), "GLB chunk header is truncated.")
        chunk_len, chunk_type = struct.unpack_from("<II", data, offset)
        _require(chunk_len > 0 or chunk_type != CHUNK_JSON, "GLB JSON chunk is empty.")
        _require(offset + 8 + chunk_len <= len(data), "GLB chunk extends past end of file.")
        chunks.append((chunk_type, data[offset + 8: offset + 8 + chunk_len]))
        offset += 8 + chunk_len
    _require(len(chunks) > 0, "GLB contains no chunks.")
    first_type, first_payload = chunks[0]
    _require(first_type == CHUNK_JSON, "GLB first chunk must be JSON.")
    json_bytes = first_payload.rstrip(b"\x00 \t\r\n")
    try:
        doc = json.loads(json_bytes.decode("utf-8"))
    except Exception as exc:  # noqa: BLE001
        raise ModelParseError(f"GLB JSON chunk is invalid: {exc}") from exc
    _require(isinstance(doc, dict), "glTF JSON root must be an object.")
    bin_chunk = None
    bin_seen = False
    for chunk_type, payload in chunks[1:]:
        if chunk_type == CHUNK_BIN:
            _require(not bin_seen, "GLB contains multiple BIN chunks.")
            bin_chunk = payload
            bin_seen = True
    return doc, bin_chunk


def read_gltf(path: Path | str):
    """Read .glb or .gltf into (doc, bin_chunk, raw_bytes, format)."""
    path = Path(path)
    _require(path.exists(), f"Model file does not exist: {path}")
    raw = path.read_bytes()
    is_glb = raw[:4] == GLB_MAGIC or path.suffix.lower() == ".glb"
    if is_glb:
        doc, bin_chunk = parse_glb(raw)
        return doc, bin_chunk, raw, "glb"
    try:
        text = raw.decode("utf-8-sig")
        doc = json.loads(text)
    except Exception as exc:  # noqa: BLE001
        raise ModelParseError(f"glTF JSON is invalid: {exc}") from exc
    _require(isinstance(doc, dict), "glTF JSON root must be an object.")
    return doc, None, raw, "gltf"


def _decode_data_uri(uri: str) -> tuple[bytes, str | None]:
    _require(uri.startswith("data:"), "Not a data URI.")
    header, sep, payload = uri[5:].partition(",")
    _require(bool(sep), "Data URI is missing a comma separator.")
    mime = header.split(";")[0] or None
    if ";base64" in header.split(";")[1:]:
        try:
            data = base64.b64decode(payload, validate=True)
        except Exception as exc:  # noqa: BLE001
            raise ModelParseError(f"Invalid base64 data URI: {exc}") from exc
    else:
        data = urllib.parse.unquote_to_bytes(payload)
    return data, mime


def _resolve_external(uri: str, base_dir: Path) -> bytes:
    rel = urllib.parse.unquote(uri)
    target = (base_dir / rel).resolve()
    _require(target.exists(), f"External asset '{uri}' is missing.")
    return target.read_bytes()


def _resolve_buffers(doc: dict, bin_chunk: bytes | None, base_dir: Path, fmt: str) -> list[bytes]:
    buffers = doc.get("buffers")
    _require(isinstance(buffers, list) and len(buffers) > 0, "glTF must contain at least one buffer.")
    resolved: list[bytes] = []
    for index, buffer in enumerate(buffers):
        _require(isinstance(buffer, dict), f"Buffer {index} must be an object.")
        byte_length = buffer.get("byteLength")
        _require(isinstance(byte_length, int) and byte_length >= 0, f"Buffer {index} byteLength is invalid.")
        uri = buffer.get("uri")
        if uri is None:
            _require(fmt == "glb" and index == 0, f"Buffer {index} is missing uri.")
            _require(bin_chunk is not None, "GLB buffer 0 has no uri and no BIN chunk.")
            _require(len(bin_chunk) >= byte_length, "GLB BIN chunk is smaller than buffer 0 byteLength.")
            resolved.append(bin_chunk[:byte_length])
            continue
        _require(isinstance(uri, str) and uri != "", f"Buffer {index} uri must be a string.")
        if uri.startswith("data:"):
            data, _ = _decode_data_uri(uri)
        else:
            data = _resolve_external(uri, base_dir)
        _require(len(data) >= byte_length, f"Buffer {index} data is smaller than byteLength {byte_length}.")
        resolved.append(data[:byte_length])
    return resolved


def _validate_views_and_accessors(doc: dict, buffers: list[bytes]) -> list[dict]:
    accessors = doc.get("accessors")
    _require(isinstance(accessors, list) and len(accessors) > 0, "glTF must contain accessors.")
    buffer_views = doc.get("bufferViews", [])
    _require(isinstance(buffer_views, list), "glTF bufferViews must be an array.")
    for index, view in enumerate(buffer_views):
        _require(isinstance(view, dict), f"bufferView {index} must be an object.")
        buf_idx = view.get("buffer")
        _require(isinstance(buf_idx, int) and 0 <= buf_idx < len(buffers), f"bufferView {index} buffer index is out of range.")
        byte_offset = view.get("byteOffset", 0)
        byte_length = view.get("byteLength")
        _require(isinstance(byte_offset, int) and byte_offset >= 0, f"bufferView {index} byteOffset is invalid.")
        _require(isinstance(byte_length, int) and byte_length > 0, f"bufferView {index} byteLength is invalid.")
        _require(byte_offset + byte_length <= len(buffers[buf_idx]), f"bufferView {index} exceeds buffer {buf_idx} bounds.")
        byte_stride = view.get("byteStride")
        if byte_stride is not None:
            _require(isinstance(byte_stride, int) and 4 <= byte_stride <= 252, f"bufferView {index} byteStride is invalid.")

    for index, accessor in enumerate(accessors):
        _require(isinstance(accessor, dict), f"Accessor {index} must be an object.")
        component_type = accessor.get("componentType")
        _require(component_type in COMPONENT_SIZES, f"Accessor {index} componentType is invalid.")
        acc_type = accessor.get("type")
        _require(acc_type in TYPE_COMPONENTS, f"Accessor {index} type is invalid.")
        count = accessor.get("count")
        _require(isinstance(count, int) and count > 0, f"Accessor {index} count is invalid.")
        view_idx = accessor.get("bufferView")
        _require(isinstance(view_idx, int), f"Accessor {index} is missing bufferView.")
        _require(0 <= view_idx < len(buffer_views), f"Accessor {index} bufferView index is out of range.")
        view = buffer_views[view_idx]
        elem_size = COMPONENT_SIZES[component_type] * TYPE_COMPONENTS[acc_type]
        byte_offset = accessor.get("byteOffset", 0)
        _require(isinstance(byte_offset, int) and byte_offset >= 0, f"Accessor {index} byteOffset is invalid.")
        stride = view.get("byteStride")
        if stride is None:
            needed = byte_offset + elem_size * count
        else:
            needed = byte_offset + stride * (count - 1) + elem_size
        _require(needed <= view["byteLength"], f"Accessor {index} data exceeds bufferView {view_idx} bounds.")
    return accessors


def _image_dimensions(data: bytes, mime: str | None) -> tuple[int | None, int | None, str | None]:
    if data.startswith(b"\x89PNG\r\n\x1a\n") and len(data) >= 24:
        width, height = struct.unpack_from(">II", data, 16)
        return width, height, "image/png"
    if data.startswith(b"\xff\xd8"):
        pos = 2
        while pos + 4 <= len(data):
            if data[pos] != 0xFF:
                pos += 1
                continue
            marker = data[pos + 1]
            pos += 2
            if marker in (0xD8, 0xD9) or 0xD0 <= marker <= 0xD7:
                continue
            if pos + 2 > len(data):
                break
            seg_len = struct.unpack_from(">H", data, pos)[0]
            if seg_len < 2 or pos + seg_len > len(data):
                break
            if marker in (0xC0, 0xC1, 0xC2, 0xC3, 0xC5, 0xC6, 0xC7, 0xC9, 0xCA, 0xCB, 0xCD, 0xCE, 0xCF):
                if pos + 7 <= len(data):
                    height, width = struct.unpack_from(">HH", data, pos + 3)
                    return width, height, "image/jpeg"
                break
            pos += seg_len
        return None, None, "image/jpeg"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return None, None, "image/webp"
    return None, None, mime


def _image_metadata(doc: dict, buffers: list[bytes], base_dir: Path) -> list[dict]:
    images = doc.get("images", [])
    _require(isinstance(images, list), "glTF images must be an array.")
    buffer_views = doc.get("bufferViews", [])
    results: list[dict] = []
    for index, image in enumerate(images):
        _require(isinstance(image, dict), f"Image {index} must be an object.")
        uri = image.get("uri")
        data: bytes | None = None
        embedded = False
        mime = image.get("mimeType")
        if uri is not None:
            _require(isinstance(uri, str) and uri != "", f"Image {index} uri is invalid.")
            if uri.startswith("data:"):
                data, data_mime = _decode_data_uri(uri)
                embedded = True
                mime = mime or data_mime
            else:
                data = _resolve_external(uri, base_dir)
                embedded = False
        elif "bufferView" in image:
            view_idx = image.get("bufferView")
            _require(isinstance(view_idx, int) and 0 <= view_idx < len(buffer_views), f"Image {index} bufferView index is out of range.")
            view = buffer_views[view_idx]
            buf = buffers[view["buffer"]]
            start = view.get("byteOffset", 0)
            data = buf[start:start + view["byteLength"]]
            embedded = True
        else:
            raise ModelParseError(f"Image {index} has neither uri nor bufferView.")
        _require(data is not None, f"Image {index} has no data.")
        width, height, detected_mime = _image_dimensions(data, mime)
        results.append({
            "index": index,
            "embedded": embedded,
            "width": width,
            "height": height,
            "mimeType": detected_mime or mime or "application/octet-stream",
            "bytes": len(data),
        })
    return results


def _quat_matrix(q) -> list[list[float]]:
    x, y, z, w = [float(v) for v in q]
    n = math.sqrt(x * x + y * y + z * z + w * w)
    if n > 0:
        x, y, z, w = x / n, y / n, z / n, w / n
    return [
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 0.0],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 0.0],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y), 0.0],
        [0.0, 0.0, 0.0, 1.0],
    ]


def _node_local_matrix(node: dict) -> list[list[float]]:
    if "matrix" in node:
        m = [float(v) for v in node["matrix"]]
        _require(len(m) == 16, "Node matrix must have 16 elements.")
        # glTF matrices are column-major.
        return [[m[0], m[4], m[8], m[12]],
                [m[1], m[5], m[9], m[13]],
                [m[2], m[6], m[10], m[14]],
                [m[3], m[7], m[11], m[15]]]
    t = [float(v) for v in node.get("translation", [0.0, 0.0, 0.0])]
    r = node.get("rotation", [0.0, 0.0, 0.0, 1.0])
    s = [float(v) for v in node.get("scale", [1.0, 1.0, 1.0])]
    rm = _quat_matrix(r)
    m = [[0.0] * 4 for _ in range(4)]
    for i in range(3):
        for j in range(3):
            m[i][j] = rm[i][j] * s[j]
        m[i][3] = t[i]
    m[3][3] = 1.0
    return m


def _mat_mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def _mat_vec(m, v):
    x, y, z = v
    return [
        m[0][0] * x + m[0][1] * y + m[0][2] * z + m[0][3],
        m[1][0] * x + m[1][1] * y + m[1][2] * z + m[1][3],
        m[2][0] * x + m[2][1] * y + m[2][2] * z + m[2][3],
    ]


def _compute_bounds(doc: dict, accessors: list[dict]) -> dict:
    nodes = doc.get("nodes", [])
    _require(isinstance(nodes, list) and len(nodes) > 0, "glTF must contain at least one node.")
    meshes = doc.get("meshes", [])
    _require(isinstance(meshes, list) and len(meshes) > 0, "glTF must contain at least one mesh.")
    parent: dict[int, int] = {}
    for i, node in enumerate(nodes):
        _require(isinstance(node, dict), f"Node {i} must be an object.")
        children = node.get("children", [])
        _require(isinstance(children, list), f"Node {i} children must be an array.")
        for child in children:
            _require(isinstance(child, int) and 0 <= child < len(nodes), f"Node {i} child index is out of range.")
            _require(child not in parent, f"Node {child} has multiple parents.")
            parent[child] = i

    world_cache: dict[int, list[list[float]]] = {}
    visiting: set[int] = set()

    def world_matrix(index: int):
        if index in world_cache:
            return world_cache[index]
        _require(index not in visiting, "Node hierarchy contains a cycle.")
        visiting.add(index)
        local = _node_local_matrix(nodes[index])
        if index in parent:
            wm = _mat_mul(world_matrix(parent[index]), local)
        else:
            wm = local
        visiting.discard(index)
        world_cache[index] = wm
        return wm

    min_v = [math.inf, math.inf, math.inf]
    max_v = [-math.inf, -math.inf, -math.inf]
    found = False
    for node_index, node in enumerate(nodes):
        if "mesh" not in node:
            continue
        mesh_index = node["mesh"]
        _require(isinstance(mesh_index, int) and 0 <= mesh_index < len(meshes), f"Node {node_index} mesh index is out of range.")
        mesh = meshes[mesh_index]
        primitives = mesh.get("primitives")
        _require(isinstance(primitives, list) and len(primitives) > 0, f"Mesh {mesh_index} has no primitives.")
        wm = world_matrix(node_index)
        for primitive in primitives:
            attrs = primitive.get("attributes", {})
            pos_idx = attrs.get("POSITION")
            if pos_idx is None:
                continue
            _require(isinstance(pos_idx, int) and 0 <= pos_idx < len(accessors), "POSITION accessor index is out of range.")
            accessor = accessors[pos_idx]
            amin = accessor.get("min")
            amax = accessor.get("max")
            _require(isinstance(amin, list) and len(amin) >= 3 and isinstance(amax, list) and len(amax) >= 3,
                     f"POSITION accessor {pos_idx} is missing min/max bounds.")
            for xi in (amin[0], amax[0]):
                for yi in (amin[1], amax[1]):
                    for zi in (amin[2], amax[2]):
                        p = _mat_vec(wm, (xi, yi, zi))
                        for k in range(3):
                            min_v[k] = min(min_v[k], p[k])
                            max_v[k] = max(max_v[k], p[k])
            found = True
    _require(found, "glTF contains no rendered mesh geometry.")
    size = [max_v[k] - min_v[k] for k in range(3)]
    center = [(max_v[k] + min_v[k]) * 0.5 for k in range(3)]
    return {
        "min": [round(v, 4) for v in min_v],
        "max": [round(v, 4) for v in max_v],
        "size": [round(v, 4) for v in size],
        "center": [round(v, 4) for v in center],
    }


def analyze_model(path: Path | str) -> dict:
    path = Path(path)
    doc, bin_chunk, raw, fmt = read_gltf(path)
    base_dir = path.parent
    asset = doc.get("asset")
    _require(isinstance(asset, dict) and isinstance(asset.get("version"), str), "glTF asset.version is missing.")
    _require(asset["version"].startswith("2."), "glTF asset.version must be 2.x.")
    buffers = _resolve_buffers(doc, bin_chunk, base_dir, fmt)
    accessors = _validate_views_and_accessors(doc, buffers)
    nodes = doc.get("nodes", [])
    _require(isinstance(nodes, list) and len(nodes) > 0, "glTF must contain at least one node.")
    meshes = doc.get("meshes", [])
    _require(isinstance(meshes, list) and len(meshes) > 0, "glTF must contain at least one mesh.")
    materials = doc.get("materials", [])
    _require(isinstance(materials, list), "glTF materials must be an array.")
    textures = doc.get("textures", [])
    _require(isinstance(textures, list), "glTF textures must be an array.")
    images = _image_metadata(doc, buffers, base_dir)
    for index, texture in enumerate(textures):
        _require(isinstance(texture, dict), f"Texture {index} must be an object.")
        if "source" in texture:
            source = texture["source"]
            _require(isinstance(source, int) and 0 <= source < len(images), f"Texture {index} source image index is out of range.")

    material_names: list[str] = []
    textured_material_names: list[str] = []
    for index, material in enumerate(materials):
        _require(isinstance(material, dict), f"Material {index} must be an object.")
        name = material.get("name", f"material_{index}")
        material_names.append(str(name))
        pbr = material.get("pbrMetallicRoughness", {})
        _require(isinstance(pbr, dict), f"Material {index} pbrMetallicRoughness must be an object.")
        uses_texture = False
        for key in ("baseColorTexture", "metallicRoughnessTexture"):
            info = pbr.get(key)
            if isinstance(info, dict):
                tex_idx = info.get("index")
                _require(isinstance(tex_idx, int) and 0 <= tex_idx < len(textures), f"Material {index} {key} index is out of range.")
                uses_texture = True
        for key in ("normalTexture", "occlusionTexture", "emissiveTexture"):
            info = material.get(key)
            if isinstance(info, dict):
                tex_idx = info.get("index")
                _require(isinstance(tex_idx, int) and 0 <= tex_idx < len(textures), f"Material {index} {key} index is out of range.")
                uses_texture = True
        if uses_texture:
            textured_material_names.append(str(name))

    triangles = 0
    primitives_count = 0
    primitives_without_uv = 0
    for mesh_index, mesh in enumerate(meshes):
        _require(isinstance(mesh, dict), f"Mesh {mesh_index} must be an object.")
        primitives = mesh.get("primitives")
        _require(isinstance(primitives, list) and len(primitives) > 0, f"Mesh {mesh_index} has no primitives.")
        for primitive in primitives:
            _require(isinstance(primitive, dict), f"Mesh {mesh_index} primitive must be an object.")
            mode = primitive.get("mode", 4)
            _require(mode == 4, f"Mesh {mesh_index} primitive mode must be triangles (4).")
            attrs = primitive.get("attributes")
            _require(isinstance(attrs, dict), f"Mesh {mesh_index} primitive is missing attributes.")
            pos_idx = attrs.get("POSITION")
            _require(isinstance(pos_idx, int) and 0 <= pos_idx < len(accessors), f"Mesh {mesh_index} POSITION accessor is invalid.")
            _require(accessors[pos_idx].get("type") == "VEC3", f"Mesh {mesh_index} POSITION accessor must be VEC3.")
            primitives_count += 1
            if "TEXCOORD_0" not in attrs:
                primitives_without_uv += 1
            else:
                uv_idx = attrs["TEXCOORD_0"]
                _require(isinstance(uv_idx, int) and 0 <= uv_idx < len(accessors), f"Mesh {mesh_index} TEXCOORD_0 accessor is invalid.")
            if "indices" in primitive:
                idx_acc_idx = primitive["indices"]
                _require(isinstance(idx_acc_idx, int) and 0 <= idx_acc_idx < len(accessors), f"Mesh {mesh_index} indices accessor is invalid.")
                _require(accessors[idx_acc_idx].get("type") == "SCALAR", f"Mesh {mesh_index} indices accessor must be SCALAR.")
                triangles += accessors[idx_acc_idx]["count"] // 3
            else:
                triangles += accessors[pos_idx]["count"] // 3
            if "material" in primitive:
                mat_idx = primitive["material"]
                _require(isinstance(mat_idx, int) and 0 <= mat_idx < len(materials), f"Mesh {mesh_index} material index is out of range.")

    animations = doc.get("animations", [])
    _require(isinstance(animations, list), "glTF animations must be an array.")
    animation_clips: list[str] = []
    animation_channels: dict[str, int] = {}
    animation_samplers: dict[str, int] = {}
    for anim_index, animation in enumerate(animations):
        _require(isinstance(animation, dict), f"Animation {anim_index} must be an object.")
        name = str(animation.get("name", f"animation_{anim_index}"))
        channels = animation.get("channels", [])
        samplers = animation.get("samplers", [])
        _require(isinstance(channels, list) and isinstance(samplers, list), f"Animation {anim_index} channels/samplers must be arrays.")
        for sampler in samplers:
            _require(isinstance(sampler, dict), f"Animation {anim_index} sampler must be an object.")
            _require(isinstance(sampler.get("input"), int) and 0 <= sampler["input"] < len(accessors), f"Animation {anim_index} sampler input accessor is invalid.")
            _require(isinstance(sampler.get("output"), int) and 0 <= sampler["output"] < len(accessors), f"Animation {anim_index} sampler output accessor is invalid.")
        for channel in channels:
            _require(isinstance(channel, dict), f"Animation {anim_index} channel must be an object.")
            sampler_idx = channel.get("sampler")
            _require(isinstance(sampler_idx, int) and 0 <= sampler_idx < len(samplers), f"Animation {anim_index} channel sampler index is out of range.")
            target = channel.get("target")
            _require(isinstance(target, dict), f"Animation {anim_index} channel target is missing.")
            node_idx = target.get("node")
            if node_idx is not None:
                _require(isinstance(node_idx, int) and 0 <= node_idx < len(nodes), f"Animation {anim_index} channel node index is out of range.")
            _require(isinstance(target.get("path"), str) and target["path"] in ("translation", "rotation", "scale", "weights"),
                     f"Animation {anim_index} channel path is invalid.")
        animation_clips.append(name)
        animation_channels[name] = animation_channels.get(name, 0) + len(channels)
        animation_samplers[name] = animation_samplers.get(name, 0) + len(samplers)

    bounds = _compute_bounds(doc, accessors)
    texture_resolution = 0
    for image in images:
        for dim in (image.get("width"), image.get("height")):
            if isinstance(dim, int):
                texture_resolution = max(texture_resolution, dim)
    return {
        "format": fmt,
        "gltfVersion": asset["version"],
        "bytes": len(raw),
        "sha256": hashlib.sha256(raw).hexdigest(),
        "triangles": triangles,
        "nodes": len(nodes),
        "nodeNames": [str(node.get("name", f"node_{i}")) for i, node in enumerate(nodes)],
        "meshes": len(meshes),
        "primitives": primitives_count,
        "primitivesWithoutUv": primitives_without_uv,
        "materials": len(materials),
        "materialNames": material_names,
        "texturedMaterialNames": textured_material_names,
        "images": images,
        "textureCount": len(textures),
        "textureResolution": texture_resolution,
        "animations": len(animations),
        "animationClips": animation_clips,
        "animationChannels": animation_channels,
        "animationSamplers": animation_samplers,
        "bounds": bounds,
    }


def validate_model_against_spec(model_path: Path | str, spec: dict, require_all_clips: bool = True) -> list[str]:
    try:
        model = analyze_model(model_path)
    except (ModelParseError, OSError, ValueError, KeyError) as exc:
        return [f"parse error: {exc}"]
    errors: list[str] = []
    spec3d = spec.get("model3d", {}) if isinstance(spec, dict) else {}
    budget = spec3d.get("triangleBudget", MAX_TRIANGLES)
    if not isinstance(budget, int):
        budget = MAX_TRIANGLES
    triangles = model["triangles"]
    if triangles <= 0:
        errors.append(f"triangle count must be > 0 (got {triangles}).")
    if triangles > MAX_TRIANGLES:
        errors.append(f"triangle count {triangles} exceeds hard cap {MAX_TRIANGLES}.")
    if triangles > budget:
        errors.append(f"triangle count {triangles} exceeds spec budget {budget}.")
    node_names = set(model["nodeNames"])
    for name in spec3d.get("requiredNodes", []):
        if name not in node_names:
            errors.append(f"required node '{name}' is missing.")
    material_names = set(model["materialNames"])
    for name in spec3d.get("requiredMaterials", []):
        if name not in material_names:
            errors.append(f"required material '{name}' is missing.")
    entity_kind = spec.get("entityKind", "")
    if entity_kind in ("unit", "building", "addon"):
        if not any(name.startswith("Owner") for name in model["materialNames"]):
            errors.append("units/buildings/addons must define at least one Owner* material.")
    if model["primitivesWithoutUv"] > 0:
        errors.append(f"{model['primitivesWithoutUv']} primitive(s) are missing TEXCOORD_0.")
    images = model["images"]
    if len(images) < 1:
        errors.append("model must embed at least one texture image.")
    for image in images:
        if not image["embedded"]:
            errors.append(f"image {image['index']} is not embedded.")
    if not model["texturedMaterialNames"]:
        errors.append("at least one material must reference a texture.")
    spec_res = spec3d.get("textureResolution", 0)
    if not isinstance(spec_res, int) or spec_res <= 0:
        spec_res = 512
    min_resolution = max(512, min(spec_res, 1024))
    if model["textureResolution"] < min_resolution:
        errors.append(f"largest texture {model['textureResolution']} is below required minimum {min_resolution}.")
    if require_all_clips:
        for clip in REQUIRED_CLIPS:
            if clip not in model["animationClips"]:
                errors.append(f"required animation clip '{clip}' is missing.")
                continue
            if model["animationChannels"].get(clip, 0) <= 0:
                errors.append(f"animation clip '{clip}' has no channels.")
            if model["animationSamplers"].get(clip, 0) <= 0:
                errors.append(f"animation clip '{clip}' has no samplers.")
    else:
        for clip in spec3d.get("plannedClips", []):
            if clip not in model["animationClips"]:
                errors.append(f"planned animation clip '{clip}' is missing.")
    bounds = model["bounds"]
    min_y = bounds["min"][1]
    max_y = bounds["max"][1]
    center_x = bounds["center"][0]
    center_z = bounds["center"][2]
    if min_y < -0.35:
        errors.append(f"bounds minY {min_y} is below -0.35.")
    if min_y > 0.30:
        errors.append(f"bounds minY {min_y} is above 0.30.")
    if max_y < 0.15:
        errors.append(f"bounds maxY {max_y} is below 0.15.")
    if abs(center_x) > 0.75:
        errors.append(f"bounds centerX {center_x} is outside ±0.75.")
    if abs(center_z) > 0.75:
        errors.append(f"bounds centerZ {center_z} is outside ±0.75.")
    return errors


def manifest_fields_from_meta(meta: dict) -> dict:
    model = meta.get("model") if isinstance(meta.get("model"), dict) else meta
    return {
        "gltfVersion": model["gltfVersion"],
        "bytes": model["bytes"],
        "nodes": model["nodes"],
        "meshes": model["meshes"],
        "materials": model["materials"],
        "triangles": model["triangles"],
        "animations": model["animations"],
        "animationClips": list(model["animationClips"]),
        "textureResolution": model["textureResolution"],
        "bounds": model["bounds"],
        "sha256": model["sha256"],
    }


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="Analyze/validate glTF or GLB models against a Vibecraft spec.")
    parser.add_argument("model", help="Path to .glb or .gltf model")
    parser.add_argument("--spec", help="Path to entity spec.json for validation")
    parser.add_argument("--json", action="store_true", help="Print JSON analysis")
    args = parser.parse_args(argv)
    try:
        model = analyze_model(args.model)
    except (ModelParseError, OSError, ValueError, KeyError) as exc:
        if args.json:
            print(json.dumps({"ok": False, "parseError": str(exc)}, indent=2))
        else:
            print(f"error: {exc}", file=sys.stderr)
        return 2
    errors: list[str] = []
    if args.spec:
        try:
            spec = json.loads(Path(args.spec).read_text(encoding="utf-8"))
        except Exception as exc:  # noqa: BLE001
            print(f"error: could not read spec: {exc}", file=sys.stderr)
            return 2
        errors = validate_model_against_spec(args.model, spec, require_all_clips=True)
    output = {
        "ok": len(errors) == 0,
        "errors": errors,
        "model": model,
    }
    if args.json:
        print(json.dumps(output, indent=2))
    else:
        b = model["bounds"]
        print(
            f"{Path(args.model).name}: {model['format']} {model['gltfVersion']} tris={model['triangles']} "
            f"nodes={model['nodes']} meshes={model['meshes']} materials={model['materials']} "
            f"clips={','.join(model['animationClips'])} texRes={model['textureResolution']} "
            f"bounds=({b['size'][0]} x {b['size'][1]} x {b['size'][2]}) sha256={model['sha256'][:12]}..."
        )
        if args.spec:
            if errors:
                print("validation FAILED:")
                for error in errors:
                    print(f"  - {error}")
            else:
                print("validation OK")
    if not args.spec:
        return 0
    return 0 if not errors else 1


if __name__ == "__main__":
    raise SystemExit(main())
