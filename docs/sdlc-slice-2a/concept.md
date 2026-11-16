# Stay-Behind UK (Slice 2A: Raid, Scavenge & Hideout)

## Problem

Slice 1 proves one rural firefight works, but readiness buffs, medkits, and unified ammo arrive free each run, and extraction requires a full patrol wipe. Without persistence between raids, players never ghost targets, break contact early, or trade warmth and battery power against hideout detection.

## Who it is for

Me — a solo developer building this for my own enjoyment. If the hideout feels like bookkeeping rather than tense survival-versus-signature choices that reshape the next raid, I will rethink it before building a regional map.

## The smallest thing that proves it

A 5–7 day operation linking a 2D hideout screen to raids across two hand-authored maps (`FarmsteadSlice1` and a Roadside Pharmacy & Comms Relay):

- **Covert hideout**: Staying cold and dark emits zero signature, leaving wet kit wet and batteries flat. Running a stove (hot-food stamina, dry-kit accuracy) or charger (drone batteries) burns fuel and raises `Hideout Compromise` (`0–100%`). Medical rest spends meds over 1–2 days to heal past `25%` HP; radio use previews weather and patrols (transmitting adds RF signature). Relocating spends a day within carry limits to reset compromise; `100%` forces a midnight bug-out, losing uncarried stores and leaving the squad cold and exhausted.
- **Scavenging and calibre scarcity**: Timed searches of containers and Russian bodies yield slot-light bundles (`Rations`, `Fuel`, `Meds`, `Batteries`, `5.45mm` rifles/ammo, demolition parts/codes). Fighting Order pockets one light item; bulk haul requires wearing or loading cached bergens. Finite `5.56mm` forces switching to captured `5.45mm` rifles.
- **Open extraction, runners, and QRF**: Bergen extraction stays open for ghost raids or mid-fight retreats; map-edge retreats in Fighting Order forfeit cached bergens. Broken patrol survivors flee off-map as runners, spiking `Parish Alert` and `Hideout Compromise`. Loud contact starts a `~90–120s` QRF timer; at `0:00`, mobile survivors scatter off-map in Fighting Order, losing cached bergens, bulk loot, and unrevived `0`-HP casualties (permadeath).
- **Win/loss**: Scavenge demolition parts and codes, rig the comms relay, and extract at bergens before QRF reaches `0:00`; squad wipe loses.

## Out of scope

- Stitched terrain chunks, 3D walkable hideouts, grid inventory, and spawned QRF combat waves.
- Regional OS map, cell seeding, recruitment, civilians, grey-man stealth, and dialogue.
- Enemy drones, EW jammers, night/thermal optics, grenades, and suppression systems.

## Open questions

None.
