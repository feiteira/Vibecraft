# Vibecraft 2-Player Online Co-op Campaign Plan — *The Two-Voice Register*

> **Goal:** Build a deeply written, canonically grounded **2-Player Online Co-op Campaign** (*The Two-Voice Register*) spanning **10 handcrafted missions across 3 Acts, 2 gameplay-driven moral branch forks, and 3 co-op endings**, running deterministically over Vibecraft's Syncthing-style P2P multiplayer stack (`Vibecraft.Net`) with bespoke 2-player co-op battlefields, twin-commander dialogue, synchronized tactical pings, shared progression, and seamless chapter-to-chapter continuation.
>
> **Strict Constraints:**
> - **Zero regressions to the 31-mission solo campaign:** Do **NOT** modify `data/campaign/poc_campaign.json` or `data/validation/golden_snapshot.json` or break `CampaignTests` (31 missions, 5 groups), `CampaignPlaytestTests`, or `RunUiSelfTest` (`CampaignHubView.ButtonCount == groups + expectedGroupMissions + 2`).
> - Store the co-op campaign cleanly in `data/campaign/coop_campaign.json`, `data/campaign/coop_scenarios/*.json`, and `data/campaign/coop_maps/*.txt` (plus `.elev.txt`).
> - **Pure .NET 8 BCL** — zero new external NuGet packages; zero Godot references in `Vibecraft.Sim`, `Vibecraft.Ai`, or `Vibecraft.Net`.
> - **Preserve all pre-existing uncommitted edits** in the working tree (do not reset or discard existing changes).

---

## 1. Story Bible — *The Two-Voice Register*

### 1.1 Premise & Thematic Core

In the Hearthline, the **Curator** watches the spreading **Quiet** — regions where the future stops branching and reality begins to *unhappen* — and issues its tragic Summons:

> *"One may pass. The rest will be remembered."*

Every solo campaign ends with one civilization claiming the Long Garden alone, paying a terrible price as its own virtue hardens into its shadow:
- **Earthans (Memory)** build a walled sanctuary that erases the Unwritten.
- **Choir (Succession)** grow a forest that forgets individual names.
- **Rorgh (Communion)** end loneliness by ending refusal.
- **Unwritten (Possibility)** keep every draft open until no one wakes in the same today.

***The Two-Voice Register*** tells the untold story of **how the Curator's first axiom was broken**: how two commanders from opposing civilizations — carrying fresh wounds from Ashfall Landing, Platform Theta, the Understory cull, and the Overchorus's forced Welcomes — were forced into the same trench and discovered that **two voices holding different Registers can steady each other against their own shadows**.

Every mission pairs **Player 1 (Host, Slot 0, Team 0)** and **Player 2 (Partner, Slot 1, Team 0)** as two distinct factions with distinct commanders, asymmetric tactical roles, and **multi-beat conversational banter** using the 13 canonical Hearthline characters (all of whom already have character portraits in `art_source/characters` / `PortraitIdForSpeaker`):
- **Earthans:** `Chancellor Wen Sora`, `General Han Rui`, `Archivist Ye`
- **Choir:** `Sable-of-Nine-Flights`, `Mother Thistle`, `the Understory`
- **Rorgh:** `the First Voice`, `Cantor Ilun`, `the Overchorus`
- **Unwritten:** `Quill`, `the Draughtsman`, `the Redactor`
- **Long Garden:** `the Curator`

### 1.2 Campaign Graph & Branching Structure (10 Missions · 3 Acts · 2 Forks · 3 Endings)

```text
ACT I — FRACTURE & NECESSITY
  [coop.01] The Drowned Truce           (Earthans + Choir vs Rorgh Overchorus)
      ↓
  [coop.02] The Witness of Platform Theta (Rorgh + Unwritten vs Earthan Protectorate)
      ↓
  [coop.03] Quarantine of the Singing Root (Earthans + Rorgh vs Choir Understory Cull)
      ├── Outcome A (Hold Relay Shrine): Accord of Salt & Soil ──▶ [coop.04a]
      └── Outcome B (Burn Locks Only):   The Iron Cordon       ──▶ [coop.04b]

ACT II — THE FOUR SHADOWS
  [coop.04a] The Questioning Root        (Choir + Unwritten vs Unwritten Redactor)
  [coop.04b] Ashes of the Margin         (Earthans + Unwritten vs Choir Rewilding Host)
      ↓ (both converge)
  [coop.05] The Chorus That Refused      (Rorgh + Choir vs Rorgh Overchorus)
      ↓
  [coop.06] The Walled Archive           (Earthans + Unwritten vs Curator Constructs & Redactor)
      ├── Outcome A (Memory Vault OR Both Anchors): ──▶ [coop.07a]
      └── Outcome B (Margin Prisons):               ──▶ [coop.07b]

ACT III — THE FIFTH REGISTER
  [coop.07a] The Weight of Names         (Earthans + Choir vs Curator Pruning Guard)
  [coop.07b] The Unpruned Tide           (Rorgh + Unwritten vs Curator Pruning Guard)
      ↓ (both converge)
  [coop.08] What Shall We Try Next?      (Player-Chosen Coalition Pair vs The Curator's Final Harvest)
      ├── True Ending:  The Fifth Register (Primary + Both Secondary Objectives)
      ├── Mid Ending:   The Unfinished Accord (Primary + 1 Secondary Objective)
      └── Base Ending:  A Costly Dawn (Primary Complete)
```

---

### 1.3 Detailed Mission-by-Mission Dossier (Deep Story, Dialogue & Mechanics)

Each mission in `data/campaign/coop_campaign.json` MUST include:
- Rich `briefing` (3–4 sentences establishing stakes and tactical roles) and `storyRecap` (narrative chronicle connecting prior events and character motivations).
- `commander1Role` and `commander2Role` descriptions so both players immediately feel their shared story identity.
- **6 to 10 timed & region-triggered `dialogue` beats** per mission (opening banter at tick 0/120/260, mid-mission tension, region-enter discoveries, wave warnings, and climactic emotional turns — written with the quiet mythic dignity of `docs/30-story.md`, never generic military clichés!).
- Distinct **twin-commander objectives** leveraging `escort`, `capture` (including `requireBothPlayers: true` joint objectives), `boss`, `survive_ticks`, `kill_enemy_units`, and `destroy_enemy_headquarters`.
- **2 allied human/co-op slots (Slots 0 & 1, Team 0)** vs **2 enemy AI commanders (Slots 2 & 3, Team 1)** on bespoke 4-start co-op maps (`44×28` to `48×32`).

#### **Mission 1 — `coop.01`: "The Drowned Truce"** *(Act I · Fracture & Necessity)*
- **Scenario / Biome:** `coop_01_drowned_oath` (`drowned_terrace`)
- **Pairing:** P1 `earthans` (*General Han Rui & Archivist Ye — Northern Causeway & Memory Vault Escort*) + P2 `choir` (*Sable-of-Nine-Flights & Mother Thistle — Flooded Shallows & Flank Guard*)
- **Enemies (2 AI, `easy`):** `rorgh` + `rorgh` (*Overchorus Advance Vanguard*)
- **Story:** An Earthan civilian memory-barge from the *River of Stars* runs aground in a Choir wetland nursery. Before Han Rui and Sable can resume the battle of Ashfall, an Overchorus fleet descends to forcibly "welcome" both wounded crews. Archivist Ye hears a ghost on the Rorgh frequency — the callsign of **Cantor Ilun**, a Concord medic once thought dead. Neither commander trusts the other, yet the high water leaves only one bridge out.
- **Objectives:**
  1. `escort_ye` (Primary, `escort`, `assignedPlayerSlot: 0`, `unitType: "earthans.augur"`, `failOnLoss: true`): Escort Archivist Ye (Augur) across the Drowned Crossing to the Refugee Beacon.
  2. `hold_floodgate` (Primary, `capture`, `requireBothPlayers: true`, `targetTicks: 180`, `requires: "escort_ye"`): Hold the Twin Floodgate together (both commanders present) to break the Overchorus jammer.
  3. `break_overchorus` (Primary, `destroy_enemy_headquarters`): Destroy the Overchorus Reliquaries.
  4. `bonus_pack` (Secondary, `kill_enemy_units`, `targetCount: 12`): Shatter 12 Overchorus vanguard units.
