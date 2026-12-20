#!/usr/bin/env python3
"""Migrate every Vibecraft map/scenario to the unified self-contained v2 format.

Converts all 8 skirmish/PvE/FFA maps (data/match/scenarios/*.json), all 31 solo
campaign maps (data/match/scenarios/campaign_*.json) and all 10 co-op maps
(data/campaign/coop_scenarios/*.json) into single-file v2 JSON with inline
terrain/elevation arrays and an explicit biome. The now-redundant external
.txt/.elev.txt files are removed (except data/maps/test_water_crossing.txt,
which TerrainGridTests loads directly).

Run: python3 tools/migrate_maps_v2.py --data data
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

SKIRMISH_SCENARIO_DIR = Path("match") / "scenarios"
COOP_SCENARIO_DIR = Path("campaign") / "coop_scenarios"
MAP_DIR = Path("maps")
COOP_MAP_DIR = Path("campaign") / "coop_maps"
KEEP_MAP_FILES = {"test_water_crossing.txt"}


def resolve_biome(scenario_id: str) -> str:
    """Mirror of WorldShaders.ResolveBiomeId for migration-time biome selection."""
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


def read_ascii_rows(path: Path) -> list[str]:
    """Read a terrain/elevation ASCII file, dropping comments and blank lines."""
    rows: list[str] = []
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.rstrip("\r\n \t")
        if not line:
            continue
        if line.lstrip().startswith(";"):
            continue
        rows.append(line)
    return rows


def migrate_scenario(data_root: Path, scenario_path: Path) -> tuple[bool, str | None]:
    data = json.loads(scenario_path.read_text(encoding="utf-8"))
    if "terrain" in data and data.get("formatVersion", 0) >= 2:
        return False, None

    map_file = data.get("mapFile")
    if not map_file:
        raise SystemExit(f"scenario {scenario_path} has no mapFile and no inline terrain")

    map_path = data_root / map_file
    if not map_path.exists():
        raise SystemExit(f"scenario {scenario_path} references missing map {map_path}")
    terrain = read_ascii_rows(map_path)
    if not terrain:
        raise SystemExit(f"map {map_path} has no terrain rows")
    width = len(terrain[0])
    for index, row in enumerate(terrain):
        if len(row) != width:
            raise SystemExit(f"map {map_path} row {index} has width {len(row)}, expected {width}")

    elevation: list[str] | None = None
    elevation_file = data.get("elevationFile")
    if elevation_file:
        elevation_path = data_root / elevation_file
        if not elevation_path.exists():
            raise SystemExit(f"scenario {scenario_path} references missing elevation {elevation_path}")
        elevation = read_ascii_rows(elevation_path)
        if len(elevation) != len(terrain):
            raise SystemExit(f"elevation {elevation_path} has {len(elevation)} rows, expected {len(terrain)}")

    scenario_id = data.get("id") or scenario_path.stem
    migrated: dict = {
        "formatVersion": 2,
        "id": scenario_id,
        "name": data.get("name", scenario_id),
        "biome": resolve_biome(scenario_id),
        "width": width,
        "height": len(terrain),
        "terrain": terrain,
    }
    if elevation is not None:
        migrated["elevation"] = elevation
    if "metadata" in data:
        migrated["metadata"] = data["metadata"]
    migrated["starts"] = data.get("starts", [])
    migrated["nodes"] = data.get("nodes", [])
    if data.get("baseSites"):
        migrated["baseSites"] = data["baseSites"]
    if data.get("watchtowers"):
        migrated["watchtowers"] = data["watchtowers"]
    if data.get("destructibles"):
        migrated["destructibles"] = data["destructibles"]

    scenario_path.write_text(json.dumps(migrated, indent=2) + "\n", encoding="utf-8")
    return True, map_file


def remove_redundant_maps(data_root: Path) -> list[str]:
    removed: list[str] = []
    for directory in (data_root / MAP_DIR, data_root / COOP_MAP_DIR):
        if not directory.exists():
            continue
        for path in sorted(directory.glob("*.txt")):
            if path.name in KEEP_MAP_FILES:
                continue
            path.unlink()
            removed.append(str(path.relative_to(data_root)))
    return removed


def main() -> None:
    parser = argparse.ArgumentParser(description="Migrate all maps to unified v2 JSON.")
    parser.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / "data"))
    args = parser.parse_args()
    data_root = Path(args.data).resolve()

    scenario_paths: list[Path] = []
    for directory in (data_root / SKIRMISH_SCENARIO_DIR, data_root / COOP_SCENARIO_DIR):
        if not directory.exists():
            raise SystemExit(f"missing scenario directory {directory}")
        scenario_paths.extend(sorted(directory.glob("*.json")))

    migrated = 0
    skipped = 0
    for scenario_path in scenario_paths:
        changed, _ = migrate_scenario(data_root, scenario_path)
        if changed:
            migrated += 1
        else:
            skipped += 1

    removed = remove_redundant_maps(data_root)

    print(
        f"migrated={migrated} skipped={skipped} scenarios={len(scenario_paths)} "
        f"removed_maps={len(removed)}"
    )


if __name__ == "__main__":
    main()
