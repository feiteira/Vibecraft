# Vol. 2 — Unit & Campaign Character Visual Design Bible (46 Units + 13 Characters)

> **Lead Owner:** Lead Concept Artist (Units, Characters & Creatures)
> **Purpose:** Complete per-unit visual briefs ready to drop into `art_source/units/<race>/<slug>/spec.json` and drive OpenRouter Orthographic Model Sheets (`turnaround_sheet.png`), Selection Portraits (`portrait_master.png`), Command Icons (`icon_master.png`), and 3D glTF models.

---

## Global Readability Rules Across All 46 Units

1. **Zero Silhouette Collisions Within a Race:** Every unit inside a faction owns an unmistakable top-down/isometric silhouette shape (e.g., Earthans: cone hat worker vs. tall vertical banner vs. compact horizontal crossbow vs. wheeled twin-flame cart vs. bronze dragon barrel vs. four-legged jade mech).
2. **Scale Honesty (`radius` & `supply`):** Visual volume strictly scales with `poc_rosters.json` radius (`0.18` swarm -> `0.22` worker -> `0.30–0.38` medium/walker -> `0.48–0.55` massive/capital).
3. **Water & Signature Mechanical Tells:** Wading units have visible amphibious treads/stilts/webbed feet; Hover units have glowing repulsion skirts/rings; Aquatic units have dorsal fins/bioluminescent lateral lines; Air units have unmistakable sails, wings, or suspended hulls casting grounded drop-shadows; Detectors carry rotating optics, listening crests, or lantern-eyes.
4. **Portrait Consistency Contract:** Every unit portrait is a `1:1` head-and-shoulders (or prow/cockpit/crest for vehicles & beasts) bust generated using that unit's approved `turnaround_sheet.png` as OpenRouter `input_references[0]`.

---

## 1. EARTHANS — 11 Units (*Silk-and-Ceramic Futurism*)

*Shared Faction Style Anchor:* `art_source/_anchors/earthans/style_anchor.png` — Porcelain-white composite (`#EAE4D7`), imperial lacquer vermilion (`#B83227`), dark iron-ink alloy (`#242B35`), celadon jade (`#4E8C75`), brushed gold circuitry (`#D9A74A`), warm hearth-amber lantern glow (`#FFB84D`).

### 1.1 `earthans.artisan` — Artisan *(Worker | Terrestrial | r=0.22 | 5,000 tris budget)*
* **Visual Concept:** Agile diaspora field-craftsman in a lacquered bamboo-weave wide conical sun-hat reinforced with gold sensor rims, lightweight porcelain chest vest over indigo-slate utility robes, carrying a multi-tool jade-tipped mattock and a woven collapsible Loam/Lumen背-basket (pannier) that visibly fills with glowing jade soil or amber starlight canisters.
* **Silhouette Hook:** Wide conical hat + backpack pannier basket + angled mattock. *(During **Call the Banners / Militia**, the pannier drops and a folding lacquer buckler + short glaive unfold with an amber battle-seal glow.)*
* **Turnaround Sheet Panels:** Neutral A-Pose Front / Back (showing pannier harness) / Left Profile / Bust Close-Up / 35° Iso + Callouts (Loam Mattock, Lumen Canister, Militia Shield).
* **Selection Portrait:** Warm, earnest young technician smiling slightly beneath the wide lacquered conical hat's rim; brass caliper goggles pushed onto forehead; warm amber workshop glow reflecting off porcelain collar.
* **Team-Color (`Owner*`) & Rig Hooks:** Hat ribbon & waist sash (`OwnerPrimary`), pannier trim (`OwnerSecondary`); nodes `LegL`, `LegR`, `Muzzle` (tool tip), `Glow` (carry pack).

### 1.2 `earthans.banner_guard` — Banner Guard *(Melee / Standard Anchor | Terrestrial | r=0.24 | 5,000 tris budget)*
* **Visual Concept:** Frontline ceremonial shock-infantry clad in flared porcelain-white lamellar shoulder pauldrons, lacquer-red forearm vambraces, dark iron-ink greaves, and a face-framing ceramic kabuto/song-style open helm. Left arm locks an octagonal jade-inlaid buckler; right hand bears a towering **Standard Halberd** topped with a lotus-shaped gold finial and long vertical notched silk battle pennant.
* **Silhouette Hook:** Tallest vertical profile of all infantry (`1.6×` height with Standard pole) + broad lamellar shoulders + octagonal shield.
* **Turnaround Sheet Panels:** Front / Back (showing back-mounted Standard socket & lamellar spine) / Side Profile / Helmeted Bust / 35° Iso + Callout (Planted Standard with glowing lotus aura).
* **Selection Portrait:** Resolute veteran soldier seen from a slight low angle, porcelain cheek-guards catching warm amber light, scarred jaw, flowing team-colored silk banner rising behind left shoulder.
* **Ability & Rig Hooks:** `Rallying Cry` / planted Standard opens lotus finial with golden ground calligraphy ring; `LegL`, `LegR`, `Muzzle` (halberd), `Glow` (finial).

### 1.3 `earthans.repeater_crossbow` — Repeater Crossbow *(Ranged Core | Terrestrial | r=0.20 | 1,500 tris)*
* **Visual Concept:** Compact, crisp disciplined marksman wearing a fitted dark-slate gambeson with sleek ceramic chest-plate, asymmetrical right-shoulder recoil pad, low-profile plumed brimmed helm with single brass rangefinder monocle, wielding a heavy horizontal **Chu-ko-nu magazine-fed repeating crossbow** with top-mounted translucent jade bolt cassette and warm glowing gold string-rails.
* **Silhouette Hook:** Distinct wide **T-shape horizontal crossbow limbs** projecting forward + low hunched firing stance + stacked magazine box on top.
* **Turnaround Sheet Panels:** Front / Back (spare bolt quiver across lower back) / Side / Bust / 35° Iso + Callout (Repeater Crossbow top & side mechanism).
* **Selection Portrait:** Focused sharpshooter sighting down brass rangefinder monocle, warm amber reflection from bolt-rail illuminating porcelain cheek-guard and determined brow.
* **Team-Color & Rig Hooks:** Shoulder scarf & bolt-cassette stripe (`OwnerPrimary`); `LegL`, `LegR`, `Muzzle` (bow tip).

### 1.4 `earthans.firecart` — Firecart *(Anti-Swarm / Canopy Clearer | Wading | r=0.34 | 2,200 tris)*
* **Visual Concept:** Amphibious armored war-chariot / low-slung wheeled gun-carriage driven by a helmeted crew-operator perched behind a sloped lacquer-and-porcelain prow shield. Rides on **four oversized spoked bronze-rimmed amphibious paddle-wheels** built to churn through shallow water, mounting twin ribbed dragon-mouth hearthfire nozzles fed by pressurized amber ceramic fuel spheres at the rear.
* **Silhouette Hook:** Wide wheeled chariot chassis + twin flared dragon-nozzle flamethrowers + glowing amber rear fuel tanks + churning paddle-wheels.
* **Turnaround Sheet Panels:** Front / Back / Side (showing high water-clearance wheel axle) / Operator+Nozzle Close-Up / 35° Iso + Callout (Paddle-wheel treads & `Fireburst` nozzle flare).
* **Selection Portrait:** Goggled, soot-smudged Firecart gunner grinning behind a brass heat-visor, fiery amber glare from twin furnace nozzles reflected on red lacquer shield.
* **Water & Ability Tells:** Wheels kick bright shallow-water spray while wading (`+3` shallow water bonus visually shown via steam vents hissing around superheated nozzles); `Fireburst` emits a circular dragon-breath flame ring. Nodes: `Spin` (wheels), `Muzzle`, `Glow` (fuel spheres).

