"""Earthans — Memory: Act 0 prologue and Act I–III race arc (8 authored missions)."""
from __future__ import annotations

from typing import Any

from .common import area, obj, outcome, prop, quiet_zone


def _base(center: tuple[float, float], facing: float, slot: int | None = None, main: bool = True, profile=(8, 2)) -> dict[str, Any]:
    entry: dict[str, Any] = {"center": center, "facing": facing, "main": main, "profile": profile}
    if slot is not None:
        entry["slot"] = slot
    return entry


def _u(unit_id: str, owner: int, unit_type: str, position: tuple[float, float], *, tag: str | None = None, order: str = "idle", **extra: Any) -> dict[str, Any]:
    record: dict[str, Any] = {
        "id": unit_id,
        "ownerSlot": owner,
        "unitType": unit_type,
        "position": list(position),
        "initialOrder": order,
    }
    if tag:
        record["tag"] = tag
    record.update({k: v for k, v in extra.items() if v is not None})
    return record


MISSIONS: list[dict[str, Any]] = []

# ---------------------------------------------------------------------------
# earthans.00 — The Long Watch (Act 0 prologue, no economy)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.00",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT 0 - BEFORE THE SUMMONS",
        "order": 0,
        "title": "The Long Watch",
        "subtitle": "Ark River of Stars — seed deck",
        "briefing": (
            "On the ark-fleet's last quiet watch, a Quiet micro-breach starts unremembering the seed archive. "
            "Hold the deck with Artisans and Banner Guards while Archivist Ye anchors three memory-seals and carries the archive to the beacon."
        ),
        "storyRecap": "Before the Hearthline answers, the Concord keeps a promise to people not yet born.",
        "levelKind": "prologue",
        "enemyRace": "unwritten",
        "width": 30,
        "height": 19,
        "biome": "origin_land",
        "seed": 1000,
        "topology": "highland_terraces",
        "topology_params": {
            "plateaus": [(10, 2, 19, 4), (11, 14, 22, 16), (1, 5, 4, 12)],
        },
        "terrain_overlays": [{"kind": "pond", "center": [24.0, 4.5], "rx": 2.0, "ry": 1.2}],
        "economy": False,
        "bases": [],
        "mapName": "Ark Seed Deck — River of Stars",
        "mapDescription": "Act 0 prologue — the River of Stars seed deck before the Summons.",
        "startingResources": {"loam": 0, "lumen": 0},
        "startingForces": {
            "player": ["earthans.augur", "earthans.banner_guard", "earthans.artisan", "earthans.artisan"],
            "enemy": ["unwritten.skirmisher", "unwritten.eraser"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": False,
        "parTicks": 3000,
        "mid_tick": 520,
        "late_tick": 1400,
        "heroTag": "archivist_ye",
        "primaryAreaId": "seed_vault",
        "areas": [
            area("seed_vault", "Seed Archive Vault", (14.2, 8.8), 2.7, "#f5c45b"),
            area("evac_beacon", "Evacuation Beacon", (23.4, 9.6), 2.5, "#55d6ff"),
            area("ark_deck_mid", "Mid-Deck Watch", (9.0, 9.4), 2.4, "#8fe6ff"),
        ],
        "props": [
            prop("ark_vault_ring", "memory_monolith", (14.2, 8.8), tag="seed_vault_prop", label="Ark Seed Archive", scale=1.4, glow="#f5c45b"),
            prop("ark_bulkhead_west", "ark_bulkhead", (3.0, 9.0), tag="west_bulkhead", label="West Deck Bulkhead", scale=1.2),
            prop("quiet_scar_deck", "quiet_scar", (19.4, 9.0), tag="quiet_breach_prop", label="Quiet Micro-Breach", scale=1.1, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone(
                "quiet_breach_alpha",
                "Deck Quiet Micro-Breach",
                (19.2, 9.0),
                3.1,
                effect="slow_and_mute",
                severity=0.42,
                expand_per_tick=0.002,
                max_radius=6.2,
                anchor_tag="archivist_ye",
            )
        ],
        "preplacedUnits": [
            _u("ye", 0, "earthans.augur", (8.4, 9.1), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("lin", 0, "earthans.banner_guard", (7.3, 8.6), tag="guard_line", displayName="Watch Captain Lin", storyRole="guest", facingDeg=0),
            _u("artisan_a", 0, "earthans.artisan", (6.9, 9.9), tag="crews", displayName="Deck Artisan", facingDeg=0),
            _u("artisan_b", 0, "earthans.artisan", (6.7, 8.3), tag="crews", displayName="Deck Artisan", facingDeg=0),
            _u("guard_a", 0, "earthans.banner_guard", (9.4, 10.1), tag="banner_line", displayName="Deck Warden", facingDeg=0),
            _u("guard_b", 0, "earthans.banner_guard", (9.7, 7.9), tag="banner_line", displayName="Deck Warden", facingDeg=0),
            _u("quiet_echo_a", 1, "unwritten.skirmisher", (18.6, 10.6), tag="quiet_anomalies", displayName="Unremembered Echo", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
            _u("quiet_echo_b", 1, "unwritten.skirmisher", (19.9, 8.2), tag="quiet_anomalies", displayName="Unremembered Echo", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
            _u("deck_warden_a", 1, "unwritten.eraser", (17.1, 7.5), tag="deck_wardens", displayName="Glitched Deck Warden", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.8),
            _u("quiet_mote_far", 1, "unwritten.marginal", (26.8, 15.8), tag="quiet_reserve", displayName="Distant Quiet Mote", storyRole="quiet_anomaly", invulnerable=True, initialOrder="hold", facingDeg=180),
        ],
        "objectives": [
            obj(
                "seal_cores",
                "Anchor the 3 Seed-Archive Seals from the vault ring",
                "custom_counter",
                True,
                targetCount=3,
                variableName="seals_anchored",
                counterLabel="Seals Anchored",
                areaId="seed_vault",
                showProgressBar=True,
            ),
            obj(
                "save_ye",
                "Bring Archivist Ye to the Evacuation Beacon",
                "reach_area",
                True,
                targetTag="archivist_ye",
                targetCount=1,
                areaId="evac_beacon",
                requires=["seal_cores"],
            ),
            obj(
                "zero_loss",
                "Keep both Deck Artisans alive until the seals hold",
                "protect_tagged_units",
                False,
                targetTag="crews",
                targetCount=2,
            ),
        ],
        "counter_triggers": [
            {
                "id_prefix": "ark_seal_anchor",
                "name": "Anchor seal secured",
                "objectiveId": "seal_cores",
                "areaId": "seed_vault",
                "ticks": [0, 300, 600],
                "delta": 1,
            }
        ],
        "triggers_extra": [
            {
                "id": "deck_quiet_pulse",
                "name": "A sealed seal frees a cold echo",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 240},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "seed_vault", "count": 1},
                ],
                "tasks": [
                    {
                        "kind": "spawn_units",
                        "owner": "enemy",
                        "unitTypeId": "unwritten.skirmisher",
                        "count": 1,
                        "targetPosition": [17.2, 11.1],
                        "tag": "quiet_surge",
                        "storyRole": "quiet_anomaly",
                    },
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "seed_vault"},
                ],
            }
        ],
        "lines": {
            "intro": [
                ("Archivist Ye", "The seed vault is forgetting itself. Hold the deck while we anchor the cores."),
                ("Chancellor Wen Sora", "No one has fired a shot in nine years. Keep this quiet breach contained."),
                ("General Han Rui", "Banner Guard, form on the Artisans. Every core is a promise to the living."),
            ],
            "escalation": [
                ("Banner Guard", "Unremembered echoes on the deck! They wear faces we have not met yet."),
                ("Ark Artisan", "Seal anchors are holding. Give us another breath to lock the vault."),
                ("Archivist Ye", "I hear a signal under the quiet—a garden calling back through the dark."),
            ],
            "resolution": [
                ("Chancellor Wen Sora", "The watch holds. Carry those cores to the beacon before the deck forgets our names."),
                ("General Han Rui", "Whatever answered us is not lost. It is waiting at the edge of Hearth."),
            ],
            "region": [
                ("Archivist Ye", "The vault ring is awake. Its memory-cores still remember Earth."),
            ],
        },
        "barks": [
            {
                "id": "earthans_00_bark_seals",
                "eventKind": "objective_halfway",
                "speaker": "Ark Artisan",
                "flipbook": "units_earthans_artisan",
                "text": "Two seals down! Keep the echoes off the ring while we seat the third.",
                "targetFilter": "seal_cores",
            },
            {
                "id": "earthans_00_bark_ye",
                "eventKind": "hero_low_hp",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Ring around Archivist Ye! The archive keys do not leave this deck!",
            },
            {
                "id": "earthans_00_bark_breach",
                "eventKind": "quiet_surge",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "The Quiet just swelled across the deck. Stand clear of the grey edge!",
            },
        ],
        "outcomes": [
            outcome(
                "long_watch_perfect",
                "Unbroken Memory",
                "All three seals hold, Ye reaches the beacon, and both Artisans survive to carry the archive.",
                ["seal_cores", "save_ye", "zero_loss"],
                "earthans.01",
                {"earthans.cores_saved": 2},
            ),
            outcome(
                "long_watch_held",
                "The Long Watch",
                "The cores are saved and Ye answers the impossible signal, though the deck paid a price.",
                ["seal_cores", "save_ye"],
                "earthans.01",
                {"earthans.cores_saved": 1},
            ),
            outcome(
                "long_watch_fragment",
                "Fragments of the Watch",
                "The beacon answers with whatever memory survived the quiet breach.",
                [],
                "earthans.01",
                {"earthans.cores_saved": 0},
            ),
        ],
        "roster": {"units": ["earthans.artisan", "earthans.banner_guard"], "buildings": [], "upgrades": [], "addons": []},
    }
)

