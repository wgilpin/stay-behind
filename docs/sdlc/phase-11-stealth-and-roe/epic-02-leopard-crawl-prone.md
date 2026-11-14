# Epic 02 — Leopard Crawl (`Prone`) Stance, Bergen Gate, and Procedural Crawl Animations

**Phase:** 11 Squad Stealth, Leopard Crawl, and ROE
**Goal:** Add bergen-gated `SoldierStance.Prone` leopard crawling (`0.30x` speed, `0.25x` open-ground detection, `0.30m` LOS height, ranged `Partial` cover floor) with `C`/`X` stance controls and procedural humanoid `prone` and `crawl` animations.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, once a soldier has cached their heavy bergen (`CarryingBergen = false`) and is not piloting the drone, pressing `C` cycles `Standing -> Kneeling -> Prone -> Standing` and pressing `X` (`toggle_prone`) toggles directly between `Prone` and `Standing` (while carrying a bergen, `SetStance(..., Prone)` and `X` are rejected and `C` cycles `Standing <-> Kneeling`). `Prone` soldiers lie flat (`0.30m` sightline height, occluded by `CoverLayer` walls, banks, and hedges), leopard-crawl across ground orders at `0.30x` speed (`ProneMoveSpeedMultiplier = 0.30f`), stand up on `SetSprint(_, true)`, shrink open-ground patrol detection range to `0.25x` (`ProneDetectionRangeMultiplier = 0.25f`), and receive at least `CoverGrade.Partial` hit reduction against incoming ranged fire beyond point-blank distance (`>= 4.0m`). Visually, `humanoid_locomotion.tres` gains procedurally generated Mixamo-schema "In Place" `prone.fbx` and `crawl.fbx` clips wired into `SoldierActor.tscn`, `PatrolActor.tscn`, and `ActorPresenter.cs`, with `[PRONE]` / `STANCE: PRONE` and `X Prone` shown on the 3D label and `TacticalHud`.

## Acceptance criteria

- **AC-1** — Given a living soldier with `CarryingBergen = true` or `ActiveOrder = PilotDrone`, when `SetStance(actorId, SoldierStance.Prone)` is stepped, then the command is rejected and `Stance` is unchanged; once `CarryingBergen = false` (after `OrderCacheBergens` completes or when seeded without bergens), `SetStance(actorId, SoldierStance.Prone)` transitions `Stance` to `Prone` and clears `IsSprinting`.
- **AC-2** — Given a living soldier in `Prone`, when `MoveSoldier`, `OrderReviveAlly`, `OrderExtract`, or `OrderAttackTarget` chase movement is stepped, then `Stance` remains `Prone` and ground speed scales by `0.30x` (`ProneMoveSpeedMultiplier = 0.30f` combined with `HpRatio`); when `SetSprint(actorId, true)` is stepped with positive stamina, `Stance` transitions to `Standing` and `IsSprinting` becomes `true`.
- **AC-3** — Given unobstructed open-ground sightlines, when a soldier is `Prone` vs `Standing` or `Kneeling`, then `Ai.effectiveSoldierDetectionRange` applies `ProneDetectionRangeMultiplier = 0.25f`, and incoming patrol shots from distance `>= 4.0m` resolve hit probability with at least `CoverGrade.Partial` even when `SightlineSample.TargetCover = CoverGrade.None` (preserving `CoverGrade.High` when already in high cover and leaving close-range `< 4.0m` shots unbuffed).
- **AC-4** — Given `SpatialSensorService` and `FogOfWarRenderer` sampling a `Prone` soldier, when evaluating sightlines and ground fog-of-war rays, then sample height drops to `0.30m` against `Terrain | Obstacles | Cover` (`1 | 4 | 16`), occluding `Prone` soldiers behind low banks, stone walls, and hedgerows.
- **AC-5** — Given the procedural humanoid animation pipeline and `CommandController` / `TacticalHud`, when `SoldierActor.tscn` presents a stationary or moving `Prone` soldier, then `AnimationTree` transitions into `prone` (idle/firing flat pose) or `crawl` (alternating low-elbow leopard crawl scaled by crawl speed) from `Assets/Characters/Animations/prone.fbx` and `crawl.fbx`, `C` cycles 3 stances (2 while carrying bergens) and `X` toggles `Prone`, and `Label3D` / `TacticalHud` display `[PRONE]`, `STANCE: PRONE`, and `X Prone`.