### 1.5 `earthans.dragon_cannon` — Dragon Cannon *(Siege | Terrestrial | r=0.45 | 2,800 tris)*
* **Visual Concept:** Monumental tracked-and-legged porcelain siege battery shaped like a stylized coiled ceremonial dragon crouched on heavy folding bronze hydraulic recoil spades. Its massive tapered jade-and-lacquer barrel is ringed with gold accelerator coils and crowned with sculpted porcelain dragon horns; when using **`Brace`**, four armored jade-inlaid stabilization spades slam down into the earth and outer barrel plates flare open.
* **Silhouette Hook:** Huge long cannon barrel dominating top-down footprint + horned muzzle shroud + heavy folding stabilizer legs.
* **Turnaround Sheet Panels:** Front / Back (breech loader & ammo drum) / Side (standard vs. Braced stance!) / Dragon-Muzzle Close-Up / 35° Iso.
* **Selection Portrait:** Stoic artillery commander wearing heavy ceramic acoustic ear-guards inside the cannon's open armored cupola, amber targeting telemetry glowing across the lens visor, massive dragon-barrel silhouette behind.
* **Ability & Rig Hooks:** `Brace` lowers chassis and opens stabilizer legs + golden defensive ring; `Muzzle` (heavy recoil slide), `Glow` (coil rings).

### 1.6 `earthans.sky_lantern` — Sky Lantern *(Transport / Heal | Air | r=0.38 | 2,000 tris)*
* **Visual Concept:** Graceful ceremonial airship-medevac shaped like an armored, ribbed **octagonal Kongming sky lantern** suspended above a slung porcelain-and-teak passenger gondola (`transportCapacity: 4`). Translucent amber-gold silk-composite balloon panels glow softly from within an internal hearthfire core; underside features a brass lotus-emitter that streams warm healing motes (`Lantern Mend`) down to injured allies.
* **Silhouette Hook:** Tall glowing octagonal lantern dome + suspended slatted transport gondola below + four delicate tail-streamer ribbons.
* **Turnaround Sheet Panels:** Front / Back / Side / Top-Down (octagonal roof seal) / Gondola & Pilot Bust / 35° Iso.
* **Selection Portrait:** Calm field medic-pilot in white porcelain flight cap and amber-tinted goggles peering from the lantern's lit cockpit window, soft golden medical lantern aura glowing behind.
* **Team-Color & Rig Hooks:** Upper lantern rib banners & trailing silk ribbons (`OwnerPrimary`); `Spin` (internal hearth turbine), `Glow` (lantern core), `Muzzle` (ventral heal beam).

### 1.7 `earthans.jade_ox` — Jade Ox *(Heavy Walker | Massive | Terrestrial | r=0.42 | 3,400 tris)*
* **Visual Concept:** Towering quadruped/heavy bipedal armored siege-mech inspired by carved imperial guardian oxen and heavy field-crane walkers. Massive emerald-jade composite armor plates bolted over dark iron-ink hydraulic pistons, sweeping forward-curved gilded ceramic ox-horns mounted on an armored cockpit brow, and heavy twin seismic ram-fists / short-range shock hammers for close armored brawling.
* **Silhouette Hook:** Broad hunched bull-like shoulders + unmistakable curved golden ox-horns + chunky glowing jade chest core + stomping pillar legs.
* **Turnaround Sheet Panels:** Front / Back (vented hearth-furnace exhaust stacks) / Side / Head & Cockpit Bust / 35° Iso + Callout (Horned prow & Hydraulic Piston detail).
* **Selection Portrait:** Veteran mech-pilot framed inside the dimly lit jade-glass cockpit slit, warm gold HUD calligraphy reflecting on face, massive curved ox-horn visible just outside the armored canopy.
* **Team-Color & Rig Hooks:** Shoulder heraldic banners & horn-base lacquer collars (`OwnerPrimary`); `LegL`, `LegR`, `Glow` (chest hearth core), `Muzzle` (ram fists).

### 1.8 `earthans.sky_kite` — Sky Kite *(Air Control | Air | r=0.34 | 2,100 tris)*
* **Visual Concept:** Sleek high-speed interceptor craft modeled after a swallow-tailed imperial war kite — stretched tensioned silk-composite delta wings framed by articulated gold-and-lacquer struts, narrow needle-nosed porcelain fuselage housing a prone fighter pilot, twin wingtip repeater-bolt pods, and dual fluttering silk stabilizer tails that stream in flight.
* **Silhouette Hook:** Sharp swallow-tail crescent delta-wing silhouette (immediately distinct from the round Sky Lantern and massive Dragon Junk!).
* **Turnaround Sheet Panels:** Top-Down (crucial primary RTS read!) / Front / Side / Rear Thruster / Pilot Bust / 35° Iso.
* **Selection Portrait:** Razor-focused interceptor pilot in streamlined lacquer-red flight helmet with gold reflective visor and trailing silk scarf, windswept clouds and kite-wing struts behind.
* **Team-Color & Rig Hooks:** Wing sail panels & twin tail streamers (`OwnerPrimary`); `WingL`, `WingR` (subtle bank/flex), `Muzzle` (twin wing pods), `Glow` (rear amber jet).

### 1.9 `earthans.augur` — Augur *(Detection / Caster | Terrestrial | r=0.24 | 1,900 tris)*
* **Visual Concept:** Scholar-navigator and battlefield sensor specialist in flowing layered ceramic-trimmed ink-and-ivory robes, wearing a tall crown-like **rotating brass-and-jade armillary astrolabe collar** floating behind their head and carrying a tall divination staff topped with spinning concentric sighting rings.
* **Silhouette Hook:** Floating concentric golden armillary ring halo behind shoulders + tall divination staff + flowing asymmetric scholar cloak.
* **Turnaround Sheet Panels:** Front / Back / Side / Bust Close-Up / 35° Iso + Callout (Armillary Staff & `Farsight`/`Oathmark` seal glyph).
* **Selection Portrait:** Keen-eyed middle-aged strategist-scholar with gold geometric lenses perched on bridge of nose, glowing jade astrolabe rings rotating softly behind their shoulders, serene analytical gaze.
* **Ability & Rig Hooks:** Detector eye pulse; `Farsight` expands a massive golden star-chart projection ring; `Oathmark` stamps a vermilion calligraphy seal above the target. Nodes: `LegL`, `LegR`, `Spin` (armillary ring), `SpinInner`, `Glow`.

### 1.10 `earthans.dragon_junk` — Dragon Junk *(Capital Ship | Massive | Air | r=0.55 | 4,400 tris)*
* **Visual Concept:** Majestic flying flagship patterned after an armored celestial treasure-junk — sculpted porcelain-and-vermilion upturned dragon-prow hull, three tiered slatted battened solar-silk sails rigged along cantilevered gold masts, suspended hearthfire levitation braziers beneath the keel, and broadside dragon-cannon turrets gleaming along tiered pagoda upper decks.
* **Silhouette Hook:** Massive elongated ship hull + three dramatic fanned ribbed battened sails + towering ornate dragon figurehead bow.
* **Turnaround Sheet Panels:** Top-Down / Side Elevation (full majesty of tiered sails & pagoda stern!) / Front Bow / Rear Stern / Bridge Commander Portrait / 35° Iso.
* **Selection Portrait:** Dignified fleet admiral on an open lacquered sky-bridge, wind catching gold-embroidered collar, glowing ribbed silk sails and golden clouds stretching out behind.
* **Team-Color & Rig Hooks:** Battened sail panels & bow crest banners (`OwnerPrimary`), hull lacquer striping (`OwnerSecondary`); `Spin` (ventral levitation turbines), `Glow` (braziers), `Muzzle` (broadside turrets).

