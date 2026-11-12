# Stay-Behind UK (Slice 1: Isometric Tactical Survival Sandbox)

## Problem

Existing survival and tactical games miss the intersection of grounded preparation and modern small-unit combat: survival titles like _Rust_ lean on punishing starvation timers and visible fortress defence, while squad tactics games like _XCOM_ break immersion with jarring transitions between exploration and turn-based combat, and almost none use a recognisable UK setting. For a solo developer building this for personal enjoyment—drawing on lived play across _Valheim_, _7 Days to Die_, _Squad Leader_, _Traveller_, and _Modern Warfare_—doing nothing means either settling for genres that keep survival and squad tactics apart, or starting an unscoped dream project that bogs down in asset and AI sprawl before a single firefight works.

## Proposed change

Build a solo, isometric, real-time-with-pause small-unit survival and resistance game set in Russian-occupied Britain, starting with **Slice 1**: a self-contained tactical combat sandbox on one hand-authored rural UK map. A four-person stay-behind team enters the map with pre-set survival readiness (warmth, food, hydration, dry kit), caches their heavy bergens to establish both fighting mobility and their extraction point, navigates line-of-sight fog of war, shifting UK weather, and contested electronic warfare (hover-locking recon drones, signal degradation, scavenged EW kit), breaks a Russian patrol by inflicting >50% casualties using cover and flanking, patches up any downed teammates to 25% HP, and rallies back at their cached bergens to complete the run.

## Key decisions made during exploration

- **Isometric real-time with spacebar pause**: Supports four-person fire-and-manoeuvre tactics while avoiding _XCOM_'s artificial seam between exploration, stealth, and combat.
- **Individual orders with autonomous idle cover/fire**: The player commands each soldier individually, while any stationary soldier not actively moving automatically takes adjacent cover and returns fire at spotted threats.
- **Cover-and-HP combat for Slice 1**: Combat resolution relies on sightlines, cover modifiers, and hit points; morale and suppression states are deferred beyond a deterministic patrol rout rule (>50% Russian casualties dead or downed causes survivors to flee).
- **HP-linked speed and 25% first-aid cap**: Movement speed scales directly with current HP. Reaching 0 HP puts a character out of action for the slice unless revived with first aid, which restores up to 25% HP (leaving casualties limping back to the bergens at quarter speed).
- **Physical bergen caching as extraction rally**: Heavy packs penalise combat and stealth, forcing the squad to stash them before engaging; reaching the cached bergens after breaking the Russian patrol ends the slice.
- **Hover-locking drone vs. operator movement**: Flying a quadcopter locks the operator stationary; ordering the operator to move leaves the drone hover-locked in place as a draining aerial camera until piloted again or its battery dies.
- **Weather and electronic warfare as tactical terrain**: Russian EW noise (stronger when regular forces are nearby) degrades drone range and video, players can find/steal/make EW gear, rain and fog ground drones and shorten sightlines, and snow exposes tracks.
- **Unified small-arms ammunition (Slice 1)**: All small-arms ammo is interchangeable in Slice 1 to keep logistics light while proving the combat loop.
- **Valheim-style readiness buffs over Rust-style decay timers**: Warmth, food, water, and dry kit govern combat stamina and handling rather than ticking starvation meters.
- **Campaign architecture preserved for future slices**: Clandestine hideouts (warmth/power/RF vs. detection), a four-person travelling cap that seeds surplus recruits/gear into Amber cells across an 8–12 district UK region, leader succession on death, and an autonomous national war remain the north-star structure wrapping Slice 1 later.

## Open questions

- **Unrevived casualties at extraction**: If a squadmate is at 0 HP and the team has no first-aid kits left (or chooses to abandon them), can the surviving squadmates still end the run at the bergens by leaving them behind?
- **Slice 1 EW gear scope**: Does Slice 1 include a lootable/usable handheld jammer on the map to counter an enemy quadcopter, or only ambient EW signal degradation against the player's drone?
- **Readiness buff mapping**: Which exact combat stats (e.g., max stamina, aim accuracy, reload speed, max HP) are modified by pre-mission food, water, and warmth states in Slice 1?

## Red-team findings

The concept survived red-teaming after cutting the initial build boundary down to a pure isometric combat slice. The full vision stacks three heavy genres together—a regional insurgency strategy layer, an isometric social-stealth RPG with civilian routines and psych profiles, and a real-time tactical survival sim—which routinely stalls solo projects in AI edge cases and architectural asset creation. Procedural level generation was also considered and rejected for Slice 1: _Squad Leader_-style firefights depend on believable dead ground, hedgerow gaps, and cover geometry, so writing a UK village generator upfront would burn weeks on geometry bugs before firing a shot. One hand-authored rural UK map proves the core readiness, drone/EW, cover combat, and bergen-extraction loop immediately.

## Feasibility flags

- **Isometric line-of-sight and interiors**: Visibility cones interacting with elevation, hedgerows, windows, and building roof cutaways can consume disproportionate early effort if Slice 1 structures have complex multi-storey interiors.
- **Autonomous cover and patrol AI**: Stationary squadmates auto-snapping to directional cover and Russian patrols investigating cues, seeking cover, and triggering the >50% casualty rout need clean, predictable state machines.
- **Scenario state boundary**: Squad readiness buffs, inventory/bergen loadouts, weather, and ambient EW noise should enter Slice 1 via a clean configuration payload so the future hideout and regional OS layers can drive missions without refactoring combat code.

## Out of scope

- **Whole-UK campaign map (permanent)**: Replaced by an 8–12 district regional sector.
- **Visible base construction and wave defence (permanent)**: Contradicts covert stay-behind survival against modern indirect fire and drones.
- **Morale, pinning, and suppression subsystems (Slice 1)**: Deferred in favour of cover modifiers, HP-scaled movement speed, and the >50% casualty rout rule.
- **Calibre-specific ammunition scarcity (Slice 1)**: Deferred; all small-arms ammo is interchangeable in Slice 1.
- **Regional OS layer, hideout compromise loop, and Red/Amber cell seeding (Slice 1)**: Deferred until Slice 1 combat is proven fun.
- **Isometric civilian crowds, grey-man stealth, and psych-profile dialogue (Slice 1)**: Deferred to avoid building civilian suspicion AI alongside combat AI.
- **Procedural or stamp-stitched map generation (Slice 1)**: Deferred in favour of one hand-authored map.

## Ready for /specify?

Yes — core mechanics, controls, wound/drone rules, and win/loss conditions for Slice 1 are all locked; the three remaining items in Open Questions are minor edge-case decisions that `/specify` can settle directly.
