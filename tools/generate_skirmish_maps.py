#!/usr/bin/env python3
"""Generate deterministic competitive skirmish and PvE maps/scenarios.

Produces six original 2-player 180-degree rotationally symmetric competitive
maps (curved rivers/lakes, multi-tier elevation 0..3, 2-wide ramps, bridges,
fords, watchtowers/destructibles where designed), one dedicated 4-player
90-degree rotationally symmetric PvE map, and the 9-slot radial Ninefold Basin
FFA map. All scenarios include symmetry/fairness metadata checked by
DataValidator.

Run: python3 tools/generate_skirmish_maps.py --data data
"""
from __future__ import annotations

import argparse
import json
import math
from collections import deque
from pathlib import Path

import base_layout
from base_layout import (
    BASE_PAD_RADIUS,
    MAIN_BASE_PAD_RADIUS,
    BaseRequest,
    base_node_layout,
    footprint_ok,
    node_footprint_radius,
)

LAND = "."
CLIFF = "#"
SHALLOW = "s"
DEEP = "d"
BRIDGE = "b"

CLUSTER_JOIN_DISTANCE = base_layout.CLUSTER_JOIN_DISTANCE
ELEV_LEVEL = {".": 0, "0": 0, "^": 1, "1": 1, "2": 2, "3": 3}


def resolve_biome(scenario_id: str) -> str:
    """Mirror of WorldShaders.ResolveBiomeId for generation-time biome selection."""
    sid = (scenario_id or "").lower()
    if sid.startswith("coop_"):
        if sid.startswith("coop_01") or sid.startswith("coop_07b"):
            return "drowned_terrace"
        if sid.startswith("coop_02") or sid.startswith("coop_06"):
            return "glass_flats"
        if sid.startswith("coop_03") or sid.startswith("coop_07a"):
            return "highland_canal"
        if sid.startswith("coop_04"):
            return "ember_basin"
        return "ninefold_sanctum"
    if "drowned" in sid:
        return "drowned_terrace"
    if "highland" in sid:
        return "highland_canal"
    if "glass" in sid:
        return "glass_flats"
    if "ember" in sid:
        return "ember_basin"
    if "ninefold" in sid or "fourfold" in sid:
        return "ninefold_sanctum"
    if sid.startswith("campaign_finale"):
        return "ninefold_sanctum"
    if sid.startswith("campaign_rorgh"):
        return "ninefold_sanctum"
    if sid.startswith("campaign_unwritten"):
        return "glass_flats"
    if sid.startswith("campaign_choir"):
        return "ember_basin" if (sid.endswith("_05b") or sid.endswith("_06")) else "drowned_terrace"
    if sid.startswith("campaign_earthans"):
        return "hearthline_meadow" if (sid.endswith("_01") or sid.endswith("_02")) else "highland_canal"
    return "hearthline_meadow"


def ascii_rows(text: str) -> list[str]:
    """Strip comment/blank lines from a terrain or elevation ASCII block."""
    return [line.rstrip("\r\n \t") for line in text.splitlines()
            if line.strip() and not line.lstrip().startswith(";")]


def scenario_v2(scenario: dict, terrain_text: str, elevation_text: str | None) -> dict:
    """Build a self-contained unified v2 scenario dict from a v1 scenario + ASCII layers."""
    scenario_id = scenario["id"]
    terrain = ascii_rows(terrain_text)
    if not terrain:
        raise ValueError(f"scenario {scenario_id} has no terrain rows")
    migrated: dict = {
        "formatVersion": 2,
        "id": scenario_id,
        "name": scenario.get("name", scenario_id),
        "biome": resolve_biome(scenario_id),
        "width": len(terrain[0]),
        "height": len(terrain),
        "terrain": terrain,
    }
    if elevation_text is not None:
        migrated["elevation"] = ascii_rows(elevation_text)
    if scenario.get("metadata"):
        migrated["metadata"] = scenario["metadata"]
    migrated["starts"] = scenario.get("starts", [])
    migrated["nodes"] = scenario.get("nodes", [])
    if scenario.get("baseSites"):
        migrated["baseSites"] = scenario["baseSites"]
    if scenario.get("watchtowers"):
        migrated["watchtowers"] = scenario["watchtowers"]
    if scenario.get("destructibles"):
        migrated["destructibles"] = scenario["destructibles"]
    return migrated


def level_for_glyph(glyph: str) -> int:
    return ELEV_LEVEL.get(glyph, 0)


def effective_elevation(elevation: list[list[str]], grid: list[list[str]] | None = None) -> list[list[int]]:
    """Resolve ramp glyph levels using the same adjacent land-minimum rule as TerrainGrid."""
    height = len(elevation)
    width = len(elevation[0])
    levels = [[level_for_glyph(elevation[y][x]) for x in range(width)] for y in range(height)]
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
                lowest = min(lowest, level_for_glyph(elevation[ny][nx]))
                found = True
            levels[y][x] = lowest if found else 0
    return levels


