# Movement, Crowds, and Pushing

Movement is a simulation system, not an animation detail. A unit is a physical body on the map with a radius, mass, movement class, and collision channel; animation and rendering follow the simulated result.

## Body model

Every movable unit in `/sim/Vibecraft.Sim/Movement` is a `UnitBody`:

| Field | Meaning |
|---|---|
| `Id` | Stable simulation id; also used for deterministic ordering |
| `Position` | Continuous world position in tile units (cell `(0,0)` spans `[0,1) × [0,1)`) |
| `Radius` | Body radius in tiles; drives collision spacing and group slots |
| `Mass` | Resistance to being pushed; heavier bodies move less in an overlap |
| `MaxSpeed` | Base speed in tiles per second before terrain multipliers |
| `MovementClass` | Terrestrial / Wading / Aquatic / Hover / Air (see [maps and water](50-maps-and-water.md)) |
| `CollisionLayer` | `Ground` (all non-air classes) or `Air`; layers do not body-block each other |
| `Immovable` | Rooted units/structures that never move from pushes |

POC example values (authoritative in `/data/races/poc_rosters.json`):

- Workers and light infantry: radius `0.20–0.24`, mass `0.8–1.5`
- Medium units: radius `0.30–0.38`, mass `1.8–4.0`
- Heavy units: radius `0.42–0.50`, mass `6.0–7.0`

A Dragon Cannon (radius `0.45`, mass `6.0`) can shove a Repeater Crossbow (radius `0.20`, mass `0.9`) out of the way. Two light units meet as peers. A Weaver (radius `0.48`, mass `7.0`) barely notices a Wolfpack.

## One simulation tick

`CrowdMover.Step(bodies, grid, table, dt)` runs three phases:

1. **Steer and integrate.**
   - Walk the unit's waypoint queue; advance past intermediate waypoints within `waypointArrivalRadius`. This radius is larger than the body itself so a group sharing a cell-centre waypoint does not form a ring around it and deadlock; the final slot still uses the tighter `holdArrivalRadius`.
   - Move toward the current waypoint at `maxSpeed × terrain speed multiplier`.
   - **Local avoidance:** when enabled (`localAvoidance`), a spatial query finds nearby *moving* bodies on the same collision channel that are ahead and within collision distance + `avoidanceLookahead`. Each contributes a lateral (right-hand) sidestep weight proportional to proximity; the direct direction is blended with the avoidance vector by `avoidanceStrength`. For head-on groups, both sides take their own right-hand lateral, so they pass instead of pushing symmetrically into a deadlock. Parked bodies still rely on mass-weighted pushing (heavy units continue to shove light ones ahead).
   - Movement is capped so a unit cannot overshoot its waypoint in one tick.
   - The displacement is applied through `MoveWithTerrain`: the full move must pass `CanOccupy` with the body's radius as **clearance** (centre cell plus 8 circumference samples), otherwise try axis-only sliding (X or Y), otherwise stay put. Large bodies can therefore no longer overhang shorelines or squeeze through one-tile gaps.
   - Wading units move at `0.85×` in shallow water; all other class/terrain pairs are `1.0×` where passable.
2. **Resolve overlaps.**
   - Run `collisionIterations` passes. Each pass rebuilds a uniform spatial hash and resolves every colliding pair once, in stable body order.
   - Only bodies sharing a collision channel interact (`Ground` with `Ground`, `Air` with `Air`).
   - Overlap resolution is mass-weighted: see below. Building bodies are part of the crowd solver as immovable `Ground` bodies, so moving units collide with and steer/path around structures.
3. **Write velocities.**
   - `Velocity = (finalPosition − startPosition) / dt`. This includes self-movement and pushes, so rendering/AI can use it for lean, trails, wakes, dust, and “being shoved” animation.

Units that reach their final waypoint get a **hold position**. If another body later displaces them by more than `holdArrivalRadius`, they steer back toward that hold point. `Stop()` clears both waypoints and the hold point. This is what lets a front rank settle without being permanently bulldozed by units arriving behind it.

## Pushing math

For overlapping bodies A and B with radii `rA`, `rB`, distance `d`, and penetration `rA + rB − d`:

