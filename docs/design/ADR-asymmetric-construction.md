# ADR — Asymmetric Four-Race Construction (Phase 0 Design Evaluation & Decision Record)

- **Status:** Accepted (Phase 0 design lock)
- **Date:** 2026-12-22
- **Scope:** §4.7 of `docs/CAMPAIGN_STORY_AND_EDITOR_PLAN.md`; gated by §12 balance protocol.
- **Consulted:** DeepSeek architectural/balance evaluation (this document) + maintainer review.
- **Deliverable contract:** This ADR records the *decision* only. No code or data file is modified in Phase 0. Phase 1 implements per §4.7.D and this ADR.

---

## 1. Context & Problem

All four races currently share one identical SCV-style build loop:

- `MatchSimulation.Commands.cs::ApplyBuild` validates worker(s), deducts Loam/Lumen, spawns an incomplete `MatchBuilding` at 10% HP (`BuildProgressTicks = 0`, `IsComplete = false`), and assigns `UnitOrderKind.Build`.
- `MatchSimulation.Orders.cs::UpdateBuild` increments `BuildProgressTicks` **+1 per worker per tick** while a worker stands in build range; progress pauses when all workers leave/die; `ResumeBuildCommand` (`ApplyResumeBuild`) reassigns workers.
- `MatchSimulation.Orders.cs::UpdateBuildings` only advances add-ons, training, and research queues — not construction.
- `MatchSimulation.Commands.cs::ApplyAdvance` (Unwritten) snaps an in-progress building/unit/research to 100% for 25% Debt; `ApplyWarpIn` (Rorgh) warps **units** inside `processionRadius`.

`BuildingDefinition` (`MatchDefinitions.cs`) and `MatchBuilding` (`MatchEntities.cs`) already carry racial hooks — `canDecamp`/add-ons (Earthans), `canopyRadius`/`HatchBrood`/Succession (Choir), `processionRadius`/`WarpInCommand` (Rorgh), `frameRadius`/`AdvanceCommand` (Unwritten) — but construction itself is uniform, contradicting Vision Pillar 1 ("Macro identity first") and flattening each race's Mission `01`.

This ADR selects the final `ConstructionMode` per race, the exact data/runtime schema, the `CancelBuildCommand` contract, the AI placement/replenishment strategy, the client VFX/overlay spec, and the Mission `01` teaching beats.

---

## 2. Decision Summary (TL;DR)

| Race | Mode | One-line signature |
|---|---|---|
| **Earthans** | **E1 — `WorkerChannel`** | Worker(s) stay on-site; diminishing cooperative assist (`1.0 / 1.5 / 1.85 / 2.0`); Artisan Repair. |
| **Choir** | **C1 — `WorkerMutate`** | Forager is consumed on arrival; structure grows autonomously; non-HQ/non-tap require Living Canopy; Bloom Canopy +15%. |
| **Rorgh** | **R1 — `AutonomousWarp`** | Pilgrim initiates (~15 ticks) then returns; structure warps in autonomously inside `processionRadius`; power loss **stalls** (progress preserved); unpowered production/tech pause queues. |
| **Unwritten** | **U1 — `EchoDraft`** | Draughtsman sketches (~20 ticks), leaves a targetable **Drafting Echo (25 HP)** that finishes the draft autonomously; kill the Echo to stall; `ResumeBuildCommand` re-anchors; `AdvanceCommand` snaps to 100%. |
| **All races** | **`CancelBuildCommand`** | 75% Loam/Lumen refund (floor); restores a Choir Forager on `WorkerMutate`; frees a bound Hearthwell; replay-coded `"cancel_build"`. |

Fallbacks retained in the enum but not shipped: `CanopySeed` (C2) and `FrameRemote` (U2) — see §9.

---

## 3. Scoring Rubric & Full Option Evaluation

Rubric (100 pts) from §4.7.C: **Macro Identity & Fantasy (25)**, **Counterplay & Readability (20)**, **Synergy with Existing Racial Mechanics (15)**, **Balance & 16-Pairing Stability (15)**, **Sim/AI/Net Implementation Cleanliness (15)**, **Campaign Mission `01` Teaching Clarity (10)**.

Scores are the consultant's engineering-grounded judgment against the verified codebase (each option is scored independently, then a winner per race).

### 3.1 Earthans — Memory (Craft, Endurance & Field Engineering)

| Option | Identity 25 | Counterplay 20 | Synergy 15 | Balance 15 | Clean 15 | M01 10 | **Total** |
|---|---|---|---|---|---|---|---|
| **E1** Cooperative on-site craft + diminishing assist | 22 | 16 | 14 | 13 | 14 | 9 | **88** |
| E2 Strict 1-worker SCV | 17 | 17 | 10 | 14 | 13 | 7 | 78 |
| E3 Frame-then-auto-finish | 12 | 13 | 9 | 12 | 13 | 6 | 65 |

