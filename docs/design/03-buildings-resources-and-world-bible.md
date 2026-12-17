# Vol. 3 — Buildings, Add-ons, Resources, Map Biomes & 3D World Overhaul Bible

> **Lead Owner:** Lead Environment & Architecture Designer
> **Scope:** All **32 buildings**, **5 add-ons**, **2 resource nodes** (Loam Bed & Hearthwell), **2 neutral map objects**, **6 Hearthline biomes**, **4 faction ground overlays**, and the concrete **Godot `WorldView3D.cs` rendering overhaul** that transforms flat untextured green squares into an atmospheric RTS world.

---

## 1. Architectural Grounding Rules (Why RTS Buildings Look Real Instead of "Floating Toys")

Every building and resource node in `art_source/buildings/` and `art_source/resources/` follows four strict architectural rules:
1. **Base Skirt / Terrain Collar:** Every structure extends `0.15` tiles *below* `y = 0` with an organic stone/root/ceramic/parchment plinth so buildings never look like boxes dropped onto a flat plane — even near ramps or uneven terraces.
2. **Roof-First Readability:** Because players view buildings at `-35.264°` orthographic pitch, **70% of architectural identity must live in the upper third and roof plan** (e.g., Earthans pagoda eaves + Edict pennant, Choir terraced flower/canopy crown, Rorgh hovering concentric rings, Unwritten exposed skylight blueprints).
3. **Live State Readability:** Every building visibly reflects its sim state:
   - *Under Construction:* Faction-specific build scaffold (Earthans bamboo/porcelain crane rigging -> Choir growing spiral root-chrysalis -> Rorgh golden Procession lattice wireframe -> Unwritten floating cyan schematic solidifying top-to-bottom!).
   - *Active Training / Research:* Emissive heart brightens, `Spin`/`SpinInner` rings accelerate, subtle chimney/spore/incense/blueprint particles rise.
   - *Damaged (<40% HP):* Smoke, fractured porcelain sparks, wilting pollen, flickering shield arcs, or redlined tearing paper!
   - *Relocating (`canDecamp == true` for Earthans T2/T3 production):* Base skirt retracts and folding porcelain crane-legs/hover-braziers ignite!