class MapBuilder:
    def __init__(
            self,
            width: int,
            height: int,
            start0: tuple[float, float],
            symmetry_order: int = 2):
        if symmetry_order not in (1, 2, 4):
            raise ValueError(f"Unsupported symmetry order {symmetry_order}")
        if symmetry_order == 4 and width != height:
            raise ValueError("90-degree rotational symmetry requires a square map")
        self.width = width
        self.height = height
        self.symmetry_order = symmetry_order
        self.grid = [[LAND for _ in range(width)] for _ in range(height)]
        self.elevation = [["." for _ in range(width)] for _ in range(height)]
        self.start0 = start0
        self.protected_footprint: set[tuple[int, int]] = set()
        if symmetry_order == 1:
            self.start1 = start0
            self.starts = [
                {"slot": 0, "center": [round(start0[0], 3), round(start0[1], 3)]},
            ]
        elif symmetry_order == 2:
            self.start1 = (width - start0[0], height - start0[1])
            self.starts = [
                {"slot": 0, "center": [round(start0[0], 3), round(start0[1], 3)]},
                {"slot": 1, "center": [round(self.start1[0], 3), round(self.start1[1], 3)]},
            ]
        else:
            self.start1 = self.rotate_point(start0, 1)
            self.starts = [
                {"slot": slot, "center": list(self.rotate_point(start0, slot))}
                for slot in range(symmetry_order)
            ]

    def rotate_cell(self, x: int, y: int) -> tuple[int, int]:
        if self.symmetry_order == 1:
            return (x, y)
        if self.symmetry_order == 4:
            return (self.height - 1 - y, x)
        return (self.width - 1 - x, self.height - 1 - y)

    def cell_orbit(self, x: int, y: int) -> list[tuple[int, int]]:
        points: list[tuple[int, int]] = []
        cx, cy = x, y
        for _ in range(self.symmetry_order):
            if (cx, cy) not in points:
                points.append((cx, cy))
            cx, cy = self.rotate_cell(cx, cy)
        return points

    def rotate_point(self, point: tuple[float, float], steps: int = 1) -> tuple[float, float]:
        x, y = point
        for _ in range(steps % self.symmetry_order):
            if self.symmetry_order == 4:
                x, y = self.width - y, x
            else:
                x, y = self.width - x, self.height - y
        return (round(x, 3), round(y, 3))

    def set_sym(self, x: int, y: int, glyph: str) -> None:
        for cx, cy in self.cell_orbit(x, y):
            if 0 <= cx < self.width and 0 <= cy < self.height:
                self.grid[cy][cx] = glyph

    def rect_sym(self, x0: int, y0: int, x1: int, y1: int, glyph: str) -> None:
        for y in range(min(y0, y1), max(y0, y1) + 1):
            for x in range(min(x0, x1), max(x0, x1) + 1):
                self.set_sym(x, y, glyph)

    def ellipse_sym(self, cx: float, cy: float, rx: float, ry: float, glyph: str) -> None:
        for y in range(self.height):
            for x in range(self.width):
                px = x + 0.5
                py = y + 0.5
                if ((px - cx) / rx) ** 2 + ((py - cy) / ry) ** 2 <= 1.0:
                    self.set_sym(x, y, glyph)

    def rotated_ellipse_sym(
            self, cx: float, cy: float, rx: float, ry: float,
            angle_radians: float, glyph: str, wobble: float = 0.0, lobes: int = 4) -> None:
        ca = math.cos(angle_radians)
        sa = math.sin(angle_radians)
        for y in range(self.height):
            for x in range(self.width):
                px = x + 0.5 - cx
                py = y + 0.5 - cy
                if wobble:
                    theta = math.atan2(py, px)
                    scale = 1.0 + wobble * math.cos(lobes * theta)
                else:
                    scale = 1.0
                lx = (px * ca + py * sa) / (rx * scale)
                ly = (-px * sa + py * ca) / (ry * scale)
                if lx * lx + ly * ly <= 1.0:
                    self.set_sym(x, y, glyph)

    def paint_curve_sym(
            self, y_values: range | list[int], center_x_fn, half_width: float,
            shallow_glyph: str = SHALLOW, deep_glyph: str | None = DEEP,
            deep_half_width: float = 0.0) -> None:
        for y in y_values:
            cx = center_x_fn(y)
            for x in range(self.width):
                if abs(x + 0.5 - cx) <= half_width:
                    self.set_sym(x, y, shallow_glyph)
                if deep_glyph is not None and abs(x + 0.5 - cx) <= deep_half_width:
                    self.set_sym(x, y, deep_glyph)

    def clear_land_footprint_sym(self, cx: float, cy: float, radius: float) -> None:
        radius_squared = radius * radius
        for y in range(self.height):
            for x in range(self.width):
                closest_x = min(max(cx, x), x + 1)
                closest_y = min(max(cy, y), y + 1)
                dx = cx - closest_x
                dy = cy - closest_y
                if dx * dx + dy * dy <= radius_squared + 1e-6:
                    self.set_sym(x, y, LAND)

    def clear_land_ellipse_sym(self, cx: float, cy: float, rx: float, ry: float) -> None:
        for y in range(self.height):
            for x in range(self.width):
                px = x + 0.5
                py = y + 0.5
                if ((px - cx) / rx) ** 2 + ((py - cy) / ry) ** 2 <= 1.0:
                    self.set_sym(x, y, LAND)

    def set_elev_sym(self, x: int, y: int, glyph: str) -> None:
        for cx, cy in self.cell_orbit(x, y):
            if 0 <= cx < self.width and 0 <= cy < self.height and self.grid[cy][cx] == LAND:
                self.elevation[cy][cx] = glyph

    def rect_elev_sym(self, x0: int, y0: int, x1: int, y1: int, glyph: str) -> None:
        for y in range(min(y0, y1), max(y0, y1) + 1):
            for x in range(min(x0, x1), max(x0, x1) + 1):
                self.set_elev_sym(x, y, glyph)

    def ellipse_elev_sym(self, cx: float, cy: float, rx: float, ry: float, glyph: str) -> None:
        for y in range(self.height):
            for x in range(self.width):
                px = x + 0.5
                py = y + 0.5
                if ((px - cx) / rx) ** 2 + ((py - cy) / ry) ** 2 <= 1.0:
                    self.set_elev_sym(x, y, glyph)

    def rotated_elev_ellipse_sym(
            self, cx: float, cy: float, rx: float, ry: float,
            angle_radians: float, glyph: str,
            wobble: float = 0.0, lobes: int = 4) -> None:
        ca = math.cos(angle_radians)
        sa = math.sin(angle_radians)
        for y in range(self.height):
            for x in range(self.width):
                px = x + 0.5 - cx
                py = y + 0.5 - cy
                if wobble:
                    theta = math.atan2(py, px)
                    scale = 1.0 + wobble * math.cos(lobes * theta)
                else:
                    scale = 1.0
                lx = (px * ca + py * sa) / (rx * scale)
                ly = (-px * sa + py * ca) / (ry * scale)
                if lx * lx + ly * ly <= 1.0:
                    self.set_elev_sym(x, y, glyph)

    def carve_ramp_sym(
            self, x_hint: int, y_hint: int,
            low_level: int, high_level: int, width: int = 2,
            search_radius: int = 12) -> list[tuple[int, int, str]]:
        """Convert boundary cells on the lower terrace into 2-wide ramp glyphs."""
        candidates: list[tuple[float, int, int]] = []
        for y in range(max(0, y_hint - search_radius), min(self.height, y_hint + search_radius + 1)):
            for x in range(max(0, x_hint - search_radius), min(self.width, x_hint + search_radius + 1)):
                if self.grid[y][x] != LAND or self.elevation[y][x] == "r":
                    continue
                if level_for_glyph(self.elevation[y][x]) != low_level:
                    continue
                touches_high = False
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if (0 <= nx < self.width and 0 <= ny < self.height and
                            self.grid[ny][nx] == LAND and
                            level_for_glyph(self.elevation[ny][nx]) == high_level):
                        touches_high = True
                        break
                if touches_high:
                    candidates.append((math.dist((x, y), (x_hint, y_hint)), x, y))
        if not candidates:
            raise ValueError(f"No ramp boundary near ({x_hint},{y_hint}) between {low_level} and {high_level}")
        candidates.sort()
        chosen = [(candidates[0][1], candidates[0][2])]
        if width > 1:
            # Find an adjacent boundary candidate to form a wide ramp.
            base_x, base_y = chosen[0]
            for _, x, y in candidates[1:]:
                if abs(x - base_x) + abs(y - base_y) == 1:
                    chosen.append((x, y))
                    break
            if len(chosen) < width:
                # Fallback: pick another nearby boundary cell (must still touch high ground).
                for _, x, y in candidates[1:]:
                    if (x, y) in chosen:
                        continue
                    if abs(x - base_x) <= 2 and abs(y - base_y) <= 2:
                        chosen.append((x, y))
                        if len(chosen) >= width:
                            break
        result: list[tuple[int, int, str]] = []
        for x, y in chosen[:width]:
            self.set_elev_sym(x, y, "r")
            for cx, cy in self.cell_orbit(x, y):
                if 0 <= cx < self.width and 0 <= cy < self.height and self.grid[cy][cx] == LAND:
                    result.append((cx, cy, self.elevation[cy][cx]))
        return result

    def carve_ramp_sym_to_level(
            self, x_hint: int, y_hint: int,
            low_level: int, high_level: int, width: int = 2,
            search_radius: int = 7) -> list[tuple[int, int]]:
        # Compatibility wrapper returning coordinates.
        return [(x, y) for x, y, _ in self.carve_ramp_sym(x_hint, y_hint, low_level, high_level, width, search_radius)]

    def has_elevation(self) -> bool:
        return any(glyph != "." for row in self.elevation for glyph in row)

    def elevation_text(self, title: str) -> str:
        return (f"; {title} elevation layer: . low  ^ tier 1  2 tier 2  3 tier 3  r ramp\n" +
                "\n".join("".join(row) for row in self.elevation) + "\n")

    def line_sym(self, cells: list[tuple[int, int]], glyph: str) -> None:
        for x, y in cells:
            self.set_sym(x, y, glyph)

    def is_land_cell(self, x: int, y: int) -> bool:
        return 0 <= x < self.width and 0 <= y < self.height and self.grid[y][x] == LAND

    def build_nodes(
            self,
            requests: list[BaseRequest],
            obstacles: list[tuple[float, float, float]] | None = None,
            angle_step: int = 15,
            center_step: float = 0.5) -> tuple[list[dict], list[dict]]:
        """Place symmetric base clusters and return (nodes, baseSites).

        Base pads and resource footprints are flattened onto the base's current
        elevation tier. Candidates are rejected if their footprint touches
        water, cliffs, bridges, or ramps.
        """
        obstacles = list(obstacles or [])
        placed_sites: list[dict] = []
        placed_nodes: list[dict] = []
        nodes: list[dict] = []
        base_sites: list[dict] = []
        level_glyph = {0: ".", 1: "^", 2: "2", 3: "3"}

        def orbit_point(point: tuple[float, float]) -> list[tuple[float, float]]:
            return [self.rotate_point(point, step) for step in range(self.symmetry_order)]

        def footprint_cells(center: tuple[float, float], radius: float) -> list[tuple[int, int]]:
            cx, cy = center
            width, height = self.width, self.height
            min_x = int(math.floor(cx - radius))
            max_x = int(math.floor(cx + radius))
            min_y = int(math.floor(cy - radius))
            max_y = int(math.floor(cy + radius))
            cells: list[tuple[int, int]] = []
            radius_squared = radius * radius
            for y in range(min_y, max_y + 1):
                for x in range(min_x, max_x + 1):
                    closest_x = min(max(cx, x), x + 1)
                    closest_y = min(max(cy, y), y + 1)
                    dx = cx - closest_x
                    dy = cy - closest_y
                    if dx * dx + dy * dy < radius_squared - 1e-6:
                        cells.append((x, y))
            return cells

        def collision_issues(
                new_sites: list[tuple[float, float]],
                new_nodes: list[dict],
                pad_radius: float) -> list[str]:
            issues: list[str] = []
            for copy_a in range(len(new_sites)):
                copy_a_nodes = [node for node in new_nodes if node["copy"] == copy_a]
                for copy_b in range(copy_a + 1, len(new_sites)):
                    copy_b_nodes = [node for node in new_nodes if node["copy"] == copy_b]
                    if math.dist(new_sites[copy_a], new_sites[copy_b]) < pad_radius * 2.0 + 0.2:
                        issues.append("symmetric base copies overlap")
                    for node_a in copy_a_nodes:
                        for node_b in copy_b_nodes:
                            if math.dist(node_a["position"], node_b["position"]) <= CLUSTER_JOIN_DISTANCE + 0.05:
                                issues.append("symmetric base clusters are too close")
            def centroid(nodes: list[dict], copy: int) -> tuple[float, float]:
                members = [node for node in nodes if node["copy"] == copy]
                return (
                    sum(node["position"][0] for node in members) / len(members),
                    sum(node["position"][1] for node in members) / len(members),
                )

            for site in new_sites:
                for node in new_nodes:
                    if math.dist(site, node["position"]) < (
                            pad_radius + node_footprint_radius(node["kind"]) + 0.2):
                        issues.append("base pad overlaps a resource node")
            # Cluster ownership is resolved by comparing cluster centers, not individual
            # node proximity: large main-base rings can legitimately sit closer to an
            # expansion site than to their own center.
            for copy_index, own_site in enumerate(new_sites):
                center = centroid(new_nodes, copy_index)
                own_distance = math.dist(center, own_site)
                for other_index, other_site in enumerate(new_sites):
                    if other_index == copy_index:
                        continue
                    if math.dist(center, other_site) <= own_distance + 0.25:
                        issues.append("resource cluster is closer to another base site")
            for existing in placed_sites:
                for site in new_sites:
                    if math.dist(site, existing["center"]) < (pad_radius + existing["pad"] + 0.2):
                        issues.append("base pads overlap another base")
                for node in new_nodes:
                    if math.dist(existing["center"], node["position"]) < (
                            existing["pad"] + node_footprint_radius(node["kind"]) + 0.2):
                        issues.append("a resource node overlaps another base pad")
                existing_members = [
                    node for node in placed_nodes
                    if node["cluster"] == existing["cluster"] and node["copy"] == existing["copy"]]
                existing_center = (
                    sum(node["position"][0] for node in existing_members) / len(existing_members),
                    sum(node["position"][1] for node in existing_members) / len(existing_members))
                for copy_index, site in enumerate(new_sites):
                    center = centroid(new_nodes, copy_index)
                    if math.dist(center, existing["center"]) <= math.dist(center, site) + 0.25:
                        issues.append("new resource cluster is closer to another base site")
                if existing_members:
                    own_existing_distance = math.dist(existing_center, existing["center"])
                    for site in new_sites:
                        if math.dist(existing_center, site) <= own_existing_distance + 0.25:
                            issues.append("existing resource cluster is closer to another base site")
                for existing_node in placed_nodes:
                    for site in new_sites:
                        if math.dist(site, existing_node["position"]) < (
                                pad_radius + node_footprint_radius(existing_node["kind"]) + 0.2):
                            issues.append("base pad overlaps another base's resource node")
                    for node in new_nodes:
                        if math.dist(existing_node["position"], node["position"]) <= CLUSTER_JOIN_DISTANCE + 0.05:
                            issues.append("resource clusters from different bases are too close")
            for ox, oy, radius in obstacles:
                obstacle = (ox, oy)
                for site in new_sites:
                    if math.dist(site, obstacle) < pad_radius + radius + 0.2:
                        issues.append("base pad overlaps an obstacle")
                for node in new_nodes:
                    if math.dist(node["position"], obstacle) < (
                            node_footprint_radius(node["kind"]) + radius + 0.2):
                        issues.append("resource node overlaps an obstacle")
            return issues

        for request in requests:
            pad_radius = MAIN_BASE_PAD_RADIUS if request.main else BASE_PAD_RADIUS
            anchor = (round(float(request.anchor[0]), 3), round(float(request.anchor[1]), 3))
            if request.fixed:
                centers = [anchor]
            else:
                step = center_step
                steps = int(round(request.search_radius / step))
                candidates: list[tuple[float, tuple[float, float]]] = []
                for iy in range(-steps, steps + 1):
                    for ix in range(-steps, steps + 1):
                        point = (round(anchor[0] + ix * step, 3), round(anchor[1] + iy * step, 3))
                        distance = math.dist(point, anchor)
                        if distance <= request.search_radius + 1e-6:
                            candidates.append((distance, point))
                candidates.sort(key=lambda entry: (entry[0], entry[1][1], entry[1][0]))
                centers = [point for _, point in candidates]

            if request.preferred_angle is not None:
                preferred = request.preferred_angle
            else:
                preferred = math.degrees(math.atan2(
                    self.height / 2.0 - anchor[1], self.width / 2.0 - anchor[0]))
            angles = sorted(
                range(-180, 180, angle_step),
                key=lambda angle: (
                    abs(base_layout.normalize_angle(math.radians(angle - preferred))), angle))
            if request.n_lumen == 1:
                sides = ((request.preferred_side, -request.preferred_side)
                         if request.preferred_side in (1, -1) else (1, -1))
            else:
                sides = (1,)

            found = None
            levels = base_layout.effective_elevation(self.elevation, self.grid)
            for center in centers:
                center_cell = (int(math.floor(center[0])), int(math.floor(center[1])))
                if not (0 <= center_cell[0] < self.width and 0 <= center_cell[1] < self.height):
                    continue
                if self.grid[center_cell[1]][center_cell[0]] != LAND:
                    continue
                orbit_sites = orbit_point(center)
                if any(
                        not (0 <= int(math.floor(site[0])) < self.width and
                             0 <= int(math.floor(site[1])) < self.height)
                        for site in orbit_sites):
                    continue
                base_level = levels[center_cell[1]][center_cell[0]]
                base_glyph = level_glyph[base_level]
                pad_cells = []
                for site in orbit_sites:
                    pad_cells.extend(footprint_cells(site, pad_radius))
                pad_invalid = False
                pad_clear: set[tuple[int, int]] = set()
                for x, y in pad_cells:
                    if not (0 <= x < self.width and 0 <= y < self.height):
                        pad_invalid = True
                        break
                    if self.elevation[y][x] == "r":
                        if self.grid[y][x] != LAND:
                            pad_invalid = True
                            break
                        pad_clear.add((x, y))
                        continue
                    glyph = self.grid[y][x]
                    if glyph != LAND:
                        if glyph == BRIDGE or (glyph == DEEP and not request.main):
                            pad_invalid = True
                            break
                        pad_clear.add((x, y))
                if pad_invalid:
                    continue
                for angle in angles:
                    for side in sides:
                        rep_nodes = base_node_layout(
                            center, angle, request.n_loam, request.n_lumen, side,
                            main_base=request.main,
                            loam_span_degrees=request.loam_span_degrees,
                            lumen_end_offset_degrees=request.lumen_end_offset_degrees)
                        try:
                            main_building = (
                                base_layout.main_building_position(center, angle, rep_nodes)
                                if request.main else None)
                        except ValueError:
                            continue
                        new_nodes: list[dict] = []
                        flatten_cells: set[tuple[int, int]] = set(pad_cells)
                        clear_cells: set[tuple[int, int]] = set(pad_clear)
                        valid = True
                        for kind, position in rep_nodes:
                            for copy_index, (rx, ry) in enumerate(orbit_point(position)):
                                cell = (int(math.floor(rx)), int(math.floor(ry)))
                                if not (0 <= cell[0] < self.width and 0 <= cell[1] < self.height):
                                    valid = False
                                    break
                                node_cells = footprint_cells(
                                    (rx, ry), node_footprint_radius(kind))
                                for x, y in node_cells:
                                    if not (0 <= x < self.width and 0 <= y < self.height):
                                        valid = False
                                        break
                                    if self.elevation[y][x] == "r":
                                        if self.grid[y][x] != LAND:
                                            valid = False
                                            break
                                        clear_cells.add((x, y))
                                        continue
                                    if self.grid[y][x] != LAND:
                                        glyph = self.grid[y][x]
                                        if glyph != BRIDGE and (request.main or glyph != DEEP):
                                            clear_cells.add((x, y))
                                        else:
                                            valid = False
                                            break
                                if not valid:
                                    break
                                flatten_cells.update(node_cells)
                                new_nodes.append({
                                    "kind": kind,
                                    "position": (rx, ry),
                                    "copy": copy_index,
                                })
                            if not valid:
                                break
                        if not valid:
                            continue
                        # Reject any duplicate node cells (e.g., overlapping symmetry copies).
                        if len({(int(math.floor(n["position"][0])), int(math.floor(n["position"][1])))
                                for n in new_nodes}) != len(new_nodes):
                            continue
                        if any(
                                cell in self.protected_footprint and
                                self.elevation[cell[1]][cell[0]] != base_glyph
                                for cell in flatten_cells):
                            continue
                        if collision_issues(orbit_sites, new_nodes, pad_radius):
                            continue

                        # Temporarily clear/flatten the proposed footprint to validate geometry.
                        saved_elev = [(x, y, self.elevation[y][x]) for x, y in flatten_cells]
                        saved_grid = [(x, y, self.grid[y][x]) for x, y in clear_cells]
                        for x, y in clear_cells:
                            self.grid[y][x] = LAND
                        for x, y in flatten_cells:
                            self.elevation[y][x] = base_glyph
                        temp_levels = base_layout.effective_elevation(self.elevation, self.grid)
                        geometry_issues = base_layout.validate_base_geometry(
                            center, rep_nodes, self.grid, self.elevation, temp_levels,
                            main_base=request.main, main_building=main_building)
                        for x, y, glyph in saved_elev:
                            self.elevation[y][x] = glyph
                        for x, y, glyph in saved_grid:
                            self.grid[y][x] = glyph
                        if geometry_issues:
                            continue
                        found = (
                            center, rep_nodes, orbit_sites, new_nodes,
                            flatten_cells, clear_cells, base_glyph, main_building)
                        break
                    if found is not None:
                        break
                if found is not None:
                    break
            if found is None:
                raise ValueError(
                    f"No valid base layout near anchor {anchor} "
                    f"(main={request.main}, search={request.search_radius})")

            center, rep_nodes, orbit_sites, new_nodes, flatten_cells, clear_cells, base_glyph, main_building = found
            for x, y in clear_cells:
                self.grid[y][x] = LAND
            for x, y in flatten_cells:
                self.elevation[y][x] = base_glyph
            self.protected_footprint.update(flatten_cells)
            if request.main and main_building is not None:
                for copy_index, site in enumerate(orbit_sites):
                    rotated_building = self.rotate_point(main_building, copy_index)
                    building_center = [round(rotated_building[0], 3), round(rotated_building[1], 3)]
                    for start_entry in self.starts:
                        if math.dist(start_entry["center"], site) <= 0.05:
                            start_entry["center"] = building_center
                            break
            cluster_index = len(placed_sites)
            for kind, position in rep_nodes:
                for copy_index, (rx, ry) in enumerate(orbit_point(position)):
                    amount = request.loam_amount if kind == "loam" else request.lumen_amount
                    nodes.append({"kind": kind, "position": [rx, ry], "amount": amount})
                    placed_nodes.append({
                        "kind": kind,
                        "position": (rx, ry),
                        "copy": copy_index,
                        "cluster": cluster_index,
                    })
            for copy_index, site in enumerate(orbit_sites):
                base_sites.append({"center": [site[0], site[1]]})
                placed_sites.append({
                    "center": site,
                    "pad": pad_radius,
                    "main": request.main,
                    "copy": copy_index,
                    "cluster": cluster_index,
                })
        self.repair_elevation_connectivity(nodes)
        return nodes, base_sites

    def repair_elevation_connectivity(self, nodes: list[dict]) -> None:
        """Keep base pads valid while repairing ramps and land connectivity after flattening."""
        if not self.has_elevation():
            return
        from collections import deque

        glyph_for = {0: ".", 1: "^", 2: "2", 3: "3"}
        protected = set(self.protected_footprint)

        def recompute() -> list[list[int]]:
            return effective_elevation(self.elevation, self.grid)

        def passable(x: int, y: int) -> bool:
            return (0 <= x < self.width and 0 <= y < self.height and
                    self.grid[y][x] in (LAND, BRIDGE))

        # Cells near base pads may need a narrow terrace step to avoid >1 tier walls.
        adjustable: set[tuple[int, int]] = set()
        for px, py in protected:
            for dy in range(-3, 4):
                for dx in range(-3, 4):
                    nx, ny = px + dx, py + dy
                    if 0 <= nx < self.width and 0 <= ny < self.height:
                        adjustable.add((nx, ny))

        levels = recompute()
        for _ in range(12):
            changed = False
            for y in range(self.height):
                for x in range(self.width):
                    if ((x, y) in protected or (x, y) not in adjustable or
                            self.grid[y][x] != LAND or self.elevation[y][x] == "r"):
                        continue
                    orbit = self.cell_orbit(x, y)
                    if any(
                            cell in protected or cell not in adjustable or
                            self.grid[cell[1]][cell[0]] != LAND or
                            self.elevation[cell[1]][cell[0]] == "r"
                            for cell in orbit):
                        continue
                    current = levels[y][x]
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        nx, ny = x + dx, y + dy
                        if not (0 <= nx < self.width and 0 <= ny < self.height):
                            continue
                        if self.grid[ny][nx] == LAND and self.elevation[ny][nx] != "r":
                            other = levels[ny][nx]
                        elif self.grid[ny][nx] == BRIDGE:
                            other = 0
                        else:
                            continue
                        if abs(current - other) > 1:
                            new_level = max(0, min(3, current + (1 if other > current else -1)))
                            self.set_elev_sym(x, y, glyph_for[new_level])
                            levels = recompute()
                            changed = True
                            break
            if not changed:
                break

        def ramp_is_valid(x: int, y: int, level_table: list[list[int]]) -> bool:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if passable(nx, ny) and abs(level_table[ny][nx] - level_table[y][x]) == 1:
                    return True
            return False

        for _ in range(8):
            levels = recompute()
            changed = False
            for y in range(self.height):
                for x in range(self.width):
                    if self.grid[y][x] == LAND and self.elevation[y][x] == "r":
                        if not ramp_is_valid(x, y, levels):
                            self.set_elev_sym(x, y, glyph_for[levels[y][x]])
                            changed = True
            if not changed:
                break
        levels = recompute()

        start_cell = (int(math.floor(self.starts[0]["center"][0])),
                      int(math.floor(self.starts[0]["center"][1])))
        targets = [(int(math.floor(start["center"][0])), int(math.floor(start["center"][1])))
                   for start in self.starts]
        targets += [(int(math.floor(node["position"][0])), int(math.floor(node["position"][1])))
                    for node in nodes]

        def reachable(level_table: list[list[int]]) -> set[tuple[int, int]]:
            seen = {start_cell}
            queue = deque([start_cell])
            while queue:
                x, y = queue.popleft()
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if not passable(nx, ny) or (nx, ny) in seen:
                        continue
                    if not terrain_transition_allowed(
                            level_table, self.elevation, x, y, nx, ny):
                        continue
                    seen.add((nx, ny))
                    queue.append((nx, ny))
            return seen

        def try_ramp(x: int, y: int, u: tuple[int, int], v: tuple[int, int]) -> bool:
            if ((x, y) in protected or not passable(x, y) or
                    self.grid[y][x] != LAND or self.elevation[y][x] == "r"):
                return False
            orbit = self.cell_orbit(x, y)
            if any(cell in protected or self.grid[cell[1]][cell[0]] != LAND or
                   self.elevation[cell[1]][cell[0]] == "r" for cell in orbit):
                return False
            saved = [(cx, cy, self.elevation[cy][cx]) for cx, cy in orbit]
            self.set_elev_sym(x, y, "r")
            table = recompute()
            valid = all(ramp_is_valid(cx, cy, table) for cx, cy in orbit)
            edge_ok = terrain_transition_allowed(table, self.elevation, u[0], u[1], v[0], v[1])
            if valid and edge_ok:
                return True
            for cx, cy, glyph in saved:
                self.elevation[cy][cx] = glyph
            return False

        for _ in range(120):
            levels = recompute()
            seen = reachable(levels)
            missing = {target for target in targets if target not in seen}
            if not missing:
                break
            # BFS through passable cells ignoring elevation to find a path to any missing target.
            parent: dict[tuple[int, int], tuple[int, int] | None] = {cell: None for cell in seen}
            queue = deque(seen)
            found = None
            while queue and found is None:
                x, y = queue.popleft()
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if not passable(nx, ny) or (nx, ny) in parent:
                        continue
                    parent[(nx, ny)] = (x, y)
                    queue.append((nx, ny))
                    if (nx, ny) in missing:
                        found = (nx, ny)
                        break
            if found is None:
                break
            # First crossing from reachable into unreachable along the path.
            v = found
            while parent[v] is not None and parent[v] not in seen:
                v = parent[v]
            u = parent[v]
            if u is None:
                break
            diff = abs(levels[u[1]][u[0]] - levels[v[1]][v[0]])
            if diff == 1:
                endpoints = [v, u] if levels[v[1]][v[0]] > levels[u[1]][u[0]] else [u, v]
                if any(try_ramp(ex, ey, u, v) for ex, ey in endpoints):
                    continue
                # Try any diff-1 boundary edge adjacent to the reachable region.
                added = False
                for ux in list(seen):
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        nx, ny = ux[0] + dx, ux[1] + dy
                        if not passable(nx, ny) or (nx, ny) in seen:
                            continue
                        if abs(levels[ux[1]][ux[0]] - levels[ny][nx]) != 1:
                            continue
                        candidates = [(nx, ny), ux]
                        candidates.sort(key=lambda cell: levels[cell[1]][cell[0]])
                        if any(try_ramp(cell[0], cell[1], ux, (nx, ny)) for cell in candidates):
                            added = True
                            break
                    if added:
                        break
                if added:
                    continue
            # Smooth a >1 tier boundary by moving an unprotected endpoint one step.
            changed = False
            for (ex, ey), other in ((u, v), (v, u)):
                if ((ex, ey) in protected or (ex, ey) not in adjustable or
                        self.grid[ey][ex] != LAND or self.elevation[ey][ex] == "r"):
                    continue
                orbit = self.cell_orbit(ex, ey)
                if any(cell in protected or cell not in adjustable or
                       self.grid[cell[1]][cell[0]] != LAND or
                       self.elevation[cell[1]][cell[0]] == "r" for cell in orbit):
                    continue
                current = levels[ey][ex]
                goal = levels[other[1]][other[0]]
                new_level = current + (1 if goal > current else -1)
                new_level = max(0, min(3, new_level))
                self.set_elev_sym(ex, ey, glyph_for[new_level])
                changed = True
                break
            if not changed:
                break
        # Final cleanup of any ramp left invalid by neighbor edits.
        for _ in range(4):
            levels = recompute()
            changed = False
            for y in range(self.height):
                for x in range(self.width):
                    if self.grid[y][x] == LAND and self.elevation[y][x] == "r":
                        if not ramp_is_valid(x, y, levels):
                            self.set_elev_sym(x, y, glyph_for[levels[y][x]])
                            changed = True
            if not changed:
                break

    def text(self, title: str) -> str:
        header = f"; {title}\n"
        return header + "\n".join("".join(row) for row in self.grid) + "\n"