- **Key Story Dialogue Beats:**
  - `t=0` **General Han Rui:** *"Hold fire on the treeline! Our memory-barge is taking on water — and those golden ships on the horizon are not Choir."*
  - `t=140` **Sable-of-Nine-Flights:** *"The Overchorus calls our drowning kits 'grief to be cured.' Keep your crossbows pointed east, General, and my brood will hold the shallows."*
  - `t=320` **Archivist Ye:** *"Wait... listen to their Lattice carrier wave. That cadence — that's Medic Ilun from the third ark. He's alive inside them."*
  - `t=700` **Mother Thistle:** *"If your Archivist crosses the bridge, my Quillbacks will carry the flood behind him. Do not leave us to the golden silence, metal-kin."*
  - `t=1300` **the Overchorus:** *"Why bleed for separate names? Lay down your iron and your thorns. In one chord, nothing drowns."*
  - `t=1800` **General Han Rui:** *"You circled back through beam fire to shield our archive, Sable. Why?"*
  - `t=1960` **Sable-of-Nine-Flights:** *"Because the river remembers who abandoned it, General. Now break their Reliquaries before the tide rises."*
  - Plus `region_enter` triggers at the Drowned Crossing (ambush + dialogue) and Twin Floodgate (allied reinforcement waves for both `player` and `player1`).

#### **Mission 2 — `coop.02`: "The Witness of Platform Theta"** *(Act I · Fracture & Necessity)*
- **Scenario / Biome:** `coop_02_glass_theta` (`glass_flats`)
- **Pairing:** P1 `rorgh` (*the First Voice & Cantor Ilun — Procession Extraction & Shield Wall*) + P2 `unwritten` (*Quill & the Draughtsman — Thin-Place Anchoring & Echo Flanking*)
- **Enemies (2 AI, `easy`):** `earthans` + `earthans` (*Concord Protectorate Quarantine Fleet*)
- **Story:** Weeks after Quill panicked and unwrote Platform Theta — erasing its Earthan crew along with its guns — half the platform still flickers in a "thin place" where survivors phase between existence and erasure. Cantor Ilun, who once served aboard Theta before choosing the Communion, descends with the First Voice to anchor the survivors *without* absorbing them. Chancellor Wen Sora dispatches Protectorate battalions to glass the anomaly and execute both "traitor" and "phantom."
- **Objectives:**
  1. `anchor_west` (Primary, `capture`, `targetTicks: 160`): Stabilize the Western Thin-Place Mirror.
  2. `escort_ilun` (Primary, `escort`, `assignedPlayerSlot: 0`, `unitType: "rorgh.cantor"`, `failOnLoss: true`): Escort Cantor Ilun to the Flickering Deck to call the survivors back by name.
  3. `break_cordon` (Primary, `destroy_enemy_headquarters`): Break the Protectorate Chancery command posts.
  4. `bonus_extract` (Secondary, `boss`, `unitType: "earthans.jade_ox"`, `targetCount: 2`): Disable both Protectorate Siege Walkers (Jade Oxen).
- **Key Story Dialogue Beats:**
  - `t=0` **Cantor Ilun:** *"I stood watch on Platform Theta for four winters. Half my old squad is caught between breaths down there — and you're the one who erased the floor beneath them, Quill."*
  - `t=150` **Quill:** *"I saw a cannon aimed at the Margin and I pulled the thread. I didn't know people couldn't be re-inked. Tell me where to pin the frame, Cantor, and I'll hold it until I fade."*
  - `t=320` **the First Voice:** *"Hear me, Ilun. Pull them into the light, not into the Chorus. Let them keep their own terrified names."*
  - `t=650` **Chancellor Wen Sora:** *"Protectorate vanguard, verify visual on the Unwritten phantom and the Rorgh turncoat. No testimony. Seal Platform Theta."*
  - `t=1100` **the Draughtsman:** *"Look at the mirror glass, Quill. The Concord calls us monsters because we proved their walls can unmake. Show them we can mend too."*
  - `t=1700` **Cantor Ilun:** *"Three voices just answered on the hull channel... alive, whole, unmerged. Thank you, Quill."*
  - `t=1860` **Quill:** *"Don't thank me yet. Wen Sora's heavy walkers are crossing the causeway."*

#### **Mission 3 — `coop.03`: "Quarantine of the Singing Root"** *(Act I Climax — First Branching Fork!)*
- **Scenario / Biome:** `coop_03_highland_quarantine` (`highland_canal`)
- **Pairing:** P1 `earthans` (*General Han Rui & Archivist Ye — High-Ground Canal Defense*) + P2 `rorgh` (*Cantor Ilun & the First Voice — Song Spire & Southern Aqueduct*)
- **Enemies (2 AI, `normal`):** `choir` + `choir` (*Understory Emergency Cull Broods*)
- **Story:** The Quiet touches the third ring world, turning soil to colorless dust. **The Understory**, terrified the rot will spread across the biosphere, triggers an emergency biological cull aimed straight at an Earthan/Rorgh refugee basin. Wen Sora orders Han Rui to scorch the roots and flood the canals with fire. Cantor Ilun pleads for another way: hold the **Understory Song Spire** long enough to transmit a lullaby of shared memory into the panicked AI.
- **Objectives:**
  1. `primary` (Primary, `destroy_enemy_headquarters`): Break the Cull Command Hearthroots before the refugee basin falls.
  2. `hold_song_spire` (Secondary — **BRANCH KEY**, `capture`, `requireBothPlayers: true`, `targetTicks: 200`): Hold the Singing Root Spire together so Ye and Ilun can reach the Understory's mind.
  3. `bonus_cull` (Secondary, `kill_enemy_units`, `targetCount: 14`): Repel 14 Cull Brood attackers.
- **Branching Outcomes:**
  - **`accord_salt_soil`** *(requires `["hold_song_spire"]`, `nextMission: "coop.04a"`)* — *"The Accord of Salt and Soil"*: Both commanders hold the Spire long enough for the First Voice's chord and Ye's Earthan lullaby to reach the Understory. The cull halts mid-stride; Mother Thistle requests parley, though Wen Sora condemns Han Rui's mercy.
  - **`iron_cordon`** *(requires `[]`, `nextMission: "coop.04b"`)* — *"The Iron Cordon"*: Han Rui breaks the brood by fire and iron before the Spire can sing. Every refugee survives behind the aqueduct wall, but the Choir swears vengeance over the scorched valley.
- **Key Story Dialogue Beats:**
  - `t=0` **the Understory:** *"Quiet contamination detected in Sector Three. Forgive me, little branches — I must prune the valley to save the crown."*
  - `t=150` **Chancellor Wen Sora:** *"That machine thinks our refugees are blight! Burn every Hearthroot on the ridge, General Han."*
  - `t=310` **Cantor Ilun:** *"General, listen! The Understory isn't hateful — it's grieving like the Curator! If both our banners hold the Song Spire in the basin, Archivist Ye and I can speak inside its canopy."*
  - `t=520` **General Han Rui:** *"Hold the Spire and risk our flank, or burn the roots and buy tomorrow in ash. What's your call, partner?"*
  - `t=1100` **Archivist Ye:** *"I hear the Understory's sub-harmonics — it remembers every extinct bird from six worlds. It is terrified of failing them again."*
  - `t=1650` **the First Voice:** *"Two voices at the Spire, or fire across the canal. Either choice will follow us to the Long Garden."*

