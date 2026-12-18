#!/usr/bin/env python3
"""Shared StarCraft-style base layout geometry for Vibecraft map tooling.

A valid base consists of:
* a flat, same-elevation, unobstructed buildable pad around the base center
  (main bases get a larger pad than expansions so production/supply buildings
  fit comfortably);
* Loam beds arranged in a shallow arc facing the base, all on that same
  elevation and far enough away for the headquarters footprint;
* Lumen Hearthwell(s) sitting beyond either end of the Loam arc (never between
  the base and the Loam beds), also on the same elevation.
"""
from __future__ import annotations

import math
from dataclasses import dataclass

LAND = "."
LEVEL = {".": 0, "0": 0, "^": 1, "1": 1, "2": 2, "3": 3}

# Building/gameplay geometry constants. Keep these in sync with DataValidator.cs.
# Expansion bases need room for an HQ (radius 1.35) plus supply/defense
# buildings; 2.7 is the smallest circular pad that fits a tangent supply depot
# footprint (2.05 center offset + 0.6 radius = 2.65).
BASE_PAD_RADIUS = 2.7
# Main bases provide exactly 5x the free build space left after subtracting
# the HQ footprint of an expansion base:
#   (5.4^2 - 1.35^2) / (2.7^2 - 1.35^2) = 5.0
MAIN_BASE_PAD_RADIUS = 5.4
HQ_FOOTPRINT_RADIUS = 1.35
MIN_MAIN_TO_EXPANSION_AREA_RATIO = 5.0
MAX_MAIN_TO_EXPANSION_AREA_RATIO = 5.0
LOAM_FOOTPRINT_RADIUS = 0.55
LUMEN_FOOTPRINT_RADIUS = 0.60
LOAM_RADIUS = 4.0
LUMEN_RADIUS = 4.25
MAIN_LOAM_RADIUS = 6.2
MAIN_LUMEN_RADIUS = 6.3
LUMEN_END_OFFSET_DEG = 20.0
LUMEN_END_MIN_GAP_DEG = 5.0
LUMEN_END_MAX_GAP_DEG = 50.0
MIN_BASE_NODE_DISTANCE = 3.5
MAX_BASE_NODE_DISTANCE = 5.4
MAIN_MAX_BASE_NODE_DISTANCE = 6.5
# Main buildings sit inside the main pad, offset toward their resource arc.
# Every main-base resource node must be 3.5-5.4 tiles from the main building
# itself (closer than the pad center, which is always >=6.05 away).
MIN_MAIN_BUILDING_NODE_DISTANCE = 3.5
MAX_MAIN_BUILDING_NODE_DISTANCE = 5.4
MAIN_BUILDING_PAD_MARGIN = 0.05
MIN_NODE_SPACING = 1.1
MAX_LOAM_ARC_SPAN_DEG = 110.0
CLUSTER_JOIN_DISTANCE = 3.0


@dataclass(frozen=True)
class BaseRequest:
    anchor: tuple[float, float]
    fixed: bool = False
    main: bool = False
    preferred_angle: float | None = None
    preferred_side: int = 0
    search_radius: float = 3.0
    n_loam: int = 4
    n_lumen: int = 1
    loam_span_degrees: float | None = None
    lumen_end_offset_degrees: float | None = None
    loam_amount: int = 900
    lumen_amount: int = 1200


def normalize_angle(radians: float) -> float:
    return (radians + math.pi) % (2.0 * math.pi) - math.pi


def loam_angles(n_loam: int) -> list[float]:
    if n_loam <= 1:
        return [0.0]
    # Two-bed bases stay within single-linkage cluster distance even on the
    # larger main-base resource ring (radius 6.2): 2 * 6.2 * sin(10deg) = 2.15.
    span = 20.0 if n_loam == 2 else 10.0 + 10.0 * n_loam
    return [-span / 2.0 + span * i / (n_loam - 1) for i in range(n_loam)]


def node_footprint_radius(kind: str) -> float:
    return LUMEN_FOOTPRINT_RADIUS if kind == "lumen" else LOAM_FOOTPRINT_RADIUS


def base_pad_radius(main_base: bool) -> float:
    return MAIN_BASE_PAD_RADIUS if main_base else BASE_PAD_RADIUS


def max_base_node_distance(main_base: bool) -> float:
    return MAIN_MAX_BASE_NODE_DISTANCE if main_base else MAX_BASE_NODE_DISTANCE


