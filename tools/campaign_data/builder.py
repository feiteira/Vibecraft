"""Deterministic Map Format v3 compiler for the Release A solo campaign.

Terrain topologies are parameterized recipes (rivers, moats/islands, highland
terraces, canyon walls, delta ponds) combined with authored per-mission bases,
areas, props, Quiet zones, units, objectives, camera shots and dialogue.
"""
from __future__ import annotations

import math
from typing import Any

import base_layout
from base_layout import base_node_layout, main_building_position

from .common import (
    LEDGER_PAYOFFS,
    ROSTER_UNLOCKS,
    asset_manifest,
    cast_for,
    difficulty_scaling,
    roster_for,
    visual_id_for_speaker,
)

LAND, SHALLOW, DEEP, BRIDGE, CLIFF = ".", "s", "d", "b", "#"

TOPOLOGY_NAMES = (
    "river_crossing",
    "two_rivers",
    "central_moat",
    "horizontal_fords",
    "highland_terraces",
    "drowned_delta",
    "canyon_ridges",
    "river_ferries",
)


def _clamp(value: float, low: float, high: float) -> float:
    return max(low, min(high, value))


def _paint_rect(grid: list[list[str]], x0: int, y0: int, x1: int, y1: int, glyph: str) -> None:
    h, w = len(grid), len(grid[0])
    for y in range(max(0, y0), min(h, y1 + 1)):
        for x in range(max(0, x0), min(w, x1 + 1)):
            grid[y][x] = glyph


def _paint_ellipse(grid: list[list[str]], cx: float, cy: float, rx: float, ry: float) -> None:
    h, w = len(grid), len(grid[0])
    for y in range(max(0, int(cy - ry)), min(h, int(cy + ry) + 1)):
        for x in range(max(0, int(cx - rx)), min(w, int(cx + rx) + 1)):
            dx = (x + 0.5 - cx) / max(0.1, rx)
            dy = (y + 0.5 - cy) / max(0.1, ry)
            dist = dx * dx + dy * dy
            if dist <= 1.0:
                grid[y][x] = DEEP if dist <= 0.38 else SHALLOW