### 1.11 `earthans.censor` — Censor *(Sniper / Stealth Specialist | Terrestrial | r=0.26 | 1,900 tris)*
* **Visual Concept:** Covert Concord intelligence operative draped in a matte obsidian-slate optical-weave cloak lined with shimmering iridescent lacquer scales (`Censor Veil`), wearing a smooth featureless white porcelain half-mask with a glowing jade slit-optic, carrying an extra-long folding **ceramic rail-longrifle** and a waist-mounted brass **EMP Resonance Bell** (`EMP Pulse`).
* **Silhouette Hook:** Ultra-long sniper rifle silhouette + swept asymmetrical stealth cloak + tall smooth porcelain mask.
* **Turnaround Sheet Panels:** Front / Back (optical cloak & EMP canister) / Side / Masked Bust / 35° Iso + Callout (Longrifle & EMP Bell).
* **Selection Portrait:** Enigmatic porcelain half-mask reflecting cold cyan-jade optic glow, dark collared stealth hood pulled high, crisp laser range-reticle glinting off rifle scope in foreground.
* **Ability & Rig Hooks:** `Censor Veil` shifts material into translucent shimmer with faint gold circuit outlines; `EMP Pulse` rings a bright jade-blue shockwave disrupting Rorgh Lattice links. Nodes: `LegL`, `LegR`, `Muzzle`, `Glow`.

---

## 2. CHOIR — 13 Units (*Bioluminescent Multispecies Biosphere*)

*Shared Faction Style Anchor:* `art_source/_anchors/choir/style_anchor.png` — Deep heartwood bark (`#3B2E26`), living canopy moss (`#3F7347`), polished bone/chitin ivory (`#D8CEB8`), porous reef coral (`#C96A4B`), Understory mint-emerald mycelium glow (`#5BE8A8`). **Every unit is a dignified intelligent animal partner wearing symbiotic fungal/botanical gear — never mindless horror!**

### 2.1 `choir.forager` — Forager *(Worker | Terrestrial | r=0.22 | 1,200 tris)*
* **Visual Concept:** Clever, nimble **giant badger-pangolin / corvid-tended burrowing marsupial** hybrid (stocky agile quadruped-semi-biped with expressive dark eyes, articulated digging foreclaws, woven root-wicker saddlebags, and a small glowing turquoise lichen-cap symbiont perched cheerfully behind its ears acting as its Understory transceiver).
* **Silhouette Hook:** Compact rounded hunched gatherer body + oversized twin woven seed-pannier baskets + glowing antenna-mushroom crest.
* **Turnaround Sheet Panels:** Front / Back / Side / Expressive Face & Symbiont Close-Up / 35° Iso.
* **Selection Portrait:** Alert, intelligent whiskered badger-creature face with delicate glowing mint mycelium filaments woven neatly around a wooden ear-cuff, warm dappled forest light and drifting spores.
* **Team-Color & Rig Hooks:** Woven saddle-cloth & painted gourd baskets (`OwnerPrimary`); `LegL`, `LegR`, `Glow` (symbiont crest).

### 2.2 `choir.wolfpack` — Wolfpack *(Melee Swarm | Terrestrial | r=0.20 | 1,400 tris)*
* **Visual Concept:** Sleek, athletic timber-wolf warrior (depicted as an agile lead runner or tight pair silhouette) with dark forest-slate fur streaked with mossy silver, wearing a minimalist braided-vine collar inlaid with a glowing mint Understory throat-chime (resonates during `Terrifying Howl`), and natural chitin-armored foreleg bracers grown by symbiotic fungi.
* **Silhouette Hook:** Low predatory loping canine silhouette + swept bushy tail + glowing throat-collar crest.
* **Turnaround Sheet Panels:** Front / Rear / Full Side Profile / Top-Down / Snarling Noble Wolf Head Bust / 35° Iso.
* **Selection Portrait:** Fierce yet dignified lupine face in 3/4 profile, intelligent amber eyes, braided root collar glowing emerald at the throat, lush misty undergrowth behind.
* **Ability & Rig Hooks:** `Terrifying Howl` lifts head and releases acoustic ripple rings; `LegL`, `LegR`, `Glow` (collar chime).

### 2.3 `choir.quillback` — Quillback *(Durable Short-Range | Wading | r=0.32 | 2,000 tris)*
* **Visual Concept:** Heavily armored **amphibious porcupine-pangolin / snapping-turtle-boar** bruiser built to wade river shallows. Thick layered bark-and-ivory dorsal plates bristling with fanned bioluminescent coral-tipped launchable quills along its spine, broad webbed elephantine wading feet, and symbiotic river-moss trailing from its jaw and shoulders (`+2 HP/sec` water regeneration!).
* **Silhouette Hook:** Wide domed spiked-shell silhouette + unmistakable fanned quill crown along upper back + heavy low stance.
* **Turnaround Sheet Panels:** Front / Rear / Side Profile / Top-Down (critical quill fan read!) / Head Bust / 35° Iso.
* **Selection Portrait:** Stoic, weathered armored snout and deep gentle eyes beneath an overhanging crown of glowing coral-tipped quills glistening with river water droplets.
* **Water & Rig Hooks:** Standing in shallow water brightens the moss sheen and rises faint emerald healing bubbles; `LegL`, `LegR`, `Muzzle` (quill volley crest), `Glow`.

### 2.4 `choir.scythe_mantis` — Scythe Mantis *(Wading Ambusher | Wading | r=0.30 | 2,100 tris)*
* **Visual Concept:** Tall, lethal, reed-slender **orchid-and-river praying mantis** hunter standing on long stilt-like wading legs ideal for shallow marshes. Curved translucent jade-chitin raptorial scythe-arms edged with bioluminescent razor serrations, folded leaf-veined wing covers, and an expressive triangular head wearing a coral Understory headband node.
* **Silhouette Hook:** Tall angular predatory posture + massive oversized twin curved scythe-blades projecting forward + slender stilt legs.
* **Turnaround Sheet Panels:** Front / Back (leaf-mimic wing mantle) / Side / Head & Compound-Eye Close-Up / 35° Iso.
* **Selection Portrait:** Sharp, calculating mantis visage peering through misty river reeds, iridescent emerald compound eyes and glowing coral antennae framed by twin raised ivory-jade scythe edges.
* **Water/Ability & Rig Hooks:** `Mire Cloak` shifts chitin into translucent reed-camo mist; `Scythe Whirl` triggers 360° emerald slash arc. Nodes: `LegL`, `LegR`, `WingL`, `WingR`, `Muzzle`, `Glow`.

### 2.5 `choir.tide_serpent` — Tide Serpent *(Aquatic Skirmisher | Aquatic | r=0.30 | 1,900 tris)*
* **Visual Concept:** Sinuous **bioluminescent sea-dragon / river-orca-eel** swimmer that lives exclusively in shallow and deep water. Sleek kelp-emerald and pearl-ivory scaled body with sweeping translucent fan-fins, coral-armored crest behind a streamlined dolphin-serpent snout, and glowing Understory lateral lines pulsing beneath the surface.
* **Silhouette Hook:** Undulating S-curved aquatic ribbon body + wide fanned pectoral & dorsal fins cutting cleanly above the waterline.
* **Turnaround Sheet Panels:** Top-Down (primary aquatic read!) / Side Profile / Front Snout / Head Bust / 35° Iso (partially submerged waterline callout).
* **Selection Portrait:** Sleek aquatic serpent head breaking through shimmering teal water spray, glowing cyan-mint coral frills flared wide, keen ocean-intelligent eyes.
* **Water & Rig Hooks:** Constant trailing wake foam + healing water shimmer (`4 HP/sec` in water); `Spin` / articulated sinuous spine wave, `Glow`, `Muzzle`.

### 2.6 `choir.skyherd` — Skyherd *(Supply / Scout / Detector / Transport | Air | r=0.50 | 2,800 tris)*
* **Visual Concept:** Gentle, awe-inspiring **buoyant sky-jellyfish / flying manta-cetacean** living biosphere ship — a vast translucent ribbed pale-ivory gas-blossom canopy veined with glowing emerald mycelium, gracefully trailing delicate root-cradle hammocks underneath (`transportCapacity: 4`), escorted by tiny symbiotic scouting fireflies/corvids (`detector: true`).
* **Silhouette Hook:** Huge rounded glowing parasol/manta canopy + hanging woven root transport cradle underneath (immediately screams "Choir Overlord + Sky-Whale transport").
* **Turnaround Sheet Panels:** Top-Down / Front / Side Profile / Underside Cradle / Bioluminescent Eye-Crest Bust / 35° Iso.
* **Selection Portrait:** Serene ancient whale-like sky-creature brow bathed in soft turquoise bioluminescence, floating pollen spores and tiny guardian songbirds drifting past its translucent crest.
* **Team-Color & Rig Hooks:** Canopy petal stripes & woven cradle ribbons (`OwnerPrimary`); `WingL`, `WingR` (slow rhythmic manta undulation), `Glow`, `Spin` (orbiting detector fireflies).