def free_buildable_area(pad_radius: float) -> float:
    """Circular pad buildable area excluding the HQ footprint."""
    return math.pi * max(pad_radius * pad_radius - HQ_FOOTPRINT_RADIUS * HQ_FOOTPRINT_RADIUS, 0.0)


def base_node_layout(
        center: tuple[float, float],
        facing_degrees: float,
        n_loam: int = 4,
        n_lumen: int = 1,
        lumen_side: int = 1,
        main_base: bool = False,
        loam_span_degrees: float | None = None,
        lumen_end_offset_degrees: float | None = None) -> list[tuple[str, tuple[float, float]]]:
    """Return node kinds/positions for a base facing `facing_degrees`."""
    cx, cy = center
    ca = math.cos(math.radians(facing_degrees))
    sa = math.sin(math.radians(facing_degrees))
    loam_radius = MAIN_LOAM_RADIUS if main_base else LOAM_RADIUS
    lumen_radius = MAIN_LUMEN_RADIUS if main_base else LUMEN_RADIUS

    def point(relative_degrees: float, radius: float) -> tuple[float, float]:
        angle = math.radians(relative_degrees)
        x = radius * math.cos(angle)
        y = radius * math.sin(angle)
        return (round(cx + x * ca - y * sa, 3), round(cy + x * sa + y * ca, 3))

    if loam_span_degrees is not None:
        if n_loam <= 1:
            angles = [0.0]
        else:
            angles = [
                -loam_span_degrees / 2.0 + loam_span_degrees * index / (n_loam - 1)
                for index in range(n_loam)]
    else:
        angles = loam_angles(n_loam)
    nodes = [("loam", point(angle, loam_radius)) for angle in angles]
    outer = max((abs(angle) for angle in angles), default=0.0)
    end_offset = (
        lumen_end_offset_degrees if lumen_end_offset_degrees is not None
        else LUMEN_END_OFFSET_DEG)
    if n_lumen >= 2:
        lumen_angles = [-(outer + end_offset), outer + end_offset]
    elif n_lumen == 1:
        lumen_angles = [lumen_side * (outer + end_offset)]
    else:
        lumen_angles = []
    nodes.extend(("lumen", point(angle, lumen_radius)) for angle in lumen_angles)
    return nodes


def main_building_position(
        center: tuple[float, float],
        facing_degrees: float,
        nodes: list[tuple[str, tuple[float, float]]]) -> tuple[float, float]:
    """Pick the main building position inside the main pad toward the resource arc.

    Returns a point offset from the pad center along `facing_degrees` such that
    the HQ footprint stays inside the main pad and every listed resource node is
    3.5-5.4 tiles from the main building. Prefers the midpoint of the widest
    feasible offset interval.
    """
    cx, cy = center
    facing = math.radians(facing_degrees)
    ca = math.cos(facing)
    sa = math.sin(facing)
    max_offset = MAIN_BASE_PAD_RADIUS - HQ_FOOTPRINT_RADIUS - MAIN_BUILDING_PAD_MARGIN
    intervals: list[tuple[float, float]] = [(0.0, max_offset)]
    for kind, position in nodes:
        vx = float(position[0]) - cx
        vy = float(position[1]) - cy
        along = vx * ca + vy * sa
        perpendicular_sq = max(vx * vx + vy * vy - along * along, 0.0)
        max_reach_sq = MAX_MAIN_BUILDING_NODE_DISTANCE ** 2 - perpendicular_sq
        if max_reach_sq < 0.0:
            raise ValueError(
                f"main base resource {kind} at {position} cannot be within "
                f"{MAX_MAIN_BUILDING_NODE_DISTANCE:.1f} tiles of any in-pad main building")
        max_reach = math.sqrt(max_reach_sq)
        min_reach = None
        min_reach_sq = MIN_MAIN_BUILDING_NODE_DISTANCE ** 2 - perpendicular_sq
        if min_reach_sq > 0.0:
            min_reach = math.sqrt(min_reach_sq)
        next_intervals: list[tuple[float, float]] = []
        for low, high in intervals:
            clipped_low = max(low, along - max_reach)
            clipped_high = min(high, along + max_reach)
            if clipped_low > clipped_high + 1e-9:
                continue
            if min_reach is None:
                next_intervals.append((clipped_low, clipped_high))
            else:
                if clipped_low <= along - min_reach + 1e-9:
                    next_intervals.append((clipped_low, min(clipped_high, along - min_reach)))
                if clipped_high >= along + min_reach - 1e-9:
                    next_intervals.append((max(clipped_low, along + min_reach), clipped_high))
        intervals = [(lo, hi) for lo, hi in next_intervals if lo <= hi + 1e-9]
        if not intervals:
            raise ValueError(
                f"main base resource {kind} at {position} leaves no valid main building offset")
    intervals.sort(key=lambda interval: interval[1] - interval[0], reverse=True)
    low, high = intervals[0]
    offset = (low + high) / 2.0
    return (
        round(cx + offset * ca, 3),
        round(cy + offset * sa, 3),
    )


