"""Rorgh — Communion: Act 0 prologue and Act I–III race arc (8 authored missions)."""
from __future__ import annotations

from typing import Any

from .common import area, obj, outcome, prop, quiet_zone


def _base(center, facing, slot=None, main=True, profile=(8, 2)):
    entry = {"center": center, "facing": facing, "main": main, "profile": profile}
    if slot is not None:
        entry["slot"] = slot
    return entry


def _u(unit_id, owner, unit_type, position, *, tag=None, order="idle", **extra):
    record = {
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
# rorgh.00 — A Ship of the Dying (Act 0 prologue, no economy)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.00",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT 0 - BEFORE THE SUMMONS",
        "order": 0,
        "title": "A Ship of the Dying",
        "subtitle": "Plague ark Mercy of Tides — quarantine corridors",
        "briefing": (
            "The Communion answers a plague ship's distress call while malfunctioning quarantine turrets and panicked deck drones block the med-bay corridors. "
            "Escort consenting survivors to a Chorus lens, hold the lens, and let one refusing survivor leave by the departure lane."
        ),
        "storyRecap": "Communion is compassion that must still ask.",
        "levelKind": "prologue",
        "enemyRace": "rorgh",
        "width": 32,
        "height": 20,
        "biome": "chorus_sanctum",
        "seed": 3000,
        "topology": "canyon_ridges",
        "topology_params": {"offset1": 0, "offset2": 0},
        "economy": False,
        "bases": [],
        "mapName": "Plague Ark Mercy of Tides",
        "mapDescription": "Act 0 prologue — a dying plague ark's quarantine corridors before the Summons.",
        "startingResources": {"loam": 0, "lumen": 0},
        "startingForces": {
            "player": ["rorgh.shepherd", "rorgh.cantor", "rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer"],
            "enemy": ["rorgh.chanter", "rorgh.willbearer"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": False,
        "parTicks": 3400,
        "mid_tick": 600,
        "late_tick": 1600,
        "heroTag": "first_voice",
        "primaryAreaId": "chorus_lens_area",
        "areas": [
            area("medbay_exit", "Med-Bay Exit", (9.2, 10.2), 2.4, "#55d6ff"),
            area("chorus_lens_area", "Chorus Lens", (24.6, 9.8), 2.7, "#f5c45b"),
            area("departure_lane", "Departure Lane", (26.8, 16.2), 2.2, "#8fe6ff"),
        ],
        "props": [
            prop("mercy_lens", "beacon", (24.6, 9.8), tag="mercy_lens", label="Chorus Lens", scale=1.4, glow="#f5c45b"),
            prop("mercy_quarantine_turret", "wreck", (17.4, 10.4), tag="quarantine_turret", label="Malfunctioning Quarantine Turret", scale=1.3, glow="#ff9e5e"),
            prop("mercy_refusal_door", "shrine", (26.8, 16.2), tag="refusal_door", label="Refusal Airlock", scale=1.1, glow="#8fe6ff"),
        ],
        "quietZones": [
            quiet_zone("quarantine_quiet", "Quarantine Quiet Field", (17.2, 10.2), 2.8, effect="slow_and_mute", severity=0.34, expand_per_tick=0.0016, max_radius=5.4, anchor_tag="cantor_ilun")
        ],
        "preplacedUnits": [
            _u("first_voice_00", 0, "rorgh.shepherd", (5.4, 10.0), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("ilun_00", 0, "rorgh.cantor", (5.8, 11.2), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("survivor_a", 0, "rorgh.pilgrim", (6.8, 10.8), tag="plague_survivors", displayName="Consenting Survivor", storyRole="escort", facingDeg=0),
            _u("survivor_b", 0, "rorgh.pilgrim", (7.0, 9.4), tag="plague_survivors", displayName="Consenting Survivor", storyRole="escort", facingDeg=0),
            _u("refusing_survivor", 0, "rorgh.pilgrim", (6.4, 8.2), tag="refusing_survivor", displayName="Refusing Survivor", storyRole="guest", facingDeg=0),
            _u("will_a", 0, "rorgh.willbearer", (7.8, 10.0), tag="will_line", displayName="Willbearer Line", facingDeg=0),
            _u("will_b", 0, "rorgh.willbearer", (7.8, 11.4), tag="will_line", displayName="Willbearer Line", facingDeg=0),
            _u("quarantine_turret_a", 1, "rorgh.chanter", (15.4, 10.8), tag="quarantine_turrets", displayName="Quarantine Turret", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.8, damageMultiplier=0.6),
            _u("quarantine_drone_a", 1, "rorgh.willbearer", (16.0, 8.4), tag="quarantine_drones", displayName="Deck Drone", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.75, damageMultiplier=0.65),
            _u("quarantine_drone_b", 1, "rorgh.willbearer", (17.8, 12.0), tag="quarantine_drones", displayName="Deck Drone", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.75, damageMultiplier=0.65),
            _u("sealed_drone_far", 1, "rorgh.pilgrim", (1.8, 16.8), tag="quarantine_reserve", displayName="Sealed Deck Drone", storyRole="quiet_anomaly", invulnerable=True, initialOrder="hold", facingDeg=180),
        ],
        "objectives": [
            obj("escort_survivors", "Escort both consenting survivors to the Chorus Lens", "escort", True, unitType="rorgh.pilgrim", targetTag="plague_survivors", targetCount=2, areaId="chorus_lens_area", failOnLoss=False),
            obj("hold_lens", "Hold the Chorus Lens for 100 ticks after the survivors arrive", "capture", True, areaId="chorus_lens_area", targetTicks=100, targetCount=1, requires=["escort_survivors"]),
            obj("honor_refusal", "Let the refusing survivor reach the departure airlock", "reach_area", False, targetTag="refusing_survivor", targetCount=1, areaId="departure_lane"),
        ],
        "triggers_extra": [
            {
                "id": "turret_reboot_wave",
                "name": "A quarantine turret reboots",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 260},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "chorus_lens_area", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 1, "targetPosition": [18.2, 11.4], "tag": "reboot_turret", "storyRole": "quiet_anomaly"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "chorus_lens_area"},
                ],
            }
        ],
        "lines": {
            "intro": [
                ("the First Voice", "Mercy of Tides is dying, and her quarantine systems are trying to keep us out."),
                ("Cantor Ilun", "The survivors asked us to come. We do not take anyone who has not asked."),
                ("Willbearer Line", "Deck drones ahead. They are malfunctioning—not cruel, just broken."),
            ],
            "escalation": [
                ("Pilgrim Choir", "The med-bay corridor is opening! We can see the Chorus Lens on the far side."),
                ("the First Voice", "One of the wounded has refused the lens. Let them go. Communion must still ask."),
                ("Cantor Ilun", "Then we keep the corridor open for both choices: the many who consent, and the one who does not."),
            ],
            "resolution": [
                ("the First Voice", "The lens is lit. Those who asked for welcome are with us; the one who refused has left."),
                ("Cantor Ilun", "Mercy keeps no one against their will. Remember this when the galaxy forgets."),
            ],
            "region": [
                ("Cantor Ilun", "The Chorus Lens is awake. Its chorus is gathering every consenting name."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_00_bark_lens",
                "eventKind": "objective_halfway",
                "speaker": "Pilgrim Choir",
                "flipbook": "units_rorgh_pilgrim",
                "text": "The Chorus Lens is answering! Bring the survivors across the med-bay line.",
            },
            {
                "id": "rorgh_00_bark_first_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "Shield the First Voice! The quarantine drones are breaking through!",
            },
            {
                "id": "rorgh_00_bark_drones",
                "eventKind": "ally_under_attack",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_chanter",
                "text": "Deck drones are firing on the lights. Keep the corridor clear for the wounded!",
            },
        ],
        "outcomes": [
            outcome(
                "ship_of_the_dying_consent",
                "Consent Honored",
                "The survivors reach the lens, it holds, and the refusing survivor departs free.",
                ["escort_survivors", "hold_lens", "honor_refusal"],
                "rorgh.01",
                {"rorgh.first_refusal_honored": 1},
            ),
            outcome(
                "ship_of_the_dying_saved",
                "A Ship Saved",
                "Consenting survivors are welcomed; the lens holds through the quarantine storm.",
                [],
                "rorgh.01",
                {"rorgh.first_refusal_honored": 0},
            ),
        ],
        "roster": {"units": ["rorgh.pilgrim", "rorgh.willbearer"], "buildings": [], "upgrades": [], "addons": []},
    }
)

# ---------------------------------------------------------------------------
# rorgh.01 — The Welcome (Ashfall Landing hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.01",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT I - THE SUMMONS",
        "order": 1,
        "title": "The Welcome",
        "subtitle": "Rescue fleet at Ashfall Landing — accused of murder",
        "briefing": (
            "The Communion arrives at the Hearthline as a rescue fleet and welcomes the dying of an Earthan plague ship with consent. "
            "Drop a Relay to power forward Procession warp-ins, secure the landing shrine, and keep the consenting survivors alive."
        ),
        "storyRecap": "Mercy is mistaken for invasion before a single shot is fired.",
        "levelKind": "base_establishment",
        "hingeEventId": "ashfall_landing",
        "enemyRace": "earthans",
        "width": 36,
        "height": 22,
        "biome": "chorus_sanctum",
        "seed": 3001,
        "topology": "river_crossing",
        "topology_params": {"offset_x": 0, "width": 4, "bridge_rows": [7, 15]},
        "economy": True,
        "bases": [
            _base((7.6, 11.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((28.4, 11.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Welcome",
        "mapDescription": "Hinge Event: Ashfall Landing — the Rorgh rescue fleet lands and is misread as invasion.",
        "startingResources": {"loam": 700, "lumen": 180},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow"],
        },
        "requiresMissions": ["rorgh.00"],
        "failOnHeadquartersLoss": True,
        "parTicks": 4300,
        "mid_tick": 720,
        "late_tick": 2100,
        "heroTag": "first_voice",
        "primaryAreaId": "landing_shrine",
        "areas": [
            area("landing_shrine", "Landing Shrine", (20.4, 15.2), 2.4, "#f5c45b"),
            area("rescue_line", "Rescue Line", (17.0, 11.2), 2.5, "#55d6ff"),
            area("plague_ship_wreck", "Plague Ship Wreck", (25.8, 8.6), 2.8, "#ff9e5e"),
        ],
        "props": [
            prop("rorgh_crater_ridge", "wreck", (14.6, 8.4), tag="crater_ridge", label="Crater Ridge", scale=1.4, glow="#ff9e5e"),
            prop("rorgh_landing_beacon", "beacon", (20.4, 15.2), tag="landing_beacon", label="Landing Beacon", scale=1.1, glow="#55d6ff"),
            prop("rorgh_burned_grove", "quiet_scar", (25.8, 8.6), tag="burned_eastern_grove", label="Burned Eastern Grove", scale=1.3, glow="#ff7043"),
            prop("rorgh_plague_hull", "ruined_ark", (25.8, 8.6), tag="plague_ship_hull", label="Earthan Plague Ship", scale=1.6),
        ],
        "quietZones": [
            quiet_zone("plague_ship_quiet", "Plague Ship Quiet Wake", (25.6, 8.8), 2.7, effect="vision_blind", severity=0.24, expand_per_tick=0.0014, max_radius=4.8, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_01", 0, "rorgh.shepherd", (9.4, 11.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_01", 0, "rorgh.cantor", (10.4, 10.2), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("consent_a", 0, "rorgh.pilgrim", (8.6, 12.6), tag="plague_survivors", displayName="Consenting Survivor", storyRole="guest", facingDeg=0),
            _u("consent_b", 0, "rorgh.pilgrim", (9.8, 12.9), tag="plague_survivors", displayName="Consenting Survivor", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(17.0, 11.2), (25.4, 12.4)],
        "destructibles": [(14.0, 14.6), (23.2, 9.8)],
        "objectives": [
            obj("root_rescue_line", "Drop a Relay to root the rescue line", "produce_entity", True, buildingType="rorgh.relay", targetCount=1),
            obj("secure_landing_shrine", "Secure the Landing Shrine for 110 ticks", "capture", True, areaId="landing_shrine", targetTicks=110, targetCount=1),
            obj("welcome_with_consent", "Keep both consenting plague-ship survivors alive", "protect_tagged_units", False, targetTag="plague_survivors", targetCount=2),
        ],
        "triggers_extra": [
            {
                "id": "earthan_boarding_wave",
                "name": "Earthan boarding parties answer the rescue",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 720},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "rescue_line", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetPosition": [17.4, 13.0], "tag": "boarding_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "rescue_line"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "They call our mercy murder! Hold the rescue line and keep the survivors safe!"},
                ],
            },
            {
                "id": "plague_ship_volley",
                "name": "Plague ship crossbows sweep the bridge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1550}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.repeater_crossbow", "count": 2, "targetPosition": [24.6, 9.0], "tag": "plague_crossbows"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "plague_ship_wreck"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "The plague ship is dying and her crew called for help. We are here to answer, not to conquer."),
                ("Cantor Ilun", "They consented to the Welcome. Record every name before we lift them."),
                ("Willbearer Line", "Earthan banners on the far bank. They think our rescue is an invasion."),
            ],
            "escalation": [
                ("Pilgrim Choir", "A Relay is rising! Its lattice is carrying our Procession across the water!"),
                ("the First Voice", "They are shooting at the people we are carrying. Hold the shrine and do not strike the wounded."),
                ("Cantor Ilun", "I was Earthan once. I know what they see. Show them a rescue anyway."),
            ],
            "resolution": [
                ("the First Voice", "The shrine is lit, and the dying are breathing. Mercy arrived before their fleet did."),
                ("Cantor Ilun", "They will call it murder for a while. The survivors know what it was."),
            ],
            "region": [
                ("Cantor Ilun", "The landing shrine is open. Its chorus is lifting every consenting name."),
            ],
            "conditional": [
                ("rorgh.first_refusal_honored", 1, "Cantor Ilun", "On the Mercy of Tides you let one who refused walk free. That is the Communion I serve."),
                ("rorgh.first_refusal_honored", 0, "Cantor Ilun", "On the Mercy of Tides we did not honor every refusal. I am trying to do better here."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_01_bark_relay",
                "eventKind": "first_building_built",
                "speaker": "Relay Warden",
                "flipbook": "buildings_rorgh_relay",
                "text": "Relay rooted! The Procession lattice now powers forward warp-ins.",
            },
            {
                "id": "rorgh_01_bark_chanter",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_chanter",
                "text": "Chan­ters hover ready. Their hymns can cover the rescue line from above.",
            },
            {
                "id": "rorgh_01_bark_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "The First Voice is hurt! Keep the Earthans off the shrine path!",
            },
        ],
        "outcomes": [
            outcome(
                "welcome_rooted",
                "The Welcome Rooted",
                "A Relay powers the rescue line, the shrine is held, and both survivors live.",
                ["root_rescue_line", "secure_landing_shrine", "welcome_with_consent"],
                "rorgh.02",
                {"rorgh.welcome_line_rooted": 2},
            ),
            outcome(
                "welcome_held",
                "A Welcome Under Fire",
                "The rescue line holds, though some consenting names were lost to the Earthan volley.",
                [],
                "rorgh.02",
                {"rorgh.welcome_line_rooted": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.02 — Reliquary Under Siege (Platform Theta hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.02",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT I - THE SUMMONS",
        "order": 2,
        "title": "Reliquary Under Siege",
        "subtitle": "The first welcomed and Platform Theta's stranded crew",
        "briefing": (
            "Earthan fleets retaliate for the supposed murder while the Reliquary holds the first welcomed. "
            "Hold the Reliquary for 2500 ticks, escort Platform Theta's stranded crew to the inner sanctum, and train a Visitor to watch the flanks."
        ),
        "storyRecap": "The first welcome becomes the first siege.",
        "levelKind": "defense_escort",
        "hingeEventId": "unwriting_of_platform_theta",
        "enemyRace": "earthans",
        "width": 40,
        "height": 24,
        "biome": "chorus_sanctum",
        "seed": 3002,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((7.8, 12.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((32.2, 12.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "Reliquary Under Siege",
        "mapDescription": "Hinge Event: Unwriting of Platform Theta — the Reliquary shields stranded crew under Earthan fire.",
        "startingResources": {"loam": 880, "lumen": 280},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.visitor"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow", "earthans.firecart"],
        },
        "requiresMissions": ["rorgh.01"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5300,
        "mid_tick": 850,
        "late_tick": 2400,
        "heroTag": "first_voice",
        "primaryAreaId": "inner_sanctum",
        "areas": [
            area("reliquary_heart", "Reliquary Heart", (20.2, 12.2), 2.8, "#f5c45b"),
            area("inner_sanctum", "Inner Sanctum", (16.2, 9.4), 2.3, "#55d6ff"),
            area("theta_crew_grove", "Theta Crew Camp", (25.8, 15.4), 2.4, "#ff9e5e"),
        ],
        "props": [
            prop("rorgh_theta_hull", "wreck", (25.8, 15.4), tag="platform_theta_hull", label="Platform Theta Hull", scale=1.6, glow="#ff9e5e"),
            prop("rorgh_theta_pylon", "beacon", (21.8, 15.8), tag="distress_pylon", label="Distress Pylon", scale=1.1, glow="#55d6ff"),
            prop("rorgh_theta_stamp", "memory_pillar", (23.2, 10.6), tag="timestamp_t_plus_04_12", label="T+04:12", scale=1.1, glow="#f5c45b"),
            prop("reliquary_bell_prop", "shrine", (20.2, 12.2), tag="reliquary_bell", label="Reliquary Bell", scale=1.6, glow="#f5c45b"),
        ],
        "quietZones": [
            quiet_zone("reliquary_quiet", "Reliquary Quiet Signal", (20.0, 12.4), 3.0, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0014, max_radius=5.0, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_02", 0, "rorgh.shepherd", (9.6, 12.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_02", 0, "rorgh.cantor", (10.6, 11.0), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("theta_crew_a", 0, "rorgh.pilgrim", (8.8, 10.4), tag="theta_survivors", displayName="Theta Survivor", storyRole="escort", facingDeg=0, hpMultiplier=1.75),
            _u("theta_crew_b", 0, "rorgh.pilgrim", (9.0, 13.6), tag="theta_survivors", displayName="Theta Survivor", storyRole="escort", facingDeg=0, hpMultiplier=1.75),
        ],
        "watchtowers": [(15.4, 15.0), (27.0, 10.4)],
        "destructibles": [(16.6, 18.0), (27.8, 14.4)],
        "objectives": [
            obj("hold_reliquary", "Hold the Reliquary against the Earthan siege for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("escort_theta_crew", "Escort Platform Theta's crew to the inner sanctum", "escort", True, unitType="rorgh.pilgrim", targetTag="theta_survivors", targetCount=2, areaId="inner_sanctum", failOnLoss=False),
            obj("raise_visitor_watch", "Train a Visitor to detect the flanking Earthans", "produce_entity", False, unitType="rorgh.visitor", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "earthan_retaliation_wave",
                "name": "Earthan retaliatory wave sweeps the bridge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetPosition": [25.6, 12.0], "tag": "retaliation_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "reliquary_heart"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "Earthan banners on the inner bridge. They think we stole their crew!"},
                ],
            },
            {
                "id": "firecart_bombard",
                "name": "Firecarts shell the inner sanctum",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1750}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.firecart", "count": 2, "targetPosition": [26.8, 8.6], "tag": "firecart_shells"},
                    {"kind": "spawn_vfx_cue", "state": "burst", "targetAreaId": "inner_sanctum"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "The Reliquary is holding every name we welcomed. The Earthan fleet is come to take them back by force."),
                ("Cantor Ilun", "Platform Theta's stranded crew are at the outer camp. Get them to the inner sanctum before the bridge burns."),
                ("Willbearer Line", "Earthan banners on the lane! Hold the Reliquary and let the cantors sing."),
            ],
            "escalation": [
                ("Pilgrim Choir", "The inner sanctum is lit! Theta's crew are moving through the water gate!"),
                ("the First Voice", "They call us kidnappers. I only want the stranded to be warm and alive."),
                ("Cantor Ilun", "Then keep them alive, and keep our doors open even now."),
            ],
            "resolution": [
                ("Cantor Ilun", "The Reliquary stands. The first welcomed still breathe; Theta's crew is inside."),
                ("the First Voice", "If this is what Welcome costs, let it cost us a wall and not our mercy."),
            ],
            "region": [
                ("Cantor Ilun", "The inner sanctum is open. Every lantern here is someone who asked to stay."),
            ],
            "conditional": [
                ("rorgh.welcome_line_rooted", 2, "the First Voice", "The Relay you rooted at Ashfall carried these survivors to the Reliquary. The lattice remembers."),
                ("rorgh.welcome_line_rooted", 1, "the First Voice", "Even the scarred Relay line reached us in time. That is enough."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_02_bark_sanctum",
                "eventKind": "first_building_built",
                "speaker": "Reliquary Bell",
                "flipbook": "buildings_rorgh_sanctum",
                "text": "Sanctum raised. The lattice doctrine now binds every linked defender.",
            },
            {
                "id": "rorgh_02_bark_visitor",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_visitor",
                "text": "Visitor aloft. Its eye reaches across the river and sees the flanking columns.",
            },
            {
                "id": "rorgh_02_bark_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "The First Voice is failing! Close the Reliquary ring around the bell!",
            },
        ],
        "outcomes": [
            outcome(
                "reliquary_held",
                "The Reliquary Holds",
                "The siege breaks, Theta's crew reaches the inner sanctum, and a Visitor watches the flanks.",
                ["hold_reliquary", "escort_theta_crew", "raise_visitor_watch"],
                "rorgh.03",
                {"rorgh.survivors_escorted": 1},
            ),
            outcome(
                "reliquary_scarred",
                "The Reliquary Scarred",
                "The siege breaks and Theta's crew is inside, though the outer camp was lost.",
                [],
                "rorgh.03",
                {"rorgh.survivors_escorted": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.03 — The Overchorus (Forced Welcomes hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.03",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT II - THE PRUNING",
        "order": 3,
        "title": "The Overchorus",
        "subtitle": "Hardliners force Welcomes on holdouts",
        "briefing": (
            "Hardliners in the Communion begin forcing Welcomes on Earthan holdouts. "
            "Break the Overchorus broadcast spire, hold the consent terrace, and break the Overchorus Cantor who leads the forcing."
        ),
        "storyRecap": "The First Voice must confront what unity costs when it stops asking.",
        "levelKind": "control_boss",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "rorgh",
        "width": 42,
        "height": 25,
        "biome": "chorus_sanctum",
        "seed": 3003,
        "topology": "highland_terraces",
        "economy": True,
        "bases": [
            _base((8.2, 12.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((33.8, 12.5), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Overchorus",
        "mapDescription": "Hinge Event: Forced Welcomes — the Overchorus broadcast spire and consent terrace.",
        "startingResources": {"loam": 950, "lumen": 320},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.visitor", "rorgh.cantor", "rorgh.censer"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter"],
        },
        "requiresMissions": ["rorgh.02"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5400,
        "mid_tick": 900,
        "late_tick": 2500,
        "heroTag": "cantor_ilun",
        "primaryAreaId": "overchorus_spire",
        "areas": [
            area("overchorus_spire", "Overchorus Broadcast Spire", (22.4, 12.6), 2.8, "#ff8f6b"),
            area("broadcast_terrace", "Broadcast Terrace", (26.0, 16.4), 2.4, "#f5c45b"),
            area("consent_terrace", "Consent Terrace", (17.6, 8.4), 2.3, "#55d6ff"),
        ],
        "props": [
            prop("rorgh_relay_spire", "beacon", (22.4, 12.6), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.7, glow="#f5c45b"),
            prop("rorgh_holdout", "shrine", (17.6, 8.4), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.4, glow="#55d6ff"),
            prop("overchorus_broadcast_wreck", "wreck", (30.4, 15.8), tag="overchorus_broadcast_wreck", label="Overchorus Relay Wreck", scale=1.4, glow="#ff7043"),
        ],
        "preplacedBuildings": [
            {"id": "overchorus_broadcast_building", "ownerSlot": 1, "buildingType": "rorgh.radiance_spire", "position": [22.4, 12.6], "isComplete": True, "tag": "overchorus_broadcast"}
        ],
        "quietZones": [
            quiet_zone("overchorus_quiet", "Overchorus Forced-Unity Field", (22.6, 12.8), 3.0, effect="anchor_drain", severity=0.3, expand_per_tick=0.0015, max_radius=5.2, anchor_tag="cantor_ilun")
        ],
        "preplacedUnits": [
            _u("ilun_03", 0, "rorgh.cantor", (10.0, 12.8), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("first_voice_03", 0, "rorgh.shepherd", (11.0, 11.4), tag="first_voice", displayName="the First Voice", storyRole="guest", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("boss_overchorus", 1, "rorgh.cantor", (22.4, 12.6), tag="boss_overchorus", displayName="The Overchorus Envoy", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.2, damageMultiplier=0.85, bossPhases=[{"name": "Forced Chorus", "healthPercentThreshold": 0.66}, {"name": "One Voice", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(17.6, 8.4), (26.0, 16.4)],
        "destructibles": [(14.2, 15.2), (30.6, 10.0)],
        "objectives": [
            obj("break_broadcast_spire", "Break the Overchorus broadcast spire", "destroy_tagged_buildings", True, targetTag="overchorus_broadcast", targetCount=1),
            obj("hold_consent_terrace", "Hold the Consent Terrace for 120 ticks", "capture", True, areaId="consent_terrace", targetTicks=120, targetCount=1),
            obj("break_overchorus_cantor", "Break the Overchorus Envoy leading the forced Welcomes", "boss", False, unitType="rorgh.cantor", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "overchorus_guard_wave",
                "name": "Overchorus guards defend the spire",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 860},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "consent_terrace", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [24.6, 14.8], "tag": "overchorus_guards", "postSpawnOrder": "attack_move", "orderTargetAreaId": "consent_terrace"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "They call it welcome. A forced door is not a welcome, and I will not sing it."},
                ],
            },
            {
                "id": "overchorus_beam",
                "name": "The broadcast spire projects a forced chord",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1700}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [28.0, 11.4], "tag": "spire_chanters"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "overchorus_spire"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Cantor Ilun", "They call our mercy an invasion. I remember being called a traitor."),
                ("the First Voice", "The Overchorus speaks too loudly, and its spire is pulling holdouts into the Chorus by force."),
                ("Cantor Ilun", "Break the broadcast, but do not become the thing we oppose."),
            ],
            "escalation": [
                ("Willbearer Line", "Overchorus guards on the terrace! They are singing the forced Welcome into our ranks."),
                ("the First Voice", "I wanted no one left outside. I did not want to build a door that cannot be opened from inside."),
                ("Cantor Ilun", "Then we break the spire, and we keep the Consent Terrace open to anyone who says no."),
            ],
            "resolution": [
                ("the First Voice", "The broadcast is silent. The holdouts can still refuse, and the Communion is still whole."),
                ("Cantor Ilun", "We did not erase them. We only took away the amplifier."),
            ],
            "region": [
                ("Cantor Ilun", "The Overchorus spire is singing over the terrace. I can hear the forced chord from here."),
            ],
            "conditional": [
                ("rorgh.survivors_escorted", 1, "the First Voice", "Theta's crew reached the inner sanctum. They taught us that a refuge must have an inside and a door."),
                ("rorgh.survivors_escorted", 0, "the First Voice", "Some of Theta's crew were lost before the inner sanctum. I will not force survivors to trust us."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_03_bark_cantor",
                "eventKind": "first_unit_trained",
                "speaker": "Reliquary Bell",
                "flipbook": "units_rorgh_cantor",
                "text": "Cantors ready to sing the consent liturgy. Their harmonies can hold a line.",
            },
            {
                "id": "rorgh_03_bark_censer",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_censer",
                "text": "Censers hover ready. Their censure beams can cut an Overchorus guard line.",
            },
            {
                "id": "rorgh_03_bark_gate",
                "eventKind": "first_building_built",
                "speaker": "Relay Warden",
                "flipbook": "buildings_rorgh_procession_gate",
                "text": "Procession Gate warped in. The lattice can now carry our forward chorus.",
            },
        ],
        "outcomes": [
            outcome(
                "broadcast_broken",
                "The Broadcast Broken",
                "The Overchorus spire falls, the Consent Terrace holds, and the Envoy is broken.",
                ["break_broadcast_spire", "hold_consent_terrace", "break_overchorus_cantor"],
                "rorgh.04",
                {"rorgh.overchorus_broadcast_broken": 2},
            ),
            outcome(
                "broadcast_silenced",
                "The Spire Silenced",
                "The forced Welcome broadcast is broken, though the terrace did not hold every hour.",
                [],
                "rorgh.04",
                {"rorgh.overchorus_broadcast_broken": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.04 — The First Voice (Forced Welcomes hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.04",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT II - THE PRUNING",
        "order": 4,
        "title": "The First Voice",
        "subtitle": "Toleration or forced unity",
        "briefing": (
            "An Earthan holdout refuses integration. Cantor Ilun argues for toleration while the Overchorus demands unity. "
            "Hold the First Voice's synod for 2500 ticks, and hold the holdout refuge if the refusal is to stand."
        ),
        "storyRecap": "Can the Communion be many without making everyone the same?",
        "levelKind": "branching_holdout",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "rorgh",
        "width": 44,
        "height": 24,
        "biome": "chorus_sanctum",
        "seed": 3004,
        "topology": "drowned_delta",
        "economy": True,
        "bases": [
            _base((8.2, 12.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((35.8, 12.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The First Voice",
        "mapDescription": "Hinge Event: Forced Welcomes — the synod terrace and Earthan holdout refuge.",
        "startingResources": {"loam": 980, "lumen": 320},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer", "rorgh.shepherd", "rorgh.herald"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter"],
        },
        "requiresMissions": ["rorgh.03"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5400,
        "mid_tick": 910,
        "late_tick": 2500,
        "heroTag": "first_voice",
        "primaryAreaId": "synod_terrace",
        "areas": [
            area("synod_terrace", "Synod Terrace", (22.0, 12.2), 2.7, "#f5c45b"),
            area("silent_terrace", "Silent Terrace", (25.6, 15.8), 2.4, "#8fe6ff"),
            area("holdout_refuge", "Holdout Refuge", (17.6, 8.0), 2.4, "#55d6ff"),
        ],
        "props": [
            prop("rorgh_04_relay_spire", "beacon", (22.0, 12.2), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.5, glow="#f5c45b"),
            prop("rorgh_04_holdout", "shrine", (17.6, 8.0), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.4, glow="#55d6ff"),
            prop("rorgh_04_silent_stone", "memory_pillar", (25.6, 15.8), tag="silent_terrace_stone", label="Silent Terrace Stone", scale=1.2, glow="#8fe6ff"),
        ],
        "quietZones": [
            quiet_zone("synod_quiet", "Synod Quiet Ring", (22.2, 12.4), 2.8, effect="slow_and_mute", severity=0.23, expand_per_tick=0.0012, max_radius=4.8, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_04", 0, "rorgh.shepherd", (10.0, 12.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_04", 0, "rorgh.cantor", (11.2, 11.0), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("holdout_envoy", 0, "rorgh.pilgrim", (9.0, 13.8), tag="holdout_envoy", displayName="Earthan Holdout Envoy", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(17.6, 8.0), (25.6, 15.8)],
        "destructibles": [(15.4, 14.8), (28.0, 10.0)],
        "objectives": [
            obj("hold_synod", "Hold the First Voice's synod for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("let_refusal_stand", "Tolerate refusal: hold the Holdout Refuge for 120 ticks", "capture", False, areaId="holdout_refuge", targetTicks=120, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "overchorus_forced_wave",
                "name": "Overchorus pilgrims bring the forced Welcome",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [26.2, 13.6], "tag": "forced_welcome_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "synod_terrace"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "The Overchorus is coming to force the Welcome. Stand firm, and leave the refuge open!"},
                ],
            },
            {
                "id": "overchorus_chant_yoke",
                "name": "Overchorus chanters raise a compulsion chord",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1750}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [27.2, 16.6], "tag": "compulsion_chanters"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "synod_terrace"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "Can we be many without making everyone the same?"),
                ("Cantor Ilun", "An Earthan holdout at the refuge said no. I heard them. That is the whole point."),
                ("the Overchorus", "A refusal is a wound that will fester. Let us welcome them before it spreads."),
            ],
            "escalation": [
                ("Pilgrim Choir", "Overchorus pilgrims on the terrace! They are singing the compulsion chord across our line!"),
                ("Cantor Ilun", "The Overchorus is coming to force the Welcome. Hold the synod and shield the refuge."),
                ("the First Voice", "If we cannot hear a no, then our chorus is only one voice repeated."),
            ],
            "resolution": [
                ("the First Voice", "The synod stands. Let the holdout stay outside if that is what they choose."),
                ("Cantor Ilun", "The Communion learns to hear a no. That is worth more than a hundred forced songs."),
            ],
            "region": [
                ("the First Voice", "The synod terrace is open. I can hear the holdout breathing behind their door."),
            ],
            "conditional": [
                ("rorgh.overchorus_broadcast_broken", 2, "Cantor Ilun", "You broke the Overchorus broadcast. Its compulsion chord is weaker here because of you."),
                ("rorgh.overchorus_broadcast_broken", 1, "Cantor Ilun", "The Overchorus spire fell, though not cleanly. Its echo still reaches this terrace."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_04_bark_shepherd",
                "eventKind": "first_unit_trained",
                "speaker": "Reliquary Bell",
                "flipbook": "units_rorgh_shepherd",
                "text": "Shepherds ready. They can carry a liturgy across the terrace without forcing it.",
            },
            {
                "id": "rorgh_04_bark_herald",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_herald",
                "text": "Heralds on station. Their orbs will mark every Overchorus advance.",
            },
            {
                "id": "rorgh_04_bark_first_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "The First Voice is faltering! Keep the synod ring around our speaker!",
            },
        ],
        "outcomes": [
            outcome(
                "tolerate_refusal",
                "Toleration",
                "The synod holds and the holdout refuge stays open; the Communion learns to hear a no.",
                ["hold_synod", "let_refusal_stand"],
                "rorgh.05a",
                {"rorgh.first_refusal_honored": 2},
            ),
            outcome(
                "overchorus_line",
                "The Overchorus Line",
                "Unity is preserved by force; some voices are folded in.",
                [],
                "rorgh.05b",
                {"rorgh.first_refusal_honored": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.05a — The Open Hand (Understory Cull hinge mediation)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.05a",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT II - THE PRUNING",
        "order": 5,
        "title": "The Open Hand",
        "subtitle": "Toleration branch — welcome without erasing",
        "briefing": (
            "The Communion learns to hear a no and welcome without erasing. "
            "Escort the First Voice's Shepherd to the open-hand refuge, keep the liturgy alive for 2500 ticks, and hold the open chorus."
        ),
        "storyRecap": "An open hand is not a gate; it can stay open without closing on anyone.",
        "levelKind": "escort_defense",
        "hingeEventId": "understory_cull",
        "enemyRace": "rorgh",
        "width": 46,
        "height": 26,
        "biome": "chorus_sanctum",
        "seed": 3005,
        "topology": "river_crossing",
        "topology_params": {"offset_x": 1, "width": 4, "bridge_rows": [9, 19]},
        "economy": True,
        "bases": [
            _base((8.5, 13.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((37.5, 13.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Open Hand",
        "mapDescription": "Hinge Event: The Understory Cull — Rorgh mediation at the listening ground.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.cantor", "rorgh.censer", "rorgh.shepherd", "rorgh.seraph"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor"],
        },
        "requiresMissions": ["rorgh.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5700,
        "mid_tick": 1000,
        "late_tick": 2800,
        "heroTag": "first_voice",
        "primaryAreaId": "open_hand_terrace",
        "areas": [
            area("open_hand_terrace", "Open Hand Refuge", (23.0, 13.2), 2.8, "#f5c45b"),
            area("liturgy_garden", "Liturgy Garden", (18.2, 11.8), 2.4, "#86e08c"),
            area("overchorus_watch", "Overchorus Watch", (30.4, 14.0), 2.4, "#ff9e5e"),
        ],
        "props": [
            prop("rorgh_05a_hearttree", "shrine", (23.0, 13.2), tag="hearttree_clearing", label="Hearttree Clearing", scale=1.4, glow="#86e08c"),
            prop("rorgh_05a_rebel_marker", "beacon", (18.2, 11.8), tag="rebel_chorus_marker", label="Rebel Chorus Marker", scale=1.1, glow="#ff9e5e"),
            prop("rorgh_05a_nexus", "memory_monolith", (30.4, 14.0), tag="nexus_watch", label="Nexus Watch", scale=1.4, glow="#f5c45b"),
        ],
        "quietZones": [
            quiet_zone("open_hand_quiet", "Open Hand Quiet Veil", (23.0, 13.4), 2.8, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0013, max_radius=4.8, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_05a", 0, "rorgh.shepherd", (10.2, 13.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_05a", 0, "rorgh.cantor", (11.4, 12.0), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(18.2, 11.8), (30.4, 14.0)],
        "destructibles": [(15.4, 16.6), (27.4, 9.4)],
        "objectives": [
            obj("escort_first_voice", "Escort the First Voice's Shepherd to the open-hand refuge", "escort", True, unitType="rorgh.shepherd", targetTag="first_voice", targetCount=1, areaId="open_hand_terrace", failOnLoss=False),
            obj("keep_hand_open", "Keep the open hand extended for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("hold_liturgy_garden", "Hold the Liturgy Garden for 120 ticks after the Shepherd arrives", "capture", False, areaId="liturgy_garden", targetTicks=120, targetCount=1, requires=["escort_first_voice"]),
        ],
        "triggers_extra": [
            {
                "id": "overchorus_retaliation_wave",
                "name": "Overchorus zealots strike the open hand",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 940}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [29.2, 15.2], "tag": "overchorus_zealots", "postSpawnOrder": "attack_move", "orderTargetAreaId": "open_hand_terrace"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "We offer welcome without erasure. Let us see if they believe us."},
                ],
            },
            {
                "id": "overchorus_chorus_wave",
                "name": "A hardliner chorus answers the liturgy",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1880}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [30.0, 11.6], "tag": "hardliner_chorus"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.cantor", "count": 1, "targetPosition": [29.0, 16.4], "tag": "hardliner_cantor"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Cantor Ilun", "We offer welcome without erasure. Let us see if they believe us."),
                ("the First Voice", "An open hand is not a gate. Hold it steady, even when they strike it."),
                ("Pilgrim Choir", "The refuge is open. Earthan and Choir voices can both be heard at the garden."),
            ],
            "escalation": [
                ("Willbearer Line", "Overchorus zealots on the ridge! They say an open hand is a betrayal!"),
                ("the First Voice", "Then let them see that a hand can stay open when struck. That is the harder welcome."),
                ("Cantor Ilun", "Keep the liturgy singing. The refuge does not close today."),
            ],
            "resolution": [
                ("Cantor Ilun", "The open hand held. Difference was welcomed without being erased."),
                ("the First Voice", "An open hand is not a gate. It is a choice we make again every hour."),
            ],
            "region": [
                ("the First Voice", "The open-hand refuge is in sight. I can hear children of two peoples inside."),
            ],
            "conditional": [
                ("rorgh.first_refusal_honored", 2, "Cantor Ilun", "You let refusal stand at the synod. That is why this refuge still has a door."),
                ("rorgh.first_refusal_honored", 1, "Cantor Ilun", "You honored refusal on the Mercy of Tides. That small mercy grew into this hand."),
                ("rorgh.overchorus_broadcast_broken", 2, "the First Voice", "The broadcast is broken clean. For once the Overchorus cannot shout over a no."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_05a_bark_seraph",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_seraph",
                "text": "Seraph wings overhead. Their lances can clear the ridge in a single pass.",
            },
            {
                "id": "rorgh_05a_bark_nexus",
                "eventKind": "first_building_built",
                "speaker": "Relay Warden",
                "flipbook": "buildings_rorgh_nexus_beacon",
                "text": "Nexus Beacon raised. The sanctuary lattice now reaches every liturgy line.",
            },
            {
                "id": "rorgh_05a_bark_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "The First Voice is wounded! Shield the Shepherd until the refuge gate!",
            },
        ],
        "outcomes": [
            outcome(
                "open_hand_complete",
                "The Open Hand",
                "The Shepherd reaches the refuge, the liturgy holds, and the garden stays open.",
                ["escort_first_voice", "keep_hand_open", "hold_liturgy_garden"],
                "rorgh.05a2",
                {"rorgh.open_hand_kept": 2},
            ),
            outcome(
                "open_hand_strained",
                "The Hand Remains Open",
                "Difference is welcomed without being erased, though the congregation bears scars.",
                [],
                "rorgh.05a2",
                {"rorgh.open_hand_kept": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.05b — The Overchorus Ascendant
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.05b",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT II - THE PRUNING",
        "order": 6,
        "title": "The Overchorus Ascendant",
        "subtitle": "Overchorus branch — unity preserved by force",
        "briefing": (
            "The Overchorus forces the Welcome, and some voices are folded in. "
            "Unmake every Overchorus spire, hold the spire base, and break the Overchorus Weaver."
        ),
        "storyRecap": "Unity purchased by force is still a kind of loneliness.",
        "levelKind": "siege_capture",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "rorgh",
        "width": 48,
        "height": 28,
        "biome": "ember_basin",
        "seed": 3006,
        "topology": "two_rivers",
        "topology_params": {"offset1": 1, "offset2": -1, "bridge_row1": 10, "bridge_row2": 18},
        "economy": True,
        "bases": [
            _base((9.0, 14.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((39.0, 14.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Overchorus Ascendant",
        "mapDescription": "Hinge Event: Forced Welcomes — the Overchorus spire fortress.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer", "rorgh.shepherd", "rorgh.herald", "rorgh.hymn"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor"],
        },
        "requiresMissions": ["rorgh.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6200,
        "mid_tick": 1050,
        "late_tick": 3200,
        "heroTag": "first_voice",
        "primaryAreaId": "overchorus_spire_area",
        "areas": [
            area("overchorus_spire_area", "Overchorus Spire", (24.2, 14.0), 2.9, "#ff8f6b"),
            area("ascendant_terrace", "Ascendant Terrace", (21.4, 19.0), 2.4, "#f5c45b"),
            area("radiance_ridge", "Radiance Ridge", (30.6, 10.0), 2.5, "#ff9e5e"),
        ],
        "props": [
            prop("rorgh_05b_spire", "beacon", (24.2, 14.0), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.7, glow="#f5c45b"),
            prop("rorgh_05b_holdout", "shrine", (15.8, 20.4), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.4, glow="#55d6ff"),
            prop("rorgh_05b_radiance_wreck", "wreck", (34.0, 17.8), tag="radiance_wreck", label="Overchorus Radiance Wreck", scale=1.5, glow="#ff7043"),
        ],
        "quietZones": [
            quiet_zone("ascendant_quiet", "Ascendant Forced-Unity Veil", (24.4, 14.2), 3.0, effect="anchor_drain", severity=0.28, expand_per_tick=0.0015, max_radius=5.2, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_05b", 0, "rorgh.shepherd", (10.4, 14.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_05b", 0, "rorgh.cantor", (11.6, 13.0), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("boss_overchorus_weaver", 1, "rorgh.weaver", (24.2, 14.0), tag="boss_weaver", displayName="The Overchorus Weaver", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.2, damageMultiplier=0.85, bossPhases=[{"name": "Fold the Many", "healthPercentThreshold": 0.66}, {"name": "One Chorus Forever", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(21.4, 19.0), (30.6, 10.0)],
        "destructibles": [(18.4, 16.8), (31.4, 16.0)],
        "objectives": [
            obj("unmake_overchorus_spires", "Unmake every Overchorus spire", "destroy_all_enemy_buildings", True),
            obj("hold_spire_base", "Hold the Overchorus Spire base for 150 ticks", "capture", True, areaId="overchorus_spire_area", targetTicks=150, targetCount=1),
            obj("break_overchorus_weaver", "Break the Overchorus Weaver", "boss", False, unitType="rorgh.weaver", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "overchorus_fold_wave",
                "name": "The spire folds in a defending chorus",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1080},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "ascendant_terrace", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [26.4, 16.2], "tag": "fold_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "ascendant_terrace"},
                    {"kind": "show_dialogue", "speaker": "the First Voice", "text": "Even a chorus can go wrong when it stops listening. Hold the terrace."},
                ],
            },
            {
                "id": "radiance_censure_wave",
                "name": "Radiance organ-cannons on the ridge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2200}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [31.4, 11.2], "tag": "radiance_chanters"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "radiance_ridge"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "Even a chorus can go wrong when it stops listening."),
                ("Cantor Ilun", "Break the Overchorus cohesion. Bring them home without making them us."),
                ("Willbearer Line", "The Overchorus Weaver is at the spire, binding every hardliner into one shape."),
            ],
            "escalation": [
                ("Pilgrim Choir", "The spire base is contested! Their chorus is trying to fold our line!"),
                ("the First Voice", "I could end all loneliness by removing every door. That is not love, it is a closed room."),
                ("Cantor Ilun", "Then break every false spire and leave a real door standing even for them."),
            ],
            "resolution": [
                ("Cantor Ilun", "The Overchorus spire falls. The chorus is repaired, though some voices are folded in."),
                ("the First Voice", "Unity survives. I will spend the rest of my life remembering what it cost."),
            ],
            "region": [
                ("Cantor Ilun", "The spire base is open. Every voice in that tower is singing one forced note."),
            ],
            "conditional": [
                ("rorgh.first_refusal_honored", 0, "the First Voice", "We did not let the refusal stand. I hear only my own echo in that spire."),
                ("rorgh.overchorus_broadcast_broken", 2, "Cantor Ilun", "The first broadcast fell clean. Now finish the chorus that replaced it."),
                ("rorgh.overchorus_broadcast_broken", 1, "Cantor Ilun", "The first spire was silenced. This is what grew in its shadow."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_05b_bark_hymn",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_hymn",
                "text": "Hymns rolled onto the ridge. Their organ-cannons can outrange the spire.",
            },
            {
                "id": "rorgh_05b_bark_spire",
                "eventKind": "first_building_built",
                "speaker": "Relay Warden",
                "flipbook": "buildings_rorgh_radiance_spire",
                "text": "Radiance Spire warped in. Its doctrine burns every hardliner chorus wider.",
            },
            {
                "id": "rorgh_05b_bark_weaver",
                "eventKind": "boss_spotted",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_weaver",
                "text": "The Weaver is folding the spire guards together! Break it before they fuse!",
            },
        ],
        "outcomes": [
            outcome(
                "overchorus_complete",
                "The Chorus Repaired",
                "Every Overchorus spire falls, the base holds, and the Weaver breaks.",
                ["unmake_overchorus_spires", "hold_spire_base", "break_overchorus_weaver"],
                "rorgh.05b2",
                {"rorgh.overchorus_ascendant_sealed": 2},
            ),
            outcome(
                "overchorus_cost",
                "Unity Survives",
                "Unity survives, though some voices are folded in.",
                [],
                "rorgh.05b2",
                {"rorgh.overchorus_ascendant_sealed": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.06 — The One Choir (solo ending)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.06",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT III - THE LAST DRAFT",
        "order": 7,
        "title": "The One Choir",
        "subtitle": "Solo ending — The One Choir / The Chorus's Cost",
        "briefing": (
            "The Harvest ends because there is no one left outside to prune. "
            "Break the Unwritten Scriptorium, defeat the Redactor, and keep the Sanctum open for 200 ticks to choose what the One Choir inherits."
        ),
        "storyRecap": "No one was alone. No one was only themselves.",
        "levelKind": "fortress_boss",
        "enemyRace": "unwritten",
        "width": 50,
        "height": 31,
        "biome": "chorus_sanctum",
        "seed": 3007,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((9.0, 15.5), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((41.0, 15.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The One Choir",
        "mapDescription": "One Choir Sanctum — the last Rorgh fortress against the Unwritten argument.",
        "startingResources": {"loam": 1150, "lumen": 430},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.visitor", "rorgh.cantor", "rorgh.censer", "rorgh.shepherd", "rorgh.herald", "rorgh.seraph", "rorgh.weaver", "rorgh.hymn"],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal", "unwritten.marginal", "unwritten.eraser"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": True,
        "parTicks": 7000,
        "mid_tick": 1270,
        "late_tick": 3900,
        "heroTag": "first_voice",
        "primaryAreaId": "one_choir_sanctum",
        "areas": [
            area("one_choir_sanctum", "One Choir Sanctum", (25.1, 15.5), 3.0, "#f5c45b"),
            area("willing_gate", "Willing Gate", (26.0, 18.6), 2.4, "#55d6ff"),
            area("unwritten_gate", "Unwritten Gate", (33.8, 19.4), 2.5, "#9d7cff"),
        ],
        "props": [
            prop("one_choir_bell", "shrine", (25.1, 15.5), tag="one_choir_bell", label="Bell of the One Choir", scale=2.0, glow="#f5c45b"),
            prop("one_choir_gate", "beacon", (26.0, 18.6), tag="willing_gate_prop", label="Gate for the Willing", scale=1.3, glow="#55d6ff"),
            prop("one_choir_wreck", "wreck", (36.0, 18.0), tag="unwritten_scriptorium_wreck", label="Unwritten Scriptorium Wreck", scale=1.5, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("one_choir_quiet", "One Choir Quiet Veil", (33.6, 18.8), 2.8, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0014, max_radius=5.2, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_06", 0, "rorgh.shepherd", (10.4, 15.8), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_06", 0, "rorgh.cantor", (11.6, 14.4), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("boss_redactor", 1, "unwritten.redactor", (33.8, 19.4), tag="boss_redactor", displayName="The Redactor", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.35, damageMultiplier=0.85, bossPhases=[{"name": "Clean Cut", "healthPercentThreshold": 0.66}, {"name": "Final Redline", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(19.0, 13.6), (32.0, 17.4)],
        "destructibles": [(20.4, 20.4), (30.4, 10.8)],
        "objectives": [
            obj("break_unwritten_scriptorium", "Break the Unwritten Scriptorium", "destroy_enemy_headquarters", True),
            obj("defeat_redactor", "Defeat the Unwritten Redactor", "boss", True, unitType="unwritten.redactor", targetCount=1),
            obj("keep_sanctum_open", "Keep the Sanctum open to the willing for 200 ticks", "capture", False, areaId="one_choir_sanctum", targetTicks=200, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "unwritten_argument_wave",
                "name": "Unwritten drafts test the Sanctum gate",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1320}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetPosition": [31.6, 18.4], "tag": "argument_skirmishers", "postSpawnOrder": "attack_move", "orderTargetAreaId": "one_choir_sanctum"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.marginal", "count": 2, "targetPosition": [30.4, 20.6], "tag": "argument_marginals"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "The Unwritten say we have closed every door. Hold one open for the willing!"},
                ],
            },
            {
                "id": "redactor_final_cut",
                "name": "The Redactor opens a margin cut",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2550}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.eraser", "count": 1, "targetPosition": [29.4, 16.2], "tag": "redactor_eraser", "postSpawnOrder": "attack_move", "orderTargetAreaId": "one_choir_sanctum"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "one_choir_sanctum"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "No one is alone. No one is only themselves."),
                ("Cantor Ilun", "The Unwritten say we have closed every door. Hold one open and prove them wrong."),
                ("the First Voice", "If the Harvest ends because no one is left outside, then let us make sure there is still a door."),
            ],
            "escalation": [
                ("Willbearer Line", "Unwritten skirmishers at the Scriptorium gate! Their cuts are opening our lattice!"),
                ("Cantor Ilun", "The Redactor is drafting a final redline across the Sanctum. Break the draft before it hardens."),
                ("the First Voice", "We wanted an end to loneliness. Let us not purchase it with the end of every question."),
            ],
            "resolution": [
                ("the First Voice", "The Sanctum holds. The Harvest is over, and the doors that remain are open to the willing."),
                ("Cantor Ilun", "No one was alone. Some possible voices were never sung."),
            ],
            "region": [
                ("the First Voice", "The Sanctum bell is ringing. Every voice that chose us is answering."),
            ],
            "conditional": [
                ("rorgh.first_refusal_honored", 2, "Cantor Ilun", "You let refusal stand. That is why this Sanctum has a gate instead of a wall."),
                ("rorgh.open_hand_kept", 2, "the First Voice", "The open hand stayed open. Let this Sanctum remember its shape."),
                ("rorgh.overchorus_ascendant_sealed", 2, "Cantor Ilun", "You unmade the forced chorus cleanly. Let the One Choir be something they can still leave."),
                ("rorgh.second_voice_honored", 1, "Cantor Ilun", "The Second Voice was escorted home without being folded in. That is the chorus I want."),
                ("rorgh.silent_choir_answered", 1, "the First Voice", "The Silent Choir spire is quiet now. I unmade my hardliners without unmaking their names."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_06_bark_amplifier",
                "eventKind": "first_building_built",
                "speaker": "Relay Warden",
                "flipbook": "buildings_rorgh_radiance_spire",
                "text": "Chorus Amplifier built. Every production line in the Sanctum sings faster.",
            },
            {
                "id": "rorgh_06_bark_weaver",
                "eventKind": "first_unit_trained",
                "speaker": "Reliquary Bell",
                "flipbook": "units_rorgh_weaver",
                "text": "Weavers have answered the bell. Their lattice will hold the gate line.",
            },
            {
                "id": "rorgh_06_bark_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "The First Voice is low! Keep the Sanctum ring around our speaker!",
            },
        ],
        "outcomes": [
            outcome(
                "one_choir",
                "The One Choir",
                "No one was alone. No one was only themselves.",
                ["break_unwritten_scriptorium", "defeat_redactor", "keep_sanctum_open"],
                None,
                {"rorgh.one_choir_promise": 2},
            ),
            outcome(
                "one_choir_cost",
                "The Chorus's Cost",
                "No one was alone, and some possible voices were never sung.",
                [],
                None,
                {"rorgh.one_choir_promise": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.05a2 — The Second Voice (Release B branch deepening, toleration path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.05a2",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT II - THE PRUNING",
        "order": 7,
        "title": "The Second Voice",
        "subtitle": "Toleration branch — Cantor Ilun escorts a holdout who still refuses communion",
        "briefing": (
            "The first refusal pact is tested when Cantor Ilun must escort a holdout who still refuses communion to safety without integrating them. "
            "Bring Cantor Ilun and the holdout family to the Second Voice refuge, keep the refuge open for 2300 ticks, and let the holdouts keep their no."
        ),
        "storyRecap": "The second voice in a chorus is the one that is allowed to say no.",
        "levelKind": "escort_convoy",
        "enemyRace": "rorgh",
        "width": 43,
        "height": 25,
        "biome": "chorus_sanctum",
        "seed": 3008,
        "topology": "canyon_ridges",
        "topology_params": {"offset1": 0, "offset2": 0},
        "economy": True,
        "bases": [
            _base((8.5, 12.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((35.5, 12.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Second Voice",
        "mapDescription": "Toleration branch — an escorted holdout family crosses a canyon refuge under Overchorus pressure.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": [
                "rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer",
                "rorgh.chanter", "rorgh.cantor", "rorgh.censer", "rorgh.shepherd",
                "rorgh.herald", "rorgh.seraph",
            ],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor"],
        },
        "requiresMissions": ["rorgh.05a"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5700,
        "mid_tick": 1000,
        "late_tick": 2800,
        "heroTag": "cantor_ilun",
        "primaryAreaId": "second_voice_refuge",
        "areas": [
            area("second_voice_refuge", "Second Voice Refuge", (21.6, 12.4), 2.8, "#f5c45b"),
            area("holdout_camp", "Holdout Camp", (16.8, 14.8), 2.4, "#86e08c"),
            area("overchorus_watch", "Overchorus Watch", (30.4, 10.2), 2.4, "#ff9e5e"),
        ],
        "props": [
            prop("second_voice_bell", "beacon", (21.6, 12.4), tag="second_voice_bell", label="Bell of the Second Voice", scale=1.4, glow="#f5c45b"),
            prop("holdout_camp_tent", "shrine", (16.8, 14.8), tag="holdout_camp_prop", label="Holdout Camp", scale=1.2, glow="#86e08c"),
            prop("overchorus_listening_post", "wreck", (30.4, 10.2), tag="overchorus_post", label="Overchorus Listening Post", scale=1.3, glow="#ff9e5e"),
        ],
        "quietZones": [
            quiet_zone("second_voice_quiet", "Second Voice Quiet Veil", (21.8, 12.6), 2.7, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0013, max_radius=4.8, anchor_tag="cantor_ilun")
        ],
        "preplacedUnits": [
            _u("ilun_second_voice", 0, "rorgh.cantor", (10.2, 12.8), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("first_voice_guest", 0, "rorgh.shepherd", (11.4, 13.8), tag="first_voice_guest", displayName="the First Voice", storyRole="guest", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("holdout_a", 0, "rorgh.pilgrim", (10.2, 11.4), tag="holdout_refusers", displayName="Holdout Pilgrim", storyRole="guest", facingDeg=0),
            _u("holdout_b", 0, "rorgh.pilgrim", (11.0, 10.6), tag="holdout_refusers", displayName="Holdout Pilgrim", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(17.0, 14.6), (30.4, 10.4)],
        "destructibles": [(15.2, 17.0), (27.8, 8.8)],
        "objectives": [
            obj("escort_ilun", "Escort Cantor Ilun and the holdout family to the Second Voice refuge", "escort", True, unitType="rorgh.cantor", targetTag="cantor_ilun", targetCount=1, areaId="second_voice_refuge", failOnLoss=False),
            obj("keep_second_voice", "Keep the Second Voice refuge open for 2300 ticks", "survive_ticks", True, targetTicks=2300),
            obj("protect_holdout_refusers", "Protect both holdout pilgrims who still refuse communion", "protect_tagged_units", False, targetTag="holdout_refusers", targetCount=2),
        ],
        "triggers_extra": [
            {
                "id": "overchorus_pressure_wave",
                "name": "Overchorus hardliners press the holdout road",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetAreaId": "overchorus_watch", "tag": "overchorus_pressure", "postSpawnOrder": "attack_move", "orderTargetAreaId": "second_voice_refuge"},
                    {"kind": "show_dialogue", "speaker": "Cantor Ilun", "text": "They still refuse us. Good. Our task is to bring them home, not to fold them in."},
                ],
            },
            {
                "id": "overchorus_chant_wave",
                "name": "A hardliner chorus descends on the refuge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1760}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetAreaId": "overchorus_watch", "tag": "hardliner_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.cantor", "count": 1, "targetAreaId": "holdout_camp", "tag": "hardliner_cantor"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Cantor Ilun", "A holdout family still refuses communion. We will escort them to the Second Voice refuge without asking them to change."),
                ("the First Voice", "The Overchorus calls that betrayal. I call it the first lesson of consent: a no is still a voice."),
                ("Pilgrim Choir", "They are afraid of our songs. Walk beside them without singing over their names."),
            ],
            "escalation": [
                ("Willbearer Line", "Overchorus hardliners on the canyon ridge! They are coming to welcome the holdouts by force!"),
                ("Cantor Ilun", "Stand between them and the holdout family. No one here becomes us today."),
                ("the First Voice", "The refuge door stays open from both sides. That is what makes it a door."),
            ],
            "resolution": [
                ("Cantor Ilun", "The holdouts reached the refuge with their refusal intact. The Second Voice is not a copy of mine."),
                ("the First Voice", "The Overchorus sang all the way here and still could not make them one note."),
            ],
            "region": [
                ("Cantor Ilun", "The Second Voice refuge is in sight. I can hear the holdouts refusing and breathing."),
            ],
            "conditional": [
                ("rorgh.open_hand_kept", 2, "Cantor Ilun", "The open hand held clean at the refuge. Now we escort a holdout without closing it."),
                ("rorgh.open_hand_kept", 1, "Cantor Ilun", "The open hand held at the refuge. Now we escort a holdout without closing it."),
                ("rorgh.first_refusal_honored", 2, "the First Voice", "You let refusal stand at the synod. That freedom is what we carry on this road."),
                ("rorgh.overchorus_broadcast_broken", 1, "Cantor Ilun", "The first broadcast fell. Let no new chorus speak over a holdout's no."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_05a2_bark_seraph",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_seraph",
                "text": "Seraphs aloft. Their lances can clear the ridge before the hardliners reach the holdouts.",
            },
            {
                "id": "rorgh_05a2_bark_holdout",
                "eventKind": "objective_halfway",
                "speaker": "Pilgrim Choir",
                "flipbook": "units_rorgh_willbearer",
                "text": "The holdout road is half-crossed. Keep the family between our shields and the ridge!",
            },
            {
                "id": "rorgh_05a2_bark_ilun",
                "eventKind": "hero_low_hp",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_cantor",
                "text": "Cantor Ilun is wounded! Close the line around the holdout family!",
            },
        ],
        "outcomes": [
            outcome(
                "second_voice_kept",
                "The Second Voice",
                "Cantor Ilun and the holdout family reach the refuge, both holdouts survive, and the refuge stays open.",
                ["escort_ilun", "keep_second_voice", "protect_holdout_refusers"],
                "rorgh.06",
                {"rorgh.second_voice_honored": 2},
            ),
            outcome(
                "second_voice_held",
                "The Holdout Reaches Safety",
                "The holdout family reaches the refuge, though the road cost them something.",
                [],
                "rorgh.06",
                {"rorgh.second_voice_honored": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# rorgh.05b2 — The Silent Choir (Release B branch deepening, Overchorus path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "rorgh.05b2",
        "group": "rorgh",
        "race": "rorgh",
        "act": "ACT II - THE PRUNING",
        "order": 9,
        "title": "The Silent Choir",
        "subtitle": "Overchorus branch — the First Voice assaults the forced-unity broadcast spire",
        "briefing": (
            "On the Overchorus path, the First Voice walks into the forced-unity broadcast spire to unmake his own hardliners. "
            "Break the Overchorus fortress headquarters, defeat the Silent Herald at the broadcast spire, and hold the spire terrace."
        ),
        "storyRecap": "To end a forced chorus, the First Voice must unmake his own hardliners without unmaking their names.",
        "levelKind": "fortress_boss",
        "enemyRace": "rorgh",
        "width": 49,
        "height": 30,
        "biome": "ember_basin",
        "seed": 3009,
        "topology": "two_rivers",
        "topology_params": {"offset1": -2, "offset2": 2, "bridge_row1": 10, "bridge_row2": 20},
        "economy": True,
        "bases": [
            _base((9.0, 15.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((40.0, 15.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Silent Choir",
        "mapDescription": "Overchorus branch — the forced-unity broadcast spire fortress under First Voice assault.",
        "startingResources": {"loam": 1080, "lumen": 380},
        "startingForces": {
            "player": [
                "rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer",
                "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer",
                "rorgh.shepherd", "rorgh.herald", "rorgh.hymn",
            ],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer"],
        },
        "requiresMissions": ["rorgh.05b"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6400,
        "mid_tick": 1100,
        "late_tick": 3300,
        "heroTag": "first_voice",
        "primaryAreaId": "silent_choir_spire",
        "areas": [
            area("silent_choir_spire", "Silent Choir Spire", (25.8, 14.6), 2.9, "#ff8f6b"),
            area("broadcast_terrace", "Broadcast Terrace", (20.4, 18.4), 2.4, "#f5c45b"),
            area("unity_relay_yard", "Unity Relay Yard", (31.2, 11.6), 2.4, "#ff9e5e"),
        ],
        "props": [
            prop("silent_choir_spire_prop", "beacon", (25.8, 14.6), tag="silent_choir_spire", label="Silent Choir Broadcast Spire", scale=1.8, glow="#ff8f6b"),
            prop("unity_relay_wreck", "wreck", (31.2, 11.6), tag="unity_relay_wreck", label="Overchorus Unity Relay", scale=1.5, glow="#ff7043"),
            prop("first_voice_pulpit", "shrine", (20.4, 18.4), tag="first_voice_pulpit", label="First Voice Pulpit", scale=1.3, glow="#f5c45b"),
        ],
        "quietZones": [
            quiet_zone("silent_choir_field", "Silent Choir Forced-Unity Field", (26.0, 14.8), 3.0, effect="anchor_drain", severity=0.28, expand_per_tick=0.0015, max_radius=5.2, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_silent", 0, "rorgh.shepherd", (10.4, 15.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_silent", 0, "rorgh.cantor", (11.6, 14.0), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("boss_silent_herald", 1, "rorgh.herald", (25.8, 14.6), tag="boss_silent_choir", displayName="The Silent Herald", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.25, damageMultiplier=0.85, bossPhases=[{"name": "One Forced Note", "healthPercentThreshold": 0.66}, {"name": "The Spire Falls Silent", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(20.4, 18.4), (31.2, 11.6)],
        "destructibles": [(16.4, 12.4), (33.2, 18.2)],
        "objectives": [
            obj("break_silent_choir_fortress", "Break the Overchorus broadcast fortress headquarters", "destroy_enemy_headquarters", True),
            obj("defeat_silent_herald", "Defeat the Silent Herald at the broadcast spire", "boss", True, unitType="rorgh.herald", targetTag="boss_silent_choir", targetCount=1),
            obj("hold_broadcast_terrace", "Hold the Broadcast Terrace for 140 ticks", "capture", False, areaId="broadcast_terrace", targetTicks=140, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "silent_choir_hardliner_wave",
                "name": "Hardliners defend the broadcast spire",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1000},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "silent_choir_spire", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetAreaId": "unity_relay_yard", "tag": "hardliner_guard", "postSpawnOrder": "attack_move", "orderTargetAreaId": "silent_choir_spire"},
                    {"kind": "show_dialogue", "speaker": "the First Voice", "text": "These were my own hardliners. I will not unmake their names to unmake their chorus."},
                ],
            },
            {
                "id": "silent_choir_relay_wave",
                "name": "The broadcast relay raises a compulsion chord",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2050}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetAreaId": "broadcast_terrace", "tag": "relay_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.censer", "count": 1, "targetAreaId": "unity_relay_yard", "tag": "relay_censer"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "silent_choir_spire"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "The Overchorus built a spire that sings one note into every mind. I will walk in and unmake that note."),
                ("Cantor Ilun", "Your own hardliners guard it. Break the fortress, but leave them a name to come home to."),
                ("Willbearer Line", "The Silent Herald waits at the spire. Every voice in that yard is being folded into his."),
            ],
            "escalation": [
                ("Chanter Platform", "The Silent Herald is binding the spire guards into one chord! Break him before they fuse!"),
                ("the First Voice", "I could end every argument by making one chorus. That is not communion; that is a sealed room."),
                ("Cantor Ilun", "Then silence the forced note and keep a door open even for the hardliners."),
            ],
            "resolution": [
                ("the First Voice", "The Silent Choir spire is quiet. The hardliners are unmade from the forced note, not from the people."),
                ("Cantor Ilun", "Unity survives because it can still ask. Let the One Choir remember that."),
            ],
            "region": [
                ("the First Voice", "The broadcast spire is in front of us. I can hear my own old voice inside the chorus."),
            ],
            "conditional": [
                ("rorgh.overchorus_ascendant_sealed", 2, "the First Voice", "We sealed the Overchorus spire cleanly once. Now I must silence the spire it left behind."),
                ("rorgh.overchorus_ascendant_sealed", 1, "the First Voice", "We sealed the Overchorus once. Now I must silence the spire it left behind."),
                ("rorgh.first_refusal_honored", 2, "Cantor Ilun", "You honored refusal at the synod. Let even these hardliners hear a door."),
                ("rorgh.overchorus_broadcast_broken", 2, "Cantor Ilun", "The first broadcast fell clean. This is the fortress that grew from its echo."),
            ],
        },
        "barks": [
            {
                "id": "rorgh_05b2_bark_hymn",
                "eventKind": "first_unit_trained",
                "speaker": "Chanter Platform",
                "flipbook": "units_rorgh_hymn",
                "text": "Hymn platforms rolled out. Their resonance can crack the spire's forced chord.",
            },
            {
                "id": "rorgh_05b2_bark_spire",
                "eventKind": "objective_halfway",
                "speaker": "Relay Warden",
                "flipbook": "buildings_rorgh_radiance_spire",
                "text": "The broadcast terrace is half-held. Keep the hardliners from retuning the spire!",
            },
            {
                "id": "rorgh_05b2_bark_herald",
                "eventKind": "boss_spotted",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_herald",
                "text": "The Silent Herald is at the spire! Break his chorus before it becomes one voice!",
            },
        ],
        "outcomes": [
            outcome(
                "silent_choir_complete",
                "The Silent Choir",
                "The Overchorus fortress falls, the Silent Herald is defeated, and the Broadcast Terrace holds.",
                ["break_silent_choir_fortress", "defeat_silent_herald", "hold_broadcast_terrace"],
                "rorgh.06",
                {"rorgh.silent_choir_answered": 2},
            ),
            outcome(
                "silent_choir_cost",
                "The Spire Falls Quiet",
                "The forced-unity spire falls silent, though the hardliners will carry its echo.",
                [],
                "rorgh.06",
                {"rorgh.silent_choir_answered": 1},
            ),
        ],
    }
)