- Normal `n = normalize(posB − posA)`.
- If both are movable, inverse masses are `invA = 1/massA`, `invB = 1/massB`.
- Each body moves by the penetration correction weighted by its share of total inverse mass:
  - A moves `−n × correction × invA / (invA + invB)`
  - B moves `+n × correction × invB / (invA + invB)`
- `correction = (penetration − collisionSlop) × pushStiffness`.
- An `Immovable` body has inverse mass 0: it never moves and the other body takes the correction.
- **Terrain-aware residual transfer:** every correction is applied through that body's own terrain rules and body-radius clearance. If A cannot move (blocked by water/cliff, clearance boundary, or immovable), B is asked to take the missing separation; if B then cannot move, the remainder is offered back to A. A Terrestrial unit can therefore be pinned against a shoreline instead of being pushed into water, while a Wading unit in the same spot can be shoved into shallow water.

This is a positional overlap solver, not a momentum engine; it is stable, cheap, deterministic for a fixed body order, and maps directly to a future custom engine. Velocity is recorded for animation and AI rather than carrying inertia between ticks.

## Collision layers

- `Ground`: Terrestrial, Wading, Aquatic, Hover.
- `Air`: Air movement class.

Ground and Air do not body-block each other. Within `Ground`, units collide only where their terrain allows them to coexist: for example, Wading and Aquatic units can crowd each other in shallow water, Hover and Aquatic units in deep water, while Terrestrial bodies never meet Aquatic ones.

Buildings/structures are included in the crowd solver as immovable `Ground` bodies; the `Immovable` flag also covers rooted/stationary bodies.

## Group movement

All units receiving the same raw destination would fight for one point and form a jostling pile. Real group movement uses **destination slots**:

1. **`DestinationPlanner.PlanSlots`**
   - Filters out immovable bodies.
   - Computes the approach direction from the group centroid to the clicked target.
   - When the group is approaching from one side, units closest to the target pick first, and each takes the available slot **farthest along the approach direction**. This fills the far side of the formation first, so front units settle without rear units having to bulldoze through them. Ties go to larger radii, then lower ids.
   - Slot candidates are generated on a golden-angle spiral in a compact cluster whose radius grows with group size and average unit radius. Each candidate must be traversable for that unit's movement class and keep `rA + rB + slotGap` spacing from every already-placed slot.
   - If the group centroid equals the target (no clear approach), largest units pick nearest-target slots first.
2. **`GroupMoveIssuer.IssueMove`**
   - Calls the planner (slot candidates must pass body-radius clearance), then for each unit runs `GridPathfinder` for that unit's own movement class from its current cell to its slot cell with that unit's radius as clearance on intermediate cells.
   - Converts the cell path into cell-centre waypoints and appends the exact slot as the final point.
   - Units with no route stop; the returned slot map lets the client/AI give feedback.
   - A mixed Terrestrial/Wading/Hover group therefore uses different routes — bridges for Terrestrial, shallow water for Wading, open water for Hover — and still assembles into one formation.

**Emergent clumping is still real.** If a group is given a single shared goal without the planner (or units are pushed together in a choke), the mass-weighted solver packs them into a cluster without stacking. The hold/return behavior and the slot planner reduce jitter at the destination but do not remove the organic shove-and-clump feel.

## Tuning data

`/data/movement/crowd_settings.json`:

| Setting | Default | Purpose |
|---|---|---|
| `hashCellSize` | `2.0` | Spatial hash cell size in tiles |
| `collisionIterations` | `4` | Solver passes per tick |
| `pushStiffness` | `0.9` | Fraction of overlap corrected per pass |
| `collisionSlop` | `0.001` | Allowed residual overlap to avoid jitter |
| `waypointArrivalRadius` | `0.4` | Intermediate waypoint advance radius; prevents shared-waypoint rings |
| `holdArrivalRadius` | `0.08` | Final hold-point return radius |
| `slotGap` | `0.05` | Extra spacing between destination slots |
| `slotSearchStep` | `0.25` | Golden-spiral candidate spacing |
| `slotSearchMaxRadius` | `12.0` | Safety cap on slot search radius |
| `localAvoidance` | `true` | Enable local avoidance steering for mutually moving bodies |
| `avoidanceStrength` | `0.85` | Lateral avoidance blend weight (0–2) |
| `avoidanceLookahead` | `0.6` | Extra look-ahead distance beyond collision radii |

