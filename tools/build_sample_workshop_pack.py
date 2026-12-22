#!/usr/bin/env python3
"""Deterministically build the Margin Workshop showcase `.vccamp` mini-campaign.

Creates `data/campaigns/samples/hearthline_margin_tale.vccamp` containing two
handcrafted v3 missions (spline + unitPov camera shots, flipbook barks, a
conditional Perspective Echo trigger), custom `codex/lore.json`, `strings/en.json`
plus `es`/`pt` localization overlays, and a procedurally generated 128x128
custom speaker portrait PNG.

Usage:
  python3 tools/build_sample_workshop_pack.py
"""
from __future__ import annotations

import json
import struct
import zlib
import argparse
import zipfile
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_OUT = ROOT / "data" / "campaigns" / "samples" / "hearthline_margin_tale.vccamp"

WIDTH = 24
HEIGHT = 16

SPEAKER_PORTRAIT_ID = "margin_ilse"


def _png_chunk(chunk_type: bytes, data: bytes) -> bytes:
    crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)


def make_portrait_png(width: int = 128, height: int = 128) -> bytes:
    """Deterministic 128x128 RGBA portrait with a soft hearth-glow emblem."""
    raw = bytearray()
    for y in range(height):
        raw.append(0)  # filter type 0
        for x in range(width):
            dx = (x - width * 0.5) / (width * 0.5)
            dy = (y - height * 0.46) / (height * 0.5)
            dist = (dx * dx + dy * dy) ** 0.5
            glow = max(0.0, 1.0 - dist)
            ring = max(0.0, 1.0 - abs(dist - 0.42) * 9.0)
            # Deep margin teal background, warm hearth-amber emblem.
            r = int(min(255, 14 + glow * 36 + ring * 168))
            g = int(min(255, 28 + glow * 84 + ring * 128))
            b = int(min(255, 43 + glow * 96 + ring * 70))
            a = 255
            # A subtle vertical dawn gradient.
            r = min(255, r + int((height - y) * 0.25))
            g = min(255, g + int((height - y) * 0.18))
            raw.extend((r, g, b, a))
    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return (
        b"\x89PNG\r\n\x1a\n"
        + _png_chunk(b"IHDR", ihdr)
        + _png_chunk(b"IDAT", zlib.compress(bytes(raw), 9))
        + _png_chunk(b"IEND", b"")
    )


def _terrain_rows() -> list[str]:
    return ["." * WIDTH for _ in range(HEIGHT)]


def _elevation_rows() -> list[str]:
    return ["." * WIDTH for _ in range(HEIGHT)]


