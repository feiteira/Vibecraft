#!/usr/bin/env python3
"""Adds lightweight rigged animation clips to Vibecraft's procedural glTF models.

The source models are embedded-buffer glTF 2.0 JSON documents. This module appends
five standard clips (`idle`, `move`, `attack`, `cast`, `death`) that animate the
existing named nodes (`LegL`, `LegR`, `WingL`, `WingR`, `Spin`, `SpinInner`, `Glow`,
`Muzzle`, `HaloRing`) plus a root transform fallback. No third-party dependencies.

The output remains deterministic: calling `apply_animations_to_gltf_text` twice on
the same file returns the document unchanged if matching clips already exist.
"""
from __future__ import annotations

import base64
import json
import math
import struct
from typing import Any

CLIP_NAMES = ("idle", "move", "attack", "cast", "death")


def _quat_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    )


def _quat_axis_angle(axis, angle):
    half = angle * 0.5
    s = math.sin(half)
    return (axis[0] * s, axis[1] * s, axis[2] * s, math.cos(half))


def _quat_x(angle):
    return _quat_axis_angle((1.0, 0.0, 0.0), angle)


def _quat_y(angle):
    return _quat_axis_angle((0.0, 1.0, 0.0), angle)


def _quat_z(angle):
    return _quat_axis_angle((0.0, 0.0, 1.0), angle)


def _normalize_quat(q):
    length = math.sqrt(sum(c * c for c in q))
    if length <= 1e-8:
        return (0.0, 0.0, 0.0, 1.0)
    return tuple(c / length for c in q)


