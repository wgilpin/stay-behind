# Stay-Behind UK (Slice 1)

## Problem

Survival games like _Rust_ rely on punishing starvation meters and visible fortress defence, while squad tactics games like _XCOM_ split exploration from turn-based combat with jarring seams, and almost none use a recognisable UK setting. Today the only options are playing genres that keep grounded survival preparation and small-unit tactics apart, or starting an unscoped dream project that stalls in asset and AI sprawl before a single firefight works.

## Who it is for

Me — a solo developer building this for my own enjoyment, drawing on _Valheim_, _7 Days to Die_, _Squad Leader_, _Traveller_, and _Modern Warfare_. If the Slice 1 firefight loop is not fun to replay on a single map, or if line-of-sight and AI state machines bog down before a working skirmish, I will stop.

## The smallest thing that proves it

A self-contained isometric, real-time-with-pause tactical sandbox on one hand-authored rural UK map:

- A four-person stay-behind squad enters with _Valheim_-style readiness buffs and unified small-arms ammo: food and hydration combine to set max stamina (governing sprint time) and fade over time until replenished, while warmth and dryness affect weapon accuracy only.
- The squad caches heavy bergens to shed movement and stealth penalties and unlock flat leopard crawling; the cache becomes their extraction point.
- Players issue individual movement, stance (standing, crouched wall-sneaking, and slow leopard crawling), and target orders while setting squad-wide fire discipline (weapons hold, tight, and free); stationary soldiers take adjacent cover and engage according to that posture.
- Russian patrols follow coherent goals—either resting around a fire with perimeter sentries or sweeping through village buildings toward the squad's arrival direction—using directional vision, reaction delays on contact, nearby cover, and casualty fallbacks to regroup and fight again.
- Weather (rain, fog, snow) degrades sightlines and grounds or limits hover-locking quadcopter drones.
- Combat uses sightlines, cover modifiers, two-hit patrol durability, and HP-linked movement speed. Reaching 0 HP downs a soldier until revived with first aid (capped at 25% HP).
- Eliminating the entire Russian patrol leaves no witnesses and unlocks extraction; surviving squadmates rally at the cached bergens to complete the run, and any unrevived 0 HP casualties left behind are lost on exit.

## Out of scope

- Whole-UK campaign map and visible base construction or wave defence (permanent).
- Electronic warfare (EW) signal degradation and jammers (deferred beyond Slice 1).
- Regional insurgency layer, hideout compromise loop, post-fight runner escape consequences, and Red/Amber cell seeding (deferred to Slice 2+).
- Morale, pinning, and suppression subsystems beyond contact shock and casualty fallback-and-regroup.
- Calibre-specific ammunition scarcity.
- Civilian crowds, grey-man stealth, and dialogue.
- Procedural or stamp-stitched map generation.

## Open questions

None.