def build_map(
    *,
    map_id: str,
    map_name: str,
    mission_id: str,
    act: str,
    order: int,
    title: str,
    subtitle: str,
    briefing: str,
    recap: str,
    survive_ticks: int,
    requires_missions: list[str],
    enemy_race: str,
    objective_id: str,
    bonus_objective_id: str,
    outcome_ideal_id: str,
    outcome_fallback_id: str,
    next_mission: str | None,
    echo_trigger: bool,
    seed_offset: int,
) -> dict[str, Any]:
    starts = [
        {"slot": 0, "center": [3.5, 8.5]},
        {"slot": 1, "center": [20.5, 8.5]},
    ]
    nodes = [
        {"kind": "loam", "position": [1.5, 1.5], "amount": 900},
        {"kind": "lumen", "position": [1.5, 6.5], "amount": 1200},
        {"kind": "loam", "position": [22.5, 1.5], "amount": 900},
        {"kind": "lumen", "position": [22.5, 6.5], "amount": 1200},
    ]
    players = [
        {
            "slot": 0,
            "defaultRace": "unwritten",
            "team": 0,
            "controller": "human",
            "startingLoam": 650,
            "startingLumen": 150,
            "spawnDefaultHeadquarters": True,
            "roster": {
                "units": ["unwritten.draughtsman", "unwritten.skirmisher"],
                "buildings": [
                    "unwritten.scriptorium",
                    "unwritten.drafting_hall",
                    "unwritten.folio_cache",
                    "unwritten.margin_siphon",
                ],
                "upgrades": ["unwritten.vision_1"],
                "addons": [],
            },
        },
        {
            "slot": 1,
            "defaultRace": enemy_race,
            "team": 1,
            "controller": "ai",
            "startingLoam": 0,
            "startingLumen": 0,
            "spawnDefaultHeadquarters": True,
        },
    ]
    preplaced_units = [
        {
            "id": f"margin_scout_{seed_offset}",
            "ownerSlot": 0,
            "unitType": "unwritten.skirmisher",
            "position": [6.5, 8.5],
            "initialOrder": "idle",
            "tag": "margin_scout",
            "displayName": "Mender Ilse",
            "storyRole": "hero",
            "revivePolicy": "retreat_and_recover",
            "facingDeg": 0.0,
        },
        {
            "id": f"margin_draughtsman_{seed_offset}",
            "ownerSlot": 0,
            "unitType": "unwritten.draughtsman",
            "position": [5.5, 9.5],
            "initialOrder": "idle",
            "tag": "margin_draughtsman",
            "displayName": "the Draughtsman",
            "storyRole": "guest",
            "facingDeg": 0.0,
        },
    ]
    areas = [
        {
            "id": "pinned_hearth",
            "name": "Pinned Hearth",
            "shape": "circle",
            "center": [7.5, 8.5],
            "radius": 1.8,
            "color": "#ffd166",
        },
        {
            "id": "margin_frame",
            "name": "Margin Frame",
            "shape": "circle",
            "center": [12.5, 8.5],
            "radius": 2.4,
            "color": "#55d6ff",
        },
        {
            "id": "overchorus_camp",
            "name": "Choir Scout Camp",
            "shape": "circle",
            "center": [20.5, 8.5],
            "radius": 2.2,
            "color": "#ff8d7e",
        },
    ]
    props = [
        {
            "id": "margin_frame_monolith",
            "propKind": "monolith",
            "position": [12.5, 7.5],
            "yawDeg": 0.0,
            "scale": 1.35,
            "blocking": False,
            "tag": "pinned_frame",
            "label": "Pinned Frame",
            "glowColor": "#55d6ff",
        }
    ]
    quiet_zones = [
        {
            "id": "margin_thin_place",
            "name": "Thin Margin",
            "shape": "circle",
            "center": [16.0, 10.0],
            "radius": 1.7,
            "enabledInitially": True,
            "effect": "slow_and_mute",
            "severity": 0.18,
            "expandPerTick": 0.0015,
            "maxRadius": 3.2,
            "anchorTag": "margin_scout",
        }
    ]
    objectives = [
        {
            "id": objective_id,
            "description": (
                "Hold the Pinned Hearth until the margin wakes"
                if seed_offset == 1
                else "Keep the pinned village breathing until the morning holds"
            ),
            "kind": "survive_ticks",
            "primary": True,
            "targetTicks": survive_ticks,
        },
        {
            "id": bonus_objective_id,
            "description": "Bring the scout to the Pinned Hearth",
            "kind": "reach_area",
            "primary": False,
            "areaId": "pinned_hearth",
            "targetTag": "margin_scout",
            "targetCount": 1,
        },
    ]
    outcomes = [
        {
            "id": outcome_ideal_id,
            "name": "A Morning Pinned",
            "description": "The margin held, and Mender Ilse reached the hearth before the Quiet closed.",
            "requiresObjectives": [objective_id, bonus_objective_id],
            "nextMission": next_mission,
            "grantLedgerFlags": {"margin.village_pinned": 1},
        },
        {
            "id": outcome_fallback_id,
            "name": "A Morning Held",
            "description": "The village survived the night, though the margin kept its scars.",
            "requiresObjectives": [],
            "nextMission": next_mission,
            "grantLedgerFlags": {"margin.morning_held": 1},
        },
    ]
    camera_shots = [
        {
            "id": f"margin_{seed_offset:02d}_spline",
            "name": f"{title} — establishing rail",
            "mode": "spline",
            "keyframes": [
                {
                    "t": 0.0,
                    "position": [2.0, 8.5 + seed_offset, 12.5],
                    "lookAt": [12.0, 0.5, 8.5],
                    "fov": 49.0,
                    "roll": 0.0,
                },
                {
                    "t": 0.5,
                    "position": [9.0, 6.5, 5.5],
                    "lookAt": [12.5, 0.5, 8.5],
                    "fov": 46.0,
                    "roll": 0.0,
                },
                {
                    "t": 1.0,
                    "position": [17.5, 4.5, 3.0],
                    "lookAt": [13.5, 0.5, 8.5],
                    "fov": 44.0,
                    "roll": 0.0,
                },
            ],
            "durationTicks": 110,
            "blendTicks": 14,
            "ease": "easeInOut",
            "letterbox": True,
            "suppressHud": True,
        },
        {
            "id": f"margin_{seed_offset:02d}_pov",
            "name": f"{title} — Mender Ilse point of view",
            "mode": "unitPov",
            "target": {"kind": "tag", "tag": "margin_scout"},
            "lookAt": {"kind": "area", "areaId": "pinned_hearth"},
            "eyeHeightRatio": 0.82,
            "forwardOffset": 0.32,
            "fov": 60.0,
            "durationTicks": 84,
            "blendTicks": 10,
            "ease": "easeInOut",
            "follow": True,
            "letterbox": True,
            "suppressHud": True,
        },
    ]
    story_sequences = [
        {
            "id": "intro",
            "name": f"{title} — opening watch",
            "skippable": True,
            "lockInput": False,
            "holdSimulation": False,
            "pauseAi": False,
            "steps": [
                {"atTick": 0, "kind": "cameraShot", "shotId": f"margin_{seed_offset:02d}_spline"},
                {"atTick": 0, "kind": "letterbox", "enabled": True},
                {"atTick": 6, "kind": "dialogue", "speaker": "Mender Ilse",
                 "text": "The frame is holding, but the margin remembers every draft we did not choose.",
                 "portraitOrFlipbookId": SPEAKER_PORTRAIT_ID, "durationTicks": 96},
                {"atTick": 36, "kind": "cameraShot", "shotId": f"margin_{seed_offset:02d}_pov"},
                {"atTick": 46, "kind": "dialogue", "speaker": "Quill",
                 "text": "Then choose this one. Keep the hearth lit until the morning is real.",
                 "portraitOrFlipbookId": "quill", "durationTicks": 96},
                {
                    "atTick": 64,
                    "kind": "choice",
                    "text": "How will you pin the village?",
                    "options": [
                        {"id": "tend_hearth", "label": "Tend the Hearth"},
                        {"id": "listen_margin", "label": "Listen to the Margin"},
                    ],
                },
                {"atTick": 92, "kind": "endCameraShot"},
                {"atTick": 94, "kind": "letterbox", "enabled": False},
                {"atTick": 96, "kind": "hud", "enabled": True},
            ],
        },
        {
            "id": "resolution",
            "name": f"{title} — resolution",
            "skippable": True,
            "steps": [
                {"atTick": 0, "kind": "dialogue", "speaker": "Mender Ilse",
                 "text": "Morning holds. The margin has a hearth, and the hearth has a name.",
                 "portraitOrFlipbookId": SPEAKER_PORTRAIT_ID, "durationTicks": 110},
            ],
        },
        {
            "id": "perspective_echo",
            "name": f"{title} — Perspective Echo",
            "skippable": True,
            "steps": [
                {"atTick": 0, "kind": "dialogue", "speaker": "Quill",
                 "text": "Another people already wrote this minute from their own side of the margin.",
                 "portraitOrFlipbookId": "quill", "durationTicks": 110},
            ],
        },
    ]
    triggers = [
        {
            "id": "story_intro",
            "name": "Opening watch",
            "enabled": True,
            "repeatable": False,
            "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 0}],
            "tasks": [{"kind": "play_story_sequence", "targetId": "intro"}],
        },
        {
            "id": "story_resolution",
            "name": "Resolution",
            "enabled": True,
            "repeatable": False,
            "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": max(1, survive_ticks - 8)}],
            "tasks": [{"kind": "play_story_sequence", "targetId": "resolution"}],
        },
        {
            "id": "overchorus_probe_wave",
            "name": "Choir probe answers the pinned frame",
            "enabled": True,
            "repeatable": False,
            "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": max(10, survive_ticks // 2)}],
            "tasks": [
                {
                    "kind": "spawn_units",
                    "owner": "enemy",
                    "unitTypeId": f"{enemy_race}.wolfpack" if enemy_race == "choir" else f"{enemy_race}.banner_guard",
                    "count": 1,
                    "targetPosition": [17.5, 8.5],
                    "tag": "margin_probe",
                }
            ],
        },
    ]
    if echo_trigger:
        triggers.append(
            {
                "id": "perspective_echo_trigger",
                "name": "Perspective Echo — replaying a witnessed minute",
                "enabled": True,
                "repeatable": False,
                "conditions": [
                    {
                        "kind": "campaign_flag_compare",
                        "variableName": "campaign.completed.hearthline_margin.01",
                        "operator": ">=",
                        "value": 1,
                    }
                ],
                "tasks": [{"kind": "play_story_sequence", "targetId": "perspective_echo"}],
            }
        )
    story_barks = [
        {
            "id": f"margin_{seed_offset:02d}_bark_scout",
            "eventKind": "hero_low_hp",
            "speaker": "Mender Ilse",
            "text": "The margin is thinning! Keep the hearth between us and the Quiet.",
            "portraitOrFlipbookId": "units_unwritten_skirmisher",
            "targetFilter": "margin_scout",
            "durationTicks": 120,
            "cooldownTicks": 300,
            "maxPlays": 1,
        },
        {
            "id": f"margin_{seed_offset:02d}_bark_idle",
            "eventKind": "idle_nudge",
            "speaker": "Quill",
            "text": "The morning is waiting to be chosen. Hold the line a little longer.",
            "portraitOrFlipbookId": "quill",
            "durationTicks": 120,
            "cooldownTicks": 400,
            "maxPlays": 1,
        },
    ]
    story = {
        "missionId": mission_id,
        "campaignGroup": "margin",
        "act": act,
        "order": order,
        "title": title,
        "subtitle": subtitle,
        "briefing": briefing,
        "storyRecap": recap,
        "levelKind": "holdout",
        "race": "unwritten",
        "enemyRace": enemy_race,
        "aiDifficulty": "easy",
        "enemyAiCount": 1,
        "parTicks": 1200,
        "startingResources": {"loam": 650, "lumen": 150},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.skirmisher"],
            "enemy": [f"{enemy_race}.wolfpack" if enemy_race == "choir" else f"{enemy_race}.banner_guard"],
        },
        "failOnHeadquartersLoss": False,
        "outcomes": outcomes,
        "cast": [
            {
                "id": "mender_ilse",
                "displayName": "Mender Ilse",
                "role": "character",
                "factionAccent": "unwritten",
                "portraitId": SPEAKER_PORTRAIT_ID,
            },
            {
                "id": "quill",
                "displayName": "Quill",
                "role": "character",
                "factionAccent": "unwritten",
                "portraitId": "quill",
            },
            {
                "id": "draughtsman",
                "displayName": "the Draughtsman",
                "role": "character",
                "factionAccent": "unwritten",
                "portraitId": "the_draughtsman",
            },
        ],
        "mastery": {"parTicks": 1200, "idealRequiresAllBonus": True},
    }
    if requires_missions:
        story["requiresMissions"] = requires_missions

    return {
        "formatVersion": 3,
        "id": map_id,
        "name": map_name,
        "biome": "thin_margin",
        "width": WIDTH,
        "height": HEIGHT,
        "terrain": _terrain_rows(),
        "elevation": _elevation_rows(),
        "metadata": {
            "layout": "campaign",
            "symmetry": "none",
            "author": "Margin Workshop Showcase",
            "description": "Showcase community campaign mission — A Hearthline Margin Tale.",
        },
        "starts": starts,
        "nodes": nodes,
        "players": players,
        "preplacedUnits": preplaced_units,
        "areas": areas,
        "props": props,
        "quietZones": quiet_zones,
        "objectives": objectives,
        "cameraShots": camera_shots,
        "storySequences": story_sequences,
        "storyBarks": story_barks,
        "triggers": triggers,
        "story": story,
    }


