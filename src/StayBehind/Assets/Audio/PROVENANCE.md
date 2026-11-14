# Audio Assets Provenance (Phase 08 — Combat & Action SFX)

All `.wav` files in `src/StayBehind/Assets/Audio/` were procedurally synthesized specifically for Stay-Behind UK (16-bit signed PCM, 44,100 Hz, mono) and are original project assets (CC0 / project-owned, zero third-party licensing restrictions).

| File | Cue Purpose | Format | Duration | Synthesis Notes |
|---|---|---|---|---|
| `sfx_rifle_uk.wav` | UK squadmate `5.56mm` rifle fire | PCM16, 44.1 kHz, Mono | ~0.28s | Sharp supersonic crack transient + high-mid body + fast exponential decay |
| `sfx_rifle_patrol.wav` | Patrol `5.45mm` AK rifle fire | PCM16, 44.1 kHz, Mono | ~0.34s | Lower-timbre punchy bark (~210 Hz body) + crisp transient + medium decay |
| `sfx_impact_hit.wav` | Bullet hit impact (`Hit = true`) | PCM16, 44.1 kHz, Mono | ~0.18s | Damped low-frequency thud (~110 Hz) + short band-limited noise burst |
| `sfx_impact_miss.wav` | Bullet miss ricochet (`Hit = false`) | PCM16, 44.1 kHz, Mono | ~0.24s | Gravel/dirt transient + frequency-swept stone ricochet ping (1650 Hz → 820 Hz) |
