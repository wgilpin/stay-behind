# Audio Assets Provenance (Phase 08 — Combat & Action SFX)

All `.wav` files in `src/StayBehind/Assets/Audio/` were procedurally synthesized specifically for Stay-Behind UK (16-bit signed PCM, 44,100 Hz, mono) and are original project assets (CC0 / project-owned, zero third-party licensing restrictions).

| File | Cue Purpose | Format | Duration | Synthesis Notes |
|---|---|---|---|---|
| `sfx_rifle_uk.wav` | UK squadmate `5.56mm` rifle fire | PCM16, 44.1 kHz, Mono | ~0.28s | Sharp supersonic crack transient + high-mid body + fast exponential decay |
| `sfx_rifle_patrol.wav` | Patrol `5.45mm` AK rifle fire | PCM16, 44.1 kHz, Mono | ~0.34s | Lower-timbre punchy bark (~210 Hz body) + crisp transient + medium decay |
| `sfx_impact_hit.wav` | Bullet hit impact (`Hit = true`) | PCM16, 44.1 kHz, Mono | ~0.18s | Damped low-frequency thud (~110 Hz) + short band-limited noise burst |
| `sfx_impact_miss.wav` | Bullet miss ricochet (`Hit = false`) | PCM16, 44.1 kHz, Mono | ~0.24s | Gravel/dirt transient + frequency-swept stone ricochet ping (1650 Hz → 820 Hz) |
| `sfx_hit_grunt.wav` | Non-lethal wound grunt (`ActorDamaged`, `RemainingHp > 0`) | PCM16, 44.1 kHz, Mono | ~0.24s | Short guttural formant-modulated grunt (~155 Hz → 115 Hz) + chest impact thud |
| `sfx_downed_uk.wav` | UK squadmate knockdown (`ActorDowned`, `soldier-*`) | PCM16, 44.1 kHz, Mono | ~0.55s | Descending vocal groan (~230 Hz → 125 Hz) + webbing/kit collapse thud |
| `sfx_downed_patrol.wav` | Patrol knockdown (`ActorDowned`, `patrol-*`) | PCM16, 44.1 kHz, Mono | ~0.52s | Harsh lower-register shout/groan (~185 Hz → 95 Hz) + heavy ground impact |
| `sfx_ally_revived.wav` | First-aid revival (`AllyRevived`, `25/25` HP) | PCM16, 44.1 kHz, Mono | ~0.48s | Crisp field-dressing cloth/bandage rip + wrap noise bursts + warm rising confirmation tone |