def build_manifest() -> dict[str, Any]:
    return {
        "schemaVersion": 2,
        "id": "hearthline_margin_tale",
        "title": "A Hearthline Margin Tale",
        "author": "Margin Workshop Showcase",
        "version": "1.0.0",
        "description": (
            "A two-mission community showcase campaign proving the Margin Workshop workflow: "
            "handcrafted v3 story maps, spline and unitPov shots, flipbook barks, custom codex lore, "
            "localization overlays and a custom speaker portrait."
        ),
        "coverArtId": "keyart_bg_unwritten",
        "missions": [
            {
                "id": "hearthline_margin.01",
                "mapId": "hearthline_margin_01",
                "group": "margin",
                "act": "ACT I — A DRAFT OF MORNING",
                "order": 1,
                "race": "unwritten",
                "unlockedByDefault": True,
            },
            {
                "id": "hearthline_margin.02",
                "mapId": "hearthline_margin_02",
                "group": "margin",
                "act": "ACT II — THE PINNED VILLAGE",
                "order": 2,
                "race": "unwritten",
                "requiresMissions": ["hearthline_margin.01"],
            },
        ],
        "hingeEvents": [],
        "difficulties": [
            {
                "id": "story",
                "name": "Story",
                "waveIntervalMultiplier": 1.25,
                "enemyHpMultiplier": 0.85,
                "enemyDamageMultiplier": 0.8,
                "bonusTimerMultiplier": 1.2,
                "heroDurabilityMultiplier": 1.2,
            },
            {
                "id": "standard",
                "name": "Standard",
                "waveIntervalMultiplier": 1.0,
                "enemyHpMultiplier": 1.0,
                "enemyDamageMultiplier": 1.0,
                "bonusTimerMultiplier": 1.0,
                "heroDurabilityMultiplier": 1.0,
            },
        ],
        "doctrines": [],
        "intermissions": [
            {
                "id": "intermission.margin.after_01",
                "raceId": "unwritten",
                "title": "The Drafting Margin — A Morning Held",
                "condition": {
                    "kind": "ifVariable",
                    "variableName": "campaign.completed.hearthline_margin.01",
                    "value": 1,
                },
                "conversationIds": ["margin.deck.after_01"],
            }
        ],
        "intermissionConversations": {
            "margin.deck.after_01": {
                "title": "The Drafting Margin — A Morning Held",
                "lines": [
                    ["Mender Ilse", "The village woke. I did not know a draft could hold warmth."],
                    ["Quill", "It only held because someone chose it. Now we choose the next morning too."],
                ],
            }
        },
        "trials": [],
    }


