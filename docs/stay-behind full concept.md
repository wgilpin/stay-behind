# Stay-Behind (Working Title) — Full Game Concept

## 1. High Concept
A solo, two-layer survival and small-unit tactics game set in Russian-occupied Britain. You are a British Army Reserve soldier who wakes alone in an abandoned hospital after the front line has rolled past. Pre-war Churchillian stay-behind plans seeded the countryside with buried caches and sabotage cells, but your link to the network is gone. Scavenge to stay warm and combat-ready, fight asymmetric skirmishes, vet and recruit survivors, and seed four-person resistance cells across a UK region until liberation.

### Reference Touchstones
- **Valheim**: Survival items (hot food, warmth, dry kit) act as combat readiness buffs rather than *Rust*-style starvation timers.
- **Squad Leader**: High-lethality small-unit firefights decided by line-of-sight, cover, suppression, flanking, and morale rather than hit-point trading.
- **Traveller**: Grounded character generation, skill specialisation, permadeath, and emergent narrative.
- **7 Days to Die**: Building-by-building scavenging across recognisable everyday structures (pharmacies, shops, farms, council depots).
- **Call of Duty: Modern Warfare**: Contemporary weapons, drones, thermal optics, and contested electronic warfare.

---

## 2. Design Pillars
- **Readiness Over Plate-Spinning**: Food, water, heat, and dry clothing determine stamina, weapon handling, and morale resilience in contact. Entering an ambush soaked and freezing gets people killed.
- **Unbroken Tactical Clock**: Isometric real-time with spacebar pause keeps scavenging, covert movement, and combat on one continuous timeline without *XCOM*-style pod transitions.
- **Survival vs. Signature**: Shelter is clandestine, never fortified. Stoves, generators, and radio transmissions restore readiness and charge batteries, but emit smoke, heat, and RF signatures that compromise the hideout.
- **Seed and Move On**: Your active travelling squad is capped at four. Surplus recruits, weapons, and supplies are invested into local stay-behind cells to flip districts from Red to Amber, preventing late-game hoarding and micromanagement bloat.
- **Contested Modern Spectrum & UK Weather**: Drones, radios, EW jamming, rain, fog, and snow dynamically reshape reconnaissance and stealth from mission to mission.

---

## 3. Setting & Campaign Arc
- **Opening**: Wake up in an empty NHS or military hospital behind Russian lines with minimal kit and no contact codes for local stay-behind Operational Bases (OBs).
- **Playable Theatre**: One bounded UK region of 8–12 districts (market towns, sunken lanes, hedgerow farmland, uplands, rail junctions, coastal approaches, and airfields).
- **Autonomous National War**: The wider UK war runs as a background simulation outside direct player control. Nearby regular battles spill over into your sector via heavier patrols, refugees, hunted British stragglers, and intense EW noise.
- **District Control (Red / Amber / Green)**:
  - **Red**: Under firm Russian Administration and military patrol. Hostile environment, scarce intel, no passive support.
  - **Amber**: Anchored by a player-built stay-behind cell. Provides radio intel, safe transit, cache access, and trickle supplies into adjacent districts. Russian counter-insurgency sweeps can roll weak Amber cells back to Red, forcing you to return or write them off.
  - **Green**: Liberated by allied regular forces via the national war simulation.
- **Succession & Loss**: Individual permadeath applies to all characters, including your original protagonist. If the leader dies, command passes to a surviving squadmate—or to an established Amber cell member if the travelling four-person team is wiped. Defeat occurs only if all active squadmates and seeded cells are eliminated.
- **Campaign Victory**: Hold and destabilise the regional sector until all districts reach Amber or Green.

---

## 4. Two-Layer Gameplay Structure