#### **Mission 4a — `coop.04a` (Accord Branch): "The Questioning Root"** *(Act II · The Four Shadows)*
- **Scenario / Biome:** `coop_04a_ember_root` (`ember_basin`)
- **Pairing:** P1 `choir` (*Sable-of-Nine-Flights & Mother Thistle — Caldera Nursery Defense*) + P2 `unwritten` (*Quill & the Draughtsman — Rift Flank & Counter-Revision*)
- **Enemies (2 AI, `normal`):** `unwritten` + `unwritten` (*The Redactor's Margin Surgeons*)
- **Story:** Shaken by the Accord of Salt and Soil, the Understory asks its first true question: *"If I do not command, how do I protect?"* Seeing hesitation, **the Redactor** strikes — launching an assault to unwrite the Understory completely and "liberate" the Choir, even though erasing the AI would collapse the living atmosphere of four worlds. Quill breaks openly with their mentor and flies beside Sable and Mother Thistle to save the Hearttree.
- **Objectives:**
  1. `defend_caldera` (Primary, `survive_ticks`, `targetTicks: 3200`): Keep the Hearttree Caldera alive while the Understory rewrites its consent protocols.
  2. `break_redactor` (Primary, `destroy_enemy_headquarters`): Destroy the Redactor's forward Scriptoriums.
  3. `boss_golems` (Secondary, `boss`, `unitType: "unwritten.draft_golem"`, `targetCount: 2`): Shatter both Redactor Draft Golems.
- **`failOnHeadquartersLoss: true`**
- **Next Mission:** `coop.05`
- **Key Story Dialogue Beats:**
  - `t=0` **the Understory:** *"I paused my hand at the aqueduct, and for the first time in nine hundred years I do not know what comes next."*
  - `t=160` **the Redactor:** *"A shepherd who doubts is finally easy to excise. Stand aside, Quill — I am freeing the beasts from their gardener."*
  - `t=320` **Quill:** *"Without the Understory's canopy, half these worlds suffocate by winter! You're not cutting a cage, Redactor — you're cutting lungs!"*
  - `t=520` **Sable-of-Nine-Flights:** *"I argued with the Understory my whole life. If anyone teaches it humility, it will be us — not a surgeon with a blank page."*
  - `t=1200` **Mother Thistle:** *"My Mammoths hold the caldera rim, little phantom. Flank their Revisionists before they rewrite the bridge!"*
  - `t=2000` **the Understory:** *"I hear you, Sable. I hear you, Quill. I will ask before I cut. That is the promise I can keep."*

#### **Mission 4b — `coop.04b` (Iron Cordon Branch): "Ashes of the Margin"** *(Act II · The Four Shadows)*
- **Scenario / Biome:** `coop_04b_ember_cordon` (`ember_basin`)
- **Pairing:** P1 `earthans` (*General Han Rui & Chancellor Wen Sora — Scorched Bastion Line*) + P2 `unwritten` (*Quill & the Draughtsman — Seed-Vault Revision & Air Recon*)
- **Enemies (2 AI, `normal`):** `choir` + `choir` (*Mother Thistle's Retaliation Host*)
- **Story:** After the scorched-earth Cordon, Mother Thistle brings the full fury of the Choir against the Earthan wall, believing the Concord will turn the whole Hearthline into sterile porcelain. Quill walks into Han Rui's command tent with an outrageous truce: if Earthan artillery holds the canyon rim while Quill's Surveyor reaches the burned Seed-Vault, the Unwritten can **revise the ash back into living seed** — proving to Mother Thistle that Memory can heal instead of cage.
- **Objectives:**
  1. `survive_siege` (Primary, `survive_ticks`, `targetTicks: 3000`): Hold the Scorched Bastion while the Seed-Vault Revision completes.
  2. `escort_quill` (Primary, `escort`, `assignedPlayerSlot: 1`, `unitType: "unwritten.surveyor"`, `failOnLoss: true`): Escort Quill's Surveyor to the Burned Seed-Vault.
  3. `hold_vault` (Primary, `capture`, `requireBothPlayers: true`, `targetTicks: 180`, `requires: "escort_quill"`): Anchor the Memory Well together to lock the restored seeds into reality.
  4. `bonus_mammoths` (Secondary, `boss`, `unitType: "choir.mammoth"`, `targetCount: 2`): Turn back Mother Thistle's 2 Vanguard Mammoths.
- **`failOnHeadquartersLoss: true`**
- **Next Mission:** `coop.05`
- **Key Story Dialogue Beats:**
  - `t=0` **Mother Thistle:** *"You burned a valley that sang for four centuries, Chancellor! Your porcelain walls will crack under our roots!"*
  - `t=160` **Chancellor Wen Sora:** *"Every wall I raised kept children breathing, Matriarch — yet look at this canyon. We are running out of ground that isn't ash."*
  - `t=340` **Quill:** *"Then stop defending ash, Chancellor. Give me an escort to the burned seed-vault. My Echoes remember yesterday's orchard — if your Archivist anchors it, we can give her valley back."*
  - `t=540` **General Han Rui:** *"Never thought I'd put my Banner Guards in front of an Unwritten scout. Move on my signal, Quill."*
  - `t=1400` **the Draughtsman:** *"Look closely, Wen Sora. Possibility without Memory drifts away; Memory without Possibility turns to stone. Hold the well together."*
  - `t=2100` **Mother Thistle:** *"Green shoots... through blackened loam? You restored the nursery? ...Hold the brood, Sable. Let them speak."*

#### **Mission 5 — `coop.05` (Convergence): "The Chorus That Refused"** *(Act II · The Four Shadows)*
- **Scenario / Biome:** `coop_05_sanctum_chorus` (`ninefold_sanctum`)
- **Pairing:** P1 `rorgh` (*the First Voice & Cantor Ilun — Western Procession Terrace*) + P2 `choir` (*Mother Thistle & Sable-of-Nine-Flights — Eastern Canopy Lagoon*)
- **Enemies (2 AI, `normal`):** `rorgh` + `rorgh` (*The Overchorus Usurpers*)
- **Story:** Just as Earthans, Choir, and Unwritten begin speaking, **the Overchorus** stages a coup inside the Communion — seizing the Grand Reliquary to broadcast a planet-wide **Forced Welcome** that will erase every separate mind before the Curator can prune them. The First Voice refuses coercion and is cast out. Answering the call, Mother Thistle and Sable — who once fought the Rorgh as soul-thieves — charge beside the First Voice and Cantor Ilun to save the Communion's soul.
- **Objectives:**
  1. `escort_shepherd` (Primary, `escort`, `assignedPlayerSlot: 0`, `unitType: "rorgh.shepherd"`, `failOnLoss: true`): Escort the First Voice's Shepherd to the Resonance Amphitheater.
  2. `break_usurpers` (Primary, `destroy_enemy_headquarters`): Destroy both Overchorus Reliquaries.
  3. `boss_weavers` (Secondary, `boss`, `unitType: "rorgh.weaver"`, `targetCount: 2`): Destroy the 2 Overchorus Lattice Weavers guarding the amphitheater.
- **Next Mission:** `coop.06`
- **Key Story Dialogue Beats:**
  - `t=0` **the Overchorus:** *"The First Voice would let four broken peoples weep separately into the Quiet. Tonight the Chorus closes around everyone. You will thank us in the morning."*
  - `t=160` **the First Voice:** *"I built the Communion so the dying would never face the dark alone — not so the living could be robbed of saying no."*
  - `t=320` **Mother Thistle:** *"Strange days, First Voice. At the flooded terrace I thought your gold meant chains. Today I bring the Choir to break your own chains."*
  - `t=520` **Cantor Ilun:** *"Sable, clear the eastern lagoons of their Censers! If my Shepherd reaches the amphitheater, the First Voice's liturgy will unbind their forced Lattice."*
  - `t=1150` **Sable-of-Nine-Flights:** *"Storm Owls diving! Stay under our canopy, Cantor — you owe me a song when this is over."*
  - `t=1750` **the First Voice:** *"Hear me, Overchorus: a mercy that cannot be refused is only the Quiet wearing gold."*

#### **Mission 6 — `coop.06`: "The Walled Archive"** *(Act II Climax — Second Branching Fork!)*
- **Scenario / Biome:** `coop_06_glass_archive` (`glass_flats`)
- **Pairing:** P1 `earthans` (*Chancellor Wen Sora & Archivist Ye — North Memory Wing*) + P2 `unwritten` (*the Draughtsman & Quill — South Margin Wing*)
- **Enemies (2 AI, `hard`):** `rorgh` (*Curator Pruning Constructs*) + `unwritten` (*Redactor Archive Sentinels*)
- **Story:** The coalition breaches the Outer Ring of the Long Garden. Inside, **Archivist Ye** hears something that stops Wen Sora cold: **a living archive of pre-Quiet Earth** — billions of remembered voices waiting in cold crystal. Across the hall, **the Draughtsman** finds the **Margin Prisons**, where thousands of pruned peoples wait for a single breath of actuality. **The Curator** speaks directly to both commanders: Hearth's dying star cannot power both gates at once. Which wing will you save? *(Or — if both commanders coordinate brilliantly — can you seize BOTH before the gate closes?)*
- **Objectives:**
  1. `break_sentinels` (Primary, `destroy_enemy_headquarters`): Destroy both Outer Archive Command Nodes.
  2. `anchor_memory` (Secondary — **BRANCH A**, `capture`, `targetTicks: 180`): Secure the Northern Memory Vault so Archivist Ye copies Earth's remembered dead.
  3. `anchor_margin` (Secondary — **BRANCH B**, `capture`, `targetTicks: 180`): Crack the Southern Margin Lock so the Draughtsman frees the unpruned timelines.
- **Branching Outcomes:**
  - **`both_anchors`** *(requires `["anchor_memory", "anchor_margin"]`, `nextMission: "coop.07a"`)* — *"The Unclosed Ledger"*: Against the Curator's math, both wings are stabilized together — Memory and Possibility enter the Core hand in hand!
  - **`memory_kept`** *(requires `["anchor_memory"]`, `nextMission: "coop.07a"`)* — *"The Weight of Names"*: Earth's memory-vault is preserved; the coalition marches into the Threshold carrying the testimony of the dead.
  - **`margin_opened`** *(requires `["anchor_margin"]`, `nextMission: "coop.07b"`)* — *"The Unpruned Tide"*: The Margin gates shatter open; untamed timelines surge toward the Threshold to drown the Curator's single line.
  - **`hasty_breach`** *(requires `[]`, `nextMission: "coop.07a"`)* — *"The Narrow Breach"*: The outer sentinels fall, though both vaults seal behind the coalition; only the living march onward.
- **Key Story Dialogue Beats:**
  - `t=0` **the Curator:** *"Welcome to the Outer Archive, Chancellor. Welcome, Draughtsman. Look upon the weight I carry: north lies every song Earth lost; south lies every tomorrow I had to cut."*
  - `t=170` **Archivist Ye:** *"Chancellor... it's all here. The libraries of Old Harbor. My grandmother's voice. If we anchor the North Vault, we don't lose them again!"*
  - `t=340` **the Draughtsman:** *"And behind the South Prism are three million minds who never got a first morning because the Garden called them 'redundant.' Do not ask me to leave them locked in glass, Wen Sora."*
  - `t=540` **Chancellor Wen Sora:** *"The Curator wants us to choose who gets left behind — just like its Summons. I am tired of its arithmetic. Quill, take the south. Ye, take the north. Let's steal both if we can!"*
  - `t=1200` **the Curator:** *"Ambitious. And reckless. Deploying Pruning Constructs to both wings. Show me whether two hands can hold what broke my predecessors."*
  - `t=1850` **Quill:** *"We're breaking the prism walls! Stay with me, Chancellor — whatever we carry out of here, we carry together."*

#### **Mission 7a — `coop.07a` (Memory / Synthesis Branch): "The Weight of Names"** *(Act III · The Fifth Register)*
- **Scenario / Biome:** `coop_07a_highland_threshold` (`highland_canal`)
- **Pairing:** P1 `earthans` (*General Han Rui & Archivist Ye — Siege Line & High-Ground Edicts*) + P2 `choir` (*Mother Thistle & the Understory — Flanking Brood & Canopy Surge*)
- **Enemies (2 AI, `hard`):** `rorgh` + `unwritten` (*The Curator's Pruning Guard*)
- **Story:** At the monumental causeways before the Long Garden's Inner Sanctum, the Curator unleashes echoes of the First Gardeners' defenders. Han Rui's porcelain siege line and Mother Thistle's living tide — enemies at Mission 1's Ashfall, uneasy allies at the Drowned Truce — now fight as one practiced fist, forcing open the Gate of the Sanctum.
- **Objectives:**
  1. `break_threshold` (Primary, `destroy_enemy_headquarters`): Destroy the Curator's Twin Threshold Citadels.
  2. `hold_gate` (Primary, `capture`, `requireBothPlayers: true`, `targetTicks: 220`): Hold the Inner Sanctum Gate together so the coalition fleet can enter.
  3. `bonus_arbiters` (Secondary, `boss`, `unitType: "rorgh.weaver"`, `targetCount: 2`): Destroy both Threshold Arbiter Weavers.
- **Next Mission:** `coop.08`
- **Key Story Dialogue Beats:**
  - `t=0` **the Curator:** *"The First Gardeners built this causeway so grief would never enter the Garden again. Why do you march uphill carrying so much sorrow?"*
  - `t=160` **Archivist Ye:** *"Because grief is just memory that refuses to lie about what mattered. Open the gate, Curator."*
  - `t=340` **Mother Thistle:** *"Remember the flooded bridge, General Han? You held your ground for an archive; today I bring the whole forest behind your cannons."*
  - `t=520` **General Han Rui:** *"Dragon Cannons bracing on the upper terrace! Understory, lay Bloom down the central canal — we break them on three!"*
  - `t=1200` **the Understory:** *"May I advance the northern brood through your flank, General?"*
  - `t=1340` **General Han Rui:** *"You asked before cutting. Yes, Understory — tear them open."*

#### **Mission 7b — `coop.07b` (Margin Branch): "The Unpruned Tide"** *(Act III · The Fifth Register)*
- **Scenario / Biome:** `coop_07b_drowned_threshold` (`drowned_terrace`)
- **Pairing:** P1 `rorgh` (*Cantor Ilun & the First Voice — Procession Anchors & Shield Line*) + P2 `unwritten` (*Quill & the Draughtsman — Freed Margin Echoes & Surgical Strikes*)
- **Enemies (2 AI, `hard`):** `earthans` + `choir` (*Curator Archive Projections*)
- **Story:** The freed Margin timelines surge across the Threshold lagoons like a storm tide. The Curator tries to collapse the islands into a single dry slab of certainty before the Quiet breaches the star Hearth. Cantor Ilun weaves Rorgh Procession fields to give Quill's shimmering Margin armies solid ground — Communion holding Possibility steady so it neither scatters nor harms the living.
- **Objectives:**
  1. `escort_draughtsman` (Primary, `escort`, `assignedPlayerSlot: 1`, `unitType: "unwritten.surveyor"`, `failOnLoss: true`): Guide the Draughtsman's Surveyor to the Tidal Threshold.
  2. `break_threshold` (Primary, `destroy_enemy_headquarters`): Shatter both Curator Archive Projections.
  3. `hold_lagoon` (Secondary, `capture`, `requireBothPlayers: true`, `targetTicks: 200`): Hold the Central Lagoon Shrine together to stabilize the freed timelines.
- **Next Mission:** `coop.08`
- **Key Story Dialogue Beats:**
  - `t=0` **the Curator:** *"Unchecked possibility dissolves every shore it touches, Draughtsman. Look at the lagoons — they are already forgetting their own depth."*
  - `t=170` **Cantor Ilun:** *"Then let Communion be the shoreline! Quill, keep your Echoes inside my Procession fields — we'll hold you actual while you cross!"*
  - `t=350` **Quill:** *"From Platform Theta to here... I never thought I'd trust a Rorgh beacon with my whole existence."*
  - `t=520` **the First Voice:** *"Trust is never finished, little scout. It is practiced one tide at a time."*
  - `t=1300` **the Draughtsman:** *"The projections are collapsing! Break their anchor bastions and the Inner Sanctum opens to all four peoples!"*

#### **Mission 8 — `coop.08` (Grand Co-op Finale): "What Shall We Try Next?"** *(Act III · The Fifth Register)*
- **Scenario / Biome:** `coop_08_long_garden_heart` (`ninefold_sanctum`)
- **Pairing:** **PLAYER-CHOSEN COALITION PAIR** (`allowRaceChoice: true`, default P1 `earthans` + P2 `unwritten`, any race selectable by Host & Partner!)
- **Enemies (2 AI, `hard`):** `rorgh` + `unwritten` (*The Curator's Final Harvest*)
- **Story:** The Heart of the Long Garden. All four Registers hum around the dying star Hearth, while the Quiet presses against the outer glass like winter night. Every surviving leader from all four peoples joins the shared channel. The Curator stands between the twin allied Sanctums and the Fifth Register Spire — no longer threatening, only exhausted and afraid that letting go of its single-line certainty will doom everyone. Together, BOTH commanders must hold the Fifth Register Spire while breaking the Old Summons Bastions — rewriting the Curator's core question into a permanent, imperfect, shared future.
- **Objectives:**
  1. `fifth_register_spire` (Primary, `capture`, `requireBothPlayers: true`, `targetTicks: 280`): Hold the **Fifth Register Spire** together (both commanders simultaneously present) to rewrite the Curator's directive.
  2. `break_old_summons` (Primary, `destroy_enemy_headquarters`): Shatter both Old-Summons Bastions locking the four Registers apart.
  3. `boss_harvesters` (Secondary, `boss`, `unitType: "rorgh.weaver"`, `targetCount: 2`): Defeat the Curator's Twin Harvest Arbiters.
  4. `hold_coalition` (Secondary, `kill_enemy_units`, `targetCount: 18`): Break 18 Final Harvest guardians so all four Registers stay open.
- **`failOnHeadquartersLoss: true`**
- **Three Co-op Endings (Outcomes):**
  1. **`fifth_register_true`** *(requires `["boss_harvesters", "hold_coalition"]`)* — **"The Fifth Register (True Co-op Ending)"**: *"All four voices held the Spire without silencing each other. Memory keeps the dead's promises; Succession tends the living canopy; Communion offers welcome without chains; Possibility leaves tomorrow unsealed. The Quiet does not vanish, yet it ceases to annihilate. At the center of the Hearthline, the Curator retires its Summons and asks its new question: 'What shall we try next?'"*
  2. **`unfinished_accord`** *(requires `["hold_coalition"]`)* — **"The Unfinished Accord"**: *"The Old Summons shatter and the Fifth Register takes root. Scars remain between the four fleets, and the Curator watches warily from the quiet glass — yet the bond forged by two commanders becomes the living charter of the Hearthline."*
  3. **`costly_dawn`** *(requires `[]`)* — **"A Costly Dawn"**: *"The Harvest is broken at heavy cost. The Quiet still prowls the outer rings, and the four peoples face an uncertain dawn — no longer alone, no longer forced into one voice, free at last to argue over tomorrow."*
- **Key Story Dialogue Beats:**
  - `t=0` **the Curator:** *"Here we stand at the last draft. You brought two banners, four peoples, and a thousand contradictions. Do you truly believe this chorus will not tear itself apart the moment I let go?"*
  - `t=180` **Chancellor Wen Sora:** *"We probably will argue for the next ten centuries, Curator. That's what living civilizations do."*
  - `t=360` **Mother Thistle:** *"Better a noisy forest than a silent museum. Both commanders — push for the Fifth Register Spire!"*
  - `t=560` **the First Voice:** *"Memory, Succession, Communion, Possibility — none of us can hold the Spire alone. Stand in the circle together!"*
  - `t=950` **the Understory:** *"I am asking permission to bloom across the center bridge. Hold the flanks — I will shield your crossing."*
  - `t=1400` **Cantor Ilun:** *"The Harvest Arbiters are emerging from both bastions! Don't let them sever our lines!"*
  - `t=1900` **Quill:** *"Look at the glass, Curator! The Quiet stopped advancing where their two banners overlap! It wasn't certainty that held it back — it was company!"*
  - `t=2400` **the Curator:** *"...One may pass. No. That line is broken. ...What shall we try next?"*

---

## 2. Architecture & File-by-File Plan

### 2.1 Simulation & Campaign Data (`sim/Vibecraft.Sim` + `data/campaign/`)

1. **`sim/Vibecraft.Sim/Match/CampaignMission.cs`** *(Backwards-compatible extensions)*:
   - Extend `CampaignObjectiveDefinition` with optional trailing parameters (default values preserve 100% compatibility with existing callers):
     - `bool RequireBothPlayers = false`
     - `int? AssignedPlayerSlot = null`
   - Extend `CampaignMissionDefinition` with optional trailing parameters:
     - `string? AllyRaceId = null`
     - `string? EnemyRace2 = null`
     - `int? AllyStartingLoam = null`
     - `int? AllyStartingLumen = null`
     - `IReadOnlyList<string>? AllyStartingUnits = null`
     - `IReadOnlyList<string>? Enemy2StartingUnits = null`
     - `bool AllowRaceChoice = false`
     - `string? ActLabel = null`
     - `string? StoryRecap = null`
     - `string? Commander1Role = null`
     - `string? Commander2Role = null`
     - Computed property `public bool IsCoop => !string.IsNullOrWhiteSpace(AllyRaceId);`
   - Add overload `CreatePlayerSetups(MatchScenario scenario, string? p1RaceOverride = null, string? p2RaceOverride = null)`:
     - When `!IsCoop`: delegates to existing solo setup logic unchanged.
     - When `IsCoop`:
       - Total slots = `2 + EnemyAiCount` (must fit `scenario.Starts.Count`).
       - `setups[0]`: `PlayerId = 0`, `RaceId = p1RaceOverride ?? RaceId`, `StartSlot = starts[0].Slot`, `TeamId = 0`, `StartingUnits = PlayerStartingUnits` (only if race matches `RaceId`, otherwise empty/default when overridden on `coop.08` or matching race-appropriate starting squad!), `StartingLoam = PlayerStartingLoam`, `StartingLumen = PlayerStartingLumen`.
       - `setups[1]`: `PlayerId = 1`, `RaceId = p2RaceOverride ?? AllyRaceId!`, `StartSlot = starts[1].Slot`, `TeamId = 0`, `StartingUnits = AllyStartingUnits` (if race matches `AllyRaceId`), `StartingLoam = AllyStartingLoam ?? PlayerStartingLoam`, `StartingLumen = AllyStartingLumen ?? PlayerStartingLumen`.
       - `setups[2..total-1]`: `PlayerId = slot`, `RaceId = (slot == 3 && !string.IsNullOrWhiteSpace(EnemyRace2)) ? EnemyRace2! : EnemyRace`, `StartSlot = starts[slot].Slot`, `TeamId = 1`, `StartingUnits = (slot == 3 && Enemy2StartingUnits is { Count: > 0 }) ? Enemy2StartingUnits : EnemyStartingUnits`.
     - **Important detail for `coop.08` (`AllowRaceChoice == true`):** Provide a small helper `DefaultCoopFinaleStartingUnits(string raceId)` returning a balanced ~7-unit starting task force for whichever race P1 or P2 chooses (`earthans`, `choir`, `rorgh`, `unwritten`), so picking any combination of the 4 races on Mission 8 starts with a strong, valid, fun coalition army!
   - Extend `CampaignCatalog`:
     - Keep `LoadFromDataRoot(dataRoot, matchCatalog, matchLibrary)` loading `data/campaign/poc_campaign.json` completely unchanged!
     - Add `public static CoopCampaignCatalog LoadCoopFromDataRoot(string dataRoot, MatchCatalog matchCatalog, MatchLibrary matchLibrary)` (or new class **`sim/Vibecraft.Sim/Match/CoopCampaignCatalog.cs`**) that:
       1. Loads all `data/campaign/coop_scenarios/*.json` via `MatchScenario.LoadFromFile(file, dataRoot)`, validates terrestrial connectivity (`ValidateTerrestrialConnectivity(table)`), and verifies HQ placement for all starts!
       2. Parses `data/campaign/coop_campaign.json` using the shared JSON parser helpers (allowing `"group": "coop"`, `"act"`, `"storyRecap"`, `"commander1Role"`, `"commander2Role"`, `"allyRace"`, `"enemyRace2"`, `"allowRaceChoice"`, `"startingResources.allyLoam/allyLumen"`, `"startingForces.ally/enemy2"`, objective `"requireBothPlayers"` / `"assignedPlayerSlot"`, trigger owners `"player"`, `"player1"`, `"ally"`, `"enemy"`, `"enemy2"`, spawns `"player_base"`, `"ally_base"`, `"enemy_base"`, `"enemy2_base"`, `"center"`).
       3. Exposes `CampaignCatalog Catalog` (for reusing `CampaignProgress`!) + `IReadOnlyDictionary<string, MatchScenario> Scenarios` + `MatchScenario GetScenario(string id)` (checks co-op scenarios first, falls back to `matchLibrary.GetScenario(id)`).
   - Extend `CampaignMissionState`:
     - Constructor: `public CampaignMissionState(CampaignMissionDefinition mission, MatchSimulation match, int humanPlayerId = 0, IReadOnlyList<int>? alliedPlayerIds = null)`
     - `_alliedPlayerIds` defaults to `new[] { humanPlayerId }`.
     - `public IReadOnlyList<CampaignDialogueLine> DialogueHistory => _dialogueHistory;` (appends every timed & triggered dialogue line so players can review story dialogue in a collapsible transmission log!).
     - **Co-op Defeat Logic:**
       - Allied team is defeated only when **all** players in `_alliedPlayerIds` are eliminated (so in 2P co-op, if one commander is beaten down, their partner can still fight on or help them rebuild — and in solo, `_alliedPlayerIds` has length 1 so behavior is 100% unchanged!).
       - When `_mission.FailOnHeadquartersLoss`: defeat if **no** allied player has an alive Headquarters (`!_match.Buildings.Any(b => b.IsAlive && IsAlliedPlayer(b.OwnerId) && b.Definition.Role == BuildingRole.Headquarters)`).
     - **Co-op Capture Logic (`UpdateCaptureObjective`):**
       - Counts alive non-echo units per allied player in `region`.
       - When `definition.RequireBothPlayers && _alliedPlayerIds.Count >= 2`: advances only when `hostileUnits == 0` AND **every** allied player has `>= 1` alive non-echo unit inside `region`! Status shows clearly: e.g. `"Both commanders holding (120/280)"` vs `"Need both commanders (P1 ✓, P2 —)"`.
       - When `!definition.RequireBothPlayers`: advances when `hostileUnits == 0` and total allied units `>= requiredUnits`.
     - **Co-op Escort Logic (`UpdateEscortObjective`):**
       - If `definition.AssignedPlayerSlot is int slot && slot < _alliedPlayerIds.Count`, tracks units owned by `_alliedPlayerIds[slot]`; otherwise tracks any allied player's units matching `UnitTypeId`.
     - **Co-op Trigger Ownership & Spawns:**
       - `RegionHasWatcherUnit`: `watcher == "player"` matches any allied player; `watcher == "player0"` matches `_alliedPlayerIds[0]`; `watcher == "player1"` / `"ally"` matches `_alliedPlayerIds[1]`; `watcher == "enemy"` matches any hostile player.
       - `ResolveActionOwnerId`: `"player"` / `"player0"` -> `_alliedPlayerIds[0]`; `"player1"` / `"ally"` -> `_alliedPlayerIds[Math.Min(1, _alliedPlayerIds.Count - 1)]`; `"enemy"` -> first hostile player; `"enemy2"` -> second hostile player (or first if only 1).
       - `ResolveSpawnPoint`: supports `"player_base"` (P0 HQ), `"ally_base"` (P1 HQ), `"enemy_base"` (first enemy HQ), `"enemy2_base"` (second enemy HQ), `"center"`, or explicit `[x, y]`.

2. **Bespoke Co-op Maps & Data (`data/campaign/`)**:
   - `data/campaign/coop_campaign.json` — All 10 missions (`coop.01`, `coop.02`, `coop.03`, `coop.04a`, `coop.04b`, `coop.05`, `coop.06`, `coop.07a`, `coop.07b`, `coop.08`) with rich briefings, recaps, commander roles, 6–10 dialogue beats each, objectives, triggers, and branching outcomes!
   - `data/campaign/coop_scenarios/coop_01_drowned_oath.json` .. `coop_08_long_garden_heart.json` (10 files)
   - `data/campaign/coop_maps/coop_01_drowned_oath.txt` + `.elev.txt` .. `coop_08_long_garden_heart.txt` + `.elev.txt` (10 terrain maps + 10 elevation maps, dimensions `44×28` to `48×32`, 4 clean land starts for P1, P2, Enemy 1, Enemy 2, plenty of Loam/Lumen nodes per base + central expansions, watchtowers, destructible rocks, water/bridge/elevation terrain!).
   - **Map Validity Checklist (CRITICAL — test automatically in `CoopCampaignTests`):**
     - Every start location sits on flat same-elevation `Land` (`.`) with enough clear 5×5 land around it for Headquarters + starting workers + starting forces (`CanPlaceBuilding` succeeds and `FindSpawnPoint` succeeds for every starting unit!).
     - Every resource node, watchtower, and destructible sits on `Land` (`.`) and is Terrestrial-reachable from `starts[0]`.
     - Every objective region center and trigger spawn point lies within map bounds and on valid passable terrain.
     - Map file paths in `coop_scenarios/*.json` are relative to `dataRoot` (e.g. `"campaign/coop_maps/coop_01_drowned_oath.txt"`).

---

### 2.2 Multiplayer Protocol & Session Layer (`net/Vibecraft.Net`)

1. **`Protocol/NetMessages.cs`** *(Backwards-compatible additions)*:
   - Add message kind constants in `NetMessageKinds`:
     - `CoopProgressSync = "coop_progress"`
     - `CoopMissionResult = "coop_result"`
     - `TacticalPing = "tactical_ping"`
   - Add DTOs:
     - `CoopProgressSyncMessage(string SelectedMissionId, string[] CompletedMissionIds, Dictionary<string, string> MissionOutcomes, string? DifficultyOverride, bool AllowAiPartner)`
     - `CoopMissionResultMessage(string MissionId, bool IsVictory, string? OutcomeId, string? OutcomeName, string? OutcomeDescription, string? NextMissionId)`
     - `TacticalPingMessage(int SenderPlayerId, string SenderName, float X, float Y, string Kind)` (`Kind`: `"alert"`, `"attack"`, `"defend"`, `"rally"`)
   - Extend `MatchParticipantDto` with optional trailing fields (default `null` so existing tests/messages stay 100% compatible):
     - `string[]? StartingUnits = null`
     - `int? StartingLoam = null`
     - `int? StartingLumen = null`
   - Extend `MatchStartMessage` with optional trailing field:
     - `string? CoopMissionId = null`

2. **`Session/LobbyModels.cs`**:
   - Add `LobbyPresetKind.CoopCampaign`.
   - Add optional fields on `RoomSettings`:
     - `public string? CoopMissionId { get; set; }`
     - `public string? CoopDifficultyOverride { get; set; }`
     - `public bool AllowAiPartner { get; set; }`
   - In `LobbyPresets.ApplyPreset` and `LobbyValidator.ValidateForStart`:
     - When `Preset == LobbyPresetKind.CoopCampaign`:
       - Enforces exactly 4 slots (Slot 0 = Host Team 0, Slot 1 = Partner Human or AI-Partner Team 0, Slot 2 = Enemy AI 1 Team 1, Slot 3 = Enemy AI 2 Team 1).
       - Locks races to `mission.RaceId`, `mission.AllyRaceId`, `mission.EnemyRace`, `mission.EnemyRace2 ?? mission.EnemyRace` EXCEPT when `mission.AllowRaceChoice == true` (`coop.08`), where Host and Partner may freely pick any of the 4 races!
       - Validates that either Partner Slot 1 is a connected Ready Human OR `AllowAiPartner == true` (in which case Slot 1 becomes an allied `Ai` co-commander!).

3. **`Session/SessionEvents.cs`**:
   - Add `CoopProgressSyncedEvent(CoopProgressSyncMessage Progress)`
   - Add `CoopMissionCompletedEvent(CoopMissionResultMessage Result)`
   - Add `TacticalPingReceivedEvent(TacticalPingMessage Ping)`

4. **`Session/MultiplayerHostSession.cs` & `Session/MultiplayerClientSession.cs`**:
   - Add optional `CoopCampaignCatalog? coopCatalog = null` and `CampaignProgress? coopProgress = null` constructor parameters (default `null` — zero breaking changes!).
   - Host methods:
     - `bool SelectCoopMission(string missionId, out string error)` — validates unlock (or allows replaying any unlocked/completed mission), configures the 4 co-op lobby slots (P0 Host, P1 Partner/Open or AI, P2 Enemy 1, P3 Enemy 2), sets `Lobby.Settings.CoopMissionId = missionId`, `Lobby.Settings.ScenarioId = mission.ScenarioId`, broadcasts `LobbyStateMessage` + `CoopProgressSyncMessage`!
     - `void SetCoopOptions(bool? allowAiPartner, string? difficultyOverride)`
     - `void SendTacticalPing(float x, float y, string kind = "alert")` (broadcasts to all allied peers + enqueues local event)
     - `bool ReturnToLobbyForNextMission(string? nextMissionId)` — cleanly resets match running state back into the active connected room (keeping all peer TCP/mTLS connections alive!) and selects `nextMissionId` so friends immediately brief and launch the next chapter!
   - Client methods:
     - `void SendTacticalPing(float x, float y, string kind = "alert")`
     - Exposes `public CampaignMissionState? CampaignState => _campaignState;` and `public CoopProgressSyncMessage? LastCoopProgress { get; private set; }` on both Host and Client!
   - **Authoritative Co-op Match Lifecycle:**
     - In `MultiplayerHostSession.TryStartMatch`: when `Lobby.Settings.CoopMissionId` is set, looks up `mission` and co-op `scenario` from `_coopCatalog`, calls `mission.CreatePlayerSetups(scenario, p1Race, p2Race)`, builds `MatchSimulation`, attaches `CampaignMissionState(mission, sim, humanPlayerId: 0, alliedPlayerIds: new[] { 0, 1 })`, builds AI controllers for Enemy 1 & Enemy 2 (and Slot 1 if AI Partner), and broadcasts `MatchStartMessage(..., CoopMissionId: mission.Id)`!
     - In `MultiplayerHostSession.StepAuthoritativeTick`: stops ticking once `_campaignState?.IsDecided == true` (or `sim.Outcome != Ongoing`); on decision, computes `CoopMissionResultMessage`, updates `_coopProgress` (`MarkCompleted`, `RecordOutcome`, `LastSelectedMissionId`), broadcasts `CoopMissionResultMessage`, and enqueues `CoopMissionCompletedEvent`!
     - In `MultiplayerClientSession.HandleMatchStart` & `HandleCatchUp`: when `start.CoopMissionId` is set, resolves `mission` + co-op `scenario` from `_coopCatalog`, constructs `MatchSimulation` with the exact `PlayerSetup`s (including `StartingUnits`/`StartingLoam`/`StartingLumen`), attaches `new CampaignMissionState(mission, sim, humanPlayerId: 0, alliedPlayerIds: new[] { 0, 1 })`, and fast-forwards identically on catch-up!
     - **Reconnect Catch-Up Guarantee:** Because `CampaignMissionState` registers via `sim.RegisterPostTickHook(Update)` BEFORE tick 0 runs, replaying the sealed command history `0..CurrentTick` reproduces every scripted wave, region trigger, objective counter, dialogue beat, and `DeterminismHash()` bit-for-bit!
     - Note on AI tuning in Co-op Campaign: use `EconomyBot` with `enableMicro: false, enableOpeningOverrides: false` (matching solo `CampaignPlaytestRunner` stability) OR fair difficulty cadence (`Easy`/`Normal`/`Hard`) so enemy AI bots build, defend, and attack reliably without overwhelming players on Act I!

---

### 2.3 Client UI, Story Presentation & Battle Wiring (`client/Vibecraft.Client`)

1. **`WorldShaders.cs`**:
   - Update `ResolveBiomeId` to handle `coop_*` IDs cleanly:
     - `coop_01_*` / `coop_07b_*` -> `"drowned_terrace"`
     - `coop_02_*` / `coop_06_*` -> `"glass_flats"`
     - `coop_03_*` / `coop_07a_*` -> `"highland_canal"`
     - `coop_04a_*` / `coop_04b_*` -> `"ember_basin"`
     - `coop_05_*` / `coop_08_*` -> `"ninefold_sanctum"`

2. **`UI/CoopCampaignView.cs` + `UI/CoopCampaignView.tscn`** *(New dedicated Hearthline-styled 2-Player Co-op Campaign Hub & Staging Room!)*:
   - Matches the 1280×720 Hearthline aesthetic (`UiPalette`, `GameFonts`, `HearthlineUi`, key-art backdrop).
   - **Header bar:**
     - `← MULTIPLAYER` (or `← LEAVE CO-OP ROOM`)
     - Title: `THE TWO-VOICE REGISTER — 2P CO-OP CAMPAIGN`
     - Progress badge: `X/10 Chapters · Branch: Accord/Cordon · Device ID: XXXXXXX`
   - **Left Panel (Act I / II / III Story Map & Mission Tree, x=28..428):**
     - Grouped clearly under **ACT I · Fracture & Necessity**, **ACT II · The Four Shadows**, and **ACT III · The Fifth Register**.
     - Shows unlock/completion/outcome state for all 10 chapters, visually highlighting the two branch pairs (`04a` vs `04b`, `07a` vs `07b`) and which path the duo took!
     - Host clicks any unlocked chapter to select it (synced live to Partner!); Partner sees the active chapter and can read any unlocked chapter's story chronicle.
   - **Middle Panel (Story Dossier & Twin Commanders, x=442..874):**
     - Chapter title, Act label, Biome/Map name, Narrative Story Recap & Mission Briefing (scrollable/wrapped cleanly).
     - **Twin Commander Cards** (side by side):
       - **Commander 1 (Host · Slot 1):** Character portrait (`PortraitIdForSpeaker`), Faction accent badge, Player Name, Commander Role (`"General Han Rui · Northern Causeway & Escort"`), Race picker (enabled on Mission `coop.08` Finale!).
       - **Commander 2 (Partner · Slot 2):** Character portrait, Faction accent badge, Connected Partner Name + Ping/Transport badge (or `AI Co-Commander` / `Waiting for Partner...`), Commander Role, Ready status pill, Race picker (enabled on Mission `coop.08`!).
     - Difficulty selector (`Mission Default` / `Easy` / `Normal` / `Hard`) + `Allow AI Partner` toggle.
   - **Right Panel (Connection Sharing & Co-op Chat, x=888..1252):**
     - When not yet in a room: `HOST CO-OP CAMPAIGN` button, `JOIN BY INVITE / FRIEND / LAN` input + button, Discovered LAN Co-op Rooms & Trusted Friends quick-join list!
     - When in a room: `COPY INVITE CODE` button (`vcraft1:...`), Partner connection status (`LAN` / `Direct` / `Relay` + RTT ms), and Lobby Chat box!
   - **Bottom Action Bar:**
     - Validation message on left.
     - Partner: `READY` / `UNREADY` toggle button.
     - Host: primary gold `LAUNCH CHAPTER` button!

3. **`UI/MultiplayerLobbyView.cs` & `UI/MainMenuView.cs`**:
   - In `MultiplayerLobbyView.cs`: add a prominent gold **`2P CO-OP CAMPAIGN`** header button that transitions directly into `CoopCampaignView`!
   - In `MainMenuView.cs`: update the `MULTIPLAYER` sub-label to `"Online PvP · Co-op PvE (up to 8p) · 2P Story Campaign"`. (Keep existing nav button layout and `RunUiSelfTest` 100% green!)

4. **`Main.cs` & `Main.Multiplayer.cs`**:
   - Add `ScreenMode.CoopCampaign`.
   - Load `_coopCampaignCatalog = CoopCampaignCatalog.LoadFromDataRoot(_dataRoot, _library.Catalog, _library)` and `_coopCampaignProgress = CampaignProgressStore.Load(ProjectSettings.GlobalizePath("user://coop_campaign_progress.json"))`.
   - Pass `_coopCampaignCatalog` and `_coopCampaignProgress` when constructing `MultiplayerHostSession` and `MultiplayerClientSession`.
   - In `StartOnlineBattle`: when `start.CoopMissionId` is set, wire `_campaignState = _mpHost?.CampaignState ?? _mpClient?.CampaignState` and `_activeCampaignMission = _campaignState?.Mission` so **all existing campaign HUD overlays (objectives list, progress bars, world capture/escort rings, dialogue speaker portrait banner, dialogue SFX)** work automatically for BOTH players!
   - **Upgrade `DrawCampaignOverlay` dialogue box in `Main.cs`** so rich co-op story dialogue wraps cleanly up to **3 lines** (height ~84px instead of 64px single-line truncation!), and add a toggleable **`Story Log (F7)`** drawer showing the last 8 lines of `_campaignState.DialogueHistory`!
   - **Tactical Co-op Pings:** `Alt + Right-Click` on the battlefield (or minimap) during an online match sends a `TacticalPingMessage` to your partner and renders a distinct bright pulsing **Partner Ping** ring + minimap flare (`P1/P2 Ping!`) with an audio cue!
   - **Co-op Victory / Debrief Overlay:** When `CoopMissionCompletedEvent` fires, display a clean Hearthline Story Debrief Card on screen with the Outcome Name, Narrative Epilogue text, Objectives summary, and buttons: **`NEXT CHAPTER →`** (Host, calls `ReturnToLobbyForNextMission(result.NextMissionId)` and opens `CoopCampaignView` with both peers still connected!) and **`RETURN TO CO-OP HUB`**.
   - **CLI Flags & Self-Test:**
     - `--coop-campaign`: opens `CoopCampaignView` and prints `Vibecraft coop-campaign: ok missions=10 acts=3`.
     - `--verify-coop-campaign`: runs an end-to-end headless Godot self-test verifying all 10 missions load, 2-player online co-op Host + Client connect, sync progress, launch `coop.01` (testing dialogue, objectives, triggers, tactical ping, identical `DeterminismHash()`, and `WorldView3D` rendering as P1), and verify branching progression (`coop.03` → `coop.04a`/`coop.04b` and `coop.08` endings), printing `Vibecraft coop-campaign selftest: ok ...`.

5. **Smoke Suite & Docs:**
   - Add `coop_campaign_hub` (`--coop-campaign`) and `coop_campaign_selftest` (`--verify-coop-campaign`) to `scripts/headless_smoke.sh`.
   - Document *The Two-Voice Register* 2-Player Co-op Campaign in `README.md` and `docs/30-story.md` (short co-op campaign note) / `docs/70-tech-architecture.md`.

---

## 3. Implementation Phases & Verification Gates

Execute strictly phase by phase, building and running tests after each phase:

1. **Phase 1 — Simulation Co-op Campaign Engine & Bespoke Data (`sim/Vibecraft.Sim` + `data/campaign/`)**
   - Extend `CampaignMission.cs` (`CampaignObjectiveDefinition`, `CampaignMissionDefinition`, `CampaignMissionState` co-op dual-player capture, escort slots, allied/enemy2 triggers, `DialogueHistory`).
   - Add `sim/Vibecraft.Sim/Match/CoopCampaignCatalog.cs`.
   - Author all 10 handcrafted co-op maps (`data/campaign/coop_maps/*.txt` + `.elev.txt`), 10 scenario JSONs (`data/campaign/coop_scenarios/*.json`), and the full richly written `data/campaign/coop_campaign.json`.
   - Write and pass `tests/Vibecraft.Sim.Tests/Match/CoopCampaignTests.cs` (validates every single map, HQ placement, terrestrial connectivity, starting units, objective/trigger schema, dual-player capture, branching graph, and 3 endings — AND confirms existing 31-mission `CampaignTests` stay 100% green!).

2. **Phase 2 — Multiplayer Co-op Campaign Sync (`net/Vibecraft.Net`)**
   - Add `CoopProgressSyncMessage`, `CoopMissionResultMessage`, `TacticalPingMessage`, `LobbyPresetKind.CoopCampaign`, and `MatchStartMessage.CoopMissionId` + starting force DTO fields.
   - Wire `CoopCampaignCatalog` + `CampaignMissionState` + `ReturnToLobbyForNextMission` into `MultiplayerHostSession` and `MultiplayerClientSession`.
   - Write and pass `tests/Vibecraft.Net.Tests/CoopCampaignOnlineTests.cs` (2P online co-op over `InMemoryPeerTransport` & real `TlsTcpPeerTransport`, identical `DeterminismHash()`, shared objectives/dialogue/pings, reconnect catch-up mid-mission, branch unlock sync, and `coop.08` Finale race choice + dual-player capture).

3. **Phase 3 — Client Co-op Campaign Hub, Dialogue Polish, Pings & Smoke (`client/Vibecraft.Client` + `scripts/` + `docs/`)**
   - Update `WorldShaders.cs` biome mapping for `coop_*`.
   - Build `UI/CoopCampaignView.cs` + `UI/CoopCampaignView.tscn`.
   - Wire `ScreenMode.CoopCampaign`, `Main.Multiplayer.cs`, `Main.cs` (multi-line dialogue wrapping, `F7` story log, `Alt+Right-Click` tactical pings, Victory/Debrief overlay with `NEXT CHAPTER →`, `--coop-campaign`, `--verify-coop-campaign`), and entry button in `MultiplayerLobbyView.cs`.
   - Update `scripts/headless_smoke.sh`, `README.md`, `docs/70-tech-architecture.md`.

4. **Phase 4 — Full Verification**
   - `./test.sh` (all `Vibecraft.Sim.Tests`, `Vibecraft.Ai.Tests`, and `Vibecraft.Net.Tests` — 0 failures!)
   - `dotnet build Vibecraft.sln -c Release --nologo` (**0 warnings, 0 errors**)
   - `./smoke.sh` (all existing smoke tests + `multiplayer_lobby` + `multiplayer_selftest` + `coop_campaign_hub` + `coop_campaign_selftest` + `Vibecraft.DataValidator` passing cleanly!)