def effective_elevation(elevation: list[list[str]], grid: list[list[str]] | None = None) -> list[list[int]]:
    """Resolve ramp glyph levels using the same adjacent land-minimum rule as TerrainGrid."""
    height = len(elevation)
    width = len(elevation[0])
    levels = [[LEVEL.get(elevation[y][x], 0) for x in range(width)] for y in range(height)]
    if not any(glyph != "." for row in elevation for glyph in row):
        return levels
    for y in range(height):
        for x in range(width):
            if elevation[y][x] != "r":
                continue
            lowest = 3
            found = False
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if not (0 <= nx < width and 0 <= ny < height):
                    continue
                if grid is not None and grid[ny][nx] != LAND:
                    continue
                if elevation[ny][nx] == "r":
                    continue
                lowest = min(lowest, LEVEL.get(elevation[ny][nx], 0))
                found = True
            levels[y][x] = lowest if found else 0
    return levels


def footprint_ok(
        grid: list[list[str]],
        levels: list[list[int]],
        elevation: list[list[str]],
        center: tuple[float, float],
        radius: float,
        expected_level: int | None = None) -> bool:
    """Match MatchSimulation.IsLandFootprint: flat, non-ramp, same-elevation land."""
    width = len(grid[0])
    height = len(grid)
    cx, cy = center
    min_x = int(math.floor(cx - radius))
    max_x = int(math.floor(cx + radius))
    min_y = int(math.floor(cy - radius))
    max_y = int(math.floor(cy + radius))
    if min_x < 0 or min_y < 0 or max_x >= width or max_y >= height:
        return False
    center_x = int(math.floor(cx))
    center_y = int(math.floor(cy))
    if grid[center_y][center_x] != LAND or elevation[center_y][center_x] == "r":
        return False
    level = levels[center_y][center_x]
    if expected_level is not None and level != expected_level:
        return False
    radius_squared = radius * radius
    for y in range(min_y, max_y + 1):
        for x in range(min_x, max_x + 1):
            closest_x = min(max(cx, x), x + 1)
            closest_y = min(max(cy, y), y + 1)
            dx = cx - closest_x
            dy = cy - closest_y
            if dx * dx + dy * dy < radius_squared - 1e-6:
                if grid[y][x] != LAND:
                    return False
                if elevation[y][x] == "r" or levels[y][x] != level:
                    return False
    return True