4. **Selection Portraits for Buildings & Resources:** Clicking ANY building, add-on, or resource node displays a crisp `256×256` dramatic architectural/environmental beauty portrait (`portrait_master.png` generated via OpenRouter using the building's approved `turnaround_sheet.png` as `input_references[0]`)!

---

## 2. ALL 32 BUILDINGS + 5 ADD-ONS (Complete Architectural Specifications)

### 2.1 EARTHANS — 8 Buildings + 2 Add-ons (*Pagoda Field Cranes & Porcelain Pavilions*)
*Shared Architectural Trim Sheet:* Carved celadon foundation plinths, white porcelain ribbed walls, upturned imperial lacquer-red pagoda eaves, gold circuit inlays, fluttering silk standard ribbons, warm interior hearth-lantern windows.

| # | Game ID | Name & Role | Silhouette & Architectural Design | Selection Portrait Framing | Tri Budget & Hooks |
|---|---|---|---|---|---|
| 1 | `earthans.chancery` | **Chancery** *(HQ — trains Artisan, Edicts, Call the Banners)* | Grand octagonal two-tiered field-court pagoda anchored on a heavy stepped stone-and-jade foundation; central gilded **Edict Mast** flying a prominent color-coded **Great Edict Banner** (Mountain=Slate-Jade, River=Azure-Gold, Hearth=Warm Amber) visible across the map; four corner warm lantern braziers. | Dramatic low-angle view of the Chancery's swept vermilion pagoda roof and glowing amber court halls beneath the fluttering golden Edict banner against dusk clouds. | `4,800` tris; `Spin` (Edict wind vane), `Glow` |
| 2 | `earthans.drill_hall` | **Drill Hall** *(Production — T1/T2 ground; `canDecamp`)* | Long fortified barracks pavilion with wide double sliding lacquer gates opening onto a cobbled muster courtyard, rack of ceremonial halberds along the facade, and **4 folding bronze crane-jacks** at the corners (visually telegraphing `Decamp/Encamp` mobility!). Right-side socket cleanly mates with `Conscription Post` or `Drill Yard`. | Warm courtyard-level view looking through open lacquered barracks gates into glowing armor racks and hanging silk regimental banners. | `3,400` tris; `Glow`, add-on socket |
| 3 | `earthans.supply_depot` | **Supply Depot** *(Supply `+8`)* | Sturdy octagonal porcelain-and-teak granary vault with a recessed bronze-banded dome roof, stacked jade Loam amphorae around its base veranda, and a small rotating weather-lantern finial on top. | Cozy close-up of the domed porcelain storehouse surrounded by glowing hearth-clay jars and hanging brass tally lanterns. | `1,800` tris; `Spin`, `Glow` |
| 4 | `earthans.lantern_kiln` | **Lantern Kiln** *(Hearthtap — Lumen extractor)* | Tall ceramic-and-gold conical **porcelain furnace-lantern** straddling a Hearthwell basin on three arched jade legs, drawing white-gold starlight upward through translucent vertical glass louvers with rising golden heat-motes. | Radiant close-up of the ornate porcelain kiln louvers pulsing with condensed white-gold starlight inside gilded dragon-scroll vents. | `2,200` tris; `Spin` (upper damper), `Glow` |
| 5 | `earthans.sky_dock` | **Sky Dock** *(Production — Air; `canDecamp`)* | Elevated octagonal timber-and-porcelain **mooring tower & cantilever launch gantry** with two sweeping red-lacquer crane arms, hanging amber approach lanterns, and wind-sock silk ribbons guiding Sky Lanterns, Sky Kites, and Dragon Junks. | Heroic upward view of sweeping red pagoda gantry cranes silhouetted against high golden clouds with warm mooring beacons glowing. | `3,600` tris; `Spin` (wind beacon), `Glow` |
| 6 | `earthans.standards_hall` | **Standards Hall** *(Tech — Aura & Upgrades)* | Refined ceremonial **Hall of Memory & Martial Seals** — circular cloister courtyard encircling a towering rotating **giant golden seal-cylinder & braided silk banner shrine**, projecting a crisp amber-gold aura perimeter ring on the ground. | Reverent interior-courtyard view of towering carved jade tablets and crimson-gold silk banners encircling a hovering glowing imperial seal. | `3,200` tris; `Spin`, `SpinInner`, `Glow` |
| 7 | `earthans.censorate` | **Censorate** *(Production — Censor & Doctrine; `canDecamp`)* | Sleek, shadowed **obsidian-slate & white-porcelain watchtower pavilion** with tall shuttered lattice blinds, a revolving stealth-sensor bronze bell hanging beneath dark upturned eaves, and faint jade-cyan diagnostic slits. | Moody twilight shot of the veiled dark-slate watch-pavilion, warm amber-jade slit lights peering from behind carved porcelain screens. | `3,200` tris; `Spin` (bell/dish), `Glow` |
| 8 | `earthans.signal_bastion` | **Signal Bastion** *(Tech — Signal Net vision aura)* | Slender high-altitude **celestial mirror-beacon tower** topped with a rotating brass-and-jade parabolic reflector dish and hanging paper-seal wind chimes that pulse subtle vision rings outward. | Crisp architectural portrait of the gleaming jade-and-gold parabolic mirror crowning a slender porcelain watch-spire against starry sky. | `2,200` tris; `Spin`, `Glow` |
| + | `earthans.conscription_post` | **Conscription Post** *(Add-on -> Drill Hall, +25% train speed)* | Compact side-annex **drum-and-muster pavilion** featuring a massive mounted lacquered war-drum, banner rack, and rapid-dispatch side archway snapping flush to the Drill Hall's flank. | Tight framing on the crimson lacquered muster drum and stacked infantry helms under lantern light. | `1,000` tris |
| + | `earthans.drill_yard` | **Drill Yard** *(Tech Add-on -> Drill Hall, unlocks T2 upgrades)* | Compact side-annex **proving forge & calibration anvil courtyard** with a glowing hearth-brazier, jade tempering vat, and rotating mechanical target dummy. | Tight framing on a glowing jade-and-gold tempering furnace with sparks rising beside lacquered armor plates. | `1,100` tris |

---

### 2.2 CHOIR — 8 Buildings + 1 Add-on (*Seed-Pod Groves & Living Server-Trees*)
*Shared Architectural Trim Sheet:* Interlocking gnarled heartwood roots, giant curved lotus/seed-pod shells, porous coral ribbing, mossy terraced roofs, glowing turquoise-emerald Understory mycelium veins (dynamically tintable toward **Bloom gold-green**, **Mire violet-teal**, or **Ember flame-orange**!).

| # | Game ID | Name & Role | Silhouette & Architectural Design | Selection Portrait Framing | Tri Budget & Hooks |
|---|---|---|---|---|---|
| 9 | `choir.hearthroot` | **Hearthroot** *(HQ — trains Forager, Canopy anchor)* | Monumental **ancient hollow banyan-sequoia sanctuary** with sprawling buttress roots gripping the soil, a broad terraced mossy canopy crown, and a luminous emerald-gold **Understory server-heart** woven inside its central arched trunk-hollow. | Breathtaking ground-level view into the cathedral-like roots of the ancient Hearthroot, bioluminescent mycelium glowing warmly in its heartwood core. | `4,800` tris; `Glow`, `Spin` (drifting spore crown) |
| 10 | `choir.brood_grove` | **Brood Grove** *(Production — ground/aquatic/wading)* | Sheltered amphitheater of curved **ribbed coral-and-wood nesting cradles** encircling a warm mist-filled bioluminescent shallow nursery pool lined with glowing incubation seed-pods. | Warm humid grove-eye view of mossy nested seed-cradles glowing softly beside a shimmering turquoise nursery pool. | `3,600` tris; `Glow` |
| 11 | `choir.seedpod` | **Seedpod** *(Supply `+8`)* | Bulbous, sculpted **translucent lotus-lantern pod** cradled in four upward-curling dark heartwood sepals, pulsing gently with golden-green nutrient pollen inside. | Intimate botanical portrait of a glowing ribbed seed-lantern nestled in velvety mossy petals surrounded by drifting pollen motes. | `1,700` tris; `Glow`, `Spin` |
| 12 | `choir.sunwell_bloom` | **Sunwell Bloom** *(Hearthtap — Lumen extractor)* | Giant **sun-catching botanical lily-chalice** blooming directly over a Hearthwell; five layered translucent ivory-and-coral petals slowly breathe open toward the sky, channeling condensed starlight through glowing golden sap-veins down into root-taps. | Radiant view inside the colossal open lily petals drinking white-gold starlight, luminous sun-sap droplets glistening on coral stamens. | `2,400` tris; `Spin` (stamen spire), `Glow` |
| 13 | `choir.hearttree` | **Hearttree** *(Tech — trains Chorister, Succession anchor)* | Tall, sculptural **mycelial willow-spire** whose translucent crystal-sap trunk reveals a vivid pulsing neural-root lattice; hanging glowing vine-chimes shift color dramatically whenever the player triggers **Bloom / Mire / Ember Succession**! | Awe-inspiring upward view of a glowing crystalline heartwood tree laced with emerald Understory filaments and hanging luminous blossoms. | `3,600` tris; `Glow`, `Spin` |
| 14 | `choir.cloud_roost` | **Cloud Roost** *(Production — Skyherd, Storm Owl, Hornet Cloud)* | Towering **spiral cliff-aerie & woven treetop bough-tower** with cantilevered twig-and-coral roosting perches, fluttering woven wind-streamers, and a glowing nesting crown high above the ground. | Sky-high portrait of mossy branching perches and woven coral nests suspended above drifting mist with glowing spore-lanterns. | `3,500` tris; `Spin` (wind chimes), `Glow` |
| 15 | `choir.elder_glade` | **Elder Glade** *(Production — Mammoth)* | Massive **megalithic living root-arch & stone-moss clearing** wide enough for a Mammoth to stride through — colossal intertwined tusk-shaped cedar arches adorned with ancient carved bone-and-coral wind-totems. | Grand framing of towering braided ancient cedar arches festooned with mossy totems and golden sunbeams piercing canopy mist. | `4,200` tris; `Glow` |
| 16 | `choir.spore_spire` | **Spore Spire** *(Tech — Canopy support)* | Slender **tiered mushroom-cap & coral-flute broadcast tower** releasing delicate vertical rings of bioluminescent spores into the air to sustain outer Living Canopy fields. | Stylized close-up of layered glowing shelf-fungi spiraling up a fluted coral spire emitting shimmering emerald spore halos. | `2,200` tris; `Spin`, `Glow` |
| + | `choir.molt_chamber` | **Molt Chamber** *(Add-on -> Brood Grove, +25% train speed & T2 upgrades)* | Curved translucent **amber-chitin conservatory cocoon** grafted smoothly onto the Brood Grove's outer root wall, illuminated by pulsing evolutionary mycelium threads inside. | Close-up of an iridescent amber-and-moss conservatory pod glowing softly with delicate interior root filaments. | `1,100` tris |

---

### 2.3 RORGH — 8 Buildings + 1 Add-on (*Porcelain Cathedrals & Floating Halo Reliquaries*)
*Shared Architectural Trim Sheet:* Fluted bone-white porcelain colonnades, mirrored smoked obsidian domes, burnished gold filigree lancet arches, hovering counter-rotating halo rings, warm incense glow, stained-glass inlays.

| # | Game ID | Name & Role | Silhouette & Architectural Design | Selection Portrait Framing | Tri Budget & Hooks |
|---|---|---|---|---|---|
| 17 | `rorgh.reliquary` | **Reliquary** *(HQ — trains Pilgrim, Lattice/Procession anchor)* | Monumental **domed white-porcelain circular sanctuary** encircled by four sweeping curved flying-buttress petals and crowned by a large **floating golden harmonic astrolabe ring** slowly revolving above a black-glass central oculus. | Majestic architectural portrait of the gleaming white-porcelain dome, mirrored obsidian oculus, and hovering golden halo rings bathed in warm choral light. | `4,800` tris; `Spin`, `SpinInner`, `Glow` |
| 18 | `rorgh.chorus_hall` | **Chorus Hall** *(Production — Willbearer, Chanter, Weaver, Visitor, Shepherd)* | Twin-aisled **liturgical nave & warp-in amphitheater** with high arched bone-ceramic ribs opening toward a sunken obsidian floor mirror where golden warp-in chevrons ignite during training. | Atmospheric view down a luminous porcelain cathedral nave lined with golden tuning-pillars and warm floating censer smoke. | `3,500` tris; `Spin`, `Glow` |
| 19 | `rorgh.relay` | **Relay** *(Supply `+8` & Procession field pylon)* | Iconic graceful **floating split-obelisk chalice** — two slender curved white porcelain crescents cradling a levitating vertical golden diamond-prism that projects the circular **Procession warp-in mandala** onto the terrain. | Crisp radiant close-up of a levitating golden choral prism suspended between smooth curved bone-ceramic prongs. | `1,700` tris; `Spin`, `SpinInner`, `Glow` |
| 20 | `rorgh.chorus_lens` | **Chorus Lens** *(Hearthtap — Lumen extractor)* | Ornate **three-spired porcelain observatory cradle** suspending a multi-faceted **stained-glass & gold focal lens** horizontally over a Hearthwell, refracting liquid starlight into focused golden choral beams. | Luminous close-up of gilded cathedral rings focusing white-gold starlight through intricate violet-and-amber stained-glass optics. | `2,400` tris; `Spin`, `SpinInner`, `Glow` |
| 21 | `rorgh.sanctum` | **Sanctum** *(Tech — Perspectives, Upgrades, Procession)* | Sacred **octagonal archive of Testimony** — tiered obsidian stained-glass rotunda wrapped in vertical golden harp-filigree ribs, housing three glowing floating memory-vessels (visually brightening as Earthan, Choir, and Unwritten Perspectives unlock!). | Reverent view of three hovering golden relic vessels glowing softly inside a stained-glass obsidian-and-porcelain rotunda. | `3,600` tris; `Spin`, `Glow` |
| 22 | `rorgh.procession_gate` | **Procession Gate** *(Production — Cantor, Censer, Herald, Seraph)* | Colossal **standing circular golden triumphal portal** framed by sweeping asymmetrical porcelain angel-wing buttresses — a shimmering vertical veil of warm choral starlight ripples inside the arch. | Dramatic low-angle shot of the soaring white-and-gold circular Procession arch shimmering with golden harmonic mist. | `3,800` tris; `Spin`, `SpinInner`, `Glow` |
| 23 | `rorgh.radiance_spire` | **Radiance Spire** *(Production — Hymn & Radiance Doctrine)* | Towering **cathedral pipe-organ bell-spire** composed of clustered ascending gilded resonant tubes encased in delicate white porcelain flying ribs and a hovering crown halo. | Heroic upward portrait of gleaming ascending golden organ spires piercing warm cathedral haze beneath a levitating halo. | `3,800` tris; `Spin`, `Glow` |
| 24 | `rorgh.nexus_beacon` | **Nexus Beacon** *(Tech — Procession support)* | Tall slender **suspended censer-lighthouse** with three concentric counter-rotating golden gimbal rings projecting wide warm golden harmonic resonance waves across nearby Relays. | Crisp focused close-up of triple rotating gilded filigree rings enveloping a radiant starlight censer core. | `2,200` tris; `Spin`, `SpinInner`, `Glow` |
| + | `rorgh.chorus_amplifier` | **Chorus Amplifier** *(Add-on -> Chorus Hall, +25% train speed & T2 upgrades)* | Sleek side-attached **golden harmonic resonator bell-dome** resting beside the Chorus Hall with floating acoustic tuning arcs linking into the main hall. | Tight framing on a resonant gilded acoustic dome humming with concentric golden light ripples. | `1,100` tris; `Spin`, `Glow` |

---

### 2.4 UNWRITTEN — 8 Buildings + 1 Add-on (*Half-Drawn Cathedrals & Layered Parchment Architecture*)
*Shared Architectural Trim Sheet:* Sculpted matte ivory-vellum slabs, layered offset parchment roof sheets, exposed glowing cyan blueprint wireframe ribs, dark graphite crosshatch recesses, bright vermilion corner crop-marks (`┌ ┐ └ ┘`) and floating drafting rulers.

| # | Game ID | Name & Role | Silhouette & Architectural Design | Selection Portrait Framing | Tri Budget & Hooks |
|---|---|---|---|---|---|
| 25 | `unwritten.scriptorium` | **Scriptorium** *(HQ — trains Draughtsman, Advance/Debt anchor)* | Breathtaking **half-solid, half-wireframe stepped ivory pavilion** resting atop an oversized luminous cyan blueprint floorplan with crisp vermilion registration corners; a huge suspended **rotating golden-cyan architectural compass & quill-spire** hovers above its open roofless atrium. | Striking architectural portrait of layered ivory vellum walls emerging out of glowing cyan geometric wireframe lines beneath a suspended drafting compass. | `4,800` tris; `Spin`, `SpinInner`, `Glow` |
| 26 | `unwritten.drafting_hall` | **Drafting Hall** *(Production — Skirmisher, Eraser, Marginal, Revisionist, Skyfold)* | Open-framed **cantilevered studio hall** whose folded parchment roof planes tilt upward like drafting tables, revealing glowing cyan holographic unit blueprints hanging in mid-air inside its double-width archway. | Crisp studio-lit view into a layered vellum drafting studio where cyan schematic lines materialize into solid ivory figures. | `3,500` tris; `Spin`, `Glow` |
| 27 | `unwritten.folio_cache` | **Folio Cache** *(Supply `+8` & Palimpsest Frame projector)* | Sculptural **vertical stacked monolith of floating folded vellum folios** bound by glowing cyan blueprint corner-brackets that project crisp right-angle drafting lines outward to form the **Palimpsest Frame**! | Clean graphic close-up of levitating ivory parchment volumes illuminated by crisp cyan blueprint border lines and a vermilion ribbon marker. | `1,800` tris; `Spin`, `Glow` |
| 28 | `unwritten.margin_siphon` | **Margin Siphon** *(Hearthtap — Lumen extractor)* | Precision **inverted fountain-nib & caliper tripod** straddling a Hearthwell — three graphite-and-ivory drafting legs suspend a glowing translucent inkwell siphon that draws golden starlight upward and refracts it into shimmering cyan-gold **Margin Ink**. | Dramatic close-up of an oversized sculpted ivory-and-graphite nib-siphon drawing swirling starlight into a luminous calibrated glass inkwell. | `2,300` tris; `Spin`, `Glow` |
| 29 | `unwritten.observatory` | **Observatory** *(Tech — Insight, Upgrades, Frame)* | Iconic **unfinished split-dome planetarium** — left hemisphere solid carved ivory stone, right hemisphere glowing open cyan meridian wireframe — housing a giant rotating brass-and-cyan drafting-eye telescope scanning the horizon. | Atmospheric view of the split half-solid/half-blueprint observatory dome framing a glowing cyan surveying lens against a dark Margin sky. | `3,600` tris; `Spin`, `SpinInner`, `Glow` |
| 30 | `unwritten.cathedral` | **Cathedral** *(Production — Surveyor, Redactor, Draft Golem, Palewing)* | Soaring **half-drawn Gothic-origami basilica** — sweeping pointed ivory arches transition seamlessly midway upward into glowing cyan architectural elevation blueprints and floating vermilion dimension callout lines! | Unforgettable low-angle portrait of soaring ivory cathedral arches dissolving gracefully into luminous cyan schematic grids and red proof-lines. | `4,200` tris; `Spin`, `Glow` |
| 31 | `unwritten.palimpsest_hall` | **Palimpsest Hall** *(Production — Treatise, `Revision` 2s time-rewind!)* | Grand **layered double-exposed sanctuary** — a solid ivory hall visually overlapped by a slightly rotated translucent cyan-ghosted "second draft" of itself, crowned with a glowing **rotating circular timeline-clock astrolabe** (pulsing dramatically when `Revision` rewinds nearby units!). | Surreal crisp close-up of overlapping solid ivory and cyan ghosted arches surrounding a luminous circular rewind-dial astrolabe. | `4,000` tris; `Spin`, `SpinInner`, `Glow` |
| 32 | `unwritten.margin_spire` | **Margin Spire** *(Tech — Frame support)* | Tall razor-slender **vertical drafting plumb-line & floating corner-bracket obelisk** — disconnected ivory segments aligned purely along a blazing cyan vertical axis with red margin calibration ticks. | Minimalist dramatic shot of floating carved ivory obelisk tiers pinned along a glowing cyan architectural axis line. | `2,200` tris; `Spin`, `Glow` |
| + | `unwritten.revision_desk` | **Revision Desk** *(Add-on -> Drafting Hall, +25% train speed & T2 upgrades)* | Compact side-annex **slanted illuminated drafting table & glowing cyan lightbox** complete with miniature floating T-square, vernier calipers, and vermilion stamp seals. | Tight graphic close-up of a glowing cyan architectural drafting desk strewn with crisp parchment schematics and red editorial stamps. | `1,100` tris; `Glow` |

---

## 3. RESOURCES & NEUTRAL MAP OBJECTS (Soil, Starlight & Precursor Relics)

Strictly honoring `docs/55-economy.md`: **NO generic blue crystal spikes, NO sci-fi gas geysers!** Every resource & neutral object gets its own folder in `art_source/resources/` or `art_source/props/`, its own Orthographic Model Sheet, and its own **Selection Portrait** (shown when a player clicks a node or rock!).

### 3.1 `loam_bed` — Loam Bed *(Common Resource: `loam`)*
* **3D Design (3 Visual Depletion States driven by `Remaining / InitialAmount`):**
  * **Rich (`>50%`):** Stepped, organic dark-peat terraced living soil mound ringed by smooth river-worn basalt border stones, topped with lush vibrant **celadon-jade shoots**, curling miniature ferns, and slow upward-drifting emerald-gold nutrient spore motes (`Glow` / gentle particle emitter).
  * **Half-Harvested (`1%–50%`):** Terraces carved halfway down with exposed dark fertile soil furrows and sparser shoots.
  * **Depleted (`0%`):** Flattened quiet bare dry soil depression with dormant greyed stones (instant macro readability at a glance!).
* **Selection Portraits (2 variants via OpenRouter):**
  * `loam_bed.png`: Rich painterly close-up of dark terraced living Hearthline soil sprouting luminous jade botanical shoots with warm floating golden-green motes.
  * `loam_bed_depleted.png`: Quiet desaturated bare excavated soil basin with dormant mossy border stones.
* **Budget:** `1,400` tris, `1024×1024` PBR texture.

### 3.2 `hearthwell` — Hearthwell *(Rare Resource: `lumen` — requires Hearthtap)*
* **3D Design (3 States + Clean Hearthtap Socket):**
  * **Active Untapped:** A sunken circular **Long Garden precursor basin** carved from weathered dark basalt and patinated bronze astrolabe inlays, brimming with swirling **white-gold liquid starlight** (`GlowCore`) and tiny levitating translucent starlight droplets orbiting slowly above the rim (`SpinShards`) — with a low luminous rim light casting warm golden glow onto adjacent ground!
  * **Tapped (Hearthtap built on top):** Hearthtap (`Lantern Kiln`, `Sunwell Bloom`, `Chorus Lens`, `Margin Siphon`) seats cleanly into the outer basalt ring so the golden pool stays visible beneath the extractor's legs/petals!
  * **Depleted (`0%`):** Basin goes dark and cold — tarnished obsidian stillness with faint fading embers (`docs/55-economy.md`).
* **Selection Portraits (2 variants via OpenRouter):**
  * `hearthwell.png`: Mesmerizing close-up of a carved precursor basalt-and-bronze starlight basin filled with radiant swirling white-gold liquid light and floating luminous motes.
  * `hearthwell_depleted.png`: Dark, quiet empty precursor stone well with extinguished bronze rings under cold shadow.
* **Budget:** `1,600` tris, `1024×1024` PBR texture + swirling UV/emissive shader.

### 3.3 Neutral Map Objects (`art_source/props/`)
* **`watchtower` — Precursor Astrolabe Watchtower:** Slender weathered basalt-and-bronze precursor pillar supporting a suspended floating **astrolabe sighting sphere** inside concentric bronze rings (`Spin`). Sphere & ground capture-ring shift cleanly from cool alabaster (neutral) to the controlling team's color (or pulsing amber-white when contested). Includes `watchtower.png` portrait!
* **`destructible_rocks` — Shattered Basalt Outcrop:** Clustered angular dark-slate volcanic/precursor ruin boulders wedged with mossy cracks and bronze surveyor pins; visually cracks further at `<50%` HP and collapses into flat passable rubble decals on destruction. Includes `destructible_rocks.png` portrait!
* **`bridge_segments` — Modular Hearthline Span Bridges:** Replacing flat `#a37b4d` brown quads! Warm weathered timber-and-dressed-sandstone bridge deck segments with low carved side-parapets, bronze bollard lanterns at bridgeheads, and stone piers plunging down into the water below — visually **100% unmistakable from shallow-water fords**!

---

## 4. SIX HEARTHLINE MAP BIOMES (Replacing Single Solid Olive Green!)

Vibecraft already ships 8 skirmish maps + 31 campaign maps across distinct environments (`docs/50-maps-and-water.md`). Adding a simple `"biome"` field to scenario metadata lets `WorldView3D` load biome-specific terrain textures, water tints, cliff strata, and directional sun mood — giving every map a memorable visual identity!

| Biome ID | Maps Using It | Land Palette & Texture | Water Mood | Cliffs & Lighting Mood |
|---|---|---|---|---|
| **`hearthline_meadow`** | `Hearthline Crossing`, `Twin Rivers`, Earthan Act I | Muted mossy highland grass, soft terraced loam footpaths, subtle wildflower/pebble macro variation | Translucent turquoise shallows with pebble bed & white ford foam; rich Prussian-teal deep river | Layered slate-grey stone cliffs; warm golden late-morning Hearth sunlight + cool sky fill |
| **`drowned_terrace`** | `Drowned Terrace`, Choir coastal missions | Pale coastal limestone flagstones, damp mossy beach sand, weathered tidal steps | Vivid aquamarine reef shallows showing coral/sand caustics; deep sapphire open bay | Sea-carved pale limestone cliffs; bright crisp coastal afternoon light |
| **`highland_canal`** | `Highland Canal`, mountain campaign maps | Cool alpine slate-grass plateaus, carved stone canal embankments, dressed cobblestone ramps | Clear glacier-jade canal shallows; dark steel-blue deep reservoirs | Sharp dark basalt vertical strata with bronze precursor drainage vents; crisp crisp high-altitude sun |
| **`glass_flats`** | `Glass Flats`, Unwritten / Curator missions | Pale wind-swept salt-slate & subtly reflective vitrified glass dust, faint precursor grid scars | Silvery-cyan mirror shallows; deep midnight-indigo basins | Fractured obsidian-glass ridges; cool ethereal silver-gold twilight lighting |
| **`ember_basin`** | `Ember Basin`, Choir Ember / Act II crisis | Dark volcanic ash-loam veined with sprouting bright green fire-renewal moss & warm slate | Smoky bronze-teal mineral ponds; deep charcoal thermal waters | Cracked charcoal basalt with subtle warm under-glow seams; dramatic amber-ochre dusk sun |
| **`ninefold_sanctum`** | `Fourfold Verge`, `Ninefold Basin`, Finale `01–03` | Ancient Long Garden mosaic paving half-reclaimed by living moss, concentric bronze astrolabe floor inlays | Luminous clear starlight-reflecting canals; deep cosmos-blue central lake | Monumental carved precursor stone terraces; dramatic dying-star golden-amber key light + violet Quiet shadows |

### Faction Ground Overlays (Shaders Replacing Flat Translucent Discs!)
* **Choir Living Canopy:** Soft noise-masked organic ground decal shader spreading from Hearthroots/Hearttrees/Spore Spires:
  * **Bloom:** Lush flowering emerald moss + soft golden-green pollen sparkles.
  * **Mire:** Dark glistening damp peat + creeping violet-teal bioluminescent fungi tendrils + clinging ground mist.
  * **Ember:** Charred cracked bark-earth glowing with warm orange renewal veins + drifting ash embers.
* **Rorgh Procession Field:** Crisp golden liturgical floor mandala (subtle concentric filigree rings & rotating outer glyph band, soft additive glow over terrain).
* **Unwritten Palimpsest Frame:** Subtle pale parchment-wash tint bounded by crisp **glowing cyan architectural blueprint grid lines** and bold **vermilion `[ ]` corner registration brackets**!
* **Earthans Planted Standard:** Crisp painted amber-gold calligraphic ring on the terrain with gentle inward pulse whenever Banner Guard infantry stand inside.

---

## 5. Godot `WorldView3D.cs` Rendering & Lighting Upgrade Blueprint

This is the exact engineering checklist our Technical Art Director hands to developers so the upgraded 3D assets and terrain actually look AAA inside Godot 4.7.2:

### 5.1 Renderer Evaluation: `Forward+` (Desktop Default) with `GL Compatibility` Fallback
Currently `project.godot` locks `renderer/rendering_method="gl_compatibility"`.
* **Recommendation:** Keep `gl_compatibility` verified for headless CI/software-WebGL/old GPUs, OR evaluate switching Desktop builds to **`forward_plus`** (or **`mobile`** Vulkan/Metal) where `SSR`/soft shadows/decal projectors/SDFGI/high-quality glow work effortlessly. Even **staying on `gl_compatibility`**, 90% of the visual transformation below works cleanly on OpenGL 3.3!

### 5.2 Six High-Impact `WorldView3D.cs` Upgrades (Ranked by Visual Bang-for-Buck)

1. **Chunked Sculpted Terrain Mesh + Splatmap Shader (Replaces `BuildTerrain` 1×1 Quads!):**
   * Generate one smooth vertex-colored / splatmap-textured `ArrayMesh` (or 16×16 chunks) per map instead of flat unconnected 1×1 quads!
   * Blend **Land / Path / Shallow-Bed / Deep-Bed / Ramp** smoothly using a `4-channel splat texture` + micro/macro seamless PBR albedo & normal maps generated via OpenRouter (`512×512` seamless tiles) — eliminating the jarring checkerboard grid!
   * Generate **actual 3D beveled cliff walls & side skirts** between high ground (`elevation > 0`), low ground (`0`), and cliffs (`#`) using triplanar rock-strata UV mapping so terraces have real vertical depth and cast real shadows!
   * Render **3D modular bridge props** over every contiguous `TerrainKind.Bridge` run instead of flat brown quads.

2. **Animated Stylized Water Plane Shader:**
   * Place a continuous translucent `WaterMesh` plane at `y = -0.08` over all water tiles with a custom Godot `spatial` shader:
     - **Depth-based color gradient:** Smooth transition from warm sandy turquoise (shallow water, clearly showing riverbed pebbles + animated Voronoi caustics) to rich dark indigo (deep water, stronger dual-scrolling normal ripples).
     - **Shoreline & Bridge-Pier Foam:** Animated stylized white foam line hugging every land/shallow-water edge and bridge pier — making shallow-water fords immediately readable!
     - **Unit Water Interaction:** Expanding ring decals around wading/aquatic/hover units (`Firecart`, `Quillback`, `Scythe Mantis`, `Tide Serpent`, `Chanter`, `Marginal`).

3. **Soft GPU-Filtered Fog of War (Replaces Pixelated 1×1 `BuildFog` Quads!):**
   * Instead of a `MultiMesh` of hard-edged `1×1` dark quads, write visibility (`0 = shroud/unexplored, 0.55 = explored-fog, 1.0 = visible`) into a tiny `Width × Height` `ImageTexture` (`R8`) updated per tick with linear texture filtering (`FilterMode.Linear`) + smooth temporal lerp (`~0.18s` fade)!
   * Sample that texture inside a single map-wide overlay shader (or directly inside the terrain/water shader) with subtle animated cloud-noise along the fog frontier — transforming blocky Minecraft fog into silky *StarCraft II* fog!

4. **Studio RTS Lighting, ACES Tonemapping & Selective Glow:**
   * Upgrade `WorldEnvironment`:
     - `TonemapMode = ACES` (prevents blown-out whites, deepens shadow richness).
     - `GlowEnabled = true` with high threshold (`1.05`) and soft intensity (`0.35`) so ONLY true emissives (Hearthwells, Lumen, shields, cyan Unwritten lines, muzzle flashes) get a crisp dreamy halo!
     - `ProceduralSkyMaterial` (used for ambient IBL/sky reflections on porcelain & obsidian glass — huge difference for Rorgh and Earthans!).
   * **3-Point Stylized RTS Rig:**
     - **Key Light:** Warm Hearth golden-white directional sun (`#FFF1D6`, energy `1.15`, `ShadowEnabled = true`, soft PCF5 shadows, tight orthogonal shadow frustum following camera!).
     - **Sky/Bounce Fill:** Cool teal-slate fill (`#8BB2D9`, energy `0.38`) from opposite angle so shadows are rich cool blue-teal instead of dead grey-black.
     - **Subtle Rim Backlight:** Soft warm-white rim light (`energy = 0.25`) catching unit shoulders & helmets at 35.3° pitch!

5. **Grounded Soft Contact Shadows + Crisp Diegetic Selection Rings:**
   * Add a lightweight soft radial AO shadow blob quad (`y = +0.015`) beneath every ground/hover unit (and offset downward for air units so players can judge exact air-unit ground position instantly!).
   * Upgrade selection circles from plain flat lines to crisp double-ring stylized tactical brackets (green=own, gold=primary focus unit, coral-red=enemy, cyan=neutral/resource) with subtle corner ticks.

6. **Kinetic Combat VFX & Material Shaders:**
   * **Unwritten Echo Shader:** Dedicated Godot `ShaderMaterial` for Echoes (translucent cyan Fresnel rim + subtle scrolling blueprint grid lines + gentle screen-space dither/alpha `0.55` for owner; crisp switch on `Observed`!).
   * **Rorgh Lattice Threads:** Upgrade `ImmediateMesh` gold threads with subtle scrolling energy-pulse shader + shield impact ripple flashes!
   * **Faction-Distinct Projectiles:** Glowing amber bolts/dragon-shells (Earthans), acid globs/coral quills/bio-lightning (Choir), harmonic starlight orbs & continuous golden beams (Rorgh), cyan calibration darts & vermilion strikethrough arcs (Unwritten).
