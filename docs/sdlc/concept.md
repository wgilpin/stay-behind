# Stay-Behind UK (Slice 2D: Seeded Persistent Parish & Garrison Attrition)

## Problem

In Slice 2C, raids launch into isolated single-target corridors where the woodland hatch teleports 120m south of whichever site was picked on a menu. Narrow corridors block lateral flanking, 4-man QRF waves can be farmed in stand-up fights, and menu-chosen raids prevent walking out purely to recce and scavenge, dodging roving foot patrols, stashing kit forward, and working multiple targets around one town over two weeks.

## Who it is for

Me — a solo developer building this for my own enjoyment. If walking out of the same woodland hatch across ten days feels like a tedious commute, or bleeding down the Russian garrison feels flat, I will rethink parish scale before building the regional map.

## The smallest thing that proves it

A compact (`~200m × 240m`), seed-generated persistent parish map supports a multi-week tour from one woodland OB hatch:

- **Seeded persistent parish**: Sector start generates country roads, a built-up area lined with closed house shells and hedges, non-overlapping POIs (`Farmstead`, `RoadsideRelay`, enterable scavenge cottages), the woodland OB hatch on one fringe, and a Russian QRF base opposite. Every road, building, hedge, and POI stays at fixed coordinates across all sorties.
- **Known town, hidden occupation**: Pre-war roads, hedges, farms, and buildings start visible in dimmed fog on Day 1, while Russian fortifications, vehicles, loot crates, and patrols stay hidden until seen—with spotted fixed installations remembered across days.
- **Persistent field state**: Cut wire, pried doors, looted containers, wrecked targets, and dropped bergen/supply stashes persist across sorties instead of vanishing on extraction, while pack limits and weather readiness drain pace each trip.
- **Far-side QRF garrison & sector win/loss**: Strong QRF detachments march physically from the Russian base, making Day 1 wave-farming suicidal. Infrastructure sabotage and patrol attrition drain the finite garrison until reducing QRF strength to zero wins the sector; 100% OB compromise blows up the bunker and its stockpile, forfeiting the sector.

## Out of scope

- Custom Godot `EditorPlugin` map-authoring UI (`ISS-7`).
- Walkable interiors for procedural BUA filler houses.
- Day/night cycles, daylight street exposure, NVGs, and thermals (Slice 5).
- Multi-district 1:50,000 OS travel UI, cell seeding, and civilian crowds/recruitment (Slices 3–4).

## Open questions

None.