def validate_base_geometry(
        center: tuple[float, float],
        nodes: list[tuple[str, tuple[float, float]]],
        grid: list[list[str]],
        elevation: list[list[str]],
        levels: list[list[int]],
        main_base: bool = False,
        main_building: tuple[float, float] | None = None) -> list[str]:
    """Return human-readable violations for one base cluster (empty when valid)."""
    issues: list[str] = []
    pad_radius = base_pad_radius(main_base)
    if not footprint_ok(grid, levels, elevation, center, pad_radius):
        issues.append(
            f"base center {center} lacks a flat same-elevation {pad_radius:.1f}-tile buildable pad")
        return issues
    cx, cy = center
    base_x = int(math.floor(cx))
    base_y = int(math.floor(cy))
    base_level = levels[base_y][base_x]
    if main_base:
        if main_building is None:
            issues.append("main base is missing its main building position")
        else:
            if math.dist(center, main_building) + HQ_FOOTPRINT_RADIUS > pad_radius + 1e-6:
                issues.append(
                    f"main building at {main_building} must sit inside the {pad_radius:.1f}-tile main base pad")
            if not footprint_ok(
                    grid, levels, elevation, main_building, HQ_FOOTPRINT_RADIUS, base_level):
                issues.append(
                    f"main building at {main_building} must sit on flat same-elevation buildable land")

    loam_positions: list[tuple[float, float]] = []
    lumen_positions: list[tuple[float, float]] = []
    for kind, position in nodes:
        if kind == "loam":
            loam_positions.append(position)
        elif kind == "lumen":
            lumen_positions.append(position)
        else:
            issues.append(f"unknown resource node kind '{kind}'")
            continue
        if not footprint_ok(
                grid, levels, elevation, position, node_footprint_radius(kind), base_level):
            issues.append(
                f"{kind} node at {position} must sit on flat same-elevation buildable land")
        distance = math.dist(center, position)
        max_node_distance = max_base_node_distance(main_base)
        if distance < MIN_BASE_NODE_DISTANCE - 1e-6 or distance > max_node_distance + 1e-6:
            issues.append(
                f"{kind} node at {position} is {distance:.2f} tiles from the base "
                f"(expected {MIN_BASE_NODE_DISTANCE:.1f}-{max_node_distance:.1f})")
        if main_base and main_building is not None:
            building_distance = math.dist(main_building, position)
            if (building_distance < MIN_MAIN_BUILDING_NODE_DISTANCE - 1e-6 or
                    building_distance > MAX_MAIN_BUILDING_NODE_DISTANCE + 1e-6):
                issues.append(
                    f"{kind} node at {position} is {building_distance:.2f} tiles from main building "
                    f"{main_building} (expected {MIN_MAIN_BUILDING_NODE_DISTANCE:.1f}-"
                    f"{MAX_MAIN_BUILDING_NODE_DISTANCE:.1f})")
        if distance < pad_radius + node_footprint_radius(kind) + 0.1 - 1e-6:
            issues.append(
                f"{kind} node at {position} intrudes on the {pad_radius:.1f}-tile base build pad")

    if len(loam_positions) < 2:
        issues.append("base cluster needs at least two Loam beds")
    if not lumen_positions:
        issues.append("base cluster needs at least one Lumen Hearthwell")

    all_positions = loam_positions + lumen_positions
    for i in range(len(all_positions)):
        for j in range(i + 1, len(all_positions)):
            spacing = math.dist(all_positions[i], all_positions[j])
            if spacing < MIN_NODE_SPACING - 1e-6:
                issues.append(
                    f"resource nodes at {all_positions[i]} and {all_positions[j]} overlap "
                    f"(spacing {spacing:.2f})")

    if loam_positions:
        loam_world = [math.atan2(y - cy, x - cx) for x, y in loam_positions]
        sorted_angles = sorted(angle % (2.0 * math.pi) for angle in loam_world)
        if len(sorted_angles) == 1:
            largest_gap = 2.0 * math.pi
            arc_center = sorted_angles[0]
            span = 0.0
        else:
            gaps = []
            for index in range(len(sorted_angles)):
                next_angle = sorted_angles[(index + 1) % len(sorted_angles)]
                if index == len(sorted_angles) - 1:
                    next_angle += 2.0 * math.pi
                gaps.append(next_angle - sorted_angles[index])
            gap_index = max(range(len(gaps)), key=lambda index: gaps[index])
            largest_gap = gaps[gap_index]
            span = 2.0 * math.pi - largest_gap
            arc_start = sorted_angles[(gap_index + 1) % len(sorted_angles)]
            arc_center = arc_start + span / 2.0
            arc_center = (arc_center + 2.0 * math.pi) % (2.0 * math.pi)
        span_degrees = math.degrees(span)
        if span_degrees > MAX_LOAM_ARC_SPAN_DEG + 1e-6:
            issues.append(
                f"Loam beds span {span_degrees:.1f} degrees instead of a compact arc "
                f"(max {MAX_LOAM_ARC_SPAN_DEG:.0f})")
        half_span = span / 2.0
        lumen_sides: list[int] = []
        for position in lumen_positions:
            angle = math.atan2(position[1] - cy, position[0] - cx)
            delta = abs(normalize_angle(angle - arc_center))
            if delta <= half_span + math.radians(LUMEN_END_MIN_GAP_DEG):
                issues.append(
                    f"Lumen node at {position} sits inside/too close to the Loam arc "
                    "(Hearthwell must be beyond an end of the Loam line, never between base and Loam)")
            elif delta > half_span + math.radians(LUMEN_END_MAX_GAP_DEG):
                issues.append(
                    f"Lumen node at {position} is detached from the ends of the Loam line")
            signed_delta = normalize_angle(angle - arc_center)
            lumen_sides.append(1 if signed_delta >= 0 else -1)
        if len(lumen_positions) == 2 and lumen_sides[0] == lumen_sides[1]:
            issues.append("two-Lumen base must place one Hearthwell at each end of the Loam line")
    return issues