### 2.7 `choir.spitter` — Spitter *(Ranged Core | Terrestrial | r=0.24 | 1,600 tris)*
* **Visual Concept:** Lithe **arboreal chameleon-cobra / hooded salamander** skirmisher with an expandable bright coral-and-amber botanical neck frill, curled prehensile tail, and twin translucent glowing lime-acid cheek sacs (`Acid Spit`) harnessed to a mossy shoulder bandolier.
* **Silhouette Hook:** Upright coiled-neck posture + wide flared botanical hood frill + glowing acid-green throat sac.
* **Turnaround Sheet Panels:** Front (frill flared) / Back / Side / Head & Hood Bust / 35° Iso.
* **Selection Portrait:** Alert hooded reptilian marksman with wide petal-like neck frill illuminated by pulsing acid-green bioluminescence from its lower jaw, intelligent golden-slit eyes.
* **Ability & Rig Hooks:** `Acid Spit` puffs throat sac and launches glowing corrosive glob; `LegL`, `LegR`, `Muzzle`, `Glow`.

### 2.8 `choir.blastcap_beetle` — Blastcap Beetle *(Suicide AoE | Terrestrial | r=0.30 | 1,600 tris)*
* **Visual Concept:** Plump, fast-scuttling **scarab-fungus spore-carrier** whose smooth dark-chitin carapace carries an enormous, swelling, translucent **luminous orange-amber puffball mushroom sac** pulsing with volatile pressurized ember-spores (`Blastcap Burst`). *(Lore-aligned: the symbiotic spore-pod detaches/bursts in a dramatic botanical flash!)*
* **Silhouette Hook:** Unmistakable glowing swollen round spore-bulb dome taking up 65% of its body silhouette — enemies spot and prioritize it instantly!
* **Turnaround Sheet Panels:** Top-Down / Front / Side / Rear Bulb / Beetle Head & Glowing Sac Bust / 35° Iso.
* **Selection Portrait:** Expressive horned scarab face peering from beneath an overwhelmingly bright, crackling amber-orange bioluminescent spore dome vibrating with floating ember sparks.
* **Ability & Rig Hooks:** `Glow` pulses rapidly faster as it closes distance; `LegL`, `LegR`.

### 2.9 `choir.rootweaver` — Rootweaver *(Control / Support Caster | Terrestrial | r=0.28 | 2,100 tris)*
* **Visual Concept:** Wise, graceful **antlered forest stag / walking dryad-sloth-elk** tender of the Understory, crowned with living branching antlers woven with flowering vines and floating emerald mycelium lanterns. Trailing aerial roots dangle from its forelimbs to cast `Root Snare` (erupting thorny vines) and `Regrowth` (blooming golden-green pollen showers).
* **Silhouette Hook:** Wide unmistakable branching antler crown strung with hanging glowing vine lanterns + slender four-legged mystic silhouette.
* **Turnaround Sheet Panels:** Front / Back / Side / Antlered Head Bust / 35° Iso + Callout (`Root Snare` & `Regrowth` pollen blooms).
* **Selection Portrait:** Noble, calm antlered forest creature with silver-moss brow, glowing emerald mycelial runes spiraling up wooden antlers, soft healing golden pollen floating in foreground.
* **Ability & Rig Hooks:** `LegL`, `LegR`, `Glow` (antler lanterns), `Spin` (orbiting pollen ring).

### 2.10 `choir.storm_owl` — Storm Owl *(Anti-Armor Air Caster | Air | r=0.34 | 2,200 tris)*
* **Visual Concept:** Regal **great horned lightning-owl** clad in layered dark-slate and copper-tipped plumage threaded with crackling bio-electric blue-mint feather filaments. Carries a carved wooden-and-coral acoustic resonator talisman strapped to its chest that channels static storms (`Storm Call`) down onto armored targets.
* **Silhouette Hook:** Wide sweeping feathered owl wingspan + bold tufted ear-crests + electric blue-mint wingtip arcs.
* **Turnaround Sheet Panels:** Top-Down (full wingspan!) / Front (hovering/gliding) / Side / Fierce Owl Head Bust / 35° Iso.
* **Selection Portrait:** Piercing luminous golden owl eyes framed by sweeping horned feather tufts crackling with subtle blue-emerald bio-lightning arcs against storm-lit twilight clouds.
* **Ability & Rig Hooks:** `WingL`, `WingR` (powerful avian wingbeats), `Glow` (chest resonator), `Muzzle` (talon/chest lightning discharge).

### 2.11 `choir.chorister` — Chorister *(Brood Support / Seed Charge Cap | Terrestrial | r=0.26 | 2,000 tris)*
* **Visual Concept:** Dignified **tall crowned crane / corvid-heron songkeeper** standing upright on slender jointed legs, draped in an ornate living-petal mantle and carrying a suspended spiral coral resonance-chime around its long arched neck. Its songs amplify nearby Hearthroot/Brood Grove seed charges and project the protective `Brood Ward` aura.
* **Silhouette Hook:** Tall graceful avian S-neck silhouette + wide crown-feathers + glowing golden-emerald hanging song-chime.
* **Turnaround Sheet Panels:** Front / Back (layered petal-feather mantle) / Side / Crowned Avian Bust / 35° Iso.
* **Selection Portrait:** Regal crowned crane-corvid head in crisp side-3/4 view, luminous turquoise throat feathers expanding mid-song, delicate coral chime catching warm canopy light.
* **Ability & Rig Hooks:** `LegL`, `LegR`, `WingL`, `WingR`, `Glow` (resonance chime).

### 2.12 `choir.hornet_cloud` — Hornet Cloud *(Air Swarm | Air | r=0.18 | 1,200 tris)*
* **Visual Concept:** Compact airborne squad rendered as a tight **trio of jewel-armored giant pollen-wasps / iridescent humming-hornets** flying in dynamic staggered formation (gives true "cloud" read within `r=0.18`!). Gold-and-emerald segmented chitin, translucent vibrating gossamer wings, and dripping bioluminescent venom stingers (`Hornet Swarm`).
* **Silhouette Hook:** Three tiny diamond-winged insects orbiting a shared center — visibly buzzing and swarming compared to single flyers.
* **Turnaround Sheet Panels:** Top-Down Trio Formation / Single Hornet Front, Side, Top Close-Up / Head Bust / 35° Iso.
* **Selection Portrait:** Dramatic macro close-up of a vibrant jewel-emerald armored hornet sentinel flanked by two blurred wingmates, translucent golden wings mid-blur, emerald venom glinting.
* **Team-Color & Rig Hooks:** Abdomen chevron stripes (`OwnerPrimary`); `WingL`, `WingR` (high-frequency buzz), `Spin` (subtle trio micro-orbit).

