# Seeded Persistent Parish Sector & Garrison Attrition

## Problem

In Slice 2B/2C, raids launch into isolated `60m × 180m` single-target corridors (`WoodlandBase → Lane → one menu-selected POI`) where the squad's woodland OB hatch effectively teleports 120m south of whichever target was chosen on the Hideout screen. For a solo developer building Stay-Behind UK, playtesting has already exposed the limits of these bowling-alley routes: cramped approaches block quiet lateral flanking (`ISS-12`), small 4-man QRF waves can be farmed in stand-up shootouts instead of forcing sabotage, and menu-picked raids eliminate the core 14-day Auxiliary loop of climbing out into your own parish purely to recce and scavenge, stumbling into roving foot patrols, stashing kit forward, and working multiple walking-distance targets over two weeks. Doing nothing means either building Slice 3's regional OS layer on top of disconnected corridor arenas or sinking weeks into a custom Godot `EditorPlugin` (`ISS-7`) before proving a persistent multi-POI sector is fun.

## Proposed change

Replace disconnected single-POI raid corridors with a compact (~`200m × 240m`), seed-generated **persistent parish tactical map** that serves as the squad's operational sector across a ~2-week stay. At sector start, pure data generation lays out 1–2 country roads, a Built-Up Area (BUA) zone, non-overlapping POIs (reusing `Farmstead`, `RoadsideRelay`, and 2–3 enterable scavenge cottages), closed UK house shells with garden walls/hedges along BUA road frontages, the squad's woodland OB hatch on one fringe, and a **Russian QRF Garrison base** on the opposite side of town. Every building, road, hedge, and POI stays frozen at the same coordinates for the entire tour so sightlines and cover remain completely consistent. Because it is the cell's home town, pre-war geography (roads, hedges, farms, houses, masts) starts visible in dimmed fog on Day 1, while Russian occupation additions (razor wire, sandbags, vehicles, generators, loot crates, patrols) remain hidden until observed—with spotted fixed installations remembered on the map across days. Cut fences, pried doors, looted containers, wrecked targets, and forward bergen/supply stashes persist across sorties. QRF physically dispatches across the parish from the far-side Russian base—strong enough on Day 1 to make stand-up wave-farming suicidal—while sabotaging outlying comms/fuel/infrastructure and bleeding patrols drains the finite local garrison until driving QRF/garrison strength to zero wins the sector; hitting 100% OB compromise causes the Russians to locate and blow the bunker, destroying its stockpile and forfeiting the sector.

## Key decisions made during exploration

- **One shared multi-POI 3D parish per sector at a compact (~`200m × 240m`) scale**: Provides lateral flanking routes, pure recce/scavenge trips, roving patrols, and multiple walking-distance targets around one OB without turning Day-10 return walks into tedious multi-minute commutes (validated by `180m` routes already warranting whole-squad selection).
- **Seeded runtime layout generation over a Godot `EditorPlugin`**: Generates roads, BUA zone, non-overlapping POIs, roadside house shells, woodland OB, and opposite-side QRF base automatically from a seed in pure F#, avoiding Godot editor friction and superseding `ISS-7` while keeping even the solo author surprised during recce.
- **Frozen layout geometry + persistent multi-day parish state**: Building, road, hedge, POI, OB, and QRF base transforms are rolled once at sector creation and persisted in `OperationState` for consistent LOS; cut wire, pried doors, looted containers, wrecked fixtures, and dropped forward stashes/bergens (no longer forfeited on Fighting Order extraction) persist across days while roving patrols re-roll daily.
- **"Pre-war town known, Russian occupation hidden" Fog of War**: Pre-war roads, hedges, and structures are visible in dimmed fog from Day 1, whereas post-invasion fortifications, vehicles, loot crates, and patrols only appear once seen by a squadmate or drone, with fixed installations remembered thereafter.
- **Physical far-side QRF garrison with strong initial waves and zero-out sector victory**: QRF deploys physically from the Russian base (making target distance govern response time) at a strength that punishes early stand-up fights; infrastructure sabotage and patrol attrition bleed the garrison down until reducing local QRF/garrison capacity to zero wins the sector.
- **100% OB compromise destroys the bunker and loses the sector**: Reaching 100% compromise means the Russians find and blow up the OB and its stored armoury/supplies; if the squad is not inside when it blows, survivors can move on to another sector's OB in the wider campaign, while the compromised sector is lost.
- **Closed exterior shells for BUA roadside filler**: Hand-authored POIs and 2–3 scavenge-cottage prefabs remain enterable, while auto-placed BUA roadside houses are closed sightline-blocking shells with garden walls/alleys to avoid doorway, roof-cutaway, and empty-room bloat.
- **Sortie pacing via pack capacity and weather/readiness drain**: Full bergens and cold/wet/stamina wear naturally pull the squad back down the hatch on quiet recce trips without pulling Slice 5's day/night and street-exposure rules forward.