# ---------------------------------------------------------------------------
# earthans.01 — The Summons (Ashfall Landing hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.01",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT I - THE SUMMONS",
        "order": 1,
        "title": "The Summons",
        "subtitle": "Ashfall Landing — first beachhead",
        "briefing": (
            "The River of Stars answers the Hearthline's distress signal at Ashfall Landing. "
            "Assign Artisans to raise a Drill Hall under fire, hold the landing beacon, and break the Choir grove already rooted there."
        ),
        "storyRecap": "The Concord lands on a living world that the Choir reached first.",
        "levelKind": "base_establishment",
        "hingeEventId": "ashfall_landing",
        "enemyRace": "choir",
        "width": 40,
        "height": 24,
        "biome": "origin_land",
        "seed": 1001,
        "topology": "river_crossing",
        "topology_params": {"offset_x": 0, "width": 4, "bridge_rows": [8, 16]},
        "economy": True,
        "bases": [
            _base((7.8, 12.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((32.2, 12.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "Ashfall Landing",
        "mapDescription": "Hinge Event: Ashfall Landing — Earthan beachhead under the first Choir defense.",
        "startingResources": {"loam": 750, "lumen": 200},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
            ],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.spitter"],
        },
        "requiresMissions": ["earthans.00"],
        "failOnHeadquartersLoss": True,
        "parTicks": 4200,
        "mid_tick": 700,
        "late_tick": 2000,
        "heroTag": "archivist_ye",
        "primaryAreaId": "landing_zone",
        "areas": [
            area("ashfall_beachhead", "Ashfall Beachhead", (15.8, 13.1), 2.8, "#ff9e5e"),
            area("landing_zone", "Landing Beacon Ring", (20.4, 8.6), 2.4, "#55d6ff"),
            area("burned_grove", "Eastern Choir Grove", (25.8, 13.4), 2.7, "#86e08c"),
        ],
        "props": [
            prop("ash_crater_ridge", "wreck", (14.6, 9.0), tag="crater_ridge", label="Crater Ridge", scale=1.5, glow="#ff9e5e"),
            prop("ash_landing_beacon", "beacon", (20.4, 8.6), tag="landing_beacon", label="Landing Beacon", scale=1.2, glow="#55d6ff"),
            prop("ash_burned_grove", "quiet_scar", (26.0, 13.4), tag="burned_eastern_grove", label="Burned Eastern Grove", scale=1.3, glow="#ff7043"),
            prop("ash_ark_pod", "ruined_ark", (10.0, 15.6), tag="ark_landing_pod", label="River of Stars Landing Pod", scale=1.3),
        ],
        "quietZones": [
            quiet_zone("ash_quiet_rim", "Crater Quiet Rim", (25.4, 13.8), 2.8, effect="vision_blind", severity=0.24, expand_per_tick=0.0015, max_radius=5.0, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_ashfall", 0, "earthans.augur", (9.4, 12.4), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ash_guard_guest", 0, "earthans.banner_guard", (10.4, 11.2), tag="ashfall_guard", displayName="Landing Guard", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(16.2, 10.4), (25.0, 10.0)],
        "destructibles": [(13.6, 14.4), (22.8, 14.2)],
        "objectives": [
            obj("establish_beachhead", "Raise a Drill Hall on the Ashfall beachhead", "produce_entity", True, buildingType="earthans.drill_hall", targetCount=1),
            obj("break_hearthroot", "Break the Choir Hearthroot above the landing", "destroy_enemy_headquarters", True),
            obj("hold_landing_zone", "Hold the Landing Beacon Ring for 110 ticks", "capture", False, areaId="landing_zone", targetTicks=110, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "ashfall_ambush_wave",
                "name": "Choir packs answer the landing",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 720},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "ashfall_beachhead", "count": 1},
                ],
                "tasks": [
                    {
                        "kind": "spawn_units",
                        "owner": "enemy",
                        "unitTypeId": "choir.wolfpack",
                        "count": 2,
                        "targetPosition": [16.6, 14.6],
                        "tag": "ashfall_ambush",
                        "postSpawnOrder": "attack_move",
                        "orderTargetAreaId": "ashfall_beachhead",
                    },
                    {"kind": "show_dialogue", "speaker": "General Han Rui", "text": "Choir packs from the ridge—hold the Artisans!"},
                ],
            },
            {
                "id": "burn_grove_fire",
                "name": "Spore fire in the eastern grove",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1500}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.spitter", "count": 2, "targetPosition": [25.4, 11.6], "tag": "grove_spitters"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "burned_grove"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Chancellor Wen Sora", "This river of stars ends at a garden. All hands, prepare to land."),
                ("General Han Rui", "Beachhead is hot. Get two Artisans on a Drill Hall and I will buy the time."),
                ("Archivist Ye", "The signal is coming from under the roots. Something here remembers Earth."),
            ],
            "escalation": [
                ("Banner Guard", "Choir packs are rooting through the crater rim! Standards up!"),
                ("Ark Artisan", "Masonry crews are on site. Give us one more minute and the Drill Hall stands."),
                ("General Han Rui", "That grove is not wild growth. They are building a Hearthroot on our landing."),
            ],
            "resolution": [
                ("Chancellor Wen Sora", "The banner is planted. Now show me what promise this world will keep."),
                ("Archivist Ye", "The Garden answered our distress call. It did not expect us to arrive armed."),
            ],
            "region": [
                ("Archivist Ye", "The landing beacon is ours. Its signal is pulling something out of the dark."),
            ],
            "conditional": [
                ("earthans.cores_saved", 2, "Archivist Ye", "You saved both seed-cores aboard the River of Stars. I built this landing from their maps."),
                ("earthans.cores_saved", 1, "Archivist Ye", "One seed-core survived the long watch. It is enough to remember why we came."),
            ],
        },
        "barks": [
            {
                "id": "earthans_01_bark_drill",
                "eventKind": "first_building_built",
                "speaker": "Drill Master",
                "flipbook": "buildings_earthans_drill_hall",
                "text": "Drill Hall raised! Two Artisans on site made that masonry sing.",
            },
            {
                "id": "earthans_01_bark_crossbow",
                "eventKind": "first_unit_trained",
                "speaker": "Repeater Crossbow",
                "flipbook": "units_earthans_repeater_crossbow",
                "text": "Repeater crews ready. Give us a lane and the ridge belongs to the Concord.",
            },
            {
                "id": "earthans_01_bark_ye",
                "eventKind": "hero_low_hp",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Shield Archivist Ye! The archive readings cannot stop under fire!",
            },
        ],
        "outcomes": [
            outcome(
                "ashfall_secured",
                "Ashfall Secured",
                "A Drill Hall stands, the Hearthroot falls, and the landing beacon is held.",
                ["establish_beachhead", "break_hearthroot", "hold_landing_zone"],
                "earthans.02",
                {"earthans.ashfall_beachhead": 2},
            ),
            outcome(
                "ashfall_held",
                "Ashfall Held",
                "The Concord owns a beachhead, though the first landing was costly.",
                [],
                "earthans.02",
                {"earthans.ashfall_beachhead": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.02 — Sanctuary Under Fire (Platform Theta hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.02",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT I - THE SUMMONS",
        "order": 2,
        "title": "Sanctuary Under Fire",
        "subtitle": "Ark civilians at the evacuation beacon",
        "briefing": (
            "Rorgh rescue ships begin welcoming the wounded from Platform Theta, and to Han Rui it looks like an invasion. "
            "Hold the beachhead, escort Archivist Ye to the evacuation beacon, and keep the Ark civilians alive."
        ),
        "storyRecap": "Mercy arrives speaking a different language, and the Concord reaches for its standards.",
        "levelKind": "defense_escort",
        "hingeEventId": "unwriting_of_platform_theta",
        "enemyRace": "rorgh",
        "width": 38,
        "height": 24,
        "biome": "hearthline_meadow",
        "seed": 1002,
        "topology": "horizontal_fords",
        "topology_params": {"offset_y": 0, "bridge_cols": [17, 21]},
        "economy": True,
        "bases": [
            _base((7.8, 6.6), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((30.2, 17.4), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "Sanctuary Under Fire",
        "mapDescription": "Hinge Event: Unwriting of Platform Theta — Earthan evacuation under Rorgh rescue.",
        "startingResources": {"loam": 800, "lumen": 250},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
                "earthans.repeater_crossbow",
                "earthans.firecart",
            ],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter"],
        },
        "requiresMissions": ["earthans.01"],
        "failOnHeadquartersLoss": True,
        "parTicks": 4800,
        "mid_tick": 700,
        "late_tick": 2200,
        "heroTag": "archivist_ye",
        "primaryAreaId": "evac_beacon_area",
        "areas": [
            area("evac_beacon_area", "Evacuation Beacon", (19.6, 14.3), 2.6, "#55d6ff"),
            area("ark_shelter", "Ark Shelter Line", (11.4, 7.6), 2.4, "#f5c45b"),
            area("theta_hull_break", "Platform Theta Hull Breach", (25.8, 9.2), 2.8, "#9d7cff"),
        ],
        "props": [
            prop("theta_hull", "wreck", (25.8, 9.2), tag="platform_theta_hull", label="Platform Theta Hull", scale=1.8, glow="#ff9e5e"),
            prop("theta_pylon", "beacon", (19.6, 14.3), tag="distress_pylon", label="Distress Pylon", scale=1.2, glow="#55d6ff"),
            prop("theta_timestamp", "memory_pillar", (22.6, 11.4), tag="timestamp_t_plus_04_12", label="T+04:12", scale=1.1, glow="#f5c45b"),
            prop("theta_standards", "shrine", (11.4, 7.6), tag="standards_shrine", label="Field Standards Shrine", scale=1.2),
        ],
        "quietZones": [
            quiet_zone("theta_quiet_field", "Hull Breach Quiet Field", (25.2, 9.4), 2.9, effect="vision_blind", severity=0.26, expand_per_tick=0.0015, max_radius=5.0, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_sanctuary", 0, "earthans.augur", (8.8, 7.0), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("civ_a", 0, "earthans.artisan", (7.3, 8.0), tag="ark_civilians", displayName="Ark Civilian", storyRole="guest", facingDeg=0),
            _u("civ_b", 0, "earthans.artisan", (8.0, 8.6), tag="ark_civilians", displayName="Ark Civilian", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(13.0, 12.6), (26.0, 11.8)],
        "destructibles": [(16.0, 15.8), (25.4, 16.2)],
        "objectives": [
            obj("hold_beachhead", "Survive the Rorgh rescue wave for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("escort_ye", "Escort Archivist Ye to the evacuation beacon", "escort", True, unitType="earthans.augur", targetTag="archivist_ye", targetCount=1, areaId="evac_beacon_area", failOnLoss=False),
            obj("save_civilians", "Keep both Ark Civilians alive through the evacuation", "protect_tagged_units", False, targetTag="ark_civilians", targetCount=2),
        ],
        "triggers_extra": [
            {
                "id": "rorgh_rescue_wave",
                "name": "Communion rescue ships sweep the ridge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [23.4, 8.4], "tag": "rescue_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "evac_beacon_area"},
                    {"kind": "show_dialogue", "speaker": "General Han Rui", "text": "They are singing at our wounded. Hold the beacon line!"},
                ],
            },
            {
                "id": "silent_lance_floor",
                "name": "Chanters lay down a covering hymn",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1800}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 1, "targetPosition": [24.8, 15.6], "tag": "chanters"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "evac_beacon_area"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Archivist Ye", "Rorgh ships are lifting our wounded from Platform Theta. They have not fired once."),
                ("General Han Rui", "They are singing over our dead! Put standards between them and the beacon."),
                ("Chancellor Wen Sora", "Hold the line, Han. Get Ye and the civilians to the beacon before this becomes war."),
            ],
            "escalation": [
                ("Banner Guard", "Willbearers on the ridge! They are trying to reach the Ark shelter."),
                ("Firecart Crew", "Firecarts are in position. Say the word and the crossing burns."),
                ("Archivist Ye", "No—hold your fire on the wounded. They are answering a distress call, same as us."),
            ],
            "resolution": [
                ("General Han Rui", "Evacuation complete. I still do not know whether we just met a rescue fleet or an occupation."),
                ("Archivist Ye", "Whatever they are, they are not Choir. And they are not the Quiet."),
            ],
            "region": [
                ("Archivist Ye", "The beacon is lit. Every transport that clears the ridge buys another name."),
            ],
            "conditional": [
                ("earthans.ashfall_beachhead", 2, "General Han Rui", "The clean beachhead you took gave us the time to set these standards."),
                ("earthans.ashfall_beachhead", 1, "General Han Rui", "After that first landing, every trench we dug here feels earned."),
            ],
        },
        "barks": [
            {
                "id": "earthans_02_bark_standards",
                "eventKind": "first_building_built",
                "speaker": "Chancery Clerk",
                "flipbook": "buildings_earthans_standards_hall",
                "text": "Standards Hall raised. The Banner doctrine now reaches farther down the line.",
            },
            {
                "id": "earthans_02_bark_banner",
                "eventKind": "objective_halfway",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Civilian column is halfway to the beacon. Keep the standards planted!",
            },
            {
                "id": "earthans_02_bark_ye",
                "eventKind": "hero_low_hp",
                "speaker": "Archivist Ye",
                "flipbook": "units_earthans_augur",
                "text": "I can still walk. Do not let them take the wounded from the Ark shelter!",
            },
        ],
        "outcomes": [
            outcome(
                "sanctuary_held",
                "Sanctuary Held",
                "Ye reaches the beacon, the Ark civilians survive, and the beachhead holds.",
                ["hold_beachhead", "escort_ye", "save_civilians"],
                "earthans.03",
                {"earthans.civilians_evacuated": 1},
            ),
            outcome(
                "beachhead_cost",
                "The Beachhead Cost",
                "The beacon answers, but not every civilian name reached the transports.",
                [],
                "earthans.03",
                {"earthans.civilians_evacuated": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.03 — The Memory Vault
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.03",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT I - THE SUMMONS",
        "order": 3,
        "title": "The Memory Vault",
        "subtitle": "A Garden archive that remembers Earth's dead",
        "briefing": (
            "Archivist Ye finds a Garden archive that remembers Earth's dead, and the Unwritten move to edit it. "
            "Seize the Memory Vault, drive off the Surveyor, and keep Ye's Oathmarks intact."
        ),
        "storyRecap": "Memory is not only what happened; it is what someone chooses to carry.",
        "levelKind": "control_boss",
        "hingeEventId": "unwriting_of_platform_theta",
        "enemyRace": "unwritten",
        "width": 44,
        "height": 26,
        "biome": "highland_canal",
        "seed": 1003,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((8.2, 13.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((35.8, 13.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Memory Vault",
        "mapDescription": "A vaulted island archive inside a ruined Garden moat.",
        "startingResources": {"loam": 850, "lumen": 300},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
                "earthans.repeater_crossbow",
                "earthans.firecart",
                "earthans.augur",
            ],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal"],
        },
        "requiresMissions": ["earthans.02"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5000,
        "mid_tick": 800,
        "late_tick": 2400,
        "heroTag": "archivist_ye",
        "primaryAreaId": "memory_vault",
        "areas": [
            area("memory_vault", "Memory Vault", (22.1, 12.7), 2.9, "#f5c45b"),
            area("oathmark_garden", "Oathmark Garden", (25.8, 10.4), 2.2, "#55d6ff"),
            area("surveyor_ridge", "Surveyor Overlook", (27.2, 15.2), 2.4, "#ff8f6b"),
        ],
        "props": [
            prop("theta_hull_02", "wreck", (12.6, 15.8), tag="platform_theta_hull", label="Platform Theta Hull", scale=1.3, glow="#9d7cff"),
            prop("theta_pylon_02", "beacon", (18.0, 16.0), tag="distress_pylon", label="Distress Pylon", scale=1.1, glow="#55d6ff"),
            prop("theta_stamp_02", "memory_pillar", (23.2, 15.4), tag="timestamp_t_plus_04_12", label="T+04:12", scale=1.1, glow="#f5c45b"),
            prop("vault_ring", "memory_monolith", (22.1, 12.7), tag="vault_ring_prop", label="Garden Memory Vault", scale=1.6, glow="#f5c45b"),
            prop("oathmark_shrine", "shrine", (25.8, 10.4), tag="oathmark_shrine", label="Oathmark Shrine", scale=1.2),
        ],
        "quietZones": [
            quiet_zone("vault_whisper", "Vault Whisper", (22.4, 13.0), 3.3, effect="slow_and_mute", severity=0.3, expand_per_tick=0.001, max_radius=5.2, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_vault", 0, "earthans.augur", (9.7, 13.6), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("boss_surveyor", 1, "unwritten.surveyor", (27.2, 15.2), tag="boss_surveyor", displayName="The Surveyor", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.35, damageMultiplier=0.85, bossPhases=[{"name": "Margin Sight", "healthPercentThreshold": 0.66}, {"name": "Erasing Draft", "healthPercentThreshold": 0.33}]),
            _u("vault_margin_guard", 1, "unwritten.marginal", (26.0, 14.6), tag="surveyor_escort", displayName="Margin Censor", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
        ],
        "watchtowers": [(16.2, 12.4), (30.6, 10.8)],
        "destructibles": [(18.8, 15.8), (29.0, 14.0)],
        "objectives": [
            obj("seize_vault", "Seize the Memory Vault island for 150 ticks", "capture", True, areaId="memory_vault", targetTicks=150, targetCount=1),
            obj("drive_off_surveyor", "Drive off the Unwritten Surveyor overwriting the archive", "boss", True, unitType="unwritten.surveyor", targetCount=1),
            obj("read_oathmarks", "Bring Archivist Ye to the Oathmark Garden to read every name", "reach_area", False, targetTag="archivist_ye", targetCount=1, areaId="oathmark_garden"),
        ],
        "triggers_extra": [
            {
                "id": "surveyor_erase_wave",
                "name": "Surveyor drafts an erasure line",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 980}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetPosition": [28.6, 12.4], "tag": "erasure_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "memory_vault"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "We are not erasing your dead. We are only trying to keep them from being used."},
                ],
            },
            {
                "id": "vault_quiet_surge",
                "name": "The vault wakes with borrowed memory",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1700}],
                "tasks": [
                    {"kind": "set_quiet_zone", "targetId": "vault_whisper", "state": "expand", "intensity": 0.12},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "memory_vault"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Archivist Ye", "The Garden remembers our dead. Every name is here, and the Unwritten want to edit the pages."),
                ("Chancellor Wen Sora", "Then hold the vault. Memory is the one thing we owe the living."),
                ("General Han Rui", "Surveyor signatures on the outer bridge. Keep them off the island."),
            ],
            "escalation": [
                ("Augur Circle", "The Surveyor is reading our line of succession. It knows our names."),
                ("Archivist Ye", "Let it read. Every name it cuts, I will write into the Oathmarks."),
                ("General Han Rui", "Vault ring is contested! Push through the bridge and break their sightline."),
            ],
            "resolution": [
                ("Chancellor Wen Sora", "The vault is ours. Now decide what memory is for: a wall, or a promise."),
                ("Archivist Ye", "We can keep the names without turning them into a cage. I want to try."),
            ],
            "region": [
                ("Archivist Ye", "The vault heart is open. I can hear Earth singing through the stone."),
            ],
            "conditional": [
                ("earthans.civilians_evacuated", 1, "Archivist Ye", "The Ark civilians you saved are already copying these names into the fleet archive."),
                ("earthans.civilians_evacuated", 0, "Archivist Ye", "So many names were lost on the beachhead. I will not lose these too."),
            ],
        },
        "barks": [
            {
                "id": "earthans_03_bark_skydock",
                "eventKind": "first_building_built",
                "speaker": "Augur Circle",
                "flipbook": "buildings_earthans_sky_dock",
                "text": "Sky Dock online. Augurs can sweep the vault approaches from above.",
            },
            {
                "id": "earthans_03_bark_vault",
                "eventKind": "objective_halfway",
                "speaker": "Repeater Crossbow",
                "flipbook": "units_earthans_repeater_crossbow",
                "text": "Vault ring is half-held. Keep the Surveyor off the archive plinth!",
            },
            {
                "id": "earthans_03_bark_boss",
                "eventKind": "boss_spotted",
                "speaker": "Archivist Ye",
                "flipbook": "units_earthans_augur",
                "text": "The Surveyor is in the open! Its lens cuts what it looks at—break it!",
            },
        ],
        "outcomes": [
            outcome(
                "memory_preserved",
                "Memory Preserved",
                "The Vault is seized, the Surveyor driven off, and the Oathmarks read aloud.",
                ["seize_vault", "drive_off_surveyor", "read_oathmarks"],
                "earthans.04",
                {"earthans.memory_choice": 2},
            ),
            outcome(
                "memory_kept_closed",
                "Memory Kept Closed",
                "The archive survives under lock and key; not every name is read.",
                [],
                "earthans.04",
                {"earthans.memory_choice": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.04 — The Protectorate Question (Understory Cull hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.04",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT II - THE PRUNING",
        "order": 4,
        "title": "The Protectorate Question",
        "subtitle": "A restored world promised to the Choir",
        "briefing": (
            "A restored human world was promised to the Choir, and hardliners demand a Protectorate roundup. "
            "Break the feral grove's Hearthroot, secure the crossing, and hold the open grove if you would offer protected passage."
        ),
        "storyRecap": "Safety and trust pull the Concord in two directions.",
        "levelKind": "branching_holdout",
        "hingeEventId": "understory_cull",
        "enemyRace": "choir",
        "width": 42,
        "height": 25,
        "biome": "hearthline_meadow",
        "seed": 1004,
        "topology": "river_crossing",
        "topology_params": {"offset_x": -1, "width": 4, "bridge_rows": [9, 16]},
        "economy": True,
        "bases": [
            _base((8.0, 12.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((34.0, 12.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Protectorate Question",
        "mapDescription": "Hinge Event: The Understory Cull — the Protectorate line meets a feral Choir grove.",
        "startingResources": {"loam": 900, "lumen": 300},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
                "earthans.repeater_crossbow",
                "earthans.firecart",
                "earthans.dragon_cannon",
            ],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.quillback"],
        },
        "requiresMissions": ["earthans.03"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5200,
        "mid_tick": 900,
        "late_tick": 2600,
        "heroTag": "han_rui",
        "primaryAreaId": "protectorate_crossing",
        "areas": [
            area("protectorate_crossing", "Protectorate Crossing", (20.8, 16.2), 2.5, "#ff9e5e"),
            area("open_grove", "Open Grove", (29.2, 9.8), 2.8, "#86e08c"),
            area("feral_heart", "Feral Grove Heart", (31.8, 16.2), 2.6, "#f5c45b"),
        ],
        "props": [
            prop("cull_hearttree", "shrine", (29.2, 9.8), tag="hearttree_clearing", label="Hearttree Clearing", scale=1.5, glow="#86e08c"),
            prop("cull_chorus_marker", "beacon", (20.8, 16.2), tag="rebel_chorus_marker", label="Rebel Chorus Marker", scale=1.1, glow="#ff9e5e"),
            prop("protectorate_ark_standard", "shrine", (10.2, 14.6), tag="protectorate_standard", label="Protectorate Standard", scale=1.1),
        ],
        "quietZones": [
            quiet_zone("grove_miasma", "Grove Miasma", (29.4, 10.2), 2.7, effect="unhappening_dot", severity=0.2, expand_per_tick=0.0012, max_radius=4.8, anchor_tag="han_rui")
        ],
        "preplacedUnits": [
            _u("han_guest", 0, "earthans.banner_guard", (9.4, 12.0), tag="han_rui", displayName="General Han Rui", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("proto_guard", 0, "earthans.banner_guard", (10.4, 13.1), tag="protectorate_vanguard", displayName="Protectorate Vanguard", facingDeg=0),
            _u("feral_quill_guard", 1, "choir.quillback", (30.4, 14.8), tag="feral_brood", displayName="Feral Quillback", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.9),
        ],
        "watchtowers": [(15.4, 11.2), (26.6, 10.4)],
        "destructibles": [(17.2, 17.6), (28.4, 17.2)],
        "objectives": [
            obj("break_feral_grove", "Break the feral Choir Hearthroot", "destroy_enemy_headquarters", True),
            obj("secure_crossing", "Secure the Protectorate Crossing for 120 ticks", "capture", True, areaId="protectorate_crossing", targetTicks=120, targetCount=1),
            obj("offer_protected_passage", "Hold the Open Grove for 120 ticks to offer protected passage", "capture", False, areaId="open_grove", targetTicks=120, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "feral_surge",
                "name": "Feral brood answers the crossing",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 860},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "protectorate_crossing", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.wolfpack", "count": 2, "targetPosition": [24.2, 15.2], "tag": "feral_surge", "postSpawnOrder": "attack_move", "orderTargetAreaId": "protectorate_crossing"},
                    {"kind": "show_dialogue", "speaker": "General Han Rui", "text": "Feral pack from the grove! Hold the crossing and keep the lane open."},
                ],
            },
            {
                "id": "grove_spore_wave",
                "name": "Spitters wake in the heart",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1750}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.spitter", "count": 2, "targetPosition": [30.2, 12.2], "tag": "grove_spitters"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "open_grove"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("General Han Rui", "Order or mercy, Chancellor? Choose before the fleet arrives."),
                ("Chancellor Wen Sora", "This world was promised to the Choir. If we must hold it, we will hold it like people, not jailers."),
                ("Archivist Ye", "There are nests in that grove, Han. Some of them are not feral at all."),
            ],
            "escalation": [
                ("Banner Guard", "Wolfpacks on the crossing! They are fighting like they have nowhere left to run."),
                ("Dragon Cannon", "Cannon line ready. Give the order and the grove stops being a problem."),
                ("General Han Rui", "Hold the crossing first. What we do in that grove will define the Protectorate."),
            ],
            "resolution": [
                ("Chancellor Wen Sora", "We kept our promise to the dead. Let us see what we can keep to the living."),
                ("Archivist Ye", "If the grove remembers this mercy, maybe our two peoples can share a sky."),
            ],
            "region": [
                ("General Han Rui", "The crossing is ours. The grove is open—keep it that way if you can."),
            ],
            "conditional": [
                ("earthans.memory_choice", 2, "Archivist Ye", "You read every name in the Memory Vault. You know what it costs to erase someone."),
                ("earthans.memory_choice", 1, "Archivist Ye", "We kept the vault closed, and now I wonder what we locked away with it."),
            ],
        },
        "barks": [
            {
                "id": "earthans_04_bark_cannon",
                "eventKind": "first_unit_trained",
                "speaker": "Dragon Cannon",
                "flipbook": "units_earthans_dragon_cannon",
                "text": "Dragon Cannon crew ready. We can crack the Hearthroot from the crossing.",
            },
            {
                "id": "earthans_04_bark_crossing",
                "eventKind": "objective_halfway",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Crossing is half-secured. Keep the wolves off the standards!",
            },
            {
                "id": "earthans_04_bark_grove",
                "eventKind": "ally_under_attack",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Spitters are firing from the open grove! The line is taking losses!",
            },
        ],
        "outcomes": [
            outcome(
                "open_sanctuary",
                "Open Sanctuary",
                "Protected passage offered; the Concord keeps its word to the living.",
                ["break_feral_grove", "secure_crossing", "offer_protected_passage"],
                "earthans.05a",
                {"earthans.grove_spared": 1},
            ),
            outcome(
                "protectorate_line",
                "Protectorate Line",
                "The fleet seals the border first; safety before trust.",
                [],
                "earthans.05b",
                {"earthans.grove_spared": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.05a — The Open Gate (Forced Welcomes hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.05a",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT II - THE PRUNING",
        "order": 5,
        "title": "The Open Gate",
        "subtitle": "Open Sanctuary branch — refugees pass unbroken",
        "briefing": (
            "The Concord opens its gates to refugees while the Communion insists on welcoming everyone first. "
            "Escort Archivist Ye to the open gate, keep it open through the assault, and hold the refugee corridor."
        ),
        "storyRecap": "An open gate is a promise that must be defended.",
        "levelKind": "escort_defense",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "rorgh",
        "width": 40,
        "height": 26,
        "biome": "hearthline_meadow",
        "seed": 1005,
        "topology": "drowned_delta",
        "economy": True,
        "bases": [
            _base((8.0, 13.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((32.0, 13.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Open Gate",
        "mapDescription": "Hinge Event: Forced Welcomes — the Concord's open gate and refugee corridor.",
        "startingResources": {"loam": 1050, "lumen": 350},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
                "earthans.repeater_crossbow",
                "earthans.firecart",
                "earthans.augur",
                "earthans.sky_lantern",
            ],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.visitor"],
        },
        "requiresMissions": ["earthans.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5600,
        "mid_tick": 1000,
        "late_tick": 2800,
        "heroTag": "archivist_ye",
        "primaryAreaId": "open_gate_area",
        "areas": [
            area("open_gate_area", "The Open Gate", (21.0, 13.2), 2.7, "#55d6ff"),
            area("refugee_corridor", "Refugee Corridor", (16.8, 11.8), 2.4, "#9ee493"),
            area("east_watch", "East Watch Ridge", (28.0, 11.4), 2.4, "#ff9e5e"),
        ],
        "props": [
            prop("open_gate_spire", "beacon", (21.0, 13.2), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.5, glow="#f5c45b"),
            prop("open_gate_sanctuary", "shrine", (29.4, 14.2), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.4, glow="#55d6ff"),
            prop("refugee_standard", "shrine", (13.8, 13.0), tag="refugee_standard", label="Refugee Welcome Standard", scale=1.1),
        ],
        "quietZones": [
            quiet_zone("corridor_quiet", "Corridor Quiet Drift", (17.0, 12.0), 2.4, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0012, max_radius=4.5, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_gate", 0, "earthans.augur", (9.4, 13.4), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("gate_warden", 0, "earthans.banner_guard", (10.6, 12.0), tag="gate_warden", displayName="Gate Warden", facingDeg=0),
        ],
        "watchtowers": [(16.8, 11.8), (28.0, 11.4)],
        "destructibles": [(14.2, 16.0), (26.4, 15.4)],
        "objectives": [
            obj("escort_ye", "Escort Archivist Ye to the Open Gate", "escort", True, unitType="earthans.augur", targetTag="archivist_ye", targetCount=1, areaId="open_gate_area", failOnLoss=False),
            obj("keep_gate_open", "Keep the Open Gate open against the Communion for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("hold_refugee_corridor", "Hold the Refugee Corridor for 120 ticks after Ye arrives", "capture", False, areaId="refugee_corridor", targetTicks=120, targetCount=1, requires=["escort_ye"]),
        ],
        "triggers_extra": [
            {
                "id": "communion_test_wave",
                "name": "Communion pilgrims test the open gate",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [27.2, 14.4], "tag": "gate_test", "postSpawnOrder": "attack_move", "orderTargetAreaId": "open_gate_area"},
                    {"kind": "show_dialogue", "speaker": "Archivist Ye", "text": "They are not attacking the refugees. They are trying to welcome them past our line."},
                ],
            },
            {
                "id": "sky_lantern_patrol",
                "name": "Sky Lanterns spot a flanking choir",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1850}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.visitor", "count": 1, "targetPosition": [25.6, 7.6], "tag": "flank_visitor"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 1, "targetPosition": [26.4, 9.0], "tag": "flank_chanter"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Archivist Ye", "The gate is open. Let them choose whether to enter, and let us mean it."),
                ("Chancellor Wen Sora", "Every refugee who walks through is a promise the Concord keeps in daylight."),
                ("General Han Rui", "The Communion is coming to welcome them first. Hold the corridor, not the people."),
            ],
            "escalation": [
                ("Banner Guard", "Willbearers on the ridge! They are singing and advancing in step."),
                ("Archivist Ye", "They think we are cruel to offer a choice. I think we are finally being honest."),
                ("General Han Rui", "Gate is under pressure. Keep the standards spaced and the road open!"),
            ],
            "resolution": [
                ("Archivist Ye", "The refugees passed unbroken. Not one was folded into someone else's welcome."),
                ("Chancellor Wen Sora", "An open gate costs more than a wall. It is also worth more."),
            ],
            "region": [
                ("Archivist Ye", "I am at the open gate. Its beacon is answering every name on the road."),
            ],
            "conditional": [
                ("earthans.grove_spared", 1, "Archivist Ye", "You spared the grove at the crossing. That mercy taught these refugees they can trust a gate."),
            ],
        },
        "barks": [
            {
                "id": "earthans_05a_bark_lantern",
                "eventKind": "first_unit_trained",
                "speaker": "Augur Circle",
                "flipbook": "units_earthans_sky_lantern",
                "text": "Sky Lantern aloft. We can see the Communion forming beyond the eastern watch.",
            },
            {
                "id": "earthans_05a_bark_gate",
                "eventKind": "objective_halfway",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Gate line is half-held. Refugees are still coming through the corridor!",
            },
            {
                "id": "earthans_05a_bark_ye",
                "eventKind": "hero_low_hp",
                "speaker": "Archivist Ye",
                "flipbook": "units_earthans_augur",
                "text": "I am still moving. Keep the gate open even if I have to crawl through it!",
            },
        ],
        "outcomes": [
            outcome(
                "open_gate_complete",
                "Gate Held Open",
                "Ye reaches the gate, the corridor holds, and the refugees pass through unbroken.",
                ["escort_ye", "keep_gate_open", "hold_refugee_corridor"],
                "earthans.05a2",
                {"earthans.open_gate_kept": 2},
            ),
            outcome(
                "open_gate_strained",
                "The Gate Strained",
                "The refugees passed, though the gate did not stay open every hour.",
                [],
                "earthans.05a2",
                {"earthans.open_gate_kept": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.05b — Protectorate Line (Forced Welcomes hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.05b",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT II - THE PRUNING",
        "order": 6,
        "title": "Protectorate Line",
        "subtitle": "Protectorate branch — safety first, some doors stay closed",
        "briefing": (
            "The Protectorate moves to clear a feral Choir grove and seal the road to the Sanctuary. "
            "Destroy every feral structure, hold the Protectorate crossing, and break the Mammoth line."
        ),
        "storyRecap": "A wall can keep out danger, and it can also keep out the living.",
        "levelKind": "siege_capture",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "choir",
        "width": 46,
        "height": 28,
        "biome": "ember_basin",
        "seed": 1006,
        "topology": "two_rivers",
        "topology_params": {"offset1": 1, "offset2": -1, "bridge_row1": 10, "bridge_row2": 18, "bridge_half_height": 2},
        "economy": True,
        "bases": [
            _base((8.5, 14.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((37.5, 14.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "Protectorate Line",
        "mapDescription": "Hinge Event: Forced Welcomes — the Protectorate pushes through a feral Choir swamp road.",
        "startingResources": {"loam": 1000, "lumen": 350},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
                "earthans.repeater_crossbow",
                "earthans.firecart",
                "earthans.firecart",
                "earthans.jade_ox",
                "earthans.dragon_cannon",
            ],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.quillback", "choir.spitter"],
        },
        "requiresMissions": ["earthans.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6000,
        "mid_tick": 950,
        "late_tick": 3000,
        "heroTag": "han_rui",
        "primaryAreaId": "protectorate_crossing_area",
        "areas": [
            area("protectorate_crossing_area", "Protectorate Crossing", (22.5, 14.0), 2.8, "#ff9e5e"),
            area("feral_grove_area", "Feral Grove", (34.0, 11.0), 3.0, "#86e08c"),
            area("mammoth_road", "Mammoth Road", (22.0, 19.5), 2.4, "#f5c45b"),
        ],
        "props": [
            prop("proto_spire", "beacon", (22.5, 14.0), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.4, glow="#f5c45b"),
            prop("proto_sanctuary", "shrine", (12.0, 20.6), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.4, glow="#55d6ff"),
            prop("proto_wall", "ark_bulkhead", (19.0, 11.6), tag="protectorate_wall", label="Protectorate Palisade", scale=1.3),
        ],
        "quietZones": [
            quiet_zone("root_rot_mire", "Root-Rot Mire", (23.0, 13.6), 3.0, effect="slow_and_mute", severity=0.25, expand_per_tick=0.0015, max_radius=5.2, anchor_tag="han_rui")
        ],
        "preplacedUnits": [
            _u("han_proto", 0, "earthans.banner_guard", (10.0, 13.4), tag="han_rui", displayName="General Han Rui", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("boss_mammoth", 1, "choir.mammoth", (34.0, 11.0), tag="boss_mammoth", displayName="Thicket Mammoth", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.1, damageMultiplier=0.8, bossPhases=[{"name": "Thicket Charge", "healthPercentThreshold": 0.66}, {"name": "Last Herd", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(18.4, 16.4), (28.6, 12.0)],
        "destructibles": [(20.2, 21.2), (31.8, 15.6)],
        "objectives": [
            obj("clear_feral_structures", "Clear every feral Choir structure in the Protectorate", "destroy_all_enemy_buildings", True),
            obj("seal_protectorate_crossing", "Hold the Protectorate Crossing for 140 ticks", "capture", True, areaId="protectorate_crossing_area", targetTicks=140, targetCount=1),
            obj("break_mammoth_line", "Break the Choir Mammoth line", "boss", False, unitType="choir.mammoth", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "mammoth_charge",
                "name": "The Mammoth line advances",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1100},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "protectorate_crossing_area", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.quillback", "count": 2, "targetPosition": [26.0, 16.4], "tag": "mammoth_escort", "postSpawnOrder": "attack_move", "orderTargetAreaId": "protectorate_crossing_area"},
                    {"kind": "show_dialogue", "speaker": "General Han Rui", "text": "Mammoth tracks through the mire! Cannon crews, find that hide!"},
                ],
            },
            {
                "id": "grove_stalkers",
                "name": "Mantis shadows flank the road",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2100}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.spitter", "count": 2, "targetPosition": [31.4, 19.2], "tag": "grove_stalkers"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Chancellor Wen Sora", "Seal the road. No feral brood crosses the Protectorate."),
                ("General Han Rui", "We clear the nests, then hold the crossing until the Sanctuary convoy passes."),
                ("Banner Guard", "Standards planted on the road. We are not opening this line for anyone."),
            ],
            "escalation": [
                ("Firecart Crew", "Quillbacks in the mire! They are using the reeds as cover!"),
                ("General Han Rui", "Mammoth tracks ahead. Keep the crossing and watch the east bank."),
                ("Chancellor Wen Sora", "We will call it safety. Let history decide whether it was also fear."),
            ],
            "resolution": [
                ("General Han Rui", "The road is sealed. The Sanctuary convoy can reach the last gate."),
                ("Chancellor Wen Sora", "Some doors stay closed. I will carry that cost into the Sanctuary."),
            ],
            "region": [
                ("General Han Rui", "The crossing is ours. Finish the nests and keep the road clear."),
            ],
            "conditional": [
                ("earthans.grove_spared", 0, "General Han Rui", "We did not spare the grove at the crossing. There is no mercy to lose on this road."),
            ],
        },
        "barks": [
            {
                "id": "earthans_05b_bark_jade_ox",
                "eventKind": "first_unit_trained",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_jade_ox",
                "text": "Jade Ox has the point. Heavy walkers will break this mire line.",
            },
            {
                "id": "earthans_05b_bark_mammoth",
                "eventKind": "boss_spotted",
                "speaker": "Dragon Cannon",
                "flipbook": "units_earthans_dragon_cannon",
                "text": "Mammoth sighted in the grove! Hit it before it reaches the crossing!",
            },
            {
                "id": "earthans_05b_bark_censorate",
                "eventKind": "first_building_built",
                "speaker": "Chancery Clerk",
                "flipbook": "buildings_earthans_censorate",
                "text": "Censorate raised. Long sightlines now cover both Protectorate approaches.",
            },
        ],
        "outcomes": [
            outcome(
                "protectorate_complete",
                "Protectorate Sealed",
                "Every feral structure falls, the crossing holds, and the Mammoth line breaks.",
                ["clear_feral_structures", "seal_protectorate_crossing", "break_mammoth_line"],
                "earthans.05b2",
                {"earthans.protectorate_sealed": 2},
            ),
            outcome(
                "protectorate_paid_for",
                "The Road Is Sealed",
                "The road is safe; some doors stay closed.",
                [],
                "earthans.05b2",
                {"earthans.protectorate_sealed": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.06 — The Sanctuary (solo ending)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.06",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT III - THE LAST DRAFT",
        "order": 7,
        "title": "The Sanctuary",
        "subtitle": "Solo ending — The Sanctuary Restored / The Sanctuary Cost",
        "briefing": (
            "The Concord raises the Sanctuary from Memory. Break the Communion siege, defeat the Herald, "
            "and keep the Sanctuary gate open long enough to decide what promise the living inherit."
        ),
        "storyRecap": "We kept our promise to the dead. Now the living ask what they inherited.",
        "levelKind": "fortress_boss",
        "enemyRace": "rorgh",
        "width": 48,
        "height": 30,
        "biome": "hearthline_meadow",
        "seed": 1007,
        "aiDifficulty": "easy",
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((8.5, 15.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((39.5, 15.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Sanctuary",
        "mapDescription": "The raised Sanctuary fortress-island under the last Communion siege.",
        "startingResources": {"loam": 1100, "lumen": 400},
        "startingForces": {
            "player": [
                "earthans.artisan",
                "earthans.artisan",
                "earthans.artisan",
                "earthans.banner_guard",
                "earthans.banner_guard",
                "earthans.repeater_crossbow",
                "earthans.repeater_crossbow",
                "earthans.firecart",
                "earthans.dragon_cannon",
                "earthans.jade_ox",
                "earthans.augur",
                "earthans.dragon_junk",
            ],
            "enemy": [
                "rorgh.willbearer",
                "rorgh.willbearer",
                "rorgh.chanter",
                "rorgh.chanter",
                "rorgh.cantor",
                "rorgh.censer",
            ],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": True,
        "parTicks": 6800,
        "mid_tick": 1200,
        "late_tick": 3600,
        "heroTag": "archivist_ye",
        "primaryAreaId": "sanctuary_gate",
        "areas": [
            area("sanctuary_gate", "Sanctuary Gate", (24.0, 15.0), 3.0, "#55d6ff"),
            area("inner_sanctuary", "Inner Sanctuary", (24.0, 15.2), 2.1, "#f5c45b"),
            area("outer_wall", "Outer Sanctuary Wall", (33.4, 18.2), 2.5, "#ff9e5e"),
            area("memory_nave", "Memory Nave", (27.6, 13.2), 2.2, "#8fe6ff"),
        ],
        "props": [
            prop("sanctuary_monolith", "memory_monolith", (24.0, 15.0), tag="sanctuary_monolith", label="The Sanctuary", scale=2.0, glow="#f5c45b"),
            prop("sanctuary_door", "shrine", (24.0, 15.2), tag="sanctuary_door", label="Gate of Every Name", scale=1.4, glow="#55d6ff"),
            prop("sanctuary_weapon", "wreck", (35.0, 17.2), tag="siege_engine", label="Communion Siege Organ", scale=1.5, glow="#ff7043"),
        ],
        "quietZones": [
            quiet_zone("sanctuary_quiet", "Sanctuary Quiet Veil", (33.0, 17.4), 3.0, effect="unhappening_dot", severity=0.22, expand_per_tick=0.0015, max_radius=5.0, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_sanctuary_final", 0, "earthans.augur", (10.0, 15.4), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("sanctuary_guard", 0, "earthans.banner_guard", (11.4, 14.2), tag="sanctuary_guard", displayName="Sanctuary Warden", facingDeg=0),
            _u("boss_herald", 1, "rorgh.herald", (33.4, 18.2), tag="boss_herald", displayName="The Communion Herald", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.35, damageMultiplier=0.85, bossPhases=[{"name": "Siege Chorus", "healthPercentThreshold": 0.66}, {"name": "Last Verse", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(18.4, 13.2), (30.8, 16.8)],
        "destructibles": [(20.0, 18.4), (29.4, 10.6)],
        "objectives": [
            obj("break_communion_siege", "Break the Communion siege at the Sanctuary", "destroy_enemy_headquarters", True),
            obj("defeat_communion_herald", "Defeat the Communion Herald", "boss", True, unitType="rorgh.herald", targetCount=1),
            obj("keep_sanctuary_open", "Keep the Sanctuary Gate open for 180 ticks", "capture", False, areaId="sanctuary_gate", targetTicks=180, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "siege_organ_volley",
                "name": "The siege organ opens fire",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1250}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.censer", "count": 1, "targetPosition": [31.2, 19.0], "tag": "siege_censer"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [32.4, 16.6], "tag": "siege_chanters", "postSpawnOrder": "attack_move", "orderTargetAreaId": "sanctuary_gate"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "sanctuary_gate"},
                ],
            },
            {
                "id": "herald_procession",
                "name": "The Herald calls the last procession",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2300}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [30.4, 14.8], "tag": "herald_guard", "postSpawnOrder": "attack_move", "orderTargetAreaId": "sanctuary_gate"},
                    {"kind": "show_dialogue", "speaker": "Chancellor Wen Sora", "text": "Hold the gate! Every name in the Sanctuary is watching."},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Chancellor Wen Sora", "We kept our promise to the dead. Now we keep one to the living."),
                ("Archivist Ye", "The Sanctuary remembers everyone. Make room for every name, not only ours."),
                ("General Han Rui", "Communion siege lines on the outer wall. They are singing the old names back at us."),
            ],
            "escalation": [
                ("Banner Guard", "Willbearers at the moat! They are trying to cross the bridges in step!"),
                ("Augur Circle", "The Herald is binding their chorus together. Break him and the siege falters."),
                ("Chancellor Wen Sora", "No wall we build can remember for us. Only people can do that."),
            ],
            "resolution": [
                ("Archivist Ye", "The gate is open. Let them come as they are, and let us not make them into us."),
                ("Chancellor Wen Sora", "We kept our promise to the dead. We could not keep every promise to the living."),
            ],
            "region": [
                ("Archivist Ye", "The Sanctuary gate is alive with names. I can hear every one of them."),
            ],
            "conditional": [
                ("earthans.grove_spared", 1, "Chancellor Wen Sora", "We spared a grove at the crossing. I want the Sanctuary to be that mercy written large."),
                ("earthans.open_gate_kept", 2, "General Han Rui", "The open gate held. That is the kind of wall I can stand behind."),
                ("earthans.protectorate_sealed", 2, "General Han Rui", "The Protectorate line held clean. Now let us hope the wall is not all we remember."),
                ("earthans.long_table_kept", 1, "Archivist Ye", "The Long Table held with both envoys alive. I still hear them arguing in the Sanctuary records."),
                ("earthans.walled_road_held", 1, "General Han Rui", "The Walled Road is open behind us. The convoy paid for every bridge and remembered why."),
            ],
        },
        "barks": [
            {
                "id": "earthans_06_bark_dragon_junk",
                "eventKind": "first_unit_trained",
                "speaker": "Chancery Clerk",
                "flipbook": "units_earthans_dragon_junk",
                "text": "Dragon Junk has cleared the docks. The Concord sky is ours to hold.",
            },
            {
                "id": "earthans_06_bark_herald",
                "eventKind": "boss_spotted",
                "speaker": "Archivist Ye",
                "flipbook": "units_earthans_augur",
                "text": "The Herald is singing the Sanctuary's names! Stop him before they merge!",
            },
            {
                "id": "earthans_06_bark_gate",
                "eventKind": "objective_halfway",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "Sanctuary gate is half-held. Keep the standards on the bridge!",
            },
        ],
        "outcomes": [
            outcome(
                "sanctuary_restored",
                "The Sanctuary Restored",
                "We kept our promise to the dead, and every promise we could to the living.",
                ["break_communion_siege", "defeat_communion_herald", "keep_sanctuary_open"],
                None,
                {"earthans.sanctuary_promise": 2},
            ),
            outcome(
                "sanctuary_cost",
                "The Sanctuary Cost",
                "We kept our promise to the dead. We could not keep every promise to the living.",
                [],
                None,
                {"earthans.sanctuary_promise": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.05a2 — The Long Table (Release B branch deepening, open-sanctuary path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.05a2",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT II - THE PRUNING",
        "order": 6,
        "title": "The Long Table",
        "subtitle": "Open Sanctuary — the refugee council under the long table",
        "briefing": (
            "Under the Open Sanctuary, Earthan and Choir delegates argue over land and memory while Protectorate hardliners try to burn the accord. "
            "Escort Archivist Ye to the Long Table, keep the council alive through the raid, and protect both envoys from the fire."
        ),
        "storyRecap": "A table long enough for enemies is a harder defense than any wall.",
        "levelKind": "fortress_defense",
        "enemyRace": "rorgh",
        "width": 44,
        "height": 27,
        "biome": "hearthline_meadow",
        "seed": 1008,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((8.8, 13.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((35.2, 13.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Long Table",
        "mapDescription": "Open-sanctuary branch — a refugee council island under a hardliner raid.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": [
                "earthans.artisan", "earthans.artisan", "earthans.artisan",
                "earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow",
                "earthans.repeater_crossbow", "earthans.firecart", "earthans.augur",
                "earthans.sky_lantern", "earthans.sky_kite",
            ],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.visitor"],
        },
        "requiresMissions": ["earthans.05a"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5600,
        "mid_tick": 980,
        "late_tick": 2700,
        "heroTag": "archivist_ye",
        "primaryAreaId": "long_table_sanctuary",
        "areas": [
            area("long_table_sanctuary", "The Long Table", (22.5, 12.6), 2.7, "#f5c45b"),
            area("refugee_border", "Refugee Border", (15.2, 17.0), 2.4, "#9ee493"),
            area("table_garden", "Table Garden", (28.2, 9.0), 2.3, "#55d6ff"),
        ],
        "props": [
            prop("long_table_hall", "shrine", (22.5, 12.6), tag="long_table_hall", label="The Long Table", scale=1.5, glow="#f5c45b"),
            prop("envoy_standard", "beacon", (28.2, 9.0), tag="envoy_standard", label="Two-People Standard", scale=1.2, glow="#55d6ff"),
            prop("burned_accord", "quiet_scar", (17.2, 9.4), tag="burned_accord", label="Hardliner Burn Scar", scale=1.2, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("long_table_quiet", "Long Table Quiet Drift", (29.2, 16.8), 2.5, effect="slow_and_mute", severity=0.22, expand_per_tick=0.0011, max_radius=4.5, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_long_table", 0, "earthans.augur", (10.0, 13.8), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("earthan_envoy", 0, "earthans.banner_guard", (10.8, 14.8), tag="council_envoys", displayName="Chancellor Wen Sora", storyRole="guest", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("choir_envoy", 0, "choir.chorister", (10.2, 12.4), tag="council_envoys", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0, hpMultiplier=0.7, damageMultiplier=0.65),
        ],
        "watchtowers": [(16.0, 16.6), (27.6, 9.8)],
        "destructibles": [(16.2, 10.4), (30.8, 17.0)],
        "objectives": [
            obj("escort_ye", "Escort Archivist Ye to the Long Table", "escort", True, unitType="earthans.augur", targetTag="archivist_ye", targetCount=1, areaId="long_table_sanctuary", failOnLoss=False),
            obj("keep_long_table", "Keep the Long Table open through the hardliner raid for 2400 ticks", "survive_ticks", True, targetTicks=2400),
            obj("protect_council_envoys", "Keep both Earthan and Choir envoys alive at the council", "protect_tagged_units", False, targetTag="council_envoys", targetCount=2),
        ],
        "triggers_extra": [
            {
                "id": "hardliner_fire_raid",
                "name": "Protectorate hardliners strike the council",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetAreaId": "refugee_border", "tag": "hardliner_raid", "postSpawnOrder": "attack_move", "orderTargetAreaId": "long_table_sanctuary"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "table_garden"},
                    {"kind": "show_dialogue", "speaker": "Archivist Ye", "text": "Hardliners on the border! We did not keep this table open to watch it burn."},
                ],
            },
            {
                "id": "hardliner_fire_second",
                "name": "The accord is tested a second time",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1750}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetAreaId": "table_garden", "tag": "hardliner_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.visitor", "count": 1, "targetAreaId": "long_table_sanctuary", "tag": "hardliner_visitor"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Archivist Ye", "The Long Table is set for two peoples. Protectorate hardliners mean to burn it before the first argument ends."),
                ("Chancellor Wen Sora", "Let them argue over land and memory. A table long enough for enemies is a harder defense than a wall."),
                ("General Han Rui", "I will hold the approaches. You keep the envoys breathing and the accord alive."),
            ],
            "escalation": [
                ("Banner Guard", "Hardliners on the refugee border! They are carrying fire toward the table!"),
                ("Archivist Ye", "I can hear the Choir envoy's voice shaking and she has not stopped speaking. That is courage."),
                ("Chancellor Wen Sora", "If this table burns, the Sanctuary will remember only the worst thing we could have been."),
            ],
            "resolution": [
                ("Archivist Ye", "The Long Table stands. Neither envoy left, and neither envoy was made to agree."),
                ("Chancellor Wen Sora", "We have kept the open gate. Now keep the same mercy in the Sanctuary."),
            ],
            "region": [
                ("Archivist Ye", "I am at the Long Table. Both envoys are still speaking to each other."),
            ],
            "conditional": [
                ("earthans.open_gate_kept", 2, "Archivist Ye", "The open gate held clean before this. That is why both envoys believed a table would wait for them."),
                ("earthans.open_gate_kept", 1, "Archivist Ye", "The open gate held before this. That is why the envoys believed there would be a table to sit at."),
                ("choir.asking_grove_held", 1, "Chancellor Wen Sora", "The Choir envoy says the Asking Grove held. Let this council answer the same way."),
                ("earthans.civilians_evacuated", 1, "General Han Rui", "We saved civilians at the beachhead. Let this be the promise that kept them alive."),
            ],
        },
        "barks": [
            {
                "id": "earthans_05a2_bark_table",
                "eventKind": "objective_halfway",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_banner_guard",
                "text": "The Long Table is half-held. Envoys are still talking through the smoke!",
            },
            {
                "id": "earthans_05a2_bark_ye",
                "eventKind": "hero_low_hp",
                "speaker": "Augur Circle",
                "flipbook": "units_earthans_augur",
                "text": "Archivist Ye is hurt! Close the line around the envoys before the table breaks!",
            },
            {
                "id": "earthans_05a2_bark_kite",
                "eventKind": "first_unit_trained",
                "speaker": "Chancery Clerk",
                "flipbook": "units_earthans_sky_kite",
                "text": "Sky Kites aloft. They can spot the hardliner fire-teams before the border.",
            },
        ],
        "outcomes": [
            outcome(
                "long_table_kept",
                "The Long Table Holds",
                "Ye reaches the table, both envoys survive, and the council outlasts the hardliner raid.",
                ["escort_ye", "keep_long_table", "protect_council_envoys"],
                "earthans.06",
                {"earthans.long_table_kept": 2},
            ),
            outcome(
                "long_table_survived",
                "The Council Endures",
                "The table holds against the raid, though not every voice around it survived.",
                [],
                "earthans.06",
                {"earthans.long_table_kept": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# earthans.05b2 — The Walled Road (Release B branch deepening, Protectorate path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "earthans.05b2",
        "group": "earthans",
        "race": "earthans",
        "act": "ACT II - THE PRUNING",
        "order": 8,
        "title": "The Walled Road",
        "subtitle": "Protectorate branch — a convoy, three bridges, and a Mammoth breakout",
        "briefing": (
            "The Protectorate convoy pushes the feral Choir from the road to the Sanctuary. "
            "Escort the Jade Ox convoy across the bridges, hold the Walled Road waystation, and survive the Mammoth breakout."
        ),
        "storyRecap": "A walled road can carry the living to safety, if the people behind the wall remember why.",
        "levelKind": "siege_escort",
        "enemyRace": "choir",
        "width": 49,
        "height": 29,
        "biome": "ember_basin",
        "seed": 1009,
        "topology": "two_rivers",
        "topology_params": {"offset1": 2, "offset2": -2, "bridge_row1": 9, "bridge_row2": 20},
        "economy": True,
        "bases": [
            _base((9.0, 14.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((40.0, 14.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Walled Road",
        "mapDescription": "Protectorate branch — an escorted convoy through two river bridges and a Mammoth breakout.",
        "startingResources": {"loam": 1080, "lumen": 380},
        "startingForces": {
            "player": [
                "earthans.artisan", "earthans.artisan", "earthans.artisan",
                "earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow",
                "earthans.repeater_crossbow", "earthans.firecart", "earthans.firecart",
                "earthans.jade_ox", "earthans.censor", "earthans.dragon_cannon",
            ],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.quillback", "choir.spitter", "choir.scythe_mantis"],
        },
        "requiresMissions": ["earthans.05b"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6200,
        "mid_tick": 1050,
        "late_tick": 3100,
        "heroTag": "han_rui",
        "primaryAreaId": "walled_road_waystation",
        "areas": [
            area("walled_road_waystation", "Walled Road Waystation", (28.2, 15.4), 2.8, "#ff9e5e"),
            area("first_bridge_ambush", "First Bridge Ambush", (18.6, 9.6), 2.4, "#f5c45b"),
            area("mammoth_breakout", "Mammoth Breakout", (34.8, 18.6), 2.5, "#86e08c"),
        ],
        "props": [
            prop("walled_road_gate", "ark_bulkhead", (28.2, 15.4), tag="walled_road_gate", label="The Walled Road", scale=1.6, glow="#ff9e5e"),
            prop("convoy_beacon", "beacon", (22.0, 14.4), tag="convoy_beacon", label="Convoy Signal Beacon", scale=1.3, glow="#55d6ff"),
            prop("mammoth_wreck", "wreck", (34.8, 18.6), tag="mammoth_wreck", label="Mammoth Breakout Wreck", scale=1.4, glow="#86e08c"),
        ],
        "quietZones": [
            quiet_zone("walled_road_quiet", "Walled Road Quiet Mire", (24.4, 14.8), 2.8, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0014, max_radius=4.8, anchor_tag="han_rui")
        ],
        "preplacedUnits": [
            _u("han_walled_road", 0, "earthans.banner_guard", (10.2, 14.0), tag="han_rui", displayName="General Han Rui", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("convoy_ox", 0, "earthans.jade_ox", (9.8, 15.6), tag="convoy_ox", displayName="Protectorate Convoy Ox", storyRole="escort", facingDeg=0),
            _u("boss_road_mammoth", 1, "choir.mammoth", (34.8, 18.6), tag="boss_road_mammoth", displayName="Roadbreak Mammoth", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.1, damageMultiplier=0.8, bossPhases=[{"name": "Break the Wall", "healthPercentThreshold": 0.66}, {"name": "Last Herd", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(19.0, 9.4), (32.0, 12.4)],
        "destructibles": [(20.4, 17.6), (33.8, 10.2)],
        "objectives": [
            obj("escort_convoy", "Escort the Protectorate Jade Ox convoy to the Walled Road waystation", "escort", True, unitType="earthans.jade_ox", targetTag="convoy_ox", targetCount=1, areaId="walled_road_waystation", failOnLoss=False),
            obj("hold_walled_road", "Hold the Walled Road waystation for 140 ticks after the convoy arrives", "capture", True, areaId="walled_road_waystation", targetTicks=140, targetCount=1, requires=["escort_convoy"]),
            obj("break_mammoth_breakout", "Break the Mammoth breakout at the eastern road", "boss", False, unitType="choir.mammoth", targetTag="boss_road_mammoth", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "bridge_ambush",
                "name": "Choir ambushers take the first bridge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 820}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.wolfpack", "count": 2, "targetAreaId": "first_bridge_ambush", "tag": "bridge_ambushers", "postSpawnOrder": "attack_move", "orderTargetAreaId": "walled_road_waystation"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.spitter", "count": 1, "targetAreaId": "first_bridge_ambush", "tag": "bridge_spitter"},
                    {"kind": "show_dialogue", "speaker": "General Han Rui", "text": "Ambushers on the bridge! Keep the convoy moving and the standard upright."},
                ],
            },
            {
                "id": "mammoth_breakout_wave",
                "name": "The Mammoth breaks out of the grove",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1650},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "walled_road_waystation", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.quillback", "count": 2, "targetAreaId": "mammoth_breakout", "tag": "mammoth_escort", "postSpawnOrder": "attack_move", "orderTargetAreaId": "walled_road_waystation"},
                    {"kind": "spawn_vfx_cue", "state": "burst", "targetAreaId": "mammoth_breakout"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("General Han Rui", "The convoy rolls at dawn. Three bridges, one waystation, and a road that has to stay open."),
                ("Chancellor Wen Sora", "We are pushing the feral Choir from the road. Let us not pretend a wall is the same as a promise."),
                ("Banner Guard", "Jade Ox has the point. Every banner in the Concord walks behind that convoy."),
            ],
            "escalation": [
                ("Firecart Crew", "Choir ambushers on the first bridge! They are trying to cut the convoy in half!"),
                ("General Han Rui", "Hold the waystation. If the Mammoth breaks out, the whole road becomes a hunting ground."),
                ("Chancellor Wen Sora", "Safety that costs every living thing on the road is not safety. Keep the convoy moving."),
            ],
            "resolution": [
                ("General Han Rui", "The Walled Road holds, and the convoy reaches the Sanctuary gate."),
                ("Chancellor Wen Sora", "Let the wall stand behind them, not in front of who they are."),
            ],
            "region": [
                ("General Han Rui", "The waystation is in sight. Convoy, close up and keep the banners high."),
            ],
            "conditional": [
                ("earthans.protectorate_sealed", 2, "General Han Rui", "The Protectorate line held clean before this. Now we see whether the road can carry more than soldiers."),
                ("earthans.protectorate_sealed", 1, "General Han Rui", "The Protectorate line held before this. Now we see whether the road can carry more than soldiers."),
                ("earthans.grove_spared", 1, "Chancellor Wen Sora", "You spared the grove at the crossing. Some of these feral packs are alive because of that mercy."),
                ("earthans.memory_choice", 1, "Banner Guard", "The archive kept its oathmarks. I will keep this convoy's names too."),
            ],
        },
        "barks": [
            {
                "id": "earthans_05b2_bark_convoy",
                "eventKind": "objective_halfway",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_jade_ox",
                "text": "Convoy is halfway to the waystation. Hold the bridges behind and ahead!",
            },
            {
                "id": "earthans_05b2_bark_mammoth",
                "eventKind": "boss_spotted",
                "speaker": "Dragon Cannon",
                "flipbook": "units_earthans_dragon_cannon",
                "text": "Mammoth breakout at the eastern road! Cannons, bring it down before it reaches the wall!",
            },
            {
                "id": "earthans_05b2_bark_censor",
                "eventKind": "first_unit_trained",
                "speaker": "Chancery Clerk",
                "flipbook": "units_earthans_censor",
                "text": "Censor on the road. Its long sight will warn the convoy of every ambush.",
            },
        ],
        "outcomes": [
            outcome(
                "walled_road_complete",
                "The Walled Road Holds",
                "The convoy reaches the waystation, the road holds, and the Mammoth breakout is broken.",
                ["escort_convoy", "hold_walled_road", "break_mammoth_breakout"],
                "earthans.06",
                {"earthans.walled_road_held": 2},
            ),
            outcome(
                "walled_road_held",
                "The Road Remains Open",
                "The convoy reaches the Sanctuary, though the road bears the marks of its cost.",
                [],
                "earthans.06",
                {"earthans.walled_road_held": 1},
            ),
        ],
    }
)