### 2.13 `choir.mammoth` — Mammoth *(Massive Tank | Massive | Terrestrial | r=0.55 | 4,000 tris)*
* **Visual Concept:** Colossal, awe-inspiring **ancient tusked forest-mammoth matriarch** bearing a living terraced canopy-howdah of twisted heartwood, moss-draped shields, and flowering coral spires upon its massive shoulders. Sweeping ivory tusks bound in protective bronze-vine rings; shaggy dark-bark coat dusted with glowing turquoise lichen (`Stampede`).
* **Silhouette Hook:** Largest ground silhouette in the game — unmistakable sweeping curved tusks, long trunk, and towering living-tree back saddle!
* **Turnaround Sheet Panels:** Front / Rear / Full Side Profile / Top-Down / Noble Elephantine Head & Tusk Bust / 35° Iso.
* **Selection Portrait:** Monumental, soulful matriarch mammoth head framed close-up — wise deep eyes, weathered mossy brow, huge ivory tusks bound with glowing coral-wood rings, lush canopy crown rising above.
* **Ability & Rig Hooks:** `Stampede` kicks earth shockwave & dust cone; `LegL`, `LegR` (heavy ground-shaking stride), `Glow` (howdah mycelium heart), `Muzzle` (tusk gore).

---

## 3. RORGH — 11 Units (*Sacred Machine & Porcelain Reliquary*)

*Shared Faction Style Anchor:* `art_source/_anchors/rorgh/style_anchor.png` — Lustrous white bone-ceramic (`#F2EFE9`), reflective smoked obsidian glass (`#151821`), liturgical burnished gold (`#E5B95C`), plum-indigo velvet trim (`#3B284D`), warm starlight Chorus Light (`#FFE29A`) + subtle stained-glass violet/amber refraction (`#A88CFF`).

### 3.1 `rorgh.pilgrim` — Pilgrim *(Worker | Terrestrial | r=0.22 | 1,200 tris)*
* **Visual Concept:** Humble hovering-ankled ceramic acolyte-automaton with a smooth white porcelain hooded cowl, dark obsidian oval faceplate showing a single warm golden circular choir-eye, modest plum-trimmed robe skirt, carrying a floating golden filigree **gathering censer-ring** that gracefully levitates harvested Loam clay and condensed Lumen light.
* **Silhouette Hook:** Slender hooded porcelain bell-silhouette + orbiting golden ring-censer held forward.
* **Turnaround Sheet Panels:** Front / Back / Side / Hooded Obsidian Visor Bust / 35° Iso.
* **Selection Portrait:** Gentle white-porcelain hooded head slightly bowed in quiet devotion, single warm starlight ring glowing softly within its mirrored obsidian faceplate, delicate incense wisps rising.
* **Team-Color & Rig Hooks:** Robe stole panel & faceplate iris ring (`OwnerPrimary`); `Spin` (gathering censer), `Glow`.

### 3.2 `rorgh.willbearer` — Willbearer *(Melee Shield-Bearer | Terrestrial | r=0.26 | 1,900 tris)*
* **Visual Concept:** Noble frontline paladin-shell in sculpted multi-layered bone-white ceramic plate shaped like stylized folded choir-vestments, crowned with a floating golden crescent halo behind a tall lancet-shaped obsidian visor. Bears a wide curved **translucent stained-glass energy tower-shield** on the left arm and a golden **tuning-fork resonant blade** in the right.
* **Silhouette Hook:** Broad luminous curved energy shield + tall mitre-like porcelain helm + hovering dorsal gold halo ring.
* **Turnaround Sheet Panels:** Front / Back (gold Lattice spine connector!) / Side / Armored Visor Bust / 35° Iso + Callout (Tower Shield & Resonant Blade).
* **Selection Portrait:** Dignified ceramic paladin helm with glowing golden choral vertical rune across obsidian glass, radiant halo arc framing the crown, translucent warm shield edge catching foreground light.
* **Team-Color & Rig Hooks:** Stained-glass shield core & shoulder mantle (`OwnerPrimary`); `LegL`, `LegR`, `Spin` (dorsal halo), `Muzzle` (blade), `Glow`.

### 3.3 `rorgh.chanter` — Chanter *(Ranged Hover-Platform | Hover | r=0.32 | 2,300 tris)*
* **Visual Concept:** Graceful levitating **choral dais / hover-skiff** sculpted from fluted white ceramic petals around a recessed obsidian basin where a merged choir-turret floats — twin golden harmonic bells aimed forward above a shimmering golden repulsion-ring that glides smoothly over land and deep water (`+2 dmg / +1 vision over water`).
* **Silhouette Hook:** Sleek crescent-shaped hover-platform + central floating harmonic bell-cannon + luminous under-hull water-skimming halo.
* **Turnaround Sheet Panels:** Top-Down / Front / Side Profile / Rear / Turret-Choir Bust / 35° Iso.
* **Selection Portrait:** Serene armored turret-cantor nestled between twin golden acoustic bells, stained-glass optics glowing warm gold as faint water-reflection caustics dance on porcelain casing.
* **Water/Ability & Rig Hooks:** Hover wake ring over water; `Chorus Ward` arcs a golden shield ribbon to target ally. Nodes: `Spin` (ventral hover ring), `Muzzle`, `Glow`.

### 3.4 `rorgh.weaver` — Weaver *(Heavy Walker | Massive | Terrestrial | r=0.48 | 3,500 tris)*
* **Visual Concept:** Monumental **four-legged porcelain cathedral-strider** built like an ambulatory gilded reliquary shrine. Arching lancet-ribbed white ceramic chassis suspended atop four articulated double-jointed obsidian-and-gold legs, housing a rotating **nested golden astrolabe neural core** inside its stained-glass thorax that lashes close enemies with resonant golden arc-filaments.
* **Silhouette Hook:** Wide four-legged spider/cathedral-arch stance + huge glowing golden lattice-heart visible inside open porcelain ribs.
* **Turnaround Sheet Panels:** Front / Back / Side / Top-Down / Central Shrine Head & Core Close-Up / 35° Iso.
* **Selection Portrait:** Looming cathedral-arched white ceramic prow with triple stained-glass lancet optics glowing softly over a spinning inner core of golden neural filaments.
* **Team-Color & Rig Hooks:** Stained-glass arch panels & leg trim bands (`OwnerPrimary`); `LegL`, `LegR`, `Spin` (outer astrolabe), `SpinInner` (core), `Glow`, `Muzzle`.

### 3.5 `rorgh.visitor` — Visitor *(Detector / Scout | Air | r=0.20 | 1,400 tris)*
* **Visual Concept:** Ethereal floating **miniature seraph-eye / suspended golden reliquary sphere** — a polished dark obsidian sensor orb cradled inside two counter-rotating razor-thin white porcelain and gold filigree gimbal rings, trailing faint golden dust motes (`detector: true`).
* **Silhouette Hook:** Crisp small concentric orb-in-gyroscope silhouette (classic scout/observer legibility with unmistakable sacred-reliquary elegance).
* **Turnaround Sheet Panels:** Front / Side / Top-Down / Detailed Gimbal & Stained-Glass Eye Close-Up / 35° Iso.
* **Selection Portrait:** Luminous faceted obsidian sensor eye pulsing with warm starlight constellation lines, surrounded by delicate rotating gold filigree rings against dark velvet sky.
* **Team-Color & Rig Hooks:** Iris glow color & outer ring inlay (`OwnerPrimary`); `Spin` (outer gimbal), `SpinInner` (inner gimbal), `Glow`.

### 3.6 `rorgh.shepherd` — Shepherd *(Transport / Forward Relay | Air | r=0.42 | 2,800 tris)*
* **Visual Concept:** Majestic floating **processional sanctuary-barge** — twin curved white porcelain cathedral wings arching around a central suspended golden portal-ring (`Forward Procession` emitter!) with an open luminescent underside cradle (`transportCapacity: 4`). When deploying `Forward Procession`, the central ring tilts horizontally and projects a 6-tile cathedral floor mandala of golden warp light!
* **Silhouette Hook:** Distinctive twin-arched crescent cathedral hull enclosing a bright vertical floating golden portal ring.
* **Turnaround Sheet Panels:** Top-Down / Front / Side / Underside Portal View / Bridge Optics Close-Up / 35° Iso.
* **Selection Portrait:** Graceful porcelain prow-crown framed by glowing golden portal arches and gentle drifting censer smoke, conveying sanctuary and quiet strength.
* **Ability & Rig Hooks:** `Forward Procession` spins central ring fast and drops golden ground mandala; `Spin`, `SpinInner`, `Glow`.