def passable_terrestrial(glyph: str) -> bool:
    return glyph in (LAND, BRIDGE)


def effective_levels_for_builder(builder: MapBuilder) -> list[list[int]]:
    return effective_elevation(builder.elevation)


def terrain_transition_allowed(
        levels: list[list[int]] | None,
        elevation: list[list[str]] | None,
        x: int, y: int, nx: int, ny: int) -> bool:
    if levels is None or elevation is None:
        return True
    if levels[y][x] == levels[ny][nx]:
        return True
    ramp = elevation[y][x] == "r" or elevation[ny][nx] == "r"
    return ramp and abs(levels[y][x] - levels[ny][nx]) == 1


def bfs_distance(
        grid: list[list[str]],
        start: tuple[int, int],
        goal: tuple[int, int],
        elevation: list[list[str]] | None = None) -> int:
    height = len(grid)
    width = len(grid[0])
    levels = effective_elevation(elevation, grid) if elevation is not None else None
    queue = deque([(start, 0)])
    seen = {start}
    while queue:
        (x, y), distance = queue.popleft()
        if (x, y) == goal:
            return distance
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if not (0 <= nx < width and 0 <= ny < height):
                continue
            if (nx, ny) in seen or not passable_terrestrial(grid[ny][nx]):
                continue
            if not terrain_transition_allowed(levels, elevation, x, y, nx, ny):
                continue
            seen.add((nx, ny))
            queue.append(((nx, ny), distance + 1))
    raise ValueError("Terrestrial path missing")


