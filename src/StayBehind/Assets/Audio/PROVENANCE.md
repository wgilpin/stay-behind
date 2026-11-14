# Audio Assets Provenance (Phase 08 — Combat & Action SFX)

All `.wav` files in `src/StayBehind/Assets/Audio/` are 16-bit signed PCM, 44,100 Hz, mono. `sfx_rifle_uk.wav`, `sfx_impact_hit.wav`, `sfx_impact_miss.wav`, `sfx_hit_grunt*.wav`, and `sfx_downed_uk*.wav` were generated with ElevenLabs Sound Effects and converted to mono 44.1 kHz PCM16; the remaining action/sting cues were procedurally synthesized for Stay-Behind UK.

| File | Cue Purpose | Format | Duration | Source / Notes |
|---|---|---|---|---|
| `sfx_rifle_uk.wav` | UK outbound single rifle fire (`ShotFired`, `soldier-*`) | PCM16, 44.1 kHz, Mono | ~2.00s | ElevenLabs Sound Effects (`rifle single outbound.wav`, converted mono 44.1 kHz) |
| `sfx_impact_hit.wav` | Patrol inbound rifle shot hit (`ShotFired`, `patrol-*`, `Hit = true`) | PCM16, 44.1 kHz, Mono | ~3.00s | ElevenLabs Sound Effects (`rifle single inbound hit.wav`, converted mono 44.1 kHz) |
| `sfx_impact_miss.wav` | Patrol inbound rifle shot miss (`ShotFired`, `patrol-*`, `Hit = false`) | PCM16, 44.1 kHz, Mono | ~2.00s | ElevenLabs Sound Effects (`rifle single inbound miss.wav`, converted mono 44.1 kHz) |
| `sfx_hit_grunt.wav`, `sfx_hit_grunt_2.wav`, `sfx_hit_grunt_3.wav`, `sfx_hit_grunt_4.wav` | Non-lethal wound grunt variants (`ActorDamaged`, `RemainingHp > 0`; patrol played at `-9 dB`) | PCM16, 44.1 kHz, Mono | ~1.48s | ElevenLabs Sound Effects (`shot grunt 1..4.wav`, converted mono 44.1 kHz) |
| `sfx_downed_uk.wav`, `sfx_downed_uk_2.wav`, `sfx_downed_uk_3.wav`, `sfx_downed_uk_4.wav` | Downed vocal cry variants (`ActorDowned`; patrol played at `-9 dB`) | PCM16, 44.1 kHz, Mono | ~2.00s | ElevenLabs Sound Effects (`shot cry 1..4.wav`, converted mono 44.1 kHz) |
| `sfx_ally_revived.wav` | First-aid revival (`AllyRevived`, `25/25` HP) | PCM16, 44.1 kHz, Mono | ~0.48s | Crisp field-dressing cloth/bandage rip + wrap noise bursts + warm rising confirmation tone |
| `sfx_bergen_cache.wav` | Bergen rucksack caching (`BergensCached`) | PCM16, 44.1 kHz, Mono | ~0.45s | Heavy canvas-and-webbing rucksack drop thud (~90 Hz → 52 Hz) + dirt/grass settle + metallic buckle clink |
| `sting_patrol_routed.wav` | Patrol rout tactical sting (`PatrolRouted`) | PCM16, 44.1 kHz, Mono | ~1.20s | Crisp rising tactical brass/horn motif (D4 → F4 → A4) with tight percussion accent |
| `sting_mission_victory.wav` | Extraction victory sting (`SquadExtracted`) | PCM16, 44.1 kHz, Mono | ~1.80s | Resolute major-fifth fanfare motif (D4 → A4 → D5) with warm harmonic sustain |
| `sting_mission_defeat.wav` | Squad wiped defeat sting (`SquadDefeated`) | PCM16, 44.1 kHz, Mono | ~1.80s | Sombre descending minor triad (F3 → D3 → A2) with low-passed drone decay |
| `sfx_campfire_crackle.wav` | Northern bivouac 3D campfire loop (`HasCampfire == true`, `ThreatCues` bus) | PCM16, 44.1 kHz, Mono | ~3.00s | Procedurally synthesized seamless loop: circular low hearth rumble, filtered ember hiss, and wood crackle pops |
| `sfx_patrol_footstep_1.wav` | Unseen/off-screen patrol turf/gravel boot step variant 1 (`ThreatCues` bus) | PCM16, 44.1 kHz, Mono | ~0.16s | Procedurally synthesized boot heel thud (~92 Hz) + filtered gravel/turf crunch & toe roll |
| `sfx_patrol_footstep_2.wav` | Unseen/off-screen patrol turf/gravel boot step variant 2 (`ThreatCues` bus) | PCM16, 44.1 kHz, Mono | ~0.19s | Procedurally synthesized boot heel thud (~84 Hz) + filtered gravel/turf crunch & toe roll |
| `sfx_patrol_footstep_3.wav` | Unseen/off-screen patrol turf/gravel boot step variant 3 (`ThreatCues` bus) | PCM16, 44.1 kHz, Mono | ~0.22s | Procedurally synthesized boot heel thud (~98 Hz) + filtered gravel/turf crunch & toe roll |
| `sfx_patrol_distant_fire.wav` | Unspotted/off-screen patrol distant 3D rifle report variant 1 (`ThreatCues` bus) | PCM16, 44.1 kHz, Mono | ~0.86s | Procedurally synthesized exterior AK rifle report: muzzle crack (~1.58 kHz) + low-mid body thump (245 → 84 Hz) + hedgerow reflections & air tail |
| `sfx_patrol_distant_fire_2.wav` | Unspotted/off-screen patrol distant 3D rifle report variant 2 (`ThreatCues` bus) | PCM16, 44.1 kHz, Mono | ~0.96s | Procedurally synthesized exterior AK rifle report: muzzle crack (~1.41 kHz) + low-mid body thump (218 → 76 Hz) + hedgerow reflections & air tail |
| `amb_weather_clear.wav` | Rural UK `Clear` pasture breeze & hedgerow ambience loop (`Ambience` bus) | PCM16, 44.1 kHz, Mono | 4.00s | Procedurally synthesized seamless loop: soft low-passed pasture wind swell + hedgerow leaf shimmer |
| `amb_weather_rain.wav` | Rural UK `Rain` steady rainfall ambience loop (`Ambience` bus) | PCM16, 44.1 kHz, Mono | 4.00s | Procedurally synthesized seamless loop: dense turf/leaf raindrop patter + steady rainfall broadband hiss |
| `amb_weather_fog.wav` | Rural UK `Fog` muffled damp lowland air ambience loop (`Ambience` bus) | PCM16, 44.1 kHz, Mono | 4.00s | Procedurally synthesized seamless loop: heavily low-passed damp mist air bed + slow barometric drift |
| `amb_weather_snow.wav` | Rural UK `Snow` cold wintry wind ambience loop (`Ambience` bus) | PCM16, 44.1 kHz, Mono | 4.00s | Procedurally synthesized seamless loop: sweeping band-passed wintry wind gusts + crisp frosty air hiss |