## Tests

- `LeopardCrawlTests.Prone_stance_requires_cached_bergen_and_rejects_carrying_bergen_or_drone_piloting` — proves bergen and `PilotDrone` gates on `SoldierStance.Prone` (`AC-1`).
- `LeopardCrawlTests.Prone_persists_across_movement_at_leopard_crawl_speed_and_stands_on_sprint` — proves `0.30x` crawl speed across ground orders and `SetSprint(_, true)` stand-up (`AC-2`).
- `LeopardCrawlTests.Prone_reduces_open_ground_detection_to_quarter_range_and_grants_ranged_partial_cover_floor` — proves `0.25x` detection range multiplier and `>= 4.0m` `CoverGrade.Partial` hit-chance floor (`AC-3`).
- `LeopardCrawlTests.Prone_sightline_height_animation_library_and_hotkey_wiring_are_configured` — proves `0.30m` `SpatialSensorService`/`FogOfWarRenderer` height, valid binary FBX 7.4 `prone.fbx` and `crawl.fbx` tracks in `humanoid_locomotion.tres` and `SoldierActor.tscn`/`PatrolActor.tscn` state machines, `ActorPresenter` `prone`/`crawl` state selection, `C`/`X` input wiring, and `[PRONE]` / `STANCE: PRONE` HUD text (`AC-4`, `AC-5`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Assets/Characters/Animations/prone.fbx`
- `src/StayBehind/Assets/Characters/Animations/crawl.fbx`
- `src/StayBehind/Assets/Characters/Animations/humanoid_locomotion.tres`
- `src/StayBehind/Assets/Characters/PROVENANCE.md`
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Actors/PatrolActor.tscn`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/LeopardCrawlTests.fs`

## Out of scope

Squad-wide `Weapons Hold / Tight / Free` ROE rules and clickable HUD ROE buttons (Epic 03), and Phase 12 patrol vision cones or patrol prone behaviour.

## Notes

- Depends on `epic-01-crouch-walk-stealth.md`.
- Follow the exact procedural binary FBX 7.4 + `humanoid_locomotion.tres` `SkeletonProfileHumanoid` bone-track convention documented in `src/StayBehind/Assets/Characters/PROVENANCE.md` and verified in `RiggedSoldiersGearTests.fs` (`%GeneralSkeleton:Hips`, `Spine`, `Chest`, `UpperChest`, `Neck`, `Head`, shoulders/arms/legs, `BoneAttachment3D` rifle compatibility, and `AnimationNodeTimeScale` for `crawl`).
- Include `!key.CtrlPressed && !key.MetaPressed && !key.AltPressed` modifier guards on `C` and `X` key handling in `CommandController.cs`.

---

## Build note — 2026-11-14

### Tasks done

- Extended `SoldierStance` in `src/StayBehind.Core/Domain.fs` with `Prone = 2`.
- Updated `SetStance` and `normalizeSoldierPostCommand` in `src/StayBehind.Core/Simulation.fs` to reject `Prone` while `CarryingBergen = true` or `PilotDrone`, clear `IsSprinting` when entering `Prone`, scale prone movement speed by `Simulation.ProneMoveSpeedMultiplier = 0.30f` (with `SetSprint(_, true)` standing the soldier up into sprint), and pass shooter/target context to `Combat.resolveShotForStance`.
- Updated `Ai.effectiveSoldierDetectionRange` (`src/StayBehind.Core/Ai.fs`) and `SpatialSensorService.ComputeSoldierDetectionRange` (`src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`) to scale prone detection range by `Ai.ProneDetectionRangeMultiplier = 0.25f`.
- Added `Combat.ProneRangedCoverMinDistance = 4.0f`, `Combat.effectiveCoverGradeForStance`, `Combat.resolveShotWithAccuracyForStance`, and `Combat.resolveShotForStance` in `src/StayBehind.Core/Combat.fs` so prone soldiers attacked from `Distance >= 4.0f` receive a `CoverGrade.Partial` floor while keeping `CoverGrade.High` intact and leaving close-quarters shots `< 4.0f` unbuffed.
- Updated `SpatialSensorService.GetSightlineEyeHeight` (`ProneHeight = 0.30f`) and `GetSightlineCollisionMask` (`TerrainLayer | ObstacleLayer | CoverLayer` for any non-`Standing` stance), and updated `FogOfWarRenderer.cs` to apply cover-layer occlusion checks for all non-`Standing` stances.
- Generated Mixamo-schema binary FBX 7.4 clips `src/StayBehind/Assets/Characters/prone.fbx` and `src/StayBehind/Assets/Characters/crawl.fbx` (and generated Godot `.import` metadata via Godot 4.7.2 headless import), added `Animation_prone` and `Animation_crawl` to `src/StayBehind/Assets/Characters/humanoid_locomotion.tres`, and documented both clips in `src/StayBehind/Assets/Characters/PROVENANCE.md`.
- Wired `prone` and `crawl` (with `AnimationNodeTimeScale` `crawl_speed_scale`) states and transitions into `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and `src/StayBehind/Scenes/Actors/PatrolActor.tscn`, and updated `ActorPresenter.cs` (`ComputeMoveSpeedScale`, `ResolveTargetAnimState`, `parameters/crawl/crawl_speed_scale/scale`, ` [PRONE]` nameplate suffix).
- Added `toggle_prone` (`X`) in `src/StayBehind/project.godot`, implemented `NextStanceForCycle`, `TryResolveToggleProne`, `HandleToggleProne`, shared `TryApplySelectedStance`, and `!CtrlPressed && !MetaPressed && !AltPressed` modifier guards in `CommandController.cs`, and updated `TacticalHud.cs` (` [PRONE]`, `STANCE: PRONE`) and `TacticalHud.tscn` (`X Prone`).

### Tests added

- `LeopardCrawlTests.Prone_stance_requires_cached_bergen_and_rejects_carrying_bergen_or_drone_piloting` (`tests/StayBehind.Core.Tests/LeopardCrawlTests.fs`)
- `LeopardCrawlTests.Prone_persists_across_movement_at_leopard_crawl_speed_and_stands_on_sprint` (`tests/StayBehind.Core.Tests/LeopardCrawlTests.fs`)
- `LeopardCrawlTests.Prone_reduces_open_ground_detection_to_quarter_range_and_grants_ranged_partial_cover_floor` (`tests/StayBehind.Core.Tests/LeopardCrawlTests.fs`)
- `LeopardCrawlTests.Prone_sightline_height_animation_library_and_hotkey_wiring_are_configured` (`tests/StayBehind.Core.Tests/LeopardCrawlTests.fs`)

### Verification

- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --import --quit` -> exit code `0` (imported `prone.fbx` and `crawl.fbx` cleanly).
- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 86, Skipped: 0, Total: 86, Duration: 97 ms`

### Deviations & follow-ups

- Deviations: Placed `prone.fbx` and `crawl.fbx` directly under `src/StayBehind/Assets/Characters/` rather than `src/StayBehind/Assets/Characters/Animations/` listed in `## Files` / `AC-5`, matching the existing repository layout (`idle.fbx`–`downed.fbx`, `humanoid_locomotion.tres`, `PROVENANCE.md`, and `RiggedSoldiersGearTests.fs`).
- Follow-ups: None.

---

## Review — 2026-11-14

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `LeopardCrawlTests.Prone_stance_requires_cached_bergen_and_rejects_carrying_bergen_or_drone_piloting` |
| AC-2 | yes | `LeopardCrawlTests.Prone_persists_across_movement_at_leopard_crawl_speed_and_stands_on_sprint` |
| AC-3 | yes | `LeopardCrawlTests.Prone_reduces_open_ground_detection_to_quarter_range_and_grants_ranged_partial_cover_floor` |
| AC-4 | yes | `LeopardCrawlTests.Prone_sightline_height_animation_library_and_hotkey_wiring_are_configured` |
| AC-5 | yes | `LeopardCrawlTests.Prone_sightline_height_animation_library_and_hotkey_wiring_are_configured` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