def is_connected(grid: list[list[str]], start: tuple[int, int], goal: tuple[int, int],
                 elevation: list[list[str]] | None = None) -> bool:
    try:
        bfs_distance(grid, start, goal, elevation)
        return True
    except ValueError:
        return False


def count_water_routes(grid: list[list[str]]) -> int:
    height = len(grid)
    width = len(grid[0])
    seen: set[tuple[int, int]] = set()
    components = 0
    for y in range(height):
        for x in range(width):
            if grid[y][x] not in (SHALLOW, DEEP, BRIDGE) or (x, y) in seen:
                continue
            components += 1
            queue = deque([(x, y)])
            seen.add((x, y))
            while queue:
                cx, cy = queue.popleft()
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < width and 0 <= ny < height and (nx, ny) not in seen and grid[ny][nx] in (SHALLOW, DEEP, BRIDGE):
                        seen.add((nx, ny))
                        queue.append((nx, ny))
    return components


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
                if any(math.dist(node["position"], member["position"]) <= CLUSTER_JOIN_DISTANCE for member in cluster):
                    cluster.append(node)
                    remaining.remove(node)
                    changed = True
        clusters.append(cluster)
    return clusters


def validate_layout(
        builder: MapBuilder, nodes: list[dict], starts: list[list[float]],
        base_sites: list[dict]) -> dict:
    grid = builder.grid
    width, height = builder.width, builder.height
    for y in range(height):
        for x in range(width):
            if grid[y][x] != grid[height - 1 - y][width - 1 - x]:
                raise ValueError(f"Terrain symmetry mismatch at {x},{y}")
            if builder.elevation[y][x] != builder.elevation[height - 1 - y][width - 1 - x]:
                raise ValueError(f"Elevation symmetry mismatch at {x},{y}")
    starts_by_x = sorted(starts, key=lambda s: s[0])
    start0 = (int(math.floor(starts[0][0])), int(math.floor(starts[0][1])))
    start1 = (int(math.floor(starts[1][0])), int(math.floor(starts[1][1])))
    if grid[start0[1]][start0[0]] != LAND or grid[start1[1]][start1[0]] != LAND:
        raise ValueError("Starts must be on land")
    elevation = builder.elevation if builder.has_elevation() else None
    if elevation is not None:
        levels = effective_elevation(elevation, grid)
        for y in range(height):
            for x in range(width):
                if elevation[y][x] != "." and grid[y][x] != LAND:
                    raise ValueError(f"Elevation glyph at ({x},{y}) must be on land")
                if grid[y][x] == LAND and elevation[y][x] == "r":
                    connects = False
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        nx, ny = x + dx, y + dy
                        if (0 <= nx < width and 0 <= ny < height and
                                abs(levels[ny][nx] - levels[y][x]) == 1):
                            connects = True
                            break
                    if not connects:
                        raise ValueError(f"Ramp at ({x},{y}) does not bridge adjacent tiers")
    pathing = bfs_distance(grid, start0, start1, elevation)
    water_routes = count_water_routes(grid)

    base_layout_issues = base_layout.validate_base_clusters(
        base_sites, starts, nodes, grid, builder.elevation)
    if base_layout_issues:
        raise ValueError("Invalid base layout: " + "; ".join(base_layout_issues))
    clusters = cluster_nodes(nodes)
    side_totals = [{"loam": 0, "lumen": 0, "clusters": 0} for _ in range(2)]
    for cluster in clusters:
        cx = sum(node["position"][0] for node in cluster) / len(cluster)
        cy = sum(node["position"][1] for node in cluster) / len(cluster)
        d0 = math.dist((cx, cy), starts[0])
        d1 = math.dist((cx, cy), starts[1])
        owner = 0 if d0 < d1 else 1
        side_totals[owner]["clusters"] += 1
        loam = sum(node["amount"] for node in cluster if node["kind"] == "loam")
        lumen = sum(node["amount"] for node in cluster if node["kind"] == "lumen")
        if sum(1 for node in cluster if node["kind"] == "loam") < 3:
            raise ValueError(f"Cluster near {cx:.1f},{cy:.1f} has too few Loam nodes")
        side_totals[owner]["loam"] += loam
        side_totals[owner]["lumen"] += lumen
    if side_totals[0] != side_totals[1]:
        raise ValueError(f"Unbalanced resource budgets: {side_totals}")
    if side_totals[0]["clusters"] != 4:
        raise ValueError(f"Expected 4 clusters per player, got {side_totals}")
    for owner, start in enumerate(starts):
        nearby = [c for c in clusters
                  if (0 if math.dist((sum(n["position"][0] for n in c) / len(c), sum(n["position"][1] for n in c) / len(c)), starts[0])
                      < math.dist((sum(n["position"][0] for n in c) / len(c), sum(n["position"][1] for n in c) / len(c)), starts[1]) else 1) == owner]
        if not any(math.dist((sum(n["position"][0] for n in c) / len(c), sum(n["position"][1] for n in c) / len(c)), start) <= 6.0 for c in nearby):
            raise ValueError("Main cluster not near start")
    for node in nodes:
        cell = (int(math.floor(node["position"][0])), int(math.floor(node["position"][1])))
        if builder.elevation[cell[1]][cell[0]] == "r":
            raise ValueError(f"Resource node {node['position']} sits on a ramp")
        if not is_connected(grid, start0, cell, elevation):
            raise ValueError(f"Resource node at {node['position']} is unreachable from start")
    return {
        "layout": "competitive",
        "symmetry": "rotational_180",
        "basesPerPlayer": side_totals[0]["clusters"],
        "loamPerPlayer": side_totals[0]["loam"],
        "lumenPerPlayer": side_totals[0]["lumen"],
        "pathingTiles": pathing,
        "waterRoutes": water_routes,
    }