class _Animator:
    def __init__(self, doc: dict[str, Any]):
        self.doc = doc
        self.buffer = bytearray(base64.b64decode(doc["buffers"][0]["uri"].split(",", 1)[1]))
        self.accessors = doc["accessors"]
        self.buffer_views = doc["bufferViews"]
        self.nodes = doc["nodes"]
        self.node_index = {node.get("name"): i for i, node in enumerate(self.nodes)}
        self.animations: list[dict[str, Any]] = []

    def _append_floats(self, values: list[float], component_count: int, accessor_type: str, time_range=None):
        while len(self.buffer) % 4:
            self.buffer.append(0)
        offset = len(self.buffer)
        for value in values:
            self.buffer.extend(struct.pack("<f", value))
        self.buffer_views.append({
            "buffer": 0,
            "byteOffset": offset,
            "byteLength": len(values) * 4,
        })
        accessor = {
            "bufferView": len(self.buffer_views) - 1,
            "componentType": 5126,
            "count": len(values) // component_count,
            "type": accessor_type,
        }
        if time_range is not None:
            accessor["min"] = [time_range[0]]
            accessor["max"] = [time_range[1]]
        self.accessors.append(accessor)
        return len(self.accessors) - 1

    def add_rotation_channel(self, channels, samplers, node_name, times, angle_fn, axis="x"):
        node = self.node_index.get(node_name)
        if node is None:
            return False
        base = tuple(self.nodes[node].get("rotation", (0.0, 0.0, 0.0, 1.0)))
        values: list[float] = []
        for t in times:
            angle = angle_fn(t)
            if axis == "x":
                delta = _quat_x(angle)
            elif axis == "y":
                delta = _quat_y(angle)
            else:
                delta = _quat_z(angle)
            q = _normalize_quat(_quat_mul(base, delta))
            values.extend(q)
        sampler_index = len(samplers)
        samplers.append({
            "input": self._append_floats(list(times), 1, "SCALAR", (times[0], times[-1])),
            "output": self._append_floats(values, 4, "VEC4"),
            "interpolation": "LINEAR",
        })
        channels.append({"sampler": sampler_index, "target": {"node": node, "path": "rotation"}})
        return True

    def add_scale_channel(self, channels, samplers, node_name, times, scale_fn):
        node = self.node_index.get(node_name)
        if node is None:
            return False
        base = tuple(self.nodes[node].get("scale", (1.0, 1.0, 1.0)))
        values: list[float] = []
        for t in times:
            factor = scale_fn(t)
            values.extend((base[0] * factor, base[1] * factor, base[2] * factor))
        sampler_index = len(samplers)
        samplers.append({
            "input": self._append_floats(list(times), 1, "SCALAR", (times[0], times[-1])),
            "output": self._append_floats(values, 3, "VEC3"),
            "interpolation": "LINEAR",
        })
        channels.append({"sampler": sampler_index, "target": {"node": node, "path": "scale"}})
        return True

    def add_translation_channel(self, channels, samplers, node_name, times, offset_fn):
        node = self.node_index.get(node_name)
        if node is None:
            return False
        base = tuple(self.nodes[node].get("translation", (0.0, 0.0, 0.0)))
        values: list[float] = []
        for t in times:
            offset = offset_fn(t)
            values.extend((base[0] + offset[0], base[1] + offset[1], base[2] + offset[2]))
        sampler_index = len(samplers)
        samplers.append({
            "input": self._append_floats(list(times), 1, "SCALAR", (times[0], times[-1])),
            "output": self._append_floats(values, 3, "VEC3"),
            "interpolation": "LINEAR",
        })
        channels.append({"sampler": sampler_index, "target": {"node": node, "path": "translation"}})
        return True

    def root_node_name(self):
        scene = self.doc.get("scenes", [{}])[0]
        roots = scene.get("nodes") or []
        if roots:
            return self.nodes[roots[0]].get("name")
        return self.nodes[0].get("name") if self.nodes else None

    def build_clip(self, name, duration, channels_fn):
        channels: list[dict[str, Any]] = []
        samplers: list[dict[str, Any]] = []
        channels_fn(channels, samplers)
        if not channels:
            root = self.root_node_name()
            if root is not None:
                self.add_scale_channel(
                    channels,
                    samplers,
                    root,
                    [0.0, duration * 0.5, duration],
                    lambda t: 1.0 + 0.015 * math.sin(2.0 * math.pi * t / duration),
                )
        if not channels:
            return
        self.animations.append({"name": name, "channels": channels, "samplers": samplers})

    def finish(self) -> dict[str, Any]:
        self._build_all_clips()
        if self.animations:
            existing = [a for a in self.doc.get("animations", []) if a.get("name") not in CLIP_NAMES]
            self.doc["animations"] = existing + self.animations
        # Animated accessors share buffer 0; re-encode the updated binary.
        while len(self.buffer) % 4:
            self.buffer.append(0)
        self.doc["buffers"][0]["byteLength"] = len(self.buffer)
        self.doc["buffers"][0]["uri"] = (
            "data:application/octet-stream;base64," + base64.b64encode(bytes(self.buffer)).decode("ascii")
        )
        return self.doc

    def _build_all_clips(self):
        def idle(channels, samplers):
            t = [0.0, 0.5, 1.0, 1.5, 2.0]
            self.add_rotation_channel(channels, samplers, "LegL", t, lambda x: 0.035 * math.sin(math.pi * x), "x")
            self.add_rotation_channel(channels, samplers, "LegR", t, lambda x: -0.035 * math.sin(math.pi * x), "x")
            self.add_rotation_channel(channels, samplers, "WingL", t, lambda x: 0.14 * math.sin(math.pi * x), "z")
            self.add_rotation_channel(channels, samplers, "WingR", t, lambda x: -0.14 * math.sin(math.pi * x), "z")
            self.add_rotation_channel(channels, samplers, "Spin", t, lambda x: math.pi * x, "y")
            self.add_rotation_channel(channels, samplers, "SpinInner", t, lambda x: -math.pi * x, "y")
            self.add_rotation_channel(channels, samplers, "HaloRing", t, lambda x: 0.25 * math.sin(math.pi * x), "y")
            self.add_scale_channel(
                channels, samplers, "Glow", t,
                lambda x: 1.0 + 0.06 * math.sin(math.pi * x * 2.0),
            )

        def move(channels, samplers):
            t = [0.0, 0.2, 0.4, 0.6, 0.8]
            self.add_rotation_channel(channels, samplers, "LegL", t, lambda x: 0.55 * math.sin(2.0 * math.pi * x / 0.8), "x")
            self.add_rotation_channel(channels, samplers, "LegR", t, lambda x: -0.55 * math.sin(2.0 * math.pi * x / 0.8), "x")
            self.add_rotation_channel(channels, samplers, "WingL", t, lambda x: 0.42 * math.sin(2.0 * math.pi * x / 0.4), "z")
            self.add_rotation_channel(channels, samplers, "WingR", t, lambda x: -0.42 * math.sin(2.0 * math.pi * x / 0.4), "z")
            self.add_rotation_channel(channels, samplers, "Spin", t, lambda x: 2.0 * math.pi * x / 0.8, "y")
            self.add_rotation_channel(channels, samplers, "SpinInner", t, lambda x: -2.0 * math.pi * x / 0.8, "y")
            self.add_scale_channel(
                channels, samplers, "Glow", t,
                lambda x: 1.0 + 0.08 * abs(math.sin(2.0 * math.pi * x / 0.8)),
            )

        def attack(channels, samplers):
            t = [0.0, 0.15, 0.3, 0.45, 0.6]
            root = self.root_node_name()
            if root is not None:
                self.add_translation_channel(
                    channels, samplers, root, t,
                    lambda x: (0.0, 0.0, 0.10 * max(0.0, math.sin(math.pi * x / 0.3))),
                )
            self.add_rotation_channel(channels, samplers, "LegL", t, lambda x: 0.22 * math.sin(2.0 * math.pi * x / 0.3), "x")
            self.add_rotation_channel(channels, samplers, "LegR", t, lambda x: -0.22 * math.sin(2.0 * math.pi * x / 0.3), "x")
            self.add_scale_channel(
                channels, samplers, "Glow", t,
                lambda x: 1.0 + 0.16 * max(0.0, math.sin(math.pi * x / 0.3)),
            )
            self.add_scale_channel(
                channels, samplers, "Muzzle", t,
                lambda x: 1.0 + 0.40 * max(0.0, math.sin(math.pi * x / 0.2)),
            )
            self.add_rotation_channel(channels, samplers, "Spin", t, lambda x: 2.0 * math.pi * x / 0.6, "y")

        def cast(channels, samplers):
            t = [0.0, 0.25, 0.5, 0.75, 1.0]
            root = self.root_node_name()
            if root is not None:
                self.add_translation_channel(
                    channels, samplers, root, t,
                    lambda x: (0.0, 0.035 * math.sin(math.pi * x), 0.0),
                )
            self.add_rotation_channel(channels, samplers, "Spin", t, lambda x: 2.0 * math.pi * x, "y")
            self.add_rotation_channel(channels, samplers, "SpinInner", t, lambda x: -2.0 * math.pi * x, "y")
            self.add_scale_channel(
                channels, samplers, "Glow", t,
                lambda x: 1.0 + 0.20 * (0.5 + 0.5 * math.sin(2.0 * math.pi * x - math.pi * 0.5)),
            )
            self.add_rotation_channel(channels, samplers, "HaloRing", t, lambda x: 2.0 * math.pi * x, "y")

        def death(channels, samplers):
            t = [0.0, 0.3, 0.6]
            root = self.root_node_name()
            if root is not None:
                self.add_scale_channel(
                    channels, samplers, root, t,
                    lambda x: 1.0 if x <= 0.0 else (0.94 if x <= 0.3 else 0.02),
                )
                self.add_translation_channel(
                    channels, samplers, root, t,
                    lambda x: (0.0, 0.0 if x <= 0.0 else (-0.04 if x <= 0.3 else -0.16), 0.0),
                )
            self.add_scale_channel(
                channels, samplers, "Glow", t,
                lambda x: 1.0 if x <= 0.0 else (0.4 if x <= 0.3 else 0.0),
            )

        self.build_clip("idle", 2.0, idle)
        self.build_clip("move", 0.8, move)
        self.build_clip("attack", 0.6, attack)
        self.build_clip("cast", 1.0, cast)
        self.build_clip("death", 0.6, death)


def has_standard_animations(doc: dict[str, Any]) -> bool:
    names = {animation.get("name") for animation in doc.get("animations", []) if isinstance(animation, dict)}
    return all(name in names for name in CLIP_NAMES)


def add_animations_to_doc(doc: dict[str, Any]) -> dict[str, Any]:
    if has_standard_animations(doc):
        return doc
    return _Animator(doc).finish()


def apply_animations_to_gltf_text(text: str) -> str:
    doc = json.loads(text)
    if has_standard_animations(doc):
        return text
    doc = add_animations_to_doc(doc)
    return json.dumps(doc, indent=2, sort_keys=False) + "\n"