### Layer 1: Regional Map (Ordnance Survey Layer)
- Topographic 1:50,000-style regional map governing travel, time of day, weather fronts, comms, and hideout management.
- **Route Planning**: Move on foot or stolen transport along B-roads, bridleways, disused railway lines, and woodland, trading travel speed against checkpoint and drone exposure.
- **Hideout Management**: Assign shelter tasks (cooking, drying kit, battery charging, radio monitoring, equipment repair, wound treatment) while monitoring local compromise levels.
- **Network Management**: Track faction activity, decode intercepted comms, rescue hunted British regulars before sweeps catch them, and hand over surplus recruits and gear to establish Amber cells.

### Layer 2: Isometric Tactical Layer
- Discrete rural, suburban, and urban UK maps built from hand-authored scenes and stitched POI chunks.
- **Real-Time with Spacebar Pause**: Issue simultaneous movement, stance, fire, drone, and inventory orders at any time; dialogue pauses the world clock.
- **Strict Fog of War**: Terrain geometry you have seen remains visible, but NPCs and vehicles render only inside squad vision cones or active drone feeds. Off-screen threats generate directional audio cues (diesel engines, boot steps, rotor whine, radio chatter).
- **Three Seamless Tactical Modes**:
  1. **Grey-Man Stealth**: Walk into occupied towns wearing civilian coats over concealed pistols. Avoid checkpoints, informants, and prolonged scrutiny while trading, scouting, or meeting contacts.
  2. **Covert Scavenging & Prep**: Cache heavy bergens outside the target area, loot pharmacies or buried stay-behind bunkers, rig demolition charges, and set fields of fire.
  3. **Small-Unit Combat**: Execute short, violent ambushes and break contact before Russian rapid-reaction forces, armoured patrols, or mortar fire lock down the map. Mauled patrols fall back to cover to regroup and keep fighting, while lone or broken survivors try to bolt off-map as runners—eliminating the whole patrol leaves no witnesses, whereas any runner who escapes compromises the area, spikes hideout/district suspicion, and triggers post-fight QRF sweeps.

---

## 5. Core Systems

### Survival, Wounds & Shelter
- **Food & Water**: Maintain physical stamina, carry capacity, and wound recovery rate; hot rations cooked at shelter grant temporary cold-weather resilience.
- **Heat & Dry Kit**: Wet British weather drains core warmth, slowing aim, reload speed, and movement. Drying kit requires shelter time and heat sources.
- **Wounds & Healing**: Gunfire and shrapnel cause bleeding, mobility penalties, and shock in combat. Post-combat recovery is accelerated relative to real life (days rather than months) but non-zero, consuming scarce antibiotics and keeping injured fighters off the line.
- **Covert Hideouts**: Barn lofts, derelict cottages, culverts, and concealed stay-behind bunkers. Lighting fires (smoke/thermal), running generators (noise/heat), or transmitting on radios (RF) pushes up a district suspicion/triangulation meter until the squad must relocate.

### Loadout Tiers & Bergen Caching
- **Grey-Man**: Civilian clothing, concealed handgun or knife, pocket medical items, handheld radio. Blends into civilian areas; minimal firepower.
- **Fighting Order**: Chest rig/webbing, assault rifle, spare magazines, grenades, trauma kit, compact drone. Full tactical mobility; immediately hostile on sight.
- **Marching Order**: Fighting order plus heavy bergen carrying rations, water, sleeping bags, spare ammo crates, explosives, and batteries. Severe combat mobility and stealth penalties; bergens must be physically stashed in ditches, barns, or car boots before an engagement, risking loss if patrols cut off your withdrawal route.

### Drones, Comms & Electronic Warfare (EW)
- **Recon & Payload Drones**: Portable quadcopters extend line-of-sight over hedgerows and rooftops, at the cost of battery life, rotor noise, and occupying one operator.
- **Noisy EW Spectrum**: Russian EW degrades drone video range and radio comms—especially when regular Russian brigades occupy adjacent districts. Active transmissions emit RF signatures that Russian direction-finding teams can pinpoint.
- **Scavenged & DIY EW Gear**: Steal, salvage, or assemble spectrum scanners, directional antennas, and short-range jammers from telecom vans, council depots, or downed Russian drones to blind enemy quadcopters or delay QRF calls.