def validate_pve_layout(
        builder: MapBuilder,
        nodes: list[dict],
        starts: list[list[float]],
        base_sites: list[dict],
        story_title: str = "PvE") -> dict:
    if builder.symmetry_order != 4 or builder.width != builder.height:
        raise ValueError("PvE 4-player layout requires a square 90-degree symmetric builder")
    if len(starts) != 4:
        raise ValueError(f"PvE 4-player map requires exactly 4 starts, got {len(starts)}")
    grid = builder.grid
    width, height = builder.width, builder.height
    for y in range(height):
        for x in range(width):
            for step in range(1, 4):
                rx, ry = x, y
                for _ in range(step):
                    rx, ry = builder.rotate_cell(rx, ry)
                if grid[y][x] != grid[ry][rx]:
                    raise ValueError(f"90-degree terrain symmetry mismatch at {x},{y}")
                if builder.elevation[y][x] != builder.elevation[ry][rx]:
                    raise ValueError(f"90-degree elevation symmetry mismatch at {x},{y}")
    start_points = [tuple(start) for start in starts]
    for slot in range(4):
        expected = builder.rotate_point(start_points[0], slot)
        if math.dist(expected, start_points[slot]) > 0.01:
            raise ValueError(f"Start slot {slot} is not a 90-degree rotation of slot 0")
        cell = (int(math.floor(start_points[slot][0])), int(math.floor(start_points[slot][1])))
        if not builder.is_land_cell(*cell):
            raise ValueError(f"Start slot {slot} must be on land")
    for node in nodes:
        for step in range(4):
            rx, ry = builder.rotate_point(tuple(node["position"]), step)
            if not any(
                    other["kind"] == node["kind"] and other["amount"] == node["amount"] and
                    math.dist(other["position"], (rx, ry)) <= 0.01 for other in nodes):
                raise ValueError(f"Node {node['kind']} at {node['position']} missing 90-degree counterpart")
    base_layout_issues = base_layout.validate_base_clusters(
        base_sites, starts, nodes, grid, builder.elevation)
    if base_layout_issues:
        raise ValueError("Invalid base layout: " + "; ".join(base_layout_issues))
    clusters = cluster_nodes(nodes)
    totals = [{"loam": 0, "lumen": 0, "clusters": 0} for _ in range(4)]
    nearest = [float("inf")] * 4
    for cluster in clusters:
        cx = sum(node["position"][0] for node in cluster) / len(cluster)
        cy = sum(node["position"][1] for node in cluster) / len(cluster)
        owner = min(range(4), key=lambda slot: (math.dist((cx, cy), start_points[slot]), slot))
        loam_nodes = sum(1 for node in cluster if node["kind"] == "loam")
        if loam_nodes < 3 or not any(node["kind"] == "lumen" for node in cluster):
            raise ValueError(f"Cluster near {cx:.1f},{cy:.1f} lacks Loam/Lumen nodes")
        totals[owner]["clusters"] += 1
        totals[owner]["loam"] += sum(node["amount"] for node in cluster if node["kind"] == "loam")
        totals[owner]["lumen"] += sum(node["amount"] for node in cluster if node["kind"] == "lumen")
        nearest[owner] = min(nearest[owner], math.dist((cx, cy), start_points[owner]))
    if any(totals[slot] != totals[0] for slot in range(1, 4)):
        raise ValueError(f"Unbalanced 4-player resource budgets: {totals}")
    if any(total["clusters"] != 3 for total in totals):
        raise ValueError(f"Expected 3 base clusters per player, got {totals}")
    if any(distance > 6.0 for distance in nearest):
        raise ValueError(f"Main base cluster too far from a start: {nearest}")
    elevation = builder.elevation if builder.has_elevation() else None
    levels = effective_elevation(elevation, grid) if elevation is not None else None
    if elevation is not None:
        for y in range(height):
            for x in range(width):
                if elevation[y][x] != "." and grid[y][x] != LAND:
                    raise ValueError(f"Elevation glyph at ({x},{y}) must be on land")
                if grid[y][x] == LAND and elevation[y][x] == "r":
                    connects = False
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        nx, ny = x + dx, y + dy
                        if (0 <= nx < width and 0 <= ny < height and
                                abs(levels[ny][nx] - levels[y][x]) == 1):
                            connects = True
                            break
                    if not connects:
                        raise ValueError(f"Ramp at ({x},{y}) does not bridge adjacent tiers")
    adjacent_distances = []
    for slot in range(4):
        start_a = (int(math.floor(start_points[slot][0])), int(math.floor(start_points[slot][1])))
        start_b = (int(math.floor(start_points[(slot + 1) % 4][0])),
                   int(math.floor(start_points[(slot + 1) % 4][1])))
        adjacent_distances.append(bfs_distance(grid, start_a, start_b, elevation))
    if len(set(adjacent_distances)) != 1:
        raise ValueError(f"Adjacent 4-player start pathing distances differ: {adjacent_distances}")
    water_routes = count_water_routes(grid)
    if water_routes < 1:
        raise ValueError("PvE 4-player map requires at least one water feature")
    for node in nodes:
        cell = (int(math.floor(node["position"][0])), int(math.floor(node["position"][1])))
        start0 = (int(math.floor(start_points[0][0])), int(math.floor(start_points[0][1])))
        if not is_connected(grid, start0, cell, elevation):
            raise ValueError(f"PvE node at {node['position']} is unreachable")
    return {
        "layout": "pve_4p",
        "symmetry": "rotational_90",
        "basesPerPlayer": totals[0]["clusters"],
        "loamPerPlayer": totals[0]["loam"],
        "lumenPerPlayer": totals[0]["lumen"],
        "pathingTiles": adjacent_distances[0],
        "waterRoutes": water_routes,
    }


def mirrored_entities(builder: MapBuilder, entities: list[dict]) -> list[dict]:
    mirrored: list[dict] = []
    for entity in entities:
        x, y = entity["position"]
        if builder.symmetry_order == 2:
            points = [(x, y), (builder.width - x, builder.height - y)]
        else:
            points = [builder.rotate_point((x, y), step) for step in range(4)]
        for step, (px, py) in enumerate(points):
            entry = dict(entity)
            entry["id"] = f"{entity['id']}_{step}"
            entry["position"] = [px, py]
            mirrored.append(entry)
    return mirrored


def build_hearthline_crossing(title: str):
    width, height = 52, 32
    builder = MapBuilder(width, height, (9.5, 16.0))
    # Sweeping S-curve river from top edge to bottom edge.
    def river_center_x(y: float) -> float:
        return 26.0 + 5.4 * math.sin(2.0 * math.pi * (y - 16.0) / 32.0)

    builder.paint_curve_sym(range(height), river_center_x, half_width=1.75, deep_half_width=0.95)
    # Two curved shallow fords on opposite arcs.
    for y in list(range(13, 16)) + list(range(17, 20)):
        cx = river_center_x(y)
        for x in range(width):
            if abs(x + 0.5 - cx) <= 1.75:
                builder.set_sym(x, y, SHALLOW)
    # Two 2-tile-wide curved arched bridges across the river.
    for y in (8, 9):
        for x in range(18, 24):
            builder.set_sym(x, y, BRIDGE)
    # Organic corner cliffs / backdoor chokes away from clusters and bridges.
    builder.rect_sym(1, 2, 2, 4, CLIFF)
    builder.rect_sym(25, 26, 26, 27, CLIFF)
    builder.rect_sym(41, 3, 42, 4, CLIFF)
    builder.rect_sym(13, 2, 14, 3, CLIFF)
    builder.clear_land_footprint_sym(9.5, 16.0, MAIN_BASE_PAD_RADIUS + 0.15)

    # Tier-2 main plateaus, Tier-1 natural expansions, central Tier-1 bluff island.
    builder.ellipse_elev_sym(15.0, 7.5, 4.2, 3.8, "^")
    builder.ellipse_elev_sym(15.0, 24.5, 4.2, 3.8, "^")
    builder.ellipse_elev_sym(12.5, 9.0, 3.5, 2.5, "^")
    builder.ellipse_elev_sym(12.5, 23.0, 3.5, 2.5, "^")
    builder.ellipse_elev_sym(20.0, 16.0, 2.8, 2.4, "^")
    builder.ellipse_elev_sym(9.0, 16.0, 5.8, 6.2, "2")
    builder.ellipse_elev_sym(9.5, 16.0, 6.05, 6.05, "2")
    builder.carve_ramp_sym(12, 10, 1, 2, width=2)
    builder.carve_ramp_sym(12, 22, 1, 2, width=2)
    builder.carve_ramp_sym(18, 8, 0, 1, width=2)
    builder.carve_ramp_sym(18, 24, 0, 1, width=2)
    builder.carve_ramp_sym(20, 18, 0, 1, width=2)

    watchtowers = mirrored_entities(builder, [
        {"id": "crossing_watch", "position": [18.5, 16.0], "vision": 10.0, "captureRadius": 3.0},
    ])
    destructibles = mirrored_entities(builder, [
        {"id": "crossing_rock", "position": [22.0, 25.5], "radius": 0.55, "hp": 240},
    ])
    obstacles = [(e["position"][0], e["position"][1], 1.2) for e in watchtowers]
    obstacles += [(e["position"][0], e["position"][1], e["radius"] + 0.8) for e in destructibles]
    requests = [
        BaseRequest(builder.start0, fixed=True, main=True),
        BaseRequest((15.0, 6.0), fixed=True, preferred_angle=-15, preferred_side=-1),
        BaseRequest((15.0, 25.0), fixed=True, preferred_angle=45, preferred_side=1),
        BaseRequest((23.0, 16.0), fixed=True, preferred_angle=75, preferred_side=1),
    ]
    nodes, base_sites = builder.build_nodes(requests, obstacles)
    starts = [start["center"] for start in builder.starts]
    metadata = validate_layout(builder, nodes, starts, base_sites)
    scenario = {
        "id": "hearthline_crossing",
        "name": title,
        "mapFile": "maps/hearthline_crossing.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
        "watchtowers": watchtowers,
        "destructibles": destructibles,
    }
    return (builder.text(f"{title} — flagship 1v1 map, 52x32, 180-degree rotational symmetry."),
            scenario, builder.elevation_text(title))