def cluster_nodes(nodes: list[dict]) -> list[list[dict]]:
    clusters: list[list[dict]] = []
    remaining = list(nodes)
    while remaining:
        seed = remaining.pop(0)
        cluster = [seed]
        changed = True
        while changed:
            changed = False
            for node in list(remaining):
                if any(
                        math.dist(node["position"], member["position"]) <= CLUSTER_JOIN_DISTANCE
                        for member in cluster):
                    cluster.append(node)
                    remaining.remove(node)
                    changed = True
        clusters.append(cluster)
    return clusters


def validate_base_clusters(
        base_sites: list[dict],
        starts: list[list[float]],
        nodes: list[dict],
        grid: list[list[str]],
        elevation: list[list[str]]) -> list[str]:
    """Validate every base cluster against explicit base-site centers."""
    issues: list[str] = []
    if not base_sites:
        return ["scenario is missing baseSites metadata"]
    levels = effective_elevation(elevation, grid)
    centers = []
    for index, site in enumerate(base_sites):
        if not isinstance(site, dict) or "center" not in site or len(site["center"]) != 2:
            issues.append(f"baseSites[{index}] must contain a [x, y] center")
            continue
        centers.append((float(site["center"][0]), float(site["center"][1])))
    if len(centers) != len(base_sites):
        return issues

    main_building_by_site: dict[int, tuple[float, float]] = {}
    for start in starts:
        main_building = (float(start[0]), float(start[1]))
        nearest_index = min(
            range(len(centers)),
            key=lambda index: (math.dist(main_building, centers[index]), index))
        main_center = centers[nearest_index]
        if math.dist(main_building, main_center) + HQ_FOOTPRINT_RADIUS > MAIN_BASE_PAD_RADIUS + 1e-6:
            issues.append(
                f"start/main building at {main_building} is not inside a {MAIN_BASE_PAD_RADIUS:.1f}-tile main base pad")
            continue
        if nearest_index in main_building_by_site:
            issues.append(f"base site {main_center} has more than one start/main building")
            continue
        main_building_by_site[nearest_index] = main_building

    clusters = cluster_nodes(nodes)
    unassigned = list(range(len(centers)))
    for cluster in clusters:
        cx = sum(float(node["position"][0]) for node in cluster) / len(cluster)
        cy = sum(float(node["position"][1]) for node in cluster) / len(cluster)
        if not unassigned:
            issues.append(f"resource cluster near ({cx:.1f},{cy:.1f}) has no base site")
            continue
        nearest_index = min(
            unassigned,
            key=lambda index: (
                sum(math.dist(centers[index], (float(node["position"][0]), float(node["position"][1])))
                    for node in cluster),
                index))
        base_center = centers[nearest_index]
        main_base = nearest_index in main_building_by_site
        if math.dist((cx, cy), base_center) > max_base_node_distance(main_base) + 1.0:
            issues.append(
                f"resource cluster near ({cx:.1f},{cy:.1f}) is too far from base site {base_center}")
        unassigned.remove(nearest_index)
        cluster_nodes_list = [
            (node["kind"], (float(node["position"][0]), float(node["position"][1])))
            for node in cluster]
        issues.extend(validate_base_geometry(
            base_center, cluster_nodes_list, grid, elevation, levels,
            main_base=main_base,
            main_building=main_building_by_site.get(nearest_index)))
    for index in unassigned:
        issues.append(f"base site {centers[index]} has no nearby resource cluster")
    if issues:
        return issues
    main_centers = [centers[index] for index in main_building_by_site]
    expansion_centers = [centers[index] for index in range(len(centers)) if index not in main_building_by_site]
    if main_centers and expansion_centers:
        main_free = free_buildable_area(MAIN_BASE_PAD_RADIUS)
        expansion_free = free_buildable_area(BASE_PAD_RADIUS)
        ratio = main_free / expansion_free if expansion_free > 0 else 0.0
        if ratio < MIN_MAIN_TO_EXPANSION_AREA_RATIO - 1e-6 or ratio > MAX_MAIN_TO_EXPANSION_AREA_RATIO + 1e-6:
            issues.append(
                f"main base free build space is {ratio:.2f}x an expansion pad "
                f"(expected {MIN_MAIN_TO_EXPANSION_AREA_RATIO:.1f}-{MAX_MAIN_TO_EXPANSION_AREA_RATIO:.1f}x)")
    return issues