def build_codex() -> dict[str, Any]:
    return {
        "entries": [
            {
                "id": "margin.menders",
                "title": "The Menders of the Margin",
                "kind": "people",
                "raceId": "unwritten",
                "portraitId": SPEAKER_PORTRAIT_ID,
                "body": (
                    "Menders live in half-sketched villages where the Quiet has not yet decided "
                    "whether a street exists. They keep a hearth lit and a frame true so that "
                    "ordinary mornings can happen."
                ),
            },
            {
                "id": "margin.pinned_frame",
                "title": "The Pinned Frame",
                "kind": "place",
                "raceId": "unwritten",
                "body": (
                    "A Palimpsest frame pinned by the Draughtsman at the edge of the Margin. "
                    "Inside it, weather has a direction and neighbors have names."
                ),
            },
        ]
    }


def build_strings_en() -> dict[str, Any]:
    return {
        "locale": "en",
        "strings": {
            "mission.hearthline_margin.01.title": "A Draft of Morning",
            "mission.hearthline_margin.01.briefing": (
                "Mender Ilse holds a half-sketched village against the Quiet. Keep the hearth lit "
                "until the margin wakes into a real morning."
            ),
            "mission.hearthline_margin.01.objective.hold_the_margin": "Hold the Pinned Hearth until the margin wakes",
            "mission.hearthline_margin.01.objective.reach_pinned_frame": "Bring the scout to the Pinned Hearth",
            "mission.hearthline_margin.01.dialogue.00": (
                "The frame is holding, but the margin remembers every draft we did not choose."
            ),
            "mission.hearthline_margin.01.dialogue.01": (
                "Then choose this one. Keep the hearth lit until the morning is real."
            ),
            "mission.hearthline_margin.01.choice.intro_choice.tend_hearth": "Tend the Hearth",
            "mission.hearthline_margin.01.choice.intro_choice.listen_margin": "Listen to the Margin",
            "mission.hearthline_margin.01.outcome.margin_pinned.name": "A Morning Pinned",
            "mission.hearthline_margin.01.outcome.margin_held.name": "A Morning Held",
            "mission.hearthline_margin.02.title": "The Pinned Village",
            "mission.hearthline_margin.02.briefing": (
                "The village has a name now, and the Choir scouts have noticed. Keep the pinned village "
                "breathing until the morning holds on its own."
            ),
            "mission.hearthline_margin.02.objective.keep_the_pinned_hearth": "Keep the pinned village breathing until the morning holds",
            "mission.hearthline_margin.02.objective.defend_menders": "Bring the scout to the Pinned Hearth",
            "mission.hearthline_margin.02.dialogue.00": (
                "The frame is holding, but the margin remembers every draft we did not choose."
            ),
            "mission.hearthline_margin.02.dialogue.01": (
                "Then choose this one. Keep the hearth lit until the morning is real."
            ),
            "mission.hearthline_margin.02.outcome.morning_pinned.name": "A Morning Pinned",
            "mission.hearthline_margin.02.outcome.morning_held.name": "A Morning Held",
            "intermission.intermission.margin.after_01.title": "The Drafting Margin — A Morning Held",
            "conversation.margin.deck.after_01.title": "The Drafting Margin — A Morning Held",
            "conversation.margin.deck.after_01.line.00": (
                "The village woke. I did not know a draft could hold warmth."
            ),
            "conversation.margin.deck.after_01.line.01": (
                "It only held because someone chose it. Now we choose the next morning too."
            ),
            "codex.margin.menders.title": "The Menders of the Margin",
            "codex.margin.menders.body": (
                "Menders live in half-sketched villages where the Quiet has not yet decided "
                "whether a street exists. They keep a hearth lit and a frame true so that "
                "ordinary mornings can happen."
            ),
            "codex.margin.pinned_frame.title": "The Pinned Frame",
            "codex.margin.pinned_frame.body": (
                "A Palimpsest frame pinned by the Draughtsman at the edge of the Margin. "
                "Inside it, weather has a direction and neighbors have names."
            ),
        },
    }