def build_twin_rivers(title: str):
    width, height = 40, 24
    builder = MapBuilder(width, height, (5.5, 5.5))
    # Twin diverging curved channels bowing outward around a sunken central marsh.
    def channel_west(y: float) -> float:
        return 15.4 - 3.4 * math.sin(math.pi * max(0.0, min(1.0, y / height)))

    def channel_east(y: float) -> float:
        return width - channel_west(height - y)

    for y in range(height):
        for cx_fn in (channel_west, channel_east):
            cx = cx_fn(y + 0.5)
            for x in range(width):
                if abs(x + 0.5 - cx) <= 1.55:
                    builder.set_sym(x, y, SHALLOW if abs(x + 0.5 - cx) > 0.8 else DEEP)
    # Bridges across the west channel; 180-degree symmetry places the east pair.
    for y in (12, 13):
        cx = round(channel_west(y + 0.5))
        for x in range(cx - 2, cx + 3):
            builder.set_sym(x, y, BRIDGE)
    # Organic cliff arcs near outer corners.
    builder.rect_sym(2, 13, 3, 14, CLIFF)
    builder.rect_sym(13, 4, 14, 5, CLIFF)
    builder.rect_sym(24, 2, 25, 3, CLIFF)
    builder.clear_land_footprint_sym(5.5, 5.5, MAIN_BASE_PAD_RADIUS + 0.15)

    # Tier-1 main plateaus + elevated central watchtower causeway.
    builder.ellipse_elev_sym(5.8, 7.4, 4.3, 4.8, "^")
    builder.ellipse_elev_sym(5.5, 5.5, 6.05, 6.05, "^")
    builder.ellipse_elev_sym(20.0, 12.0, 5.8, 2.9, "^")
    builder.carve_ramp_sym(9, 6, 0, 1, width=2)
    builder.carve_ramp_sym(7, 12, 0, 1, width=2)
    builder.carve_ramp_sym(15, 11, 0, 1, width=2)
    builder.carve_ramp_sym(20, 15, 0, 1, width=2)

    watchtowers = mirrored_entities(builder, [
        {"id": "twin_watch", "position": [18.0, 11.0], "vision": 10.0, "captureRadius": 3.0},
    ])
    obstacles = [(e["position"][0], e["position"][1], 1.2) for e in watchtowers]
    requests = [
        BaseRequest(builder.start0, fixed=True, main=True),
        BaseRequest((19.0, 4.0), fixed=True, preferred_angle=30, preferred_side=-1),
        BaseRequest((8.0, 21.0), fixed=True, preferred_angle=-30, preferred_side=1),
        BaseRequest((3.0, 18.0), fixed=True, preferred_angle=-90, preferred_side=1),
    ]
    nodes, base_sites = builder.build_nodes(requests, obstacles)
    metadata = validate_layout(
        builder, nodes, [start["center"] for start in builder.starts], base_sites)
    scenario = {
        "id": "twin_rivers",
        "name": title,
        "mapFile": "maps/twin_rivers.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
        "watchtowers": watchtowers,
    }
    return (builder.text(f"{title} — competitive 1v1 skirmish map, 180-degree rotational symmetry."),
            scenario, builder.elevation_text(title))


def build_drowned_terrace(title: str):
    width, height = 40, 24
    builder = MapBuilder(width, height, (5.5, 18.5))
    # Sweeping curved bay with a wide turquoise shallow shelf and deep center.
    builder.rotated_ellipse_sym(21.5, 10.8, 9.4, 5.0, math.radians(-12.0), SHALLOW, wobble=0.10, lobes=3)
    builder.rotated_ellipse_sym(22.5, 9.8, 6.8, 3.2, math.radians(-12.0), DEEP, wobble=0.08, lobes=3)
    builder.ellipse_sym(15.0, 14.0, 4.4, 2.3, SHALLOW)
    builder.ellipse_sym(25.0, 10.0, 4.4, 2.3, SHALLOW)
    # Curved crescent island expansion inside the bay (point-symmetric pair).
    builder.rotated_ellipse_sym(17.5, 14.0, 3.6, 2.4, math.radians(-25.0), LAND)
    builder.rotated_ellipse_sym(17.5, 14.0, 1.4, 1.1, math.radians(-25.0), LAND)
    # Bridges from mainland shore to the crescent island (mirrored pair).
    for x in (17, 18):
        for y in (15, 16, 17, 18):
            if builder.grid[y][x] != LAND:
                builder.set_sym(x, y, BRIDGE)
    builder.rect_sym(1, 21, 2, 22, CLIFF)
    builder.rect_sym(7, 2, 8, 3, CLIFF)
    builder.clear_land_footprint_sym(5.5, 18.5, MAIN_BASE_PAD_RADIUS + 0.15)

    # Stepped coastal amphitheatre: Tier-2 inland highland mains, Tier-1 terraces.
    builder.ellipse_elev_sym(13.5, 19.5, 4.4, 3.2, "^")
    builder.ellipse_elev_sym(13.5, 4.5, 4.4, 3.2, "^")
    builder.ellipse_elev_sym(5.6, 18.7, 4.6, 4.7, "2")
    builder.ellipse_elev_sym(5.5, 18.5, 6.05, 6.05, "2")
    builder.carve_ramp_sym(10, 18, 1, 2, width=2)
    builder.carve_ramp_sym(17, 19, 0, 1, width=2)
    builder.carve_ramp_sym(17, 5, 0, 1, width=2)

    requests = [
        BaseRequest(builder.start0, fixed=True, main=True),
        BaseRequest((11.0, 9.0), fixed=True, preferred_angle=-165, preferred_side=1),
        BaseRequest((13.0, 3.0), fixed=True, preferred_angle=0, preferred_side=1),
        BaseRequest((3.0, 7.0), fixed=True, preferred_angle=-90, preferred_side=1),
    ]
    nodes, base_sites = builder.build_nodes(requests)
    metadata = validate_layout(
        builder, nodes, [start["center"] for start in builder.starts], base_sites)
    scenario = {
        "id": "drowned_terrace",
        "name": title,
        "mapFile": "maps/drowned_terrace.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
    }
    return (builder.text(f"{title} — competitive 1v1 skirmish map, 180-degree rotational symmetry."),
            scenario, builder.elevation_text(title))


def build_highland_canal(title: str):
    width, height = 40, 24
    builder = MapBuilder(width, height, (5.5, 5.5))
    # Curved horizontal aqueduct canal with two reservoirs.
    def canal_y(x: float) -> float:
        theta = math.pi * (x - 20.0) / 20.0
        return 12.0 - 1.9 * math.sin(theta)

    for x in range(width):
        cy = canal_y(x + 0.5)
        for y in range(height):
            delta = abs(y + 0.5 - cy)
            if delta <= 1.55:
                builder.set_sym(x, y, SHALLOW if delta > 0.8 else DEEP)
    builder.ellipse_sym(14.0, 12.0, 2.1, 1.7, DEEP)
    builder.ellipse_sym(14.0, 12.0, 2.8, 2.2, SHALLOW)
    builder.ellipse_sym(26.0, 12.0, 2.8, 2.2, SHALLOW)
    builder.ellipse_sym(26.0, 12.0, 2.1, 1.7, DEEP)
    # Bridges crossing the canal at left/right bridgeheads (2-wide).
    for x in (8, 9):
        center_y = round(canal_y(x + 0.5))
        for y in range(max(0, center_y - 2), min(height, center_y + 3)):
            builder.set_sym(x, y, BRIDGE)
    builder.rect_sym(2, 20, 3, 21, CLIFF)
    builder.rect_sym(19, 2, 20, 3, CLIFF)
    builder.rect_sym(20, 5, 21, 6, CLIFF)
    builder.clear_land_footprint_sym(5.5, 5.5, MAIN_BASE_PAD_RADIUS + 0.15)

    # Tier-1 bridgeheads/natural plateaus and Tier-2 main fortress.
    builder.ellipse_elev_sym(10.5, 5.5, 2.8, 2.6, "^")
    builder.ellipse_elev_sym(12.0, 6.0, 3.6, 3.6, "^")
    builder.ellipse_elev_sym(5.5, 5.5, 4.6, 4.3, "2")
    builder.ellipse_elev_sym(5.5, 5.5, 6.05, 6.05, "2")
    builder.carve_ramp_sym(9, 5, 1, 2, width=2)
    builder.carve_ramp_sym(13, 7, 0, 1, width=2)

    watchtowers = mirrored_entities(builder, [
        {"id": "canal_watch", "position": [11.0, 16.0], "vision": 10.0, "captureRadius": 3.0},
    ])
    destructibles = mirrored_entities(builder, [
        {"id": "canal_rock", "position": [16.0, 4.5], "radius": 0.55, "hp": 240},
    ])
    obstacles = [(e["position"][0], e["position"][1], 1.2) for e in watchtowers]
    obstacles += [(e["position"][0], e["position"][1], e["radius"] + 0.8) for e in destructibles]
    requests = [
        BaseRequest(builder.start0, fixed=True, main=True, preferred_angle=0.0),
        BaseRequest((19.0, 8.0), fixed=True, preferred_angle=-15, preferred_side=-1),
        BaseRequest((4.0, 17.0), fixed=True, preferred_angle=75, preferred_side=1),
        BaseRequest((26.0, 3.0), fixed=True, preferred_angle=15, preferred_side=-1),
    ]
    nodes, base_sites = builder.build_nodes(requests, obstacles)
    metadata = validate_layout(
        builder, nodes, [start["center"] for start in builder.starts], base_sites)
    scenario = {
        "id": "highland_canal",
        "name": title,
        "mapFile": "maps/highland_canal.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
        "watchtowers": watchtowers,
        "destructibles": destructibles,
    }
    return (builder.text(f"{title} — competitive 1v1 skirmish map, 180-degree rotational symmetry."),
            scenario, builder.elevation_text(title))


