# Vibecraft — Vision

## Elevator pitch

A four-race real-time strategy game in the StarCraft II tradition: asymmetric economies, readable counters, fast 1v1 matches, and a campaign where every faction is the hero of its own story. Three races are reimagined classics; the fourth — **Unwritten** — fights with possibility itself.

## The four races

| Race | Inspiration | One-line identity | Signature layer |
|---|---|---|---|
| **Earthans** (Earthans) | Terran + East Asian-inspired diaspora aesthetics | Mobile combined arms, field camps, banners and edicts | Standards/Banners, Great Edicts, Call the Banners, Decamp/Encamp |
| **Choir** (Choir) | Zerg + AI-enabled biosphere-conscious animals | A multispecies civilization that heals the world and adapts the battlefield to it | Living Canopy, Succession biomes, Biomass, Pack Tactics |
| **Rorgh** (Rorgh) | Protoss + Borg-like collective | A gentle chorus of minds that believes no one should be alone | Lattice cohesion, the Welcome/Testimony/Perspectives, Procession warp-in |
| **Unwritten** | Original | Escaped possibilities fighting so no one else is pruned | Duality (Actual + Echo), the Advance (debt), Observation/Insight/Actualize |

Full mechanics, rosters, and counterplay: [20-factions.md](20-factions.md).

## Setting

The **Hearthline**: nine terraformed worlds around a dying star, curated by the precursor **Long Garden**. Its caretaker, **the Curator**, will prune all but one civilization to survive the **Quiet** — a spreading failure of possibility. Every race has a real good to protect and a real shadow it cannot see in itself. Story and endings: [30-story.md](30-story.md).

## Design pillars

1. **Macro identity first.** Each race is defined by how it earns, builds, moves, and sees before its unit stats are written.
2. **Fair, counterable asymmetry.** No faction gets an unanswerable “villain mechanic.” Every strong tool has a tell, a counter, and a reason the faction believes it is right.
3. **Readable depth.** Mechanics are data-driven and observable; the spectator and new player can tell what happened.
4. **Movement and information matter.** Units are physical bodies with radius and mass: large units shove small ones, groups take approach-aware destination slots, waterways create fords/bridges/deep routes, and configurable input/group selectors are part of the competitive core. Vision is a real resource for the Unwritten and a real defense for everyone.
5. **Performant, portable, engine-independent.** Windows, Linux, and macOS from one codebase; a pure .NET headless simulation core that can run the client, AI, tests, and later the server. Godot is a replaceable presentation/input shell; the simulation is built so a custom engine can replace it later.

## Current scope

- **POC / vertical slice:** 1v1 vs a fair utility bot, four races with small rosters, one map, local play, headless AI-vs-AI batch runs.
- **Alpha:** full rosters, online human 1v1 on a headless authoritative server, campaign vertical slice.
- **Launch:** four short perspective campaigns plus finale, ranked 1v1, full maps and rosters.

See [80-roadmap.md](80-roadmap.md) for phases and gates.