def build_strings_es() -> dict[str, Any]:
    return {
        "locale": "es",
        "strings": {
            "mission.hearthline_margin.01.title": "Un Borrador de Amanecer",
            "mission.hearthline_margin.01.briefing": (
                "Mender Ilse sostiene una aldea a medio esbozar frente al Silencio. Mantén el hogar "
                "encendido hasta que el margen despierte en una mañana real."
            ),
            "mission.hearthline_margin.01.objective.hold_the_margin": "Mantén el Hogar Fijado hasta que despierte el margen",
            "mission.hearthline_margin.01.dialogue.00": (
                "El marco resiste, pero el margen recuerda cada borrador que no elegimos."
            ),
            "mission.hearthline_margin.01.choice.intro_choice.tend_hearth": "Cuidar el Hogar",
            "mission.hearthline_margin.01.choice.intro_choice.listen_margin": "Escuchar al Margen",
            "mission.hearthline_margin.02.title": "La Aldea Fijada",
            "intermission.intermission.margin.after_01.title": "El Margen de Redacción — Una Mañana Sostenida",
            "conversation.margin.deck.after_01.title": "El Margen de Redacción — Una Mañana Sostenida",
            "conversation.margin.deck.after_01.line.00": (
                "La aldea despertó. No sabía que un borrador pudiera guardar calor."
            ),
            "codex.margin.menders.title": "Los Curadores del Margen",
        },
    }