def build_glass_flats(title: str):
    width, height = 40, 24
    builder = MapBuilder(width, height, (5.5, 5.5))
    # Two mirrored crescent mirror-pools (shallow shelf, deep core).
    builder.rotated_ellipse_sym(22.0, 8.8, 4.6, 2.1, math.radians(-28.0), SHALLOW, wobble=0.12, lobes=2)
    builder.rotated_ellipse_sym(22.0, 8.8, 2.7, 1.1, math.radians(-28.0), DEEP, wobble=0.10, lobes=2)
    # Diagonal precursor causeway with bridge decks where it crosses water.
    for x in range(10, 31):
        center_y = 4.0 + 0.4 * (x + 0.5)
        for y in range(height):
            if abs(y + 0.5 - center_y) <= 1.15:
                if builder.grid[y][x] in (SHALLOW, DEEP):
                    builder.set_sym(x, y, BRIDGE)
    builder.rect_sym(1, 22, 2, 22, CLIFF)
    builder.rect_sym(14, 3, 15, 4, CLIFF)
    builder.clear_land_footprint_sym(5.5, 5.5, MAIN_BASE_PAD_RADIUS + 0.15)

    # Jagged Tier-1 obsidian shelf plateaus + ramps.
    builder.rotated_elev_ellipse_sym(5.8, 6.0, 4.3, 3.9, 0.0, "^", wobble=0.18, lobes=5)
    builder.ellipse_elev_sym(5.5, 5.5, 6.05, 6.05, "^")
    builder.rotated_elev_ellipse_sym(10.5, 19.5, 3.4, 2.7, 0.0, "^", wobble=0.16, lobes=4)
    builder.rotated_elev_ellipse_sym(20.0, 12.0, 4.2, 2.2, math.radians(20.0), "^", wobble=0.14, lobes=4)
    builder.carve_ramp_sym(9, 6, 0, 1, width=2)
    builder.carve_ramp_sym(13, 19, 0, 1, width=2)
    builder.carve_ramp_sym(16, 12, 0, 1, width=2)
    builder.carve_ramp_sym(24, 12, 0, 1, width=2)

    requests = [
        BaseRequest((10.0, 16.0), fixed=True, preferred_angle=-15, preferred_side=-1),
        BaseRequest((4.0, 20.0), fixed=True, preferred_angle=-120, preferred_side=1),
        BaseRequest((15.0, 5.0), fixed=True, preferred_angle=30, preferred_side=-1),
        BaseRequest(builder.start0, fixed=True, main=True),
    ]
    nodes, base_sites = builder.build_nodes(requests)
    metadata = validate_layout(
        builder, nodes, [start["center"] for start in builder.starts], base_sites)
    scenario = {
        "id": "glass_flats",
        "name": title,
        "mapFile": "maps/glass_flats.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
    }
    return (builder.text(f"{title} — competitive 1v1 skirmish map, 180-degree rotational symmetry."),
            scenario, builder.elevation_text(title))


def build_ember_basin(title: str):
    width, height = 40, 24
    builder = MapBuilder(width, height, (5.5, 18.5))
    # Central thermal renewal crater with split pools and curved ridge spines.
    builder.rotated_ellipse_sym(20.0, 12.0, 4.9, 2.5, 0.0, SHALLOW, wobble=0.10, lobes=3)
    builder.rotated_ellipse_sym(20.0, 12.0, 2.7, 1.3, 0.0, DEEP, wobble=0.08, lobes=3)
    builder.rotated_ellipse_sym(15.8, 12.0, 1.8, 2.4, 0.0, SHALLOW, wobble=0.08, lobes=3)
    builder.rotated_ellipse_sym(24.2, 12.0, 1.8, 2.4, 0.0, SHALLOW, wobble=0.08, lobes=3)
    # Curved ridge spines (cliff arcs) separating the thermal pools.
    for x, y in ((17, 7), (18, 7), (18, 8), (21, 16), (22, 15), (22, 16)):
        builder.set_sym(x, y, CLIFF)
    builder.rect_sym(2, 2, 4, 3, CLIFF)
    builder.rect_sym(35, 20, 37, 21, CLIFF)
    builder.clear_land_footprint_sym(5.5, 18.5, MAIN_BASE_PAD_RADIUS + 0.15)

    # Tier-1 caldera ring, then Tier-2 outer rim bases (symmetric radial bands).
    for y in range(height):
        for x in range(width):
            px = x + 0.5 - 20.0
            py = y + 0.5 - 12.0
            q = (px / 16.5) ** 2 + (py / 10.5) ** 2
            if q >= 0.18:
                builder.set_elev_sym(x, y, "^")
    builder.ellipse_elev_sym(5.5, 18.5, 5.5, 5.0, "2")
    builder.ellipse_elev_sym(5.5, 18.5, 6.05, 6.05, "2")
    builder.carve_ramp_sym(13, 12, 0, 1, width=2)
    builder.carve_ramp_sym(9, 17, 1, 2, width=2)
    builder.carve_ramp_sym(8, 14, 1, 2, width=2)

    requests = [
        BaseRequest((4.0, 7.0), fixed=True, preferred_angle=15, preferred_side=1),
        BaseRequest((17.0, 19.0), fixed=True, preferred_angle=-60, preferred_side=1),
        BaseRequest((13.0, 8.0), fixed=True, preferred_angle=30, preferred_side=-1),
        BaseRequest(builder.start0, fixed=True, main=True),
    ]
    nodes, base_sites = builder.build_nodes(requests)
    metadata = validate_layout(
        builder, nodes, [start["center"] for start in builder.starts], base_sites)
    scenario = {
        "id": "ember_basin",
        "name": title,
        "mapFile": "maps/ember_basin.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
    }
    return (builder.text(f"{title} — competitive 1v1 skirmish map, 180-degree rotational symmetry."),
            scenario, builder.elevation_text(title))


def build_fourfold_verge(title: str):
    width = height = 48
    builder = MapBuilder(width, height, (8.5, 12.5), symmetry_order=4)
    # Curved circular central lake with four-way bridge hub & elevated Sanctuary Island.
    for y in range(height):
        for x in range(width):
            px = x + 0.5 - 24.0
            py = y + 0.5 - 24.0
            r = math.hypot(px, py)
            theta = math.atan2(py, px)
            lake_edge = 7.2 + 0.55 * math.cos(4.0 * theta) - 0.25 * math.cos(8.0 * theta)
            if 2.75 <= r <= lake_edge:
                builder.set_sym(x, y, SHALLOW if r > 4.4 else DEEP)
    # Inner Sanctuary Island land.
    builder.ellipse_sym(24.0, 24.0, 2.75, 2.75, LAND)
    # Four-way bridge spans across the lake (island stays land at the hub).
    for x in range(23, 25):
        for y in range(17, 24):
            if builder.grid[y][x] != LAND:
                builder.set_sym(x, y, BRIDGE)
    builder.rect_sym(2, 2, 3, 5, CLIFF)
    builder.rect_sym(13, 4, 14, 5, CLIFF)
    builder.clear_land_footprint_sym(8.5, 12.5, MAIN_BASE_PAD_RADIUS + 0.15)

    # Four elevated Tier-1 corner citadels; elevated Sanctuary Island Tier-1.
    builder.ellipse_elev_sym(8.5, 12.5, 4.6, 4.8, "^")
    builder.ellipse_elev_sym(8.5, 12.5, 6.05, 6.05, "^")
    builder.ellipse_elev_sym(24.0, 24.0, 2.75, 2.75, "^")
    builder.carve_ramp_sym(13, 12, 0, 1, width=2)
    # Ramp pair at each cardinal bridge landing on the Sanctuary Island.
    builder.set_elev_sym(23, 21, "r")
    builder.set_elev_sym(24, 21, "r")

    watchtowers = mirrored_entities(builder, [
        {"id": "verge_watch", "position": [23.5, 11.5], "vision": 10.0, "captureRadius": 3.0},
    ])
    destructibles = mirrored_entities(builder, [
        {"id": "verge_rock", "position": [22.5, 16.5], "radius": 0.55, "hp": 240},
    ])
    obstacles = [(e["position"][0], e["position"][1], 1.2) for e in watchtowers]
    obstacles += [(e["position"][0], e["position"][1], e["radius"] + 0.8) for e in destructibles]
    requests = [
        BaseRequest((18.0, 17.0), fixed=True, preferred_angle=105, preferred_side=1),
        BaseRequest((7.0, 28.0), fixed=True, preferred_angle=0, preferred_side=1),
        BaseRequest(builder.start0, fixed=True, main=True),
    ]
    nodes, base_sites = builder.build_nodes(requests, obstacles)
    starts = [start["center"] for start in builder.starts]
    metadata = validate_pve_layout(builder, nodes, starts, base_sites, title)
    scenario = {
        "id": "fourfold_verge",
        "name": title,
        "mapFile": "maps/fourfold_verge.txt",
        "metadata": metadata,
        "starts": builder.starts,
        "nodes": nodes,
        "baseSites": base_sites,
        "watchtowers": watchtowers,
        "destructibles": destructibles,
    }
    return (
        builder.text(f"{title} — dedicated 4-player PvE map, 90-degree rotational symmetry."),
        scenario,
        builder.elevation_text(title),
    )