## Open questions

- **Garrison attrition math & final win trigger**: How much garrison/QRF strength is removed by infrastructure sabotage (comms relay, fuel/generators, vehicles) versus patrol/QRF casualties, and does sector victory trigger immediately when garrison QRF hits zero or require sabotaging the weakened Russian base itself?
- **OB compromise destruction timing**: When OB compromise hits 100%, is the bunker blown during the post-extraction/overnight transition (wiping stored kit while letting an extracted or escaping squad abandon the sector, vs. killing the squad if compromised by overnight stove/radio signature), or via an active surface sweep?
- **Initial POI roster for the slice**: Beyond `Farmstead`, `RoadsideRelay`, enterable scavenge cottages, and the new `RussianGarrison`, should the initial seeded parish include one more infrastructure POI (e.g., fuel dump or roadblock/checkpoint) to feed garrison attrition?

## Red-team findings

The concept survived red-teaming after tightening three areas that otherwise threatened solo-dev velocity and Moment-to-Moment pacing:
1. **Commute fatigue & map-scale tax**: Rejected a sprawling `500m+` town grid because walking the same woodland approach 20+ times across two weeks (especially injured or laden) creates dead commute time and stresses full-map navmesh re-bakes; a compact `~200m × 240m` parish preserves flanking space and multi-POI variety while keeping end-to-end treks around ~60–75 seconds.
2. **Procedural interior bloat**: Rejected making every roadside BUA building enterable; keeping filler houses as closed exterior shells with garden walls/alleys while reserving interiors for POIs and 2–3 scavenge-cottage prefabs cuts asset and doorway complexity dramatically.
3. **Editor tooling detour**: Rejected building an interactive Godot `EditorPlugin` (`ISS-7`) first; seeded runtime layout generation persisted in `OperationState` delivers replayable towns and consistent multi-day geometry straight from testable code.

## Feasibility flags

- **Two-tier Fog-of-War prop visibility**: Scene nodes need a clean distinction between pre-war town geometry (visible in dimmed fog from Day 1) and Russian occupation/loot props (hidden until first LOS, then persisted in `OperationState` as discovered static intel).
- **Continuous parish ground + arbitrary lot placement**: Evolving `RaidSceneAssembler` from cardinal `60m` chunk chains to a `~200m × 240m` parish ground plane with non-overlapping POI footprints, road ribbons, and roadside shell lots must maintain clean collider spacing so runtime `NavigationRegion3D` baking stays reliable around alleys and breachable fences.
- **Localised alert + physical QRF routing**: Contact at one POI should alert nearby sentries and dispatch QRF squads along lanes from the far-side Russian base rather than snapping every distant POI across the parish into combat immediately.

## Out of scope

- Interactive Godot `EditorPlugin` map-authoring UI (`ISS-7` superseded for this slice).
- Walkable cutaway interiors for procedural BUA filler houses.
- Day/night lighting cycles, daylight street-exposure penalties, NVGs, and thermal optics (Slice 5).
- Multi-district 1:50,000 OS travel UI, Red/Amber cell handovers, and civilian crowds/grey-man stealth/recruitment dialogue (Slices 3–4).

## Ready for /specify?

Yes — once Slice 2C (`docs/sdlc/`) is archived to `docs/sdlc-slice-2c/`, this exploration is ready to drive `/sdlc:concept` and `/sdlc:architect`, where the three minor open questions can be locked down.