def build_strings_pt() -> dict[str, Any]:
    return {
        "locale": "pt",
        "strings": {
            "mission.hearthline_margin.01.title": "Um Rascunho de Manhã",
            "mission.hearthline_margin.01.briefing": (
                "Mender Ilse segura uma aldeia meio esboçada contra o Silêncio. Mantenha a lareira "
                "acesa até a margem despertar numa manhã real."
            ),
            "mission.hearthline_margin.01.objective.hold_the_margin": "Mantenha o Lar Fixado até a margem despertar",
            "mission.hearthline_margin.01.dialogue.00": (
                "A moldura está firme, mas a margem lembra cada rascunho que não escolhemos."
            ),
            "mission.hearthline_margin.01.choice.intro_choice.tend_hearth": "Cuidar da Lareira",
            "mission.hearthline_margin.01.choice.intro_choice.listen_margin": "Ouvir a Margem",
            "mission.hearthline_margin.02.title": "A Aldeia Fixada",
            "intermission.intermission.margin.after_01.title": "A Margem da Redação — Uma Manhã Mantida",
            "conversation.margin.deck.after_01.title": "A Margem da Redação — Uma Manhã Mantida",
            "conversation.margin.deck.after_01.line.00": (
                "A aldeia acordou. Não sabia que um rascunho podia guardar calor."
            ),
            "codex.margin.menders.title": "Os Mantenedores da Margem",
        },
    }