def build_ninefold_basin(title: str, current_scenario: dict | None) -> tuple[str, dict, str]:
    width = height = 64
    center = 32.0
    starts: list[dict] = []
    base_centers: list[tuple[float, float]] = []
    for slot in range(9):
        angle_deg = -90.0 + 40.0 * slot
        angle = math.radians(angle_deg)
        target_building = (
            round(center + 21.5 * math.cos(angle), 2),
            round(center + 21.5 * math.sin(angle), 2))
        side = 1 if slot % 2 == 0 else -1
        relative_layout = base_node_layout(
            (0.0, 0.0), angle_deg, 6, 1, side, main_base=True)
        offset = base_layout.main_building_position((0.0, 0.0), angle_deg, relative_layout)
        # Keep the main building near the original radial start position; the
        # larger pad/resource ring center sits slightly inward toward the map.
        base_center = (
            round(target_building[0] - offset[0], 3),
            round(target_building[1] - offset[1], 3))
        base_centers.append(base_center)
        starts.append({
            "slot": slot,
            "center": [base_center[0], base_center[1]],
        })

    # Original 64x64 Ninefold Basin terrain: land ring around the central Long Garden
    # lagoon, central Sanctuary Island and four cardinal bridge crossings.
    grid = [[LAND for _ in range(width)] for _ in range(height)]
    lagoon_rows = [
        ".............................ssbbss............................",
        "...........................ssssbbssss...........................",
        ".........................ssssssbbssssss.........................",
        "........................sssssddbbddsssss........................",
        "........................sssddddbbddddsss........................",
        ".......................sssdddddbbdddddsss.......................",
        ".......................sssdddddbbdddddsss.......................",
        "......................sssddddd....dddddsss......................",
        "......................sssdddd......ddddsss......................",
        "......................bbbbbbb......bbbbbbb......................",
        "......................bbbbbbb......bbbbbbb......................",
        "......................sssdddd......ddddsss......................",
        "......................sssddddd....dddddsss......................",
        ".......................sssdddddbbdddddsss.......................",
        ".......................sssdddddbbdddddsss.......................",
        "........................sssddddbbddddsss........................",
        "........................sssssddbbddsssss........................",
        ".........................ssssssbbssssss.........................",
        "...........................ssssbbssss...........................",
        ".............................ssbbss.............................",
    ]
    for offset, row_text in enumerate(lagoon_rows):
        row = (row_text + "." * width)[:width]
        grid[22 + offset] = list(row)
    # Enlarge the central Sanctuary Island so its base pad and resource arc fit.
    for y in range(height):
        for x in range(width):
            if math.hypot(x + 0.5 - center, y + 0.5 - center) <= 6.0:
                grid[y][x] = LAND

    elevation = [["." for _ in range(width)] for _ in range(height)]

    # Nine radial Tier-1 plateau terraces around each start base.
    start_plateau_radius = 7.0
    for sx, sy in base_centers:
        for y in range(height):
            for x in range(width):
                if grid[y][x] != LAND:
                    continue
                px = x + 0.5 - sx
                py = y + 0.5 - sy
                if px * px + py * py <= start_plateau_radius * start_plateau_radius:
                    elevation[y][x] = "^"

    # Central Tier-2 Sanctuary Island with a Tier-1 ring.
    for y in range(height):
        for x in range(width):
            if grid[y][x] != LAND:
                continue
            px = x + 0.5 - center
            py = y + 0.5 - center
            r = math.hypot(px, py)
            if r <= 6.0:
                elevation[y][x] = "2" if r <= 2.45 else "^"
    # Bridge landings become ramps so the lagoon crossing remains connected.
    for y in range(height):
        for x in range(width):
            if grid[y][x] != LAND or elevation[y][x] == ".":
                continue
            touches_bridge = any(
                0 <= x + dx < width and 0 <= y + dy < height and grid[y + dy][x + dx] == BRIDGE
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            if touches_bridge:
                elevation[y][x] = "r"

    builder = MapBuilder(width, height, (starts[0]["center"][0], starts[0]["center"][1]), symmetry_order=1)
    builder.grid = grid
    builder.elevation = elevation
    builder.starts = starts
    requests: list[BaseRequest] = []
    for slot in range(9):
        angle_deg = -90.0 + 40.0 * slot
        requests.append(BaseRequest(
            tuple(base_centers[slot]),
            fixed=True,
            main=True,
            preferred_angle=angle_deg,
            preferred_side=1 if slot % 2 == 0 else -1,
            n_loam=6,
            n_lumen=1,
            loam_amount=900,
            lumen_amount=1200))
    requests.append(BaseRequest(
        (center, center),
        fixed=True,
        main=False,
        preferred_angle=0.0,
        preferred_side=1,
        n_loam=2,
        n_lumen=2,
        lumen_end_offset_degrees=41.0,
        loam_amount=1200,
        lumen_amount=1500))
    nodes, base_sites = builder.build_nodes(requests)

    # Restore broad radial ramp access around every base plateau (the shared
    # validator only requires connectivity, but 9-player FFA flow needs multiple
    # two-wide exits per plateau).
    def carve_plateau_ramps(center_xy, low_level, high_level, max_ramps=8, radius=8.0):
        cx, cy = center_xy
        level_table = base_layout.effective_elevation(builder.elevation, builder.grid)
        protected = builder.protected_footprint
        candidates: list[tuple[float, float, int, int]] = []
        for y in range(int(cy - radius), int(cy + radius) + 1):
            for x in range(int(cx - radius), int(cx + radius) + 1):
                if not (0 <= x < width and 0 <= y < height):
                    continue
                if builder.grid[y][x] != LAND or builder.elevation[y][x] == "r":
                    continue
                if (x, y) in protected or level_table[y][x] != low_level:
                    continue
                touches_high = any(
                    0 <= x + dx < width and 0 <= y + dy < height and
                    builder.grid[y + dy][x + dx] == LAND and
                    builder.elevation[y + dy][x + dx] != "r" and
                    level_table[y + dy][x + dx] == high_level
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                if touches_high:
                    angle = math.atan2(y + 0.5 - cy, x + 0.5 - cx)
                    candidates.append((angle, math.hypot(x + 0.5 - cx, y + 0.5 - cy), x, y))
        if not candidates:
            return
        chosen: list[tuple[int, int]] = []
        chosen_set: set[tuple[int, int]] = set()
        for index in range(max_ramps):
            target = -math.pi + (2.0 * math.pi) * index / max_ramps
            ordered = sorted(
                candidates,
                key=lambda item: (
                    abs(base_layout.normalize_angle(item[0] - target)),
                    item[1]))
            for _, _, x, y in ordered:
                if (x, y) in chosen_set:
                    continue
                chosen.append((x, y))
                chosen_set.add((x, y))
                break
        # Widen each ramp with an adjacent boundary cell when available.
        all_cells = {(x, y) for _, _, x, y in candidates}
        widened: list[tuple[int, int]] = []
        for x, y in chosen:
            widened.append((x, y))
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                neighbor = (x + dx, y + dy)
                if neighbor in all_cells and neighbor not in chosen_set:
                    chosen_set.add(neighbor)
                    widened.append(neighbor)
                    break
        for x, y in widened:
            builder.elevation[y][x] = "r"

    for base_center in base_centers:
        carve_plateau_ramps(base_center, 0, 1, max_ramps=8, radius=8.0)
    carve_plateau_ramps((center, center), 1, 2, max_ramps=8, radius=7.5)

    # Interleave the four contested central nodes through the node id order so
    # FFA expansion ownership (node index modulo player count) funnels them to a
    # single claimant instead of having 3-4 players racing the same island.
    central_nodes = nodes[63:67]
    outer_nodes = nodes[:63]
    interleaved: list[dict] = []
    central_index = 0
    outer_index = 0
    central_slots = {0, 9, 18, 27}
    for index in range(67):
        if index in central_slots:
            interleaved.append(central_nodes[central_index])
            central_index += 1
        else:
            interleaved.append(outer_nodes[outer_index])
            outer_index += 1
    nodes = interleaved

    scenario = {
        "id": "ninefold_basin",
        "name": title,
        "mapFile": "maps/ninefold_basin.txt",
        "elevationFile": "maps/ninefold_basin.elev.txt",
        "starts": starts,
        "nodes": nodes,
        "baseSites": base_sites,
    }
    return (builder.text(f"{title} - 9-slot PvE / FFA map, 64x64 radial terraces."),
            scenario,
            builder.elevation_text(title))


def build_map(map_id: str, title: str, current_ninefold: dict | None = None) -> tuple[str, dict, str | None]:
    if map_id == "hearthline_crossing":
        return build_hearthline_crossing(title)
    if map_id == "twin_rivers":
        return build_twin_rivers(title)
    if map_id == "drowned_terrace":
        return build_drowned_terrace(title)
    if map_id == "highland_canal":
        return build_highland_canal(title)
    if map_id == "glass_flats":
        return build_glass_flats(title)
    if map_id == "ember_basin":
        return build_ember_basin(title)
    if map_id == "fourfold_verge":
        return build_fourfold_verge(title)
    if map_id == "ninefold_basin":
        return build_ninefold_basin(title, current_ninefold)
    raise ValueError(f"Unknown skirmish map {map_id}")


MAPS = [
    ("hearthline_crossing", "Hearthline Crossing"),
    ("twin_rivers", "Twin Rivers"),
    ("drowned_terrace", "Drowned Terrace"),
    ("highland_canal", "Highland Canal"),
    ("glass_flats", "Glass Flats"),
    ("ember_basin", "Ember Basin"),
    ("fourfold_verge", "Fourfold Verge"),
    ("ninefold_basin", "Ninefold Basin"),
]


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate deterministic competitive skirmish maps/scenarios.")
    parser.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / "data"))
    args = parser.parse_args()
    data_root = Path(args.data).resolve()
    scenario_dir = data_root / "match" / "scenarios"
    map_dir = data_root / "maps"
    scenario_dir.mkdir(parents=True, exist_ok=True)
    map_dir.mkdir(parents=True, exist_ok=True)
    for map_id, title in MAPS:
        existing_ninefold = None
        if map_id == "ninefold_basin":
            path = scenario_dir / "ninefold_basin.json"
            if path.exists():
                existing_ninefold = json.loads(path.read_text(encoding="utf-8"))
        map_text, scenario, elevation_text = build_map(map_id, title, existing_ninefold)
        v2 = scenario_v2(scenario, map_text, elevation_text)
        (scenario_dir / f"{map_id}.json").write_text(json.dumps(v2, indent=2) + "\n", encoding="utf-8")
    print(f"generated skirmish/pve maps: {len(MAPS)} maps={len(MAPS)}")


if __name__ == "__main__":
    main()