**Winner: E1.** E1 preserves the familiar Terran anchor and the existing multi-worker `UpdateBuild` path, formalizes cooperative diaspora craft, and keeps `ResumeBuildCommand` + `canDecamp`/`Call the Banners` meaningful. E2 regresses the already-shipping multi-worker behavior for a marginal simplicity win. E3 blurs identity with Rorgh/Unwritten and is hard to communicate in the HUD.

### 3.2 Choir — Succession (Living Growth, Sacrifice & Canopy)

| Option | Identity 25 | Counterplay 20 | Synergy 15 | Balance 15 | Clean 15 | M01 10 | **Total** |
|---|---|---|---|---|---|---|---|
| **C1** Forager root-mutation on Canopy | 24 | 17 | 14 | 10 | 11 | 9 | **85** |
| C2 Canopy seed planting (non-consuming) | 17 | 16 | 13 | 14 | 13 | 8 | 81 |
| C3 Hybrid (seed T1 / mutate T2-T3) | 16 | 13 | 11 | 11 | 11 | 6 | 68 |

**Winner: C1.** C1 is the only Choir option that is *structurally* distinct from Rorgh's warp-in: the worker is **consumed**, which is both the Zerg-lineage fantasy and the Succession theme ("the grove is made of us"). C2's "short channel → autonomous growth" is mechanically nearly identical to R1, differentiated only by the Canopy placement rule; its only advantages are onboarding softness and zero worker-cost shock, both of which are addressable with a bounded Loam rebate (§5.2) rather than a weaker identity. C3 splits the mental model and doubles the tuning surface.

### 3.3 Rorgh — Communion (Procession Lattice & Shared Power)

| Option | Identity 25 | Counterplay 20 | Synergy 15 | Balance 15 | Clean 15 | M01 10 | **Total** |
|---|---|---|---|---|---|---|---|
| **R1** Procession warp-in inside Relay lattice | 24 | 18 | 14 | 13 | 11 | 9 | **89** |
| R2 Fire-and-forget warp, no power | 16 | 11 | 9 | 13 | 14 | 7 | 70 |
| R3 Pilgrim conduit (stay 30%) | 15 | 13 | 10 | 12 | 12 | 6 | 68 |

**Winner: R1.** R1 is the cleanest 4-way winner. It unifies the already-shipping `processionRadius`, `WarpInCommand`, and Shepherd `DeployProcessionField`; the power requirement creates crisp counterplay (snipe Relays to stall warp-ins) that R2 discards outright; and R3's partial-conduit is forgettable micro. The only cost is the `IsPowered` check + power-grid overlay (§5.5/§5.6).

### 3.4 Unwritten — Possibility (Duality, Frames & The Advance)

| Option | Identity 25 | Counterplay 20 | Synergy 15 | Balance 15 | Clean 15 | M01 10 | **Total** |
|---|---|---|---|---|---|---|---|
| **U1** Echo-Drafting | 25 | 18 | 14 | 11 | 9 | 9 | **86** |
| U2 Frame-anchored remote drafting | 19 | 15 | 12 | 13 | 14 | 8 | 81 |
| U3 Zero-upfront blueprint | 18 | 10 | 9 | 8 | 9 | 7 | 61 |

**Winner: U1.** U1 is the *only* option that makes Unwritten's construction counterplay genuinely distinct from Rorgh's. R1's counterplay is "snipe the power source (Relay)"; U2's counterplay is "snipe the frame source (Scriptorium/Folio Cache)" — the **same** structure with a different radius shape. U1's counterplay is "kill the *per-building* Drafting Echo", which is unique, deeply thematic (Observation/Duality), and reuses the existing Echo identity. U1's extra sim/AI cost (a targetable echo sub-entity + re-anchor logic) is real but bounded (§5.4), and is the price of a genuine 4th paradigm. U3 is rejected for griefing/refund complexity.

### 3.5 Selection summary

| Race | Selected | Score | Runner-up | Δ |
|---|---|---|---|---|
| Earthans | E1 | 88 | E2 78 | +10 |
| Choir | C1 | 85 | C2 81 | +4 |
| Rorgh | R1 | 89 | R2 70 | +19 |
| Unwritten | U1 | 86 | U2 81 | +5 |

This confirms the provisional default **E1 + C1 + R1 + U1**. The C1/C2 and U1/U2 margins are narrow by design (both runner-ups are viable); the tie-breaks are identity/counterplay differentiation, resolved in §4 below.

---

## 4. Targeted Decision Questions — Engineering-Grounded Answers

### 4.1 Choir `C1` (Forager Mutation) vs `C2` (Canopy Seed Planting)

**Decision: C1.** Rationale, grounded in the verified code:

1. **Differentiation is the deciding criterion.** `MatchSimulation.Commands.cs::ApplyWarpIn` and `IsInProcessionField` already give Rorgh a "short channel → autonomous arrival" loop. C2 would give Choir a near-identical loop (Forager channels ~45 ticks → autonomous growth), leaving only the Canopy placement rule to tell them apart. C1's **worker consumption** is the only mechanism that cleanly separates "the builder becomes the building" (Choir/Succession) from "the builder invites the building" (Rorgh/Communion). This is the Zerg-vs-Protoss distinction at the macro layer.
2. **Worker consumption is the Succession theme made mechanical.** Choir canon is "Succession is care, not appetite" and the Forager giving itself to the grove is that theme's literal form. It also dovetails with the existing Choir economy: `HatchBrood` (Seed Charges) already produces units *without* a per-unit worker cost, which structurally offsets the per-building worker cost of C1.
3. **The economy cost is bounded and already named as a tuning knob.** §12.1 lists "Choir building Loam rebate (`-25` to `-50` for `WorkerMutate`)" as a primary knob. This ADR sets the default `WorkerMutateLoamRebate = 30` Loam (deducted from the building's effective Loam at `ApplyBuild`; Lumen unchanged; floor 0). Final value is gated by `scripts/run_pairing_matrix.sh`.
4. **AI replenishment is nearly free.** `EconomyBot` counts `workers = ownUnits.Where(UnitTypeId == worker)`. A consumed Forager is removed from `_units`, so `workers.Length` drops and step 4 ("Workers from every completed headquarters") retrains a replacement automatically. The only new work is reserving one worker per pending `WorkerMutate` build and, optionally, a small Choir `_workerTarget` bump (§5.6).
5. **Rejected C2 trade-off is preserved as a fallback** (`ConstructionMode.CanopySeed`) but not shipped; see §9.

### 4.2 Unwritten `U1` (Echo-Drafting) vs `U2` (Frame-Anchored Remote Drafting)

**Decision: U1.** Rationale:

1. **Counterplay differentiation.** R1 = "snipe the power source"; U2 = "snipe the frame source" — structurally identical, differing only in radius. U1 = "kill the fragile per-building Drafting Echo", which is a *different class* of counterplay: it rewards early scouts, rewards `Observe` (Unwritten vision), and does not require the opponent to find and kill a specific support building. This is the single strongest argument for U1.
2. **Readability at 30 Hz.** A cyan wireframe blueprint + a translucent cyan Echo with a small HP pip is readable as "a thing is being drafted; that glowing thing is what keeps it drafting." The Echo is rendered as a distinct `ModelBatch` instance (not a full unit), so it costs one extra instance per in-progress Unwritten building — negligible at the sim's 30 Hz budget. U2 is also readable but has no visual hook for "is this inside or outside a Frame."
3. **AI/replay edge cases are bounded, not pathological.** The Echo is a **property of the building** (`MatchBuilding.DraftingEchoHp`) plus a targetable proxy entry in the visibility/damage path (§5.4), not a second fully-simulated `MatchUnit`. It is fully deterministic (no RNG), so replay/net cost is a single integer per building. The only new AI behavior is "re-anchor a stalled draft" (§5.6), a low-frequency action.
4. **Duality is the Unwritten's identity; U2 does not touch it.** U1 merges Duality, Observation, Frames (+20%), and `AdvanceCommand` (Debt) into one ritual; U2 uses Frames + Advance but abandons Duality, leaving the race's signature system absent from its most fundamental loop.
5. **Fallback.** If the echo sub-entity proves to exceed the Phase 1 sim/AI budget during implementation, fall back to `FrameRemote` (U2) — see §9 for the exact trigger.

### 4.3 Earthans `E1` cooperative scaling curve & Rorgh `R1` power-loss stall/cancel rules

**E1 scaling curve (confirmed):** `1.0× / 1.5× / 1.85× / 2.0×` for 1/2/3/4+ active assisting Artisans, hard-capped at `2.0×`. Implemented as fixed-point work units (`×100`) mirroring the existing `AddonWorkAccumulator` pattern in `UpdateBuildings`:

```
multiplier(N) = N==1 ? 1.00 : N==2 ? 1.50 : N==3 ? 1.85 : 2.00
per tick: AssistWorkAccumulator += (int)(multiplier(ActiveAssistWorkers) * 100)
          while AssistWorkAccumulator >= 100: AssistWorkAccumulator -= 100; BuildProgressTicks++
```

This **replaces** the current implicit `+N/tick` (N workers) with a capped curve, so an 8-Artisan instant-bunker cannot break 1v1 timing; the cap is the §12.1 anti-cheese guardrail. `ActiveAssistWorkers` is the count of `UnitOrderKind.Build` units within build range of this building.

**R1 power-loss stall & cancel rules (confirmed):**

- Placement: `RequiresProcessionPower` buildings must be placed inside a completed own `processionRadius` (`Reliquary` 8.0 / `Relay` 7.0 / `Sanctum` 7.0 / `Procession Gate` 8.0 / `Radiance Spire` 9.0 / `Nexus Beacon` 8.0) **or** an own active Shepherd `MatchProcessionField`. Rejection reason: `"requires procession power"`.
- Mid-warp power loss: `UpdateBuildings` sets `IsPowerStalled = true` and **freezes** `BuildProgressTicks` (progress preserved; HP stays at the proportional value). When power returns, warp resumes from the frozen tick. No partial refund, no auto-cancel.
- Unpowered **completed** production/tech buildings: pause training/research queues (do not tick `RemainingTicks`).
- Cancel: `CancelBuildCommand` → 75% refund + remove building (§5.5). No worker to free (the Pilgrim already returned after initiation).

### 4.4 Edge-case stress checks

**Hearthtap (Lumen extractor) placement per race.** All four Hearthtaps snap to a free Lumen Hearthwell (existing `ApplyBuild` snap + `SpawnBuilding` binds `BoundNodeId`/`ExtractorBuildingId`). Mode-specific:
- `earthans.lantern_kiln` (WorkerChannel): no Canopy/power requirement; Artisan stays on-site; on completion `TryAutoGatherCompletedHearthtap` routes it to Lumen gathering (unchanged).
- `choir.sunwell_bloom` (WorkerMutate): `RequiresCanopy = false` (roots on bare land at the well), consumes the Forager on arrival; on completion the consuming Forager is already gone, so no auto-gather hook fires (the bot assigns Lumen gatherers separately).
- `rorgh.chorus_lens` (AutonomousWarp): `RequiresProcessionPower = false` (it is itself a power source); Pilgrim initiates ~15 ticks then returns.
- `unwritten.margin_siphon` (EchoDraft): no placement restriction; Draughtsman sketches ~20 ticks, Echo finishes; `AdvanceCommand` may snap it (node binding preserved).

**`AdvanceCommand` interaction with stalled Rorgh/Unwritten buildings.** `ApplyAdvance` is already race-gated to `unwritten`, so:
- **Rorgh stalled warp:** `AdvanceCommand` is *rejected* (race check). Recovery is only: restore power (resume), or `CancelBuildCommand` (75%).
- **Unwritten stalled EchoDraft (echo dead) or in-progress `FrameRemote`:** `ApplyAdvance` sees `!building.IsComplete` and completes it instantly for 25% Debt. One-line addition: clear `DraftingEchoHp` (the Echo disappears on the snap). This is the intended "Advance under pressure" rescue.
- **Advanced-then-cancel:** once `AdvanceCommand` completes a building, `IsComplete == true`, so `CancelBuildCommand` rejects — no double-refund path; the Debt record already stands.

**Worker-dies-en-route matrix (uniform, intentional).** In C1/R1/U1 the incomplete building spawns at 10% HP at command-issue (placement reserved), so the building itself is always directly killable. If the *initiating worker* dies before arrival/consumption/initiation, the 10%-HP building remains inert (C1/R1) or never anchors an Echo (U1); the only recovery is `CancelBuildCommand` (75%). This is symmetric across C1/R1/U1 and is a legitimate harassment tactic. E1 differs: worker death stalls but `ResumeBuildCommand` re-anchors (existing behavior); U1 also allows `ResumeBuildCommand` to re-anchor a *dead Echo*.

**EconomyBot/CampaignBot adaptation complexity.** See §5.6 — the deltas are (a) a placement-validity filter for Canopy/Procession, (b) worker-consumption replenishment for Choir, (c) stalled-draft re-anchoring for Unwritten. `CampaignBot` wraps `EconomyBot` (`_inner`) and inherits all of this with zero objective-layer changes; Act 0 squad-mode has no base building so it is unaffected; `MapValidator` (§4.7.D) warns when a mission roster allows a `RequiresCanopy`/`RequiresProcessionPower` building without a Canopy/Relay source.

---

## 5. Final Architecture Decision Record

### 5.1 `ConstructionMode` enum (exact)

```csharp
public enum ConstructionMode
{
    WorkerChannel,   // Earthans (E1): worker(s) stay on-site; diminishing multi-worker assist; ResumeBuildCommand supported
    WorkerMutate,    // Choir (C1): worker consumed on arrival; autonomous growth in UpdateBuildings(); optional Canopy prerequisite
    CanopySeed,      // Choir (C2 fallback, reserved): short channel then autonomous growth on Canopy
    AutonomousWarp,  // Rorgh (R1): short initiation then autonomous warp-in; requires & stalls without processionRadius power
    EchoDraft,       // Unwritten (U1): short sketch spawns a targetable Drafting Echo; autonomous draft (+Frame bonus); kill Echo to stall; ResumeBuildCommand re-anchors
    FrameRemote      // Unwritten (U2 fallback, reserved): remote autonomous inside frameRadius; worker-channeled outside
}
```

JSON values are snake_case: `worker_channel`, `worker_mutate`, `canopy_seed`, `autonomous_warp`, `echo_draft`, `frame_remote` (parsed via `EnumParsing.ParseSnake<ConstructionMode>` in `MatchCatalog.cs`). **Default when absent = `WorkerChannel`** (backward-compatible: legacy/custom buildings behave exactly as today).

### 5.2 `BuildingDefinition` fields (exact additions)

Appended to the existing record (after `RequiresBuildingId`), all with defaults so legacy JSON loads unchanged:

```csharp
public sealed record BuildingDefinition(
    // ... existing: Id, RaceId, Name, Role, Loam, Lumen, MaxHp, BuildTicks, Vision, Radius,
    //     SupplyProvided, DropOff, Trains, Armor, Researches, Addons, AuraRadius, AuraAttackBonus,
    //     AuraArmorBonus, AuraVisionBonus, AuraName, CanDecamp,
    //     CanopyRadius, ProcessionRadius, FrameRadius, RequiresBuildingId ...
    ConstructionMode ConstructionMode = ConstructionMode.WorkerChannel,
    bool RequiresCanopy = false,          // Choir C1: placement requires living Canopy
    bool RequiresProcessionPower = false, // Rorgh R1: placement requires processionRadius power
    int InitChannelTicks = 0,             // Rorgh/U1 initiation; 0 = none
    bool AllowMultiWorkerAssist = false,  // Earthans E1: diminishing cooperative assist
    int FrameSpeedBonusPercent = 0,       // U1: +% draft speed inside own frameRadius
    int DraftingEchoMaxHp = 0);           // U1: Drafting Echo HP (0 = none)
```

New JSON keys: `constructionMode`, `requiresCanopy`, `requiresProcessionPower`, `initChannelTicks`, `allowMultiWorkerAssist`, `frameSpeedBonusPercent`, `draftingEchoMaxHp`.

**Global sim constants (not per-building), recorded here:**

| Constant | Value | Notes |
|---|---|---|
| `EarthanAssistMultipliers` | `[1.00, 1.50, 1.85, 2.00]` (index by `min(N,4)-1`) | E1 cooperative curve; hard cap 2.0× |
| `WorkerMutateLoamRebate` | `30` | Choir C1; deducted from effective Loam at `ApplyBuild` (floor 0); §12.1 tuning knob `-25..-50` |
| `BloomCanopyGrowthBonusPercent` | `15` | C1: +15% autonomous growth on Bloom Canopy |
| `RorghInitChannelTicks` (default) | `15` | per-building override via `InitChannelTicks` |
| `UnwrittenInitChannelTicks` (default) | `20` | per-building override via `InitChannelTicks` |
| `UnwrittenFrameSpeedBonusPercent` (default) | `20` | per-building override via `FrameSpeedBonusPercent` |
| `DraftingEchoMaxHp` (default) | `25` | per-building override via `DraftingEchoMaxHp` |
| `CancelBuildRefundPercent` | `75` | integer floor: `(cost * 75) / 100` |

### 5.3 Per-building values — all 32 buildings in `poc_match.json`

Default unlisted values are `false`/`0`; only deviations are shown. All IDs/roles/costs are unchanged from the current file.

#### Earthans — `WorkerChannel`, `AllowMultiWorkerAssist: true`

| id | role |
|---|---|
| earthans.chancery | headquarters |
| earthans.drill_hall | production |
| earthans.supply_depot | supply |
| earthans.lantern_kiln | hearthtap |
| earthans.sky_dock | production |
| earthans.standards_hall | tech |
| earthans.censorate | production |
| earthans.signal_bastion | tech |

#### Choir — `WorkerMutate`

| id | role | requiresCanopy |
|---|---|---|
| choir.hearthroot | headquarters | **false** |
| choir.sunwell_bloom | hearthtap | **false** |
| choir.brood_grove | production | true |
| choir.seedpod | supply | true |
| choir.hearttree | tech | true |
| choir.cloud_roost | production | true |
| choir.elder_glade | production | true |
| choir.spore_spire | tech | true |

#### Rorgh — `AutonomousWarp`, `initChannelTicks: 15`

| id | role | requiresProcessionPower |
|---|---|---|
| rorgh.reliquary | headquarters | **false** |
| rorgh.relay | supply | **false** |
| rorgh.chorus_lens | hearthtap | **false** |
| rorgh.chorus_hall | production | true |
| rorgh.sanctum | tech | true |
| rorgh.procession_gate | production | true |
| rorgh.radiance_spire | production | true |
| rorgh.nexus_beacon | tech | true |

#### Unwritten — `EchoDraft`, `initChannelTicks: 20`, `frameSpeedBonusPercent: 20`, `draftingEchoMaxHp: 25`

| id | role |
|---|---|
| unwritten.scriptorium | headquarters |
| unwritten.drafting_hall | production |
| unwritten.folio_cache | supply |
| unwritten.margin_siphon | hearthtap |
| unwritten.observatory | tech |
| unwritten.cathedral | production |
| unwritten.palimpsest_hall | production |
| unwritten.margin_spire | tech |

**Counterplay symmetry (the four-way matrix this produces):**

| Race | Can build anywhere? | Stall lever | Kill lever |
|---|---|---|---|
| Earthans | Yes | harass/kill the on-site Artisan(s) | kill the 10% HP building |
| Choir | No — needs Canopy | kill the Canopy source (Hearttree/Hearthroot) | kill the 10% HP building |
| Rorgh | No — needs power | snipe Relay/Reliquary → stall warp-in | kill the 10% HP building |
| Unwritten | Yes (risky) | kill the Drafting Echo (25 HP) → stall | kill the 10% HP building |

### 5.4 `MatchBuilding` runtime fields (exact additions)

Existing: `Id`, `OwnerId`, `TypeId`, `Definition`, `Position`, `Radius`, `Hp`, `MaxHp`, `IsAlive`, `IsComplete`, `IsRelocating`, `RelocationTarget`/`Waypoints`/`Index`/`Speed`, `BuildProgressTicks`, `BuildTicksRequired`, `BoundNodeId`, `Body`, `Queue`, `ResearchQueue`, `RallyPoint`, `Tag`, `AddonId`, `AddonComplete`, `AddonProgressTicks`, `AddonWorkAccumulator`.

```csharp
public ConstructionMode ConstructionMode => Definition.ConstructionMode; // cached accessor

public int InitChannelTicksRemaining { get; internal set; }  // Rorgh/U1 initiation, decremented while the worker is on-site
public int ActiveAssistWorkers { get; internal set; }        // Earthans: workers currently in build range
internal int AssistWorkAccumulator { get; set; }             // Earthans: fixed-point (×100) assist progress
public bool ForagerConsumed { get; internal set; }           // Choir WorkerMutate: true once the Forager is consumed
public bool IsPowerStalled { get; internal set; }            // Rorgh: set in UpdateBuildings when power lost mid-warp
public int DraftingEchoHp { get; internal set; }             // Unwritten: 0 = no live Echo (or Echo dead)
public int DraftingEchoMaxHp => Definition.DraftingEchoMaxHp;
public bool IsDraftStalled => !IsComplete &&
    Definition.ConstructionMode == ConstructionMode.EchoDraft && DraftingEchoHp <= 0;
```

The Drafting Echo is a **targetable lightweight proxy**, not a second `MatchUnit`: it is exposed to enemies via `TryAcquireTarget`/`DamageEntity` as an attackable entity whose damage reduces `building.DraftingEchoHp` (not building `Hp`). When `DraftingEchoHp` reaches 0, drafting stalls. This is fully deterministic and costs one integer + one visibility entry per in-progress Unwritten building.

### 5.5 `CancelBuildCommand` contract (exact)

New command (mirrors `CancelTrainingCommand`):

```csharp
public sealed record CancelBuildCommand : PlayerCommand
{
    public CancelBuildCommand(int playerId, int buildingId) : base(playerId)
    {
        BuildingId = CommandValidation.ValidateEntityId(buildingId, nameof(buildingId));
    }
    public int BuildingId { get; }
}
```

Replay codec: `ReplayCommandDto.Kind = "cancel_build"`, `dto.BuildingId = command.BuildingId`; decode `"cancel_build" => new CancelBuildCommand(playerId, Require(BuildingId, "buildingId"))`.

**`ApplyCancelBuild` semantics (exact, deterministic):**

1. Reject if: inactive player; `!building.IsAlive`; `building.OwnerId != playerId`; `building.IsComplete`; `building.IsRelocating`.
2. Refund `refundLoam = building.Definition.Loam * 75 / 100`, `refundLumen = building.Definition.Lumen * 75 / 100` (integer floor) to `player.Loam`/`player.Lumen`. **Note:** `WorkerMutate` refund uses the *listed* cost, not the rebated effective cost — the rebate is a discount, not a refund amplifier; this keeps refund ≤ spend.
3. Mode-specific worker handling:
   - `WorkerChannel`: any `UnitOrderKind.Build` units with `BuildBuildingId == building.Id` → `ClearActionState(unit, stopBody: true); unit.Order = UnitOrderKind.Idle`.
   - `WorkerMutate`: if `ForagerConsumed`, spawn a replacement Forager (`RaceDefinition.WorkerUnitId`) at the building position via `SpawnUnit(..., countAsTrained: false)` (or nearest HQ spawn if the footprint is occupied); else the en-route Forager still holds `BuildBuildingId` → clear to Idle.
   - `AutonomousWarp`: nothing (Pilgrim already returned); reset `IsPowerStalled`.
   - `EchoDraft`: clear `DraftingEchoHp = 0`; if a Draughtsman is mid-sketch (`InitChannelTicksRemaining > 0`), clear to Idle.
   - `CanopySeed`/`FrameRemote` (fallbacks): release any channeling worker.
4. Free bound node: if `building.BoundNodeId` set and `node.ExtractorBuildingId == building.Id`, set `node.ExtractorBuildingId = null`.
5. Remove building from `_buildings`/`_buildingById`; `RebuildBlockedCells()`; do **not** increment `BuildingsLost` (voluntary cancel) and do **not** drop Remains/Testimony.
6. No RNG. Deterministic across replay/save/co-op.

**Forager consumption (WorkerMutate) is a silent removal** — not a "death": it does **not** drop `MatchRemains`, does **not** grant Testimony, and does **not** increment `UnitsLost`. It frees the Forager's 1 supply immediately (supply is derived from living units).

### 5.6 AI bot placement & replenishment strategy (exact)

**`EconomyBot` deltas (all in the existing `Decide`/`FindBuildSite` path):**

1. **Placement-validity filter.** Add `bool IsPlaceableAt(BuildingDefinition def, Vec2 candidate)`:
   - `def.RequiresCanopy` → some completed own building with `CanopyRadius > 0` is within `CanopyRadius` of `candidate` (geometry recomputed from `_catalog.Buildings` + `context.OwnBuildings`; canopy-clear suppression ignored — short-lived and rare).
   - `def.RequiresProcessionPower` → some completed own building with `ProcessionRadius > 0` is within `ProcessionRadius` of `candidate`, or an own active Shepherd procession field is within range.
   - `FindBuildSite`/`FindExpansionSite` reject candidates failing this filter (so Choir keeps production inside Hearthroot/Hearttree Canopy and Rorgh keeps production/tech inside Relay/Reliquary procession radius). Relay/Reliquary/Hearthroot/Sunwell/Chorus-Lens are exempt and always placeable on land.
2. **Choir worker-consumption replenishment.** The consumed Forager drops `workers.Length`, so the existing step-4 worker training naturally replaces it. Add: reserve one worker per `WorkerMutate` building in `_pendingBuilds` (so the bot never consumes its last gatherer), and raise the Choir worker target by a small `+2` (`ChoirWorkerTargetBonus`) gated by the pairing matrix.
3. **Unwritten stalled-draft re-anchor.** If an own incomplete Unwritten building has `DraftingEchoHp <= 0` (stalled) and an idle Draughtsman exists, issue `ResumeBuildCommand(playerId, [draughtsmanId], buildingId)` — at most once per decision interval per building.
4. **Rorgh power awareness.** The Relay-first opening order already exists (`rorgh.relay` first); the placement filter prevents out-of-power production. A destroyed Relay drops supply, which the existing supply loop re-builds; re-built Relay restores power and stalled warps resume automatically.

**`CampaignBot` deltas.** `CampaignBot` wraps `_inner` (`EconomyBot`) and inherits 1–4 with **zero objective-layer changes**. `allowGathererConstruction: true` already permits pulling a gatherer; no change needed. Roster-restricted missions are guarded by `MapValidator` (§4.7.D): warn if a `RequiresCanopy`/`RequiresProcessionPower` building is allowed without a Canopy/Relay source. Act 0 squad-mode (no HQ/base) is unaffected.

### 5.7 Client VFX / overlay specs (exact)

1. **Earthans (`WorkerChannel`):** lacquer-red scaffolding frame over the incomplete building; Artisan spark/fabrication particles at build range; HUD build bar shows progress + `N` worker icons; the active Great Edict banner icon remains as-is.
2. **Choir (`WorkerMutate`):** pulsing bioluminescent root-pod (green→amber) growing 10%→100% HP; the Forager plays a dissolve/mutation flash on consumption; on Bloom Canopy the pod pulses brighter with a +15% tint; no worker icons (autonomous).
3. **Rorgh (`AutonomousWarp`):** translucent golden processional warp-in silhouette (vertical rise + converge) + golden portal VFX at base; **power-field placement grid overlay** during placement (`processionRadius` rings, green valid / red invalid); stalled warp = dimmed, paused silhouette with a "no power" glyph; unpowered completed production/tech show a small "paused" icon on their queue.
4. **Unwritten (`EchoDraft`):** cyan wireframe blueprint (construction lines being drawn) for the incomplete building; a translucent cyan Drafting Echo silhouette with an animated "sketching" loop and a 25-HP pip; a dead Echo renders as scattered/broken wireframe with the blueprint frozen; inside `frameRadius` a subtle cyan grid underlay indicates the +20% bonus; `AdvanceCommand` resolves with an ink-flash.
5. **Cancel & placement preview:** shared placement ghost tinted by validity (land / Canopy / Procession / Frame), with tooltip rejection strings (`"requires living canopy"`, `"requires procession power"`, `"place on a free Hearthwell"`); cancel shows a 75%-refund tooltip.

### 5.8 Mission `01` diegetic teaching beats (exact)

Each `01` uses a `produce_entity` objective + a reactive flipbook bark to teach the ritual:

- **`earthans.01` — The Summons:** objective "build a Drill Hall"; bark (Han Rui, Banner Guard flipbook): *"Two Artisans will raise the wall faster than one — but not twice as fast. Assign a second."* Teaches cooperative assist and its diminishing returns (1.5×, not 2×).
- **`choir.01` — A Song for the Dying:** objective "root a Brood Grove on the first Hearthroot's Living Canopy"; bark (Mother Thistle): *"The grove is made of us — a Forager gives itself so the brood may rise."* Teaches `WorkerMutate` + the Canopy prerequisite + the freed supply.
- **`rorgh.01` — The Welcome:** objective "drop a Relay, then warp a Chorus Hall inside its Procession"; bark (Cantor Ilun): *"The Procession does not build — it arrives. Give it a place to arrive."* Teaches `AutonomousWarp` + the power requirement.
- **`unwritten.01` — The First Atrocity:** objective "let a Drafting Echo finish a Drafting Hall while your Draughtsman keeps mining; then Advance a structure under pressure"; bark (Quill/the Draughtsman): *"I can finish it if you will owe the page."* Teaches `EchoDraft` (echo finish) + `AdvanceCommand` (Debt + Correction warning).

---

## 6. Edge-case stress matrix (summary)

| Case | Behavior |
|---|---|
| Placement without Canopy/power | `ApplyBuild` rejects `"requires living canopy"` / `"requires procession power"`; client preview tints red. |
| Initiating worker dies en route (C1/R1/U1) | 10%-HP building remains inert; recover via `CancelBuildCommand` (75%) only. Symmetric, documented harassment tactic. |
| Echo killed (U1) | Draft stalls (progress frozen); `ResumeBuildCommand` re-anchors a fresh Echo; `AdvanceCommand` snaps to 100%. |
| Power lost mid-warp (R1) | Warp stalls, progress preserved; resumes on power return; unpowered completed production/tech pause queues. |
| Hearthtap cancel/destroy | `ExtractorBuildingId` cleared; well becomes re-tappable. |
| `AdvanceCommand` on stalled Rorgh | Rejected (race gate). |
| `AdvanceCommand` on stalled/in-progress Unwritten | Completes instantly (25% Debt); clears the Echo. |
| Cancel an Advanced building | Rejected (`IsComplete`); no double-refund. |
| Choir Forager consumed then canceled | Replacement Forager respawned at site (or HQ if blocked). |
| Multi-worker Earthans assist | Capped `2.0×`; `AssistWorkAccumulator` fixed-point; no instant-bunker. |

---

## 7. Balance gate & tuning knobs

Per §12.1, after Phase 1 implementation run `./scripts/run_pairing_matrix.sh` (16-pairing, no race >60%/<40%, mirrors ~50%±5%, 0 invalid commands), FFA9/1v8 soak, and campaign playtests. Primary knobs: `BuildTicksRequired`, `InitChannelTicks`, `WorkerMutateLoamRebate` (`-25..-50`), `BloomCanopyGrowthBonusPercent` (`+10–20%`), `EarthanAssistMultipliers` cap, Relay HP/`processionRadius`, `DraftingEchoMaxHp`, and `AdvanceCommand` 25% Debt / 1,200-tick Correction window. Tempo telemetry at ticks 1800/5400/9000 must hold workers/expansion/first-production within ±12% of target race curves (Choir Forager consumption vs Rorgh freed Pilgrim mining vs Unwritten Echo-drafting).

---

## 8. Consequence / non-goals

- No hardcoded race `if/else` ladders in `ApplyBuild`/`UpdateBuild` — behavior is data-driven via `ConstructionMode` + the new `BuildingDefinition` fields.
- Legacy/custom buildings without `constructionMode` default to `WorkerChannel` (current behavior), so skirmish/replay hashes for untouched maps are unchanged.
- `CanopySeed` (C2) and `FrameRemote` (U2) remain in the enum as documented fallbacks only.

---

## 9. Fallback triggers (C2, U2)

- **Choir → C2 (`CanopySeed`):** if the 16-pairing matrix cannot hold Choir tempo within §12.1 bands even at `WorkerMutateLoamRebate = 50` (i.e., worker-consumption proves too costly to balance), switch Choir buildings to `CanopySeed` (short ~45-tick channel → autonomous growth on Canopy) and drop the rebate. This is a balance-gate-triggered fallback, not a design preference.
- **Unwritten → U2 (`FrameRemote`):** if the Drafting Echo sub-entity + re-anchor logic exceeds the Phase 1 sim/AI/`ReplayCommandCodec` budget (measured: new `DamageEntity`/`TryAcquireTarget` branch + `EconomyBot` re-anchor action), switch Unwritten buildings to `FrameRemote` (remote autonomous inside `frameRadius`; worker-channeled outside; `AdvanceCommand` to finish). This preserves the in/out-of-frame tactical split but concedes the Echo counterplay.