### 3.7 `rorgh.cantor` — Cantor *(Caster / Welcome | Terrestrial | r=0.26 | 2,000 tris)*
* **Visual Concept:** Tall, stately robed **choir-conductor and diplomat of the Welcome** gliding inches above the ground in sweeping sculpted ceramic-and-plum liturgical vestments, arms outstretched in gentle invitation, crowned with an ornate **radiant multi-spoked golden halo sunburst** and three miniature floating incense thuribles orbiting its shoulders (`Welcome` mark!).
* **Silhouette Hook:** Tall robed silhouette + huge unmistakable radiant sunburst halo + three orbiting golden censer orbs.
* **Turnaround Sheet Panels:** Front / Back / Side / Crowned Head & Halo Bust / 35° Iso + Callout (`Welcome` golden halo mark).
* **Selection Portrait:** Compassionate tilted ceramic mask with gentle curved golden filigree "tears/chords" across obsidian glass, vast glowing sunburst halo illuminating swirling warm incense behind.
* **Ability & Rig Hooks:** `Welcome` extends hand and lowers a soft golden ring over targeted enemy; `Spin` (orbiting thuribles), `Glow`, `Muzzle`.

### 3.8 `rorgh.censer` — Censer *(Tall Beam Walker | Terrestrial | r=0.34 | 2,900 tris)*
* **Visual Concept:** Towering, hauntingly graceful **tri-pedal stilt-walker** (Rorgh's Colossus-analogue) rising high above infantry on three ultra-slender articulated bone-ceramic legs, supporting an ornate tiered **suspended bell-tower swinging censer** whose central obsidian prism focuses a scorching golden-white `Censure Beam` downward.
* **Silhouette Hook:** Unmistakably tall, spindly stilt-legged spire towering over the army + ornate hanging lantern-censer bell torso.
* **Turnaround Sheet Panels:** Front / Back / Side (showing dramatic leg height!) / Upper Prism Head Bust / 35° Iso.
* **Selection Portrait:** Elevated view of the ornate porcelain bell-tower chassis, central obsidian focusing lens flaring warm white-gold inside gilded lancet louvers, clouds/sky behind emphasizing height.
* **Ability & Rig Hooks:** `Censure Beam` ignites continuous focused beam from `Muzzle`; `LegL`, `LegR`, `Spin` (prism ring), `Glow`.

### 3.9 `rorgh.herald` — Herald *(Area-Denial Orb | Hover | r=0.32 | 2,200 tris)*
* **Visual Concept:** Sleek floating **choral pendulum-chariot** shaped like an inverted lotus-cup of white porcelain and black glass cradling a large hovering **pulsing stained-glass resonance sphere** (`Herald Orb`). As it glides over land or water, musical standing-wave ripples distort the air around its suspended orb.
* **Silhouette Hook:** Floating open cradle holding a huge bright central luminous pearl-orb — reads instantly as an area-denial energy caster.
* **Turnaround Sheet Panels:** Top-Down / Front / Side / Glowing Resonance Orb Close-Up / 35° Iso.
* **Selection Portrait:** Dramatic close-up of the floating porcelain cradle framing a swirling violet-and-gold stained-glass resonance sphere radiating concentric acoustic ripples.
* **Ability & Rig Hooks:** `Herald Orb` launches expanding golden-violet slowing mandala; `Spin`, `SpinInner`, `Glow`, `Muzzle`.

### 3.10 `rorgh.seraph` — Seraph *(Air Superiority | Air | r=0.36 | 2,700 tris)*
* **Visual Concept:** Razor-graceful **six-winged liturgical starfighter** — sleek spear-like white porcelain fuselage flanked by three pairs of feathered, segmented **gilded-ceramic and translucent stained-glass wings** that angle forward during diving attacks, discharging piercing `Seraph Lance` starlight beams from its golden bow-halo.
* **Silhouette Hook:** Iconic multi-tiered swept feathered-mechanical wings + sharp golden lance prow.
* **Turnaround Sheet Panels:** Top-Down (six-wing feathered span!) / Front / Side / Prow & Halo Close-Up / 35° Iso.
* **Selection Portrait:** Sleek angelic porcelain fighter-head with narrow glowing golden visor slits, translucent amber-violet stained-glass wing blades fanning out dramatically behind.
* **Team-Color & Rig Hooks:** Stained-glass feather inlays (`OwnerPrimary`); `WingL`, `WingR`, `Muzzle`, `Glow`.

### 3.11 `rorgh.hymn` — Hymn *(Long-Range Artillery | Hover | r=0.40 | 3,100 tris)*
* **Visual Concept:** Grand levitating **pipe-organ siege catamaran** hovering effortlessly over land and deep water (`+2 dmg over water`). Twin elongated porcelain hull-pontoons flank a tiered row of **seven ascending golden acoustic organ-barrels** angled skyward, firing high-arcing harmonic starlight salvos (`Hymn Barrage`) that sing across the battlefield.
* **Silhouette Hook:** Wide catamaran twin-hull footprint + unmistakable ascending row of golden cathedral organ pipes jutting upward.
* **Turnaround Sheet Panels:** Top-Down / Front / Side Elevation (organ-pipe rake!) / Pipe-Cluster Close-Up / 35° Iso.
* **Selection Portrait:** Majestic close-up of gleaming burnished-gold organ barrels lined in stepped symmetry beside white porcelain arches, warm harmonic starlight swelling from the central muzzle.
* **Water/Ability & Rig Hooks:** `Hymn Barrage` lights pipes sequentially from shortest to tallest; `Spin` (ventral stabilizers), `Glow`, `Muzzle`.

---

## 4. UNWRITTEN — 11 Units (*Living Blueprint & Escaped Draft*)

*Shared Faction Style Anchor:* `art_source/_anchors/unwritten/style_anchor.png` — Unfinished matte ivory-vellum (`#EFE7D6`), penciled graphite charcoal (`#2B303A`), holographic blueprint cyan (`#4FE3FF`), sharp vermilion editorial proofreader redline (`#F04E37`), Margin void ink (`#101722`).

> **Duality Rule (All Combat Units):** Every Unwritten combat unit renders as an **Actual** (solid ivory-vellum + cyan construction seams + vermilion brackets) paired with an **Echo** (same 3D model using a dedicated **Echo Shader**: `55%` translucent cyan-parchment + bright blueprint wireframe rim + subtle doubled offset for the owner; symmetric to enemies until Observed!). Turnaround sheets include a dedicated mini-callout showing the **Actual vs. Echo** material split AND the **Reading B (Margin)** vermilion ink flare!

### 4.1 `unwritten.draughtsman` — Draughtsman *(Worker | Terrestrial | r=0.22 | 1,200 tris)*
* **Visual Concept:** Slender, inquisitive unfinished humanoid artisan sculpted from smooth carved ivory-plaster with exposed graphite anatomical grid lines across its face and limbs, wearing an origami-folded parchment apron and carrying an oversized floating **brass-and-cyan drafting compass & ink-nib stylus** that literally sketches buildings and harvests Draft/Margin Ink into being.
* **Silhouette Hook:** Clean slim humanoid + floating circular cyan compass-arc framing its back + oversized drafting nib stylus.
* **Turnaround Sheet Panels:** Front / Back / Side / Unfinished Sculpted Face Bust / 35° Iso + Callout (Drafting Nib & Compass).
* **Selection Portrait:** Gentle, unfinished plaster-ivory face — left half smoothly sculpted with luminous cyan eye, right cheek still showing delicate graphite crosshatching and a tiny vermilion crop-mark `[` at the temple.
* **Team-Color & Rig Hooks:** Origami scarf & bookmark ribbon (`OwnerPrimary`); `LegL`, `LegR`, `Spin` (back compass ring), `Muzzle` (nib tip), `Glow`.

### 4.2 `unwritten.skirmisher` — Skirmisher *(Ranged Pair | Terrestrial | r=0.20 | 1,500 tris)*
* **Visual Concept:** Agile, light-footed **folded-vellum marksman** whose torso and cloak are composed of crisp overlapping origami parchment plates lined with cyan blueprint edges and penciled proportion ticks; carries a slender split-rail **cyan drafting-rule carbine** that fires sharp blue-white calibration darts.
* **Silhouette Hook:** Crisp angular origami-cloak shoulders + long skeletal wireframe rifle + subtle floating cyan ghost-outline behind its head.
* **Turnaround Sheet Panels:** Front / Back / Side / Bust / 35° Iso + Actual/Echo Material Callout.
* **Selection Portrait:** Sharp-profiled unfinished ivory scout with half-drawn hooded parchment cowl, glowing cyan crosshairs floating lightly over one eye, vermilion margin tick beside cheekbone.
* **Team-Color & Rig Hooks:** Layered ribbon tabs & rifle cord (`OwnerPrimary`); `LegL`, `LegR`, `Muzzle`, `Glow`.

### 4.3 `unwritten.eraser` — Eraser *(Anti-Armor Pair | Terrestrial | r=0.22 | 1,800 tris)*
* **Visual Concept:** Formidable close-quarters **editorial executioner** clad in heavy layered vellum-and-graphite faceted shoulder blocks, bearing two sweeping **vermilion-edged redaction blades** shaped like giant architectural X-acto / nib shears that leave glowing red strikethrough marks (`Erasing Mark`, `Unwrite`) in the air.
* **Silhouette Hook:** Wide crossed twin vermilion blades + stark dark graphite chest void showing blueprint ribs inside.
* **Turnaround Sheet Panels:** Front / Back / Side / Bust / 35° Iso + Callout (Vermilion Strikethrough Blade & `Unwrite` slash).
* **Selection Portrait:** Intense, stark half-sculpted helm bisected diagonally by a glowing vermilion editorial strike-line, bright cyan blueprint grid pulsing beneath hollow graphite visor cavity.
* **Ability & Rig Hooks:** `Erasing Mark` stamps a bright vermilion strikethrough bracket above enemy; `LegL`, `LegR`, `Muzzle`, `Glow`.

### 4.4 `unwritten.marginal` — Marginal *(Scout / Harasser | Hover | r=0.22 | 1,600 tris)*
* **Visual Concept:** Ultra-fast, razor-thin **origami paper-dart skimmer** hovering over land and water (`+2 vision over water`). Folded ivory-vellum twin chevron wings trace crisp cyan glowing contour lines above a graphite keel, leaving fluttering trails of tiny phantom drafting ticks and faint blue grid reflections on water surfaces.
* **Silhouette Hook:** Unmistakable folded paper-airplane / dart chevron gliding swiftly above a glowing cyan blueprint projection line.
* **Turnaround Sheet Panels:** Top-Down (primary!) / Front / Side / Bow Close-Up / 35° Iso.
* **Selection Portrait:** Sleek origami-folded ivory nose-cone with razor-sharp cyan blueprint wire-edges and bold vermilion registration marks soaring above blurred gridlines and water reflections.
* **Water & Rig Hooks:** Leaves glowing cyan drafting-grid wakes on water; `WingL`, `WingR`, `Glow`, `Muzzle`.

### 4.5 `unwritten.revisionist` — Revisionist *(Delayed-Barrage Artillery Pair | Terrestrial | r=0.38 | 2,700 tris)*
* **Visual Concept:** Walking **architectural drafting-table & mortar-compass walker** on four skeletal tripod-caliper legs. Its elevated chassis holds a hovering, rotating **luminous cyan blueprint sphere** framed by hinged ivory parchment baffles and heavy vermilion calibration needles that sketch glowing delayed impact-reticles onto distant ground before collapsing reality onto the target!
* **Silhouette Hook:** Four tall caliper-compass legs + elevated tilting drafting-ring mortar emitting bright cyan targeting beams skyward.
* **Turnaround Sheet Panels:** Front / Back / Side / Top-Down / Mortar Compass Close-Up / 35° Iso.
* **Selection Portrait:** Precision brass-and-graphite caliper lens assembly encircling a swirling cyan blueprint vortex, crisp vermilion drafting numbers and proof-marks glowing along ivory bevels.
* **Team-Color & Rig Hooks:** Folding parchment side-panels (`OwnerPrimary`); `LegL`, `LegR`, `Spin` (targeting compass), `SpinInner`, `Muzzle`, `Glow`.

### 4.6 `unwritten.skyfold` — Skyfold *(Transport | Air | r=0.42 | 2,400 tris)*
* **Visual Concept:** Elegant flying **origami crane-barge / folded folio airship** (`transportCapacity: 4`). Wide creased ivory-vellum wings fold and unfold gracefully around an open hollow geometric cyan wireframe cargo-frame where transported units visually tuck inside glowing blueprint grid pockets.
* **Silhouette Hook:** Wide folded origami-crane wing silhouette with transparent glowing cyan grid cargo frame visible through its center.
* **Turnaround Sheet Panels:** Top-Down / Front / Side / Cargo Frame Detail / Prow Bust / 35° Iso.
* **Selection Portrait:** Sculpted origami-ivory prow crest with folded layered parchment ridges, luminous cyan drafting lines projecting inward into a glowing geometric hold.
* **Team-Color & Rig Hooks:** Folded wingtip ribbons & margin seal (`OwnerPrimary`); `WingL`, `WingR` (slow paper-fold flex), `Glow`.

### 4.7 `unwritten.surveyor` — Surveyor *(Flying Detector / Insight Generator | Air | r=0.24 | 1,600 tris)*
* **Visual Concept:** Floating **draftsman's polyhedron & hovering drafting-eye** — an articulated ivory-and-graphite icosahedral frame suspended inside a rotating cyan protractor ring, sweeping a subtle conical blueprint scanning grid across the ground below (`detector: true`, generates **Insight**).
* **Silhouette Hook:** Geometric floating polyhedron surrounded by a crisp glowing cyan protractor/compass ring with downward scanning laser cone.
* **Turnaround Sheet Panels:** Front / Side / Top-Down / Optical Prism Close-Up / 35° Iso.
* **Selection Portrait:** Intricate graphite-and-ivory surveying lens encircled by glowing cyan degree markings and vermilion calibration ticks, crisp analytical light beams scanning outward.
* **Team-Color & Rig Hooks:** Protractor quadrant accents (`OwnerPrimary`); `Spin`, `SpinInner`, `Glow`.

### 4.8 `unwritten.redactor` — Redactor *(Caster / Actualize | Terrestrial | r=0.26 | 2,100 tris)*
* **Visual Concept:** Tall, commanding **architect-surgeon of the Margin** clad in sweeping pleated parchment robes inscribed with faint cyan schematic text, wearing a dramatic half-drawn asymmetrical ivory mask split by a glowing vermilion vertical bar, floating beside a vertical orbiting **trio of glowing editorial frame-brackets (`[ | ]`)** used to lock enemies in place with `Actualize`.
* **Silhouette Hook:** Tall draped silhouette flanked by huge hovering vermilion-and-cyan `[ ]` editorial brackets — reads immediately as Unwritten's signature caster.
* **Turnaround Sheet Panels:** Front / Back / Side / Masked Bust / 35° Iso + Callout (`Actualize` 3D bounding-box cage VFX!).
* **Selection Portrait:** Haunting, sharp-featured unfinished alabaster mask framed by bright vermilion `[ ]` drafting brackets hovering in mid-air, cyan insight lines spiraling from one luminous eye.
* **Ability & Rig Hooks:** `Actualize` snaps a crisp glowing cyan/vermilion 3D bounding box around the pinned enemy! Nodes: `LegL`, `LegR`, `Spin` (hovering brackets), `Glow`, `Muzzle`.

### 4.9 `unwritten.draft_golem` — Draft Golem *(Heavy Pair | Terrestrial | r=0.48 | 3,400 tris)*
* **Visual Concept:** Hulking **half-sculpted colossal architectural mannequin** — massive blocky carved-ivory shoulders and crushing forearms literally held together across hollow negative-space joints by glowing cyan structural wireframe trusses and vermilion tension-pins! Every step echoes like heavy slate striking parchment (`Rewrite Slam`).
* **Silhouette Hook:** Huge broad-shouldered brute silhouette with unmistakably hollow glowing cyan wireframe chest & floating detached armor joints!
* **Turnaround Sheet Panels:** Front / Back / Side / Massive Half-Sculpted Head Bust / 35° Iso + Callout (Floating Wireframe Joint & `Rewrite Slam` grid shockwave).
* **Selection Portrait:** Monumental, half-chiseled ivory colossus head — one side solemn classical sculpture, the other exposed glowing cyan geometric wireframe ribs pinned with stark vermilion bolts.
* **Ability & Rig Hooks:** `Rewrite Slam` smashes ground and paints a radial cyan-and-vermilion grid shockwave; `LegL`, `LegR`, `Glow`, `Muzzle`.

### 4.10 `unwritten.palewing` — Palewing *(Air Fighter Pair | Air | r=0.32 | 2,100 tris)*
* **Visual Concept:** Razor-sharp **twin-blade folded vellum interceptor** — two offset, floating crescent parchment wing-blades suspended around a hollow cyan-lit graphite spine without physical struts, held in alignment purely by shimmering blueprint guide-lines (`Rewrite Bolt`).
* **Silhouette Hook:** Swept forward-canted floating crescent wing-blades with visible empty blueprint air-gap between wings and core.
* **Turnaround Sheet Panels:** Top-Down (primary!) / Front / Side / Bow Close-Up / 35° Iso.
* **Selection Portrait:** Dynamic 3/4 nose-on close-up of twin cantilevered ivory-vellum wing-blades glowing bright cyan along their inner detached edges, sharp vermilion targeting chevrons flashing across the spine.
* **Team-Color & Rig Hooks:** Outer wing edge bands (`OwnerPrimary`); `WingL`, `WingR`, `Glow`, `Muzzle`.

### 4.11 `unwritten.treatise` — Treatise *(Capital Ship | Massive | Air | r=0.55 | 4,500 tris)*
* **Visual Concept:** Breath-taking **floating half-drawn cathedral-codex flagship** — vast tiered ivory parchment pages fanning outward like horizontal flying-buttress wings from a monumental vertical architectural spine, surrounded by orbiting concentric cyan blueprint astrolabe rings and vermilion chapter-ribbons, raining devastating `Redline Barrage` strikes from suspended drafting cannons.
* **Silhouette Hook:** Enormous fanned open-codex / winged-cathedral flagship framed by bright cyan rotating architectural rings — completely unforgettable capital ship!
* **Turnaround Sheet Panels:** Top-Down / Side Elevation / Front Bow / Rear Spine / Cathedral-Bridge Close-Up / 35° Iso.
* **Selection Portrait:** Grand low-angle close-up of the Treatise's towering half-sketched ivory cathedral spire emerging from glowing cyan structural wireframe scaffolding, bold vermilion editorial seals trailing like banners against a starry margin sky.
* **Ability & Rig Hooks:** `Redline Barrage` paints glowing vermilion cross-out beams across target; `Spin`, `SpinInner`, `Glow`, `Muzzle`.

---

## 5. CAMPAIGN CHARACTERS — 13 Named Speaker Portraits (Replacing the 5 Generic Medallions!)

Currently, all 13 named characters in `data/campaign/poc_campaign.json` share just 5 tiny `96×96` procedural icons (`earthans.png`, `choir.png`, `rorgh.png`, `unwritten.png`, `curator.png`). Our plan creates **13 bespoke, expressive `1024×1024` (baked to `256×256`) character portraits** in `art_source/characters/<slug>/`, each conditioned on its faction's Style Anchor!

| # | Character (`speaker` ID) | Faction | Visual Direction & Portrait Brief |
|---|---|---|---|
| 1 | **Chancellor Wen Sora** | Earthans | Late-40s East Asian diaspora stateswoman of steel and quiet burden; silver-streaked hair pinned with a carved celadon jade comb, high-collared ivory-porcelain & lacquer-red ceremonial mantle with subtle gold memory-circuit embroidery; warm amber bridge lighting, cool starlight rim. |
| 2 | **General Han Rui** | Earthans | Seasoned 50s field commander; sharp weathered features, neat close-cropped hair, worn porcelain-and-slate lamellar commander's gorget with subtle battle scratches, calm honorable gaze; warm field-lantern lighting against blurred war-camp banners. |
| 3 | **Archivist Ye** | Earthans | Thoughtful 60s scholar-keeper of the Concord Memory archives; gentle luminous eyes behind delicate round gold-wire diagnostic lenses, dark slate robes draped with glowing golden memory-scroll ribbons; soft amber archival holo-glyphs floating in foreground. |
| 4 | **Sable-of-Nine-Flights** | Choir | Expressive, sharp-witted **raven-corvid speaker** in 3/4 portrait; sleek iridescent blue-black feathers accented with mineral-dyed teal tips, delicate braided vine-and-coral acoustic band across the breast, skeptical piercing dark eye; dappled canopy mist light. |
| 5 | **Mother Thistle** | Choir | Monumental, ancient **mammoth matriarch** framed closely on her wise weathered brow, gentle amber eye, mossy forehead garlands, and massive ivory tusks ringed with carved heartwood protector bands; warm golden-green forest shafts behind. |
| 6 | **the Understory** | Choir | Not a human face! A serene, luminous **living botanical server-heart**: intertwining silvery heartwood roots weaving into an intricate glowing emerald-and-gold mycelial neural mandala inside an ancient hollow tree-trunk, gentle bioluminescent pollen drifting outward. |
| 7 | **the First Voice** | Rorgh | Deeply tired, profoundly gentle elder reliquary presence; tall smooth bone-white porcelain cowl framed by a subtle fractured-and-repaired kintsugi gold seam, soft warm golden starlight glowing peacefully across a curved smoked-obsidian faceplate, delicate halo arc behind. |
| 8 | **Cantor Ilun** | Rorgh | Visually tells her story as a **former Earthan volunteer**: white Rorgh porcelain cowl and golden Chorus filigree gracefully merged with a visible translucent amber-jade cheek inlay and a faint Earthan lacquer scarf-ribbon tucked beneath her collar; warm compassionate gaze. |
| 9 | **the Overchorus** | Rorgh | The hardline internal faction: **three interlocking overlapping porcelain visors** arranged in austere symmetrical triad beneath a blindingly bright razor-edged gold starburst halo and harsh cold violet-gold refraction — imposing, uncompromising unity. |
| 10 | **Quill** | Unwritten | Youthful, earnest escaped possibility; agile unfinished ivory-plaster features mostly solid around bright curious cyan-lit eyes, delicate graphite sketch lines trailing off windswept hair and folded parchment scout-collar, small vermilion margin mark on lapel. |
| 11 | **the Draughtsman** | Unwritten | Wise, melancholic founder of the Unwritten; older classical-sculpture alabaster visage half-merged with intricate compass arcs and blueprint elevation lines, holding a glowing cyan drafting divider near the lower frame, calm philosophical eyes. |
| 12 | **the Redactor** | Unwritten | Cold, surgical hardliner; razor-sharp angular unfinished marble mask bisected cleanly by a vivid **vermilion redline strike-bar**, stark empty graphite-hatched eyes glowing harsh cyan-white, razor-edged origami collar and floating `[ ]` editorial brackets. |
| 13 | **the Curator** | Precursor | Ancient, sorrowful, archaic guardian AI of the Long Garden — *"a wound with a job description"*. A symmetrical weathered-basalt and moonlit-alabaster precursor astrolabe visage surrounded by slowly drifting patinated-bronze orbital rings representing the nine Hearthline worlds, with one cracked segment fading into the dark starless Quiet. |
