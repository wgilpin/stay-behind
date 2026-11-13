# Epic 02 — Cover, Combat Fire, Downed Poses, and `HpRatio` Limp Scaling

**Phase:** 06 Rigged Soldiers and Gear
**Goal:** Extend the humanoid `AnimationTree` and `ActorPresenter.cs` with crouched `cover`, aimed `fire`, and prone `downed` animations plus `HpRatio`-scaled movement playback down to the `25%`-HP revived limp, removing all legacy capsule scale/tilt transforms.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, squadmates and patrol troops animate through the complete Slice 1 combat and survival state machine without any capsule squashing (`Scale.Y = 0.56`) or 90-degree Z-axis tipping (`RotationDegrees.Z = 90`). When a living actor snaps to adjacent cover (`InCover`) or the player presses `C` to kneel (`SoldierStance.Kneeling`), the humanoid rig blends into a crouched `cover` posture oriented toward the cover normal or active target. When an actor fires a shot (`SimEventKind.ShotFired`) or actively engages a spotted target in range, the rig rotates toward the target and plays the `fire` animation. When an actor moves while wounded or after being revived with a first-aid kit (`RevivedCap = 25`, `HpRatio = 0.25`), `ActorPresenter` scales the locomotion `AnimationTree` playback speed by `HpRatio` (and `IsSprinting`) so a `25%`-HP casualty visibly limps at quarter cadence toward the bergen cache, while `0`-HP casualties transition into the prone `downed` animation.

## Acceptance criteria

- **AC-1** — Given the humanoid animation assets and `AnimationTree` setup on `SoldierActor.tscn` and `PatrolActor.tscn`, when inspected by automated tests, then `idle`, `move`, `cover`, `fire`, and `downed` animation clips/states and a locomotion speed-scale parameter (`TimeScale` / `move_speed_scale`) are defined and wired into the `AnimationTree`.
- **AC-2** — Given `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`, when inspected by automated tests, then legacy capsule transform hacks (`RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f)` and `new Vector3(1.12f, 0.56f, 1.12f)` / `new Vector3(1.05f, 0.72f, 1.05f)`) are removed and `ActorPresenter` drives the `AnimationTree` state (`idle`, `move`, `cover`, `fire`, `downed`), facing yaw, and `HpRatio`-scaled movement playback speed (`0.25` at `25%` HP, `1.0` at `100%` HP, boosted when `IsSprinting`) from `SimulationSnapshotDto` and `SimEventKind.ShotFired`.
- **AC-3** — Given `FarmsteadSlice1` running in Godot, when a soldier enters adjacent cover (`InCover = true`), toggles `Kneeling` (`C`), fires a shot (`SimEventKind.ShotFired`), or drops to `0` HP (`Hp <= 0`), then the actor's `AnimationTree` transitions to `cover`, `fire`, or `downed` respectively while `CharacterRig.Scale` remains `Vector3.One`.
- **AC-4** — Given a wounded or revived soldier (`Hp = 25`, `RevivedCap = 25`, `HpRatio = 0.25`) ordered to move (`OrderKind.MoveTo` or `OrderKind.Extract`), when `ActorPresenter.Present` runs, then the soldier's locomotion animation speed scale is set proportional to `HpRatio` (`0.25`, four times slower than a healthy `100`-HP soldier at `1.0` and slower still than a sprinting soldier).

## Tests

- `RiggedSoldiersGearTests.Humanoid_animation_library_and_ActorPresenter_drive_cover_fire_downed_and_HpRatio_limp_states` — verifies `idle`, `move`, `cover`, `fire`, and `downed` animation clips/states, `AnimationTree` speed-scale parameter wiring, removal of capsule squash/tilt transforms in `ActorPresenter.cs`, and `HpRatio` limp / `ShotFired` state-selection logic (`AC-1`, `AC-2`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies `cover` (`[COV]` and `C` kneel), `fire` (aimed shooting oriented at target), `downed` (`0` HP prone pose), and `25%`-HP revived limp playback speed (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Assets/Characters/` (Mixamo "In Place" `.fbx` and/or `AnimationLibrary` `.tres` clips for `cover`, `fire`, and `downed`)
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Actors/PatrolActor.tscn`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`

## Out of scope

`BoneAttachment3D` rifle meshes and muzzle tracer origins (`Epic 03`), and carried/dropped bergen meshes (`Epic 04`).

## Notes

- Depends on `Epic 01`; independent of `Epic 03` once `Epic 01` is merged.
- **State priority in `ActorPresenter`:**
  1. `Hp <= 0` -> `downed` (highest priority; disables `PresenceArea/PresenceShape` on soldiers and `SelectionBody/CollisionShape3D` on downed patrols, matching existing behaviour).
  2. Active shot fired window (`SimEventKind.ShotFired` for this shooter within the last `~0.35s` or `WeaponCooldown > 0.25f` while stationary/engaging) -> `fire`, with `CharacterRig` yaw facing the target position.
  3. Moving (`OrderKind` is `MoveTo`, `ReviveAlly`, `Extract`, or `AttackTarget` out of range with non-zero XZ displacement, or patrol moving along waypoints/routing) -> `move`, with locomotion playback speed scaled by `Mathf.Clamp(hpRatio, 0.25f, 1.0f) * (isSprinting ? 1.45f : 1.0f)` and `CharacterRig` yaw facing the movement direction.
  4. Stationary in cover or kneeling (`InCover` or `Stance == SoldierStance.Kneeling`) -> `cover`, with `CharacterRig` yaw facing `CoverNormal` (or nearest spotted threat).
  5. Otherwise -> `idle`.
- Expose Variant-readable helper methods on `ActorPresenter.cs` (e.g., `GetActorAnimState(string actorId)` and `GetActorMoveSpeedScale(string actorId)`) so headless Godot verification scripts can assert exact animation states and `0.25` limp scaling deterministically.