### Weather & Seasons
- **Rain & Fog**: Grounds light drones on both sides, compresses visual sightlines, muffles footsteps, and accelerates wet/cold penalties.
- **Frost & Snow**: Exposes footprints for patrols to track, increases hideout fuel consumption, and makes thermal signatures stand out starkly against cold ground.
- **Day / Night**: Night aids infiltration and travel on the OS map, but exposes careless movement to Russian thermal optics.

### Characters, Psych Profiles & Recruitment
- **Skills & Backgrounds**: Reserve soldiers, hunted regular infantry, signallers, paramedics, gamekeepers, mechanics, telecom engineers, and local youths.
- **Simple Psychological Profiles**: Each NPC carries compact traits (e.g., Resolve under fire, Caution/Discipline, Motive/Loyalty) read during paused dialogue and tested under stress:
  - In combat, traits govern how quickly a character becomes suppressed, pinned, or breaks cover.
  - On the regional map, traits determine whether a recruit anchors an Amber cell reliably, panics during sweeps, or leaks intel to Russian Administration.

### Logistics & Gear
- **Ammunition Economy**: Pre-war British 5.56mm NATO and stay-behind demolition stores are finite unless buried caches are unlocked; prolonged fighting pushes cells toward scavenged Russian 5.45mm/7.62mm rifles, rigs, and ammo.
- **Churchillian Caches**: Hidden underground Operational Bases holding pristine weapons, explosives, rations, and encrypted radios—accessible only by finding or recruiting surviving stay-behind saboteurs who hold grid references and recognition codes.

---

## 6. Factions & NPC Ecosystem
- **Russian Military (Regulars)**: Mechanised infantry, recon/FPV drone teams, EW units, and rapid-reaction patrols. High lethality and body armour; engaging them directly burns ammo and invites overwhelming escalation.
- **Russian Administration**: Occupation police, checkpoints, ration authorities, comms relays, fuel convoys, and collaborator handlers. Primary sabotage and ambush targets to weaken district control and starve military logistics.
- **British Military Remnants**:
  - **Hunted Regulars**: Cut-off squads under active Russian pursuit; high-value rescues that bring military skills and weapons if reached in time.
  - **Lone Saboteurs**: Fellow stay-behind operatives holding cache locations, EW parts, and local intelligence.
- **British Civilians**:
  - **Passive Civilians**: Everyday townsfolk trying to get by; provide crowd cover in towns, barter opportunities, or accidental sightings near hideouts.
  - **Disorganised Anti-Russian**: Eager but untrained locals who make willing recruits or couriers, or get wiped out if left unguided.
  - **Pro-Russian Collaborators**: Informants and local administrators who spot grey-man infiltrators and report hideout smoke or movement.
  - **Warlords & Gangs**: Armed opportunists hoarding diesel, antibiotics, and food; rival scavengers who can be raided, coerced, traded with, or played against Russian patrols.

---

## 7. Incremental Build Roadmap
1. **Slice 1 — Tactical Combat Sandbox**: One hand-authored rural UK map, four-person RTwP squad control, pre-set readiness buffs, physical bergen caching, LOS fog of war, weather shifts, drone + EW noise, and Russian patrol AI.
2. **Slice 2 — Hideout Loop & Stitched POIs**: Persistent squad state across missions, post-fight runner escape consequences (escaped patrol survivors spiking local alert and hideout compromise), covert shelter management (heat, food, wounds, signature compromise), ammo calibre scarcity, and stitched UK terrain chunks.
3. **Slice 3 — Regional OS Layer & Cell Seeding**: 8–12 district county map, Red-to-Amber cell handovers, buried Churchillian caches, Russian Administration vs Military escalation, and the autonomous national war simulation.
4. **Slice 4 — Grey-Man Towns & Psych Profiles**: Occupied town maps, civilian disguise rules, paused recruitment/vetting dialogue, collaborator suspicion, and rival scavenger gangs.