def _json_bytes(payload: Any) -> bytes:
    return (json.dumps(payload, ensure_ascii=False, indent=2, sort_keys=True) + "\n").encode("utf-8")


def build_pack_entries() -> list[tuple[str, bytes]]:
    map1 = build_map(
        map_id="hearthline_margin_01",
        map_name="A Draft of Morning",
        mission_id="hearthline_margin.01",
        act="ACT I — A DRAFT OF MORNING",
        order=1,
        title="A Draft of Morning",
        subtitle="A half-sketched village chooses one real morning",
        briefing=(
            "Mender Ilse holds a half-sketched village against the Quiet. Keep the hearth lit "
            "until the margin wakes into a real morning."
        ),
        recap="Possibility needs someone to choose it before the Quiet can erase it.",
        survive_ticks=80,
        requires_missions=[],
        enemy_race="choir",
        objective_id="hold_the_margin",
        bonus_objective_id="reach_pinned_frame",
        outcome_ideal_id="margin_pinned",
        outcome_fallback_id="margin_held",
        next_mission="hearthline_margin.02",
        echo_trigger=False,
        seed_offset=1,
    )
    map2 = build_map(
        map_id="hearthline_margin_02",
        map_name="The Pinned Village",
        mission_id="hearthline_margin.02",
        act="ACT II — THE PINNED VILLAGE",
        order=2,
        title="The Pinned Village",
        subtitle="What the margin chose must now survive the morning",
        briefing=(
            "The village has a name now, and the Choir scouts have noticed. Keep the pinned village "
            "breathing until the morning holds on its own."
        ),
        recap="A chosen possibility must be defended without becoming a wall.",
        survive_ticks=70,
        requires_missions=["hearthline_margin.01"],
        enemy_race="choir",
        objective_id="keep_the_pinned_hearth",
        bonus_objective_id="defend_menders",
        outcome_ideal_id="morning_pinned",
        outcome_fallback_id="morning_held",
        next_mission=None,
        echo_trigger=True,
        seed_offset=2,
    )
    return [
        ("campaign.json", _json_bytes(build_manifest())),
        ("maps/hearthline_margin_01.vcmap.json", _json_bytes(map1)),
        ("maps/hearthline_margin_02.vcmap.json", _json_bytes(map2)),
        ("codex/lore.json", _json_bytes(build_codex())),
        ("strings/en.json", _json_bytes(build_strings_en())),
        ("strings/es.json", _json_bytes(build_strings_es())),
        ("strings/pt.json", _json_bytes(build_strings_pt())),
        ("portraits/margin_ilse.png", make_portrait_png()),
    ]


def build_pack_bytes() -> bytes:
    entries = build_pack_entries()
    import io

    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for path, data in sorted(entries, key=lambda pair: pair[0]):
            info = zipfile.ZipInfo(path, date_time=(2000, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o100644 << 16
            info.create_system = 3
            archive.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    return buffer.getvalue()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", default=str(DEFAULT_OUT), help="Output .vccamp path")
    args = parser.parse_args()
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    data = build_pack_bytes()
    output.write_bytes(data)
    print(
        f"sample workshop pack: {output.relative_to(ROOT) if output.is_relative_to(ROOT) else output} "
        f"bytes={len(data)}"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