## Tests

`/tests/Vibecraft.Sim.Tests/Movement/` covers:

- heavy body moves far less than light body under the same overlap; exact mass-weighted positions
- immovable bodies do not move and absorb no push
- a moving heavy body shoves a light body ahead of it
- a Terrestrial body is blocked by the shoreline while a Wading body can be pushed into shallow water
- Air and Ground bodies overlap in projection without interacting
- Wading units use the shallow-water speed penalty
- units sharing one goal form a clump without stacking
- destination planner slots are passable, separated, deterministic, excluded for immovable bodies, and ordered front-to-back for an approaching group
- an open-map group arrives at its slots without overlap
- a mixed Terrestrial + Wading group crosses the test water map on class-specific routes (bridge vs shallow) and reaches its slots
- head-on moving groups pass each other via local avoidance without deadlock and reach their opposite slots
- clearance-aware pathing lets small bodies use a one-tile land corridor while rejecting a 0.55-radius large body

## Performance baseline

The headless AI runner includes a 400-unit crowd benchmark:

```bash
dotnet run --project ai/Vibecraft.Ai.Runner -c Release -- --units 400 --ticks 1200 --warmup 60 --verify
```

Measured in this workspace (Release, single-thread, 30 Hz, four parallel lanes crossing a 64×64 open map, 400 Terrestrial units in four 100-unit groups):

| Metric | Result |
|---|---|
| Group setup: slot planning + 400 A* paths | ~224 ms once |
| Tick mean | 0.67 ms |
| Tick p50 / p95 / p99 | 0.48 ms / 1.98 ms / 2.86 ms |
| Tick max | 6.54 ms |
| Units within 0.16 tiles of their slot | 390 / 400 |
| Allocations after warmup | ~131 KB over 1,200 ticks (~109 B/tick) |
| Determinism | Position hash matches on repeat; `--verify` passes |

Timing varies by machine and run; observed p99 was 2.9–3.7 ms in this workspace.

This is a crowd-only baseline: no combat, projectiles, economy, vision, or replays. It meets the Phase 0 4 ms p99 crowd-movement gate on this machine, but not yet the zero-allocation target. After the local-avoidance/clearance pass the refreshed run showed 392/400 arrived, mean ≈0.67 ms, p99 ≈3.26 ms, and ~41 KB steady-state allocations; the head-on group stress case is now covered by `LocalAvoidance_HeadOnGroupsPassWithoutDeadlock`.

## Known limitations and next steps

- **Local avoidance** covers mutually moving bodies on the same channel; parked bodies still use pushing rather than side-stepping, and very dense 100+-unit head-on clumps rely on combined avoidance + overlap projection.
- **Clearance** is checked per moving body against terrain and path cells; shared flow-field pathing and destructible obstacles/watchtowers remain future map-layer work.
- **No inertia, acceleration, or turning.** Units change desired velocity instantly; the smooth turn/lean is animation work over `Velocity`.
- **Some hot-path allocations remain.** Start positions are pooled, but spatial-hash bucket growth and planner/path setup still allocate. Pooling and a zero-allocation hot path are the next performance step.
- **Not fixed-point deterministic yet.** Deterministic for a fixed body order/map/settings on one build; cross-platform lockstep is not promised.

## Built for a future custom engine

The movement system deliberately contains no Godot, rendering, input, or platform types:

- Pure functions/tables in `/sim`; data in `/data/movement` and `/data/terrain`.
- Algorithms are small and portable: golden-angle slot planning, weighted A*, uniform-grid spatial hash, inverse-mass overlap projection, fixed-tick loop.
- The Godot client should only read snapshots and draw bodies, radii, paths, collision layers, and hold points; it must never run its own physics for gameplay units.
- When the custom engine arrives, either port these algorithms to its native language or host the .NET simulation as a native library; the data files, tests, and behavioural contracts remain the reference.
- Add a render-side debug overlay early: body circles, velocity vectors, waypoint queues, hold points, collision layers, and slot plans make crowd bugs obvious without reading code.