def _apply_topology(
    grid: list[list[str]],
    elev: list[list[str]],
    width: int,
    height: int,
    topology: str,
    seed: int,
    params: dict[str, Any] | None = None,
) -> None:
    params = params or {}
    cx = width * 0.5
    cy = height * 0.5
    if topology in ("river_crossing", "river_ferries"):
        river_x = int(round(cx + float(params.get("offset_x", (seed % 5) - 2))))
        river_w = int(params.get("width", 4 if topology == "river_crossing" else 5))
        half0 = river_w // 2
        for y in range(height):
            for x in range(river_x - half0, river_x - half0 + river_w):
                if 0 <= x < width:
                    edge = x in (river_x - half0, river_x - half0 + river_w - 1)
                    grid[y][x] = SHALLOW if edge else DEEP
        bridge_rows = params.get(
            "bridge_rows",
            [int(height * 0.33), int(height * 0.67)] if topology == "river_crossing"
            else [int(height * 0.28), int(height * 0.52), int(height * 0.76)],
        )
        for row in bridge_rows:
            y = int(_clamp(row, 1, height - 2))
            for x in range(river_x - half0 - 1, river_x - half0 + river_w + 1):
                if 0 <= x < width:
                    grid[y][x] = BRIDGE
    elif topology == "two_rivers":
        rx1 = int(round(width * 0.35 + float(params.get("offset1", (seed % 3) - 1))))
        rx2 = int(round(width * 0.65 + float(params.get("offset2", ((seed // 3) % 3) - 1))))
        for rx in (rx1, rx2):
            for y in range(height):
                for x in range(rx - 1, rx + 2):
                    if 0 <= x < width:
                        grid[y][x] = DEEP if x == rx else SHALLOW
        row1 = int(_clamp(params.get("bridge_row1", height * 0.36 + (seed % 3) - 1), 1, height - 2))
        row2 = int(_clamp(params.get("bridge_row2", height * 0.64 - (seed % 3) + 1), 1, height - 2))
        bridge_half_height = int(params.get("bridge_half_height", 0))
        for row, rx in ((row1, rx1), (row2, rx2)):
            for dy in range(-bridge_half_height, bridge_half_height + 1):
                target_row = row + dy
                if not (0 <= target_row < height):
                    continue
                for x in range(rx - 2, rx + 3):
                    if 0 <= x < width:
                        grid[target_row][x] = BRIDGE
    elif topology == "central_moat":
        x0, x1 = int(cx - 8), int(cx + 8)
        y0, y1 = int(cy - 5), int(cy + 5)
        ix0, ix1 = int(cx - 4), int(cx + 4)
        iy0, iy1 = int(cy - 2), int(cy + 2)
        _paint_rect(grid, x0, y0, x1, y1, SHALLOW)
        _paint_rect(grid, x0 + 1, y0 + 1, x1 - 1, y1 - 1, DEEP)
        _paint_rect(grid, ix0, iy0, ix1, iy1, LAND)
        # Two wide crossing causeways carry the west and east mainland roads
        # through the moat to the central island.
        for row in (int(cy) - 1, int(cy)):
            if not (0 <= row < height):
                continue
            for x in range(x0, ix0):
                grid[row][x] = BRIDGE
            for x in range(ix1 + 1, x1 + 1):
                grid[row][x] = BRIDGE
    elif topology == "horizontal_fords":
        river_y = int(round(cy + float(params.get("offset_y", (seed % 5) - 2))))
        for y in range(river_y - 2, river_y + 2):
            if 0 <= y < height:
                edge = y in (river_y - 2, river_y + 1)
                for x in range(width):
                    grid[y][x] = SHALLOW if edge else DEEP
        bridge_cols = params.get(
            "bridge_cols",
            [int(width * 0.34), int(width * 0.66)],
        )
        for col in bridge_cols:
            x = int(_clamp(col, 1, width - 2))
            for y in list(range(river_y - 3, river_y - 1)) + list(range(river_y + 2, river_y + 4)):
                if 0 <= y < height:
                    grid[y][x] = BRIDGE if y in (river_y - 2, river_y + 1) else grid[y][x]
            for y in range(river_y - 2, river_y + 2):
                if 0 <= y < height:
                    grid[y][x] = BRIDGE
    elif topology == "highland_terraces":
        # Tiered plateaus with explicit ramp cells just outside the tier edge.
        plateaus = params.get(
            "plateaus",
            [
                (int(cx - 5), 2, int(cx + 5), int(height * 0.26)),
                (int(cx - 4), int(height * 0.70), int(cx + 6), height - 3),
                (2, int(cy - 3), int(width * 0.14), int(cy + 3)),
            ],
        )
        for x0, y0, x1, y1 in plateaus:
            for y in range(max(0, y0), min(height, y1 + 1)):
                for x in range(max(0, x0), min(width, x1 + 1)):
                    if grid[y][x] == LAND:
                        elev[y][x] = "^"
        for x0, y0, x1, y1 in plateaus:
            ramp_x = (x0 + x1) // 2
            if y1 + 1 < height and elev[y1 + 1][ramp_x] == "." and elev[y1][ramp_x] == "^":
                elev[y1 + 1][ramp_x] = "r"
            if x0 - 1 >= 0 and elev[(y0 + y1) // 2][x0 - 1] == "." and elev[(y0 + y1) // 2][x0] == "^":
                elev[(y0 + y1) // 2][x0 - 1] = "r"
    elif topology == "drowned_delta":
        # Shallow ponds and two short channels, with a clear central land lane.
        pond_specs = params.get(
            "ponds",
            [
                (width * 0.22, height * 0.22, 3.1, 1.8),
                (width * 0.78, height * 0.24, 3.4, 1.7),
                (width * 0.18, height * 0.78, 3.0, 1.9),
                (width * 0.82, height * 0.76, 3.2, 1.6),
                (width * 0.5, height * 0.15, 2.4, 1.4),
                (width * 0.52, height * 0.86, 2.8, 1.3),
            ],
        )
        for px, py, rx, ry in pond_specs:
            _paint_ellipse(grid, px, py, rx, ry)
        channel_x = int(width * (0.42 + (seed % 3) * 0.08))
        for y in range(int(height * 0.30), int(height * 0.42)):
            grid[y][channel_x] = SHALLOW
            grid[y][channel_x + 1] = SHALLOW
        for y in (int(height * 0.34), int(height * 0.39)):
            grid[y][channel_x] = grid[y][channel_x + 1] = BRIDGE
    elif topology == "canyon_ridges":
        wall1 = int(round(width * 0.42 + float(params.get("offset1", (seed % 3) - 1))))
        wall2 = int(round(width * 0.60 + float(params.get("offset2", ((seed // 2) % 3) - 1))))
        gap1 = int(_clamp(cy + (seed % 3) - 1, 4, height - 5))
        gap2 = int(_clamp(cy - (seed % 3) + 1, 4, height - 5))
        for wall, gap in ((wall1, gap1), (wall2, gap2)):
            for y in range(height):
                if abs(y - gap) <= 3:
                    continue
                for x in (wall, wall + 1):
                    if 0 <= x < width:
                        grid[y][x] = CLIFF
        # Low terraces on the flanks plus a shallow runnel through the corridor.
        elev[int(height * 0.18)][int(width * 0.30)] = "^"
        elev[int(height * 0.82)][int(width * 0.72)] = "^"
    else:
        raise ValueError(f"Unknown topology '{topology}'")


def _clear_base_pads(
    grid: list[list[str]],
    elev: list[list[str]],
    bases: list[dict[str, Any]],
) -> None:
    h, w = len(grid), len(grid[0])
    for base in bases:
        cx, cy = base["center"]
        radius = 7.3 if base.get("main", True) else 6.2
        for y in range(max(0, int(cy - radius)), min(h, int(cy + radius) + 1)):
            for x in range(max(0, int(cx - radius)), min(w, int(cx + radius) + 1)):
                if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= (radius + 0.6) ** 2:
                    grid[y][x] = LAND
                    elev[y][x] = "."


class _LandFinder:
    def __init__(self, grid: list[list[str]], elev: list[list[str]]):
        self.grid = grid
        self.elev = elev
        self.h = len(grid)
        self.w = len(grid[0])

    def is_open(self, point: tuple[float, float], allow_bridge: bool = True) -> bool:
        x, y = point
        if x < 0.5 or y < 0.5 or x >= self.w - 0.5 or y >= self.h - 0.5:
            return False
        cell_x, cell_y = int(math.floor(x)), int(math.floor(y))
        glyph = self.grid[cell_y][cell_x]
        if glyph == CLIFF or glyph == DEEP or glyph == SHALLOW:
            return False
        if glyph == BRIDGE and not allow_bridge:
            return False
        return self.elev[cell_y][cell_x] != "r"

    def snap(self, point: tuple[float, float], radius: int = 6, allow_bridge: bool = True) -> tuple[float, float]:
        if self.is_open(point, allow_bridge):
            return (round(float(point[0]), 3), round(float(point[1]), 3))
        cx, cy = int(round(point[0])), int(round(point[1]))
        candidates: list[tuple[int, int, float, float]] = []
        for dy in range(-radius, radius + 1):
            for dx in range(-radius, radius + 1):
                x, y = cx + dx, cy + dy
                if not (0 <= x < self.w and 0 <= y < self.h):
                    continue
                candidate = (x + 0.5, y + 0.5)
                if self.is_open(candidate, allow_bridge):
                    candidates.append((dx * dx + dy * dy, abs(dx) + abs(dy), x, y))
        if not candidates:
            raise ValueError(f"Could not snap {point} to open terrain")
        candidates.sort()
        _, _, x, y = candidates[0]
        return (round(x + 0.5, 3), round(y + 0.5, 3))


def _objective_record(record: dict[str, Any]) -> dict[str, Any]:
    """Copy objective JSON payload (all keys already match the v3 schema)."""
    out: dict[str, Any] = {}
    for key, value in record.items():
        if value is None:
            continue
        out[key] = value
    return out


def _camera_target_for_area(area_id: str) -> dict[str, Any]:
    return {"kind": "area", "areaId": area_id}


def _build_camera_shots(
    spec: dict[str, Any],
    primary_area: dict[str, Any],
    hero_tag: str,
) -> tuple[list[dict[str, Any]], str, str]:
    w, h = spec["width"], spec["height"]
    ax, ay = primary_area["center"]
    slug = spec["id"].replace(".", "_")
    spline_id = f"{slug}_spline"
    pov_id = f"{slug}_pov"
    mode = spec.get("pov_mode", "unitPov" if (spec["seed"] % 2 == 0) else "overShoulder")
    sway = ((spec["seed"] % 7) - 3) * 0.55
    spline = {
        "id": spline_id,
        "name": f"{spec['title']} — establishing rail",
        "mode": "spline",
        "keyframes": [
            {
                "t": 0.0,
                "position": [
                    round(_clamp(ax - 10.5 + sway, 1.0, w - 1.0), 2),
                    round(10.5 + (spec["seed"] % 4), 2),
                    round(_clamp(ay - 8.5 - sway, 1.0, h - 1.0), 2),
                ],
                "lookAt": [round(ax, 2), 0.45, round(ay, 2)],
                "fov": 47.0,
                "roll": 0.0,
            },
            {
                "t": 0.5,
                "position": [
                    round(_clamp(ax - 4.0 + sway, 1.0, w - 1.0), 2),
                    round(7.6 + (spec["seed"] % 3), 2),
                    round(_clamp(ay - 10.0, 1.0, h - 1.0), 2),
                ],
                "lookAt": [round(ax + 0.5, 2), 0.45, round(ay + 0.5, 2)],
                "fov": 45.0,
                "roll": 0.0,
            },
            {
                "t": 1.0,
                "position": [
                    round(_clamp(ax + 5.5 - sway, 1.0, w - 1.0), 2),
                    round(5.2 + (spec["seed"] % 2), 2),
                    round(_clamp(ay - 5.0 + sway, 1.0, h - 1.0), 2),
                ],
                "lookAt": [round(ax + 0.8, 2), 0.5, round(ay + 0.8, 2)],
                "fov": 43.0,
                "roll": 0.0,
            },
        ],
        "durationTicks": 164,
        "blendTicks": 18,
        "ease": "easeInOut",
        "letterbox": True,
        "suppressHud": True,
    }
    eye_ratio = round(0.80 + ((spec["seed"] % 5) * 0.015), 3)
    pov = {
        "id": pov_id,
        "name": f"{spec['title']} — {hero_tag.replace('_', ' ')} point of view",
        "mode": mode,
        "target": {"kind": "tag", "tag": hero_tag},
        "lookAt": _camera_target_for_area(primary_area["id"]),
        "eyeHeightRatio": eye_ratio,
        "forwardOffset": 0.35,
        "fov": 56.0,
        "durationTicks": 142,
        "blendTicks": 12,
        "ease": "easeInOut",
        "follow": True,
        "letterbox": True,
        "suppressHud": True,
        "fallbackShotId": spline_id,
    }
    return [spline, pov], spline_id, pov_id


def _dialogue_step(
    speaker: str,
    text: str,
    at_tick: int,
    duration: int = 120,
    condition: dict[str, Any] | None = None,
) -> dict[str, Any]:
    step: dict[str, Any] = {
        "atTick": at_tick,
        "kind": "dialogue",
        "speaker": speaker,
        "text": text,
        "durationTicks": duration,
        "portraitOrFlipbookId": visual_id_for_speaker(speaker),
    }
    if condition:
        step["condition"] = condition
    return step


def _build_sequences(
    spec: dict[str, Any],
    primary_area: dict[str, Any],
    hero_tag: str,
    spline_id: str,
    pov_id: str,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    lines = spec["lines"]
    intro_speakers = list(lines["intro"])
    escalation_speakers = list(lines["escalation"])
    resolution_speakers = list(lines["resolution"])
    region_lines = list(lines.get("region", []))
    conditional_lines = list(lines.get("conditional", []))

    sequences: list[dict[str, Any]] = []
    triggers: list[dict[str, Any]] = []

    # Opening hook sequence with establishing spline + PoV shot and choreography.
    intro_steps: list[dict[str, Any]] = [
        {"atTick": 0, "kind": "letterbox", "enabled": True},
        {"atTick": 0, "kind": "musicMood", "mood": spec.get("intro_mood", "tension")},
        {
            "atTick": 0,
            "kind": "atmosphere",
            "biome": spec["biome"],
            "quietIntensity": round(0.12 + (spec["seed"] % 4) * 0.05, 2),
            "durationTicks": 60,
        },
        {"atTick": 0, "kind": "cameraShot", "shotId": spline_id},
        {
            "atTick": 8,
            "kind": "unitFace",
            "targetTag": hero_tag,
            "lookAtAreaId": primary_area["id"],
        },
        {
            "atTick": 16,
            "kind": "unitAnimate",
            "targetTag": hero_tag,
            "clip": "cast",
            "durationTicks": 60,
        },
    ]
    intro_end = 140 + max(1, len(intro_speakers)) * 120
    intro_steps.append({"atTick": 140, "kind": "cameraShot", "shotId": pov_id})
    for index, (speaker, text) in enumerate(intro_speakers):
        intro_steps.append(_dialogue_step(speaker, text, 20 + index * 120))
    intro_steps.append({"atTick": intro_end, "kind": "endCameraShot"})
    intro_steps.append({"atTick": intro_end, "kind": "letterbox", "enabled": False})
    sequences.append(
        {
            "id": "intro",
            "name": f"{spec['title']} — opening watch",
            "skippable": True,
            "lockInput": False,
            "holdSimulation": False,
            "pauseAi": False,
            "steps": sorted(intro_steps, key=lambda step: (step["atTick"], step["kind"])),
        }
    )
    triggers.append(
        {
            "id": "story_intro",
            "name": "Opening transmission",
            "enabled": True,
            "repeatable": False,
            "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 0}],
            "tasks": [{"kind": "play_story_sequence", "targetId": "intro"}],
        }
    )

    # Mid-mission escalation sequence.
    escalation_steps: list[dict[str, Any]] = [
        {"atTick": 0, "kind": "musicMood", "mood": spec.get("escalation_mood", "battle")},
    ]
    tick = 0
    for speaker, text in escalation_speakers:
        escalation_steps.append(_dialogue_step(speaker, text, tick))
        tick += 120
    for flag, value, speaker, text in conditional_lines:
        escalation_steps.append(
            _dialogue_step(
                speaker,
                text,
                tick,
                duration=120,
                condition={"kind": "ifCampaignFlag", "flagName": flag, "value": value},
            )
        )
        tick += 120
    sequences.append(
        {
            "id": "escalation",
            "name": f"{spec['title']} — escalation",
            "skippable": True,
            "lockInput": False,
            "holdSimulation": False,
            "pauseAi": False,
            "steps": escalation_steps,
        }
    )
    mid_tick = spec.get("mid_tick", max(480, spec["parTicks"] // 3))
    triggers.append(
        {
            "id": "story_escalation",
            "name": "Mid-mission escalation",
            "enabled": True,
            "repeatable": False,
            "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": int(mid_tick)}],
            "tasks": [{"kind": "play_story_sequence", "targetId": "escalation"}],
        }
    )

    # Resolution / outcome beat sequence.
    resolution_steps: list[dict[str, Any]] = [
        {"atTick": 0, "kind": "musicMood", "mood": spec.get("resolution_mood", "cinematic")},
    ]
    tick = 0
    for speaker, text in resolution_speakers:
        resolution_steps.append(_dialogue_step(speaker, text, tick))
        tick += 120
    sequences.append(
        {
            "id": "resolution",
            "name": f"{spec['title']} — resolution",
            "skippable": True,
            "lockInput": False,
            "holdSimulation": False,
            "pauseAi": False,
            "steps": resolution_steps,
        }
    )
    late_tick = spec.get("late_tick", max(900, (spec["parTicks"] * 3) // 4))
    triggers.append(
        {
            "id": "story_resolution",
            "name": "Resolution beat",
            "enabled": True,
            "repeatable": False,
            "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": int(late_tick)}],
            "tasks": [{"kind": "play_story_sequence", "targetId": "resolution"}],
        }
    )

    # Region/objective-triggered beat.
    if region_lines:
        region_steps = []
        tick = 0
        for speaker, text in region_lines:
            region_steps.append(_dialogue_step(speaker, text, tick))
            tick += 120
        sequences.append(
            {
                "id": "region_beat",
                "name": f"{spec['title']} — objective region",
                "skippable": True,
                "lockInput": False,
                "holdSimulation": False,
                "pauseAi": False,
                "steps": region_steps,
            }
        )
        triggers.append(
            {
                "id": "story_region_beat",
                "name": "Objective region transmission",
                "enabled": True,
                "repeatable": False,
                "conditions": [
                    {
                        "kind": "unit_in_area",
                        "owner": "player",
                        "areaId": primary_area["id"],
                        "count": 1,
                    }
                ],
                "tasks": [{"kind": "play_story_sequence", "targetId": "region_beat"}],
            }
        )

    return sequences, triggers


def _build_barks(spec: dict[str, Any], hero_tag: str) -> list[dict[str, Any]]:
    barks: list[dict[str, Any]] = []
    for index, bark in enumerate(spec["barks"]):
        speaker = bark["speaker"]
        flipbook = bark.get("flipbook") or visual_id_for_speaker(speaker)
        record: dict[str, Any] = {
            "id": bark.get("id", f"{spec['id'].replace('.', '_')}_bark_{index + 1}"),
            "eventKind": bark["eventKind"],
            "speaker": speaker,
            "text": bark["text"],
            "portraitOrFlipbookId": flipbook,
            "durationTicks": bark.get("durationTicks", 140),
            "cooldownTicks": bark.get("cooldownTicks", 400),
            "maxPlays": bark.get("maxPlays", 1),
        }
        if bark.get("targetFilter"):
            record["targetFilter"] = bark["targetFilter"]
        elif bark["eventKind"] == "hero_low_hp":
            record["targetFilter"] = hero_tag
        if bark.get("condition"):
            record["condition"] = bark["condition"]
        barks.append(record)
    return barks


def _ledger_payoff_triggers(spec: dict[str, Any], primary_area_id: str) -> list[dict[str, Any]]:
    """Compile persistent Hearthline Ledger payoffs into campaign_flag_compare triggers."""
    triggers: list[dict[str, Any]] = []
    slug = spec["id"].replace(".", "_")
    for payoff in LEDGER_PAYOFFS.get(spec["id"], []):
        trigger_id = f"ledger_{slug}_{payoff['id']}"
        tasks: list[dict[str, Any]] = []
        for spawn in payoff.get("spawn", []):
            tasks.append(
                {
                    "kind": "spawn_units",
                    "owner": spawn.get("owner", "player"),
                    "unitTypeId": spawn["unitTypeId"],
                    "count": int(spawn.get("count", 1)),
                    "targetAreaId": primary_area_id,
                    "tag": f"ledger_{payoff['id']}_reinforcement",
                }
            )
        loam = int(payoff.get("loam", 0))
        lumen = int(payoff.get("lumen", 0))
        if loam or lumen:
            tasks.append(
                {
                    "kind": "grant_resources",
                    "owner": "player",
                    "loam": loam,
                    "lumen": lumen,
                }
            )
        if payoff.get("reveal") == "primary":
            tasks.append(
                {
                    "kind": "reveal_area",
                    "owner": "player",
                    "targetAreaId": primary_area_id,
                    "radius": 9,
                    "durationTicks": 0,
                }
            )
        if not tasks:
            continue
        triggers.append(
            {
                "id": trigger_id,
                "name": f"Hearthline Ledger payoff — {payoff['flag']}",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {
                        "kind": "campaign_flag_compare",
                        "variableName": payoff["flag"],
                        "operator": payoff.get("operator", ">="),
                        "value": int(payoff.get("value", 1)),
                    }
                ],
                "tasks": tasks,
            }
        )
    return triggers


def _build_triggers(
    spec: dict[str, Any],
    story_triggers: list[dict[str, Any]],
    areas_by_id: dict[str, dict[str, Any]],
    primary_area_id: str,
) -> list[dict[str, Any]]:
    triggers = list(story_triggers)
    # Custom counter progress triggers authored per mission.
    for entry in spec.get("counter_triggers", []):
        ticks = entry.get("ticks", [0, 300, 600])
        for index, at_tick in enumerate(ticks):
            triggers.append(
                {
                    "id": f"{entry['id_prefix']}_{index + 1}",
                    "name": entry.get("name", "Anchor seal secured"),
                    "enabled": True,
                    "repeatable": False,
                    "maxExecutions": 1,
                    "conditions": [
                        {"kind": "elapsed_ticks", "operator": ">=", "ticks": int(at_tick)},
                        {
                            "kind": "unit_in_area",
                            "owner": "player",
                            "areaId": entry["areaId"],
                            "count": 1,
                        },
                    ],
                    "tasks": [
                        {
                            "kind": "update_objective_counter",
                            "targetId": entry["objectiveId"],
                            "op": "add",
                            "value": int(entry.get("delta", 1)),
                        }
                    ],
                }
            )
    for trigger in spec.get("triggers_extra", []):
        triggers.append(trigger)
    # Optional difficulty-driven extra pressure (master/veteran) authored per mission.
    for trigger in spec.get("difficulty_triggers", []):
        triggers.append(trigger)
    # Persistent Hearthline Ledger cross-mission consequences.
    triggers.extend(_ledger_payoff_triggers(spec, primary_area_id))
    return triggers


def build_map(spec: dict[str, Any]) -> dict[str, Any]:
    width, height = int(spec["width"]), int(spec["height"])
    grid = [[LAND for _ in range(width)] for _ in range(height)]
    elev = [["." for _ in range(width)] for _ in range(height)]

    bases = list(spec.get("bases", []))
    _apply_topology(grid, elev, width, height, spec["topology"], spec["seed"], spec.get("topology_params"))
    if bases:
        _clear_base_pads(grid, elev, bases)
    finder = _LandFinder(grid, elev)

    # Extra authored water / elevation / cliff islands can be layered on top.
    for feature in spec.get("terrain_overlays", []):
        kind = feature["kind"]
        if kind == "pond":
            _paint_ellipse(grid, feature["center"][0], feature["center"][1], feature["rx"], feature["ry"])
        elif kind == "cliff_rect":
            x0, y0, x1, y1 = feature["rect"]
            _paint_rect(grid, x0, y0, x1, y1, CLIFF)
        elif kind == "plateau":
            x0, y0, x1, y1 = feature["rect"]
            for y in range(y0, y1 + 1):
                for x in range(x0, x1 + 1):
                    if grid[y][x] == LAND:
                        elev[y][x] = "^"
            rx, ry = feature.get("ramp", ((x0 + x1) // 2, min(height - 1, y1 + 1)))
            if 0 <= ry < height and 0 <= rx < width and elev[ry][rx] == ".":
                elev[ry][rx] = "r"
        elif kind == "bridge":
            for x, y in feature["cells"]:
                if 0 <= x < width and 0 <= y < height:
                    grid[y][x] = BRIDGE

    # Bases + resource nodes + starts.
    base_sites: list[dict[str, Any]] = []
    nodes: list[dict[str, Any]] = []
    starts: list[dict[str, Any]] = []
    for base in bases:
        center = (round(float(base["center"][0]), 3), round(float(base["center"][1]), 3))
        facing = float(base.get("facing", 0.0))
        n_loam, n_lumen = base.get("profile", (8, 2))
        main = bool(base.get("main", True))
        layout_nodes = base_node_layout(center, facing, n_loam, n_lumen, main_base=main)
        base_sites.append({"center": [center[0], center[1]]})
        for kind, position in layout_nodes:
            amount = 3600 // n_loam if kind == "loam" else 1200 // n_lumen
            nodes.append({"kind": kind, "position": [position[0], position[1]], "amount": amount})
        if main:
            building_pos = main_building_position(center, facing, [(kind, pos) for kind, pos in layout_nodes])
            starts.append({"slot": int(base["slot"]), "center": [building_pos[0], building_pos[1]]})
    starts.sort(key=lambda entry: entry["slot"])

    # Ensure nodes are open (base pads cleared after topology should guarantee this).
    for node in nodes:
        if not finder.is_open(tuple(node["position"]), allow_bridge=False):
            raise ValueError(f"{spec['id']}: resource node {node['position']} is not on cleared land")

    # Areas: snap authored objective centers onto walkable terrain.
    areas: list[dict[str, Any]] = []
    for entry in spec.get("areas", []):
        area_copy = dict(entry)
        if area_copy.get("shape") == "circle":
            snapped = finder.snap(tuple(area_copy["center"]), radius=5)
            area_copy["center"] = [snapped[0], snapped[1]]
        areas.append(area_copy)
    areas_by_id = {entry["id"]: entry for entry in areas}

    # Preplaced units: snap positions onto open terrain (never deep water/cliff).
    preplaced_units: list[dict[str, Any]] = []
    for index, entry in enumerate(spec.get("preplacedUnits", [])):
        unit = dict(entry)
        if "position" not in unit:
            raise ValueError(f"{spec['id']}: unit {unit.get('id')} lacks position")
        snapped = finder.snap(tuple(unit["position"]), radius=6)
        unit["position"] = [snapped[0], snapped[1]]
        preplaced_units.append(unit)

    # Watchtowers and destructibles.
    watchtowers: list[dict[str, Any]] = []
    for index, pos in enumerate(spec.get("watchtowers", [])):
        snapped = finder.snap(tuple(pos), radius=6, allow_bridge=False)
        watchtowers.append(
            {
                "id": f"{spec['id'].replace('.', '_')}_watch_{index + 1}",
                "position": [snapped[0], snapped[1]],
                "vision": 11.0,
                "captureRadius": 3.0,
            }
        )
    destructibles: list[dict[str, Any]] = []
    for index, pos in enumerate(spec.get("destructibles", [])):
        snapped = finder.snap(tuple(pos), radius=6, allow_bridge=False)
        destructibles.append(
            {
                "id": f"{spec['id'].replace('.', '_')}_rock_{index + 1}",
                "position": [snapped[0], snapped[1]],
                "radius": 0.55,
                "hp": 260,
            }
        )

    # Quiet zones, props: keep authored coordinates inside the map.
    quiet_zones = []
    for entry in spec.get("quietZones", []):
        zone = dict(entry)
        if zone.get("shape") == "circle":
            cx, cy = zone["center"]
            zone["center"] = [round(_clamp(cx, 1.0, width - 1.0), 3), round(_clamp(cy, 1.0, height - 1.0), 3)]
        quiet_zones.append(zone)
    props = []
    for entry in spec.get("props", []):
        record = dict(entry)
        px, py = record["position"]
        record["position"] = [round(_clamp(px, 0.5, width - 0.5), 3), round(_clamp(py, 0.5, height - 0.5), 3)]
        props.append(record)

    # Primary objective area & camera/sequence data.
    primary_area_id = spec.get("primaryAreaId")
    if not primary_area_id or primary_area_id not in areas_by_id:
        primary_area_id = areas[0]["id"] if areas else None
    if primary_area_id is None:
        raise ValueError(f"{spec['id']}: mission has no areas")
    primary_area = areas_by_id[primary_area_id]
    hero_tag = spec.get("heroTag")
    if not hero_tag:
        raise ValueError(f"{spec['id']}: missing heroTag")

    camera_shots, spline_id, pov_id = _build_camera_shots(spec, primary_area, hero_tag)
    sequences, story_triggers = _build_sequences(spec, primary_area, hero_tag, spline_id, pov_id)
    all_triggers = _build_triggers(spec, story_triggers, areas_by_id, primary_area["id"])
    barks = _build_barks(spec, hero_tag)

    objectives = [_objective_record(item) for item in spec["objectives"]]
    outcomes = [dict(item) for item in spec["outcomes"]]

    # Collect speakers from dialogue and barks for a complete cast.
    speakers: list[str] = []
    for group in ("intro", "escalation", "resolution", "region"):
        for speaker, _ in spec["lines"].get(group, []):
            speakers.append(speaker)
    for _, _, speaker, _ in spec["lines"].get("conditional", []):
        speakers.append(speaker)
    for bark in spec.get("barks", []):
        speakers.append(bark["speaker"])
    for trigger in spec.get("triggers_extra", []):
        for task in trigger.get("tasks", []):
            if task.get("kind") == "show_dialogue" and task.get("speaker"):
                speakers.append(task["speaker"])
    cast = cast_for(speakers)

    # Roster restriction.
    roster = spec.get("roster")
    if roster is None:
        suffix = spec["id"].split(".", 1)[1]
        roster = roster_for(spec["race"], "finale" if spec["id"].startswith("finale.") else suffix)

    # Player slots: Act 0 uses configured no-economy slots; economy missions use
    # player + enemy (finales add allied AI coalition slots).
    enemy_race = spec["enemyRace"]
    players: list[dict[str, Any]] = []
    starting_loam = int(spec.get("startingResources", {}).get("loam", 0))
    starting_lumen = int(spec.get("startingResources", {}).get("lumen", 0))
    if spec.get("economy", True):
        players.append(
            {
                "slot": 0,
                "defaultRace": spec["race"],
                "team": 0,
                "controller": "human",
                "startingLoam": starting_loam,
                "startingLumen": starting_lumen,
                "spawnDefaultHeadquarters": True,
                "roster": roster,
            }
        )
        allied_ai = list(spec.get("alliedAi", []))
        if allied_ai:
            for index, ally_race in enumerate(allied_ai):
                players.append(
                    {
                        "slot": index + 1,
                        "defaultRace": ally_race,
                        "team": 0,
                        "controller": "ai",
                        "startingLoam": 0,
                        "startingLumen": 0,
                        "spawnDefaultHeadquarters": False,
                    }
                )
            enemy_slot = len(allied_ai) + 1
        else:
            enemy_slot = 1
        players.append(
            {
                "slot": enemy_slot,
                "defaultRace": enemy_race,
                "team": 1,
                "controller": "ai",
                "startingLoam": 0,
                "startingLumen": 0,
                "spawnDefaultHeadquarters": True,
            }
        )
    else:
        players.append(
            {
                "slot": 0,
                "defaultRace": spec["race"],
                "team": 0,
                "controller": "human",
                "startingLoam": 0,
                "startingLumen": 0,
                "spawnDefaultHeadquarters": False,
                "roster": roster,
            }
        )
        players.append(
            {
                "slot": 1,
                "defaultRace": enemy_race,
                "team": 1,
                "controller": "scripted",
                "startingLoam": 0,
                "startingLumen": 0,
                "spawnDefaultHeadquarters": False,
            }
        )

    # Story mission definition.
    par_ticks = int(spec["parTicks"])
    bonus_ids = [item["id"] for item in objectives if not item.get("primary", True)]
    mastery = {
        "parTicks": par_ticks,
        "idealRequiresAllBonus": True,
    }
    if bonus_ids:
        mastery["unbrokenObjectiveId"] = bonus_ids[0]
    story: dict[str, Any] = {
        "missionId": spec["id"],
        "campaignGroup": spec["group"],
        "act": spec["act"],
        "order": int(spec["order"]),
        "title": spec["title"],
        "subtitle": spec["subtitle"],
        "briefing": spec["briefing"],
        "storyRecap": spec["storyRecap"],
        "levelKind": spec["levelKind"],
        "race": spec["race"],
        "enemyRace": enemy_race,
        "aiDifficulty": spec.get("aiDifficulty", "normal"),
        "enemyAiCount": 1,
        "parTicks": par_ticks,
        "difficultyScaling": difficulty_scaling(spec["seed"]),
        "startingResources": {
            "loam": starting_loam,
            "lumen": starting_lumen,
        },
        "startingForces": {
            "player": list(spec.get("startingForces", {}).get("player", [])),
            "enemy": list(spec.get("startingForces", {}).get("enemy", [])),
        },
        "failOnHeadquartersLoss": bool(spec.get("failOnHeadquartersLoss", spec.get("economy", True))),
        "outcomes": outcomes,
        "requiresMissions": list(spec.get("requiresMissions", [])),
        "cast": cast,
        "mastery": mastery,
    }
    if spec.get("hingeEventId"):
        story["hingeEventId"] = spec["hingeEventId"]
    if spec.get("allyRace"):
        story["allyRace"] = spec["allyRace"]
    if spec.get("enemyRace2"):
        story["enemyRace2"] = spec["enemyRace2"]
    if spec.get("alliedAi"):
        story["alliedAi"] = list(spec["alliedAi"])

    map_id = "campaign_" + spec["id"].replace(".", "_")
    result: dict[str, Any] = {
        "formatVersion": 3,
        "id": map_id,
        "name": spec["mapName"],
        "biome": spec["biome"],
        "width": width,
        "height": height,
        "terrain": ["".join(row) for row in grid],
        "elevation": ["".join(row) for row in elev],
        "metadata": {
            "layout": "campaign",
            "symmetry": "none",
            "author": "Vibecraft",
            "description": spec["mapDescription"],
        },
        "players": players,
        "starts": starts,
        "nodes": nodes,
    }
    if base_sites:
        result["baseSites"] = base_sites
    if watchtowers:
        result["watchtowers"] = watchtowers
    if destructibles:
        result["destructibles"] = destructibles
    result["preplacedUnits"] = preplaced_units
    result["preplacedBuildings"] = list(spec.get("preplacedBuildings", []))
    result["areas"] = areas
    result["triggers"] = all_triggers
    result["story"] = story
    result["props"] = props
    result["quietZones"] = quiet_zones
    result["objectives"] = objectives
    result["cameraShots"] = camera_shots
    result["storySequences"] = sequences
    result["storyBarks"] = barks
    return result
