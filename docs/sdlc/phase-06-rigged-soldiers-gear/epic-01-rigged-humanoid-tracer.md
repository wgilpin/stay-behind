# Epic 01 — Rigged Humanoid Soldiers, `SkeletonProfileHumanoid` Retargeting, and Idle/Move `AnimationTree` Tracer

**Phase:** 06 Rigged Soldiers and Gear
**Goal:** Replace the capsule mesh placeholders in `SoldierActor.tscn` and `PatrolActor.tscn` with `SkeletonProfileHumanoid`-retargeted low-poly `.glb` humanoid soldiers, UK squad and Russian patrol `StandardMaterial3D` materials, and an `AnimationTree` blending `idle` and `move` "In Place" animations while keeping `StayBehind.Core` and `Interop.fs` untouched.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, launching `godot --path src/StayBehind` displays the four UK stay-behind squadmates and six Russian patrol members as rigged low-poly 3D humanoid soldiers instead of floating capsules. Each actor uses a binary glTF 2.0 (`.glb`) humanoid rig under `src/StayBehind/Assets/Characters/` mapped to Godot 4.7's `SkeletonProfileHumanoid` via a `BoneMap` resource, styled with external `StandardMaterial3D` `.tres` materials (olive/DPM field jacket for stay-behind squadmates with per-soldier squad colour identification on an armband/beret accent or material tint, and dark field-green/crimson-accent uniform for Russian patrol troops). When stationary (`OrderKind.Hold` / non-moving), actors play a breathing `idle` animation; when moving across `FarmsteadSlice1`, `ActorPresenter` rotates the character rig smoothly toward its horizontal movement direction and transitions the `AnimationTree` into an "In Place" `move` walk/jog cycle while preserving selection rings, focus reticles, cover indicators, Jolt selection colliders, and the cutaway outbuilding `PresenceArea`.

## Acceptance criteria

- **AC-1** — Given the Phase 04 `StayBehind.Core` baseline, when `dotnet test tests/StayBehind.Core.Tests` runs, then every file under `src/StayBehind.Core/` (including `Interop.fs` and `StayBehind.Core.fsproj`) matches its Phase 04 SHA-256 digest with zero `GodotSharp` assembly references and all prior tests pass.
- **AC-2** — Given `src/StayBehind/Assets/Characters/`, when inspected by automated tests, then valid binary glTF 2.0 (`.glb`) humanoid character asset(s) containing a `Skeleton3D` with `SkeletonProfileHumanoid` bones (`Hips`, `Spine`, `Chest`, `UpperChest`, `Neck`, `Head`, `LeftUpperArm`, `LeftLowerArm`, `LeftHand`, `RightUpperArm`, `RightLowerArm`, `RightHand`, `LeftUpperLeg`, `LeftLowerLeg`, `LeftFoot`, `RightUpperLeg`, `RightLowerLeg`, `RightFoot`), a `BoneMap` `.tres` profile referencing `SkeletonProfileHumanoid`, Mixamo-compatible "In Place" `.fbx` (and/or `AnimationLibrary` `.tres`) `idle` and `move` animations, external squad/patrol `StandardMaterial3D` `.tres` materials, and `PROVENANCE.md` exist on disk.
- **AC-3** — Given `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and `src/StayBehind/Scenes/Actors/PatrolActor.tscn`, when inspected by automated tests, then `CapsuleMesh_soldier` and `CapsuleMesh_patrol` sub-resources are absent, both scenes instance the rigged humanoid `.glb` under a `CharacterRig` `Node3D` with an `AnimationPlayer` and active `AnimationTree`, and all tactical interaction/gizmo nodes (`SelectionBody` on layers `2`/`8`, `PresenceArea` on layer `2` followed by `PresenceShape` and `Label3D`, `SelectionRing`/`FocusReticle`, and `CoverIndicator`) remain intact.
- **AC-4** — Given `FarmsteadSlice1` running in Godot, when a living soldier or patrol member transitions between stationary (`Hold`) and moving (`MoveTo` / `Patrolling` / `Routing`), then `ActorPresenter` updates the character rig's `AnimationTree` between `idle` and `move` and rotates `CharacterRig` yaw (`Rotation.Y`) to face the horizontal movement vector while keeping ground elevation snapped to `Terrain` (`layer 1`).

## Tests

- `RiggedSoldiersGearTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06` — verifies SHA-256 digests of all 9 files in `src/StayBehind.Core/` and zero `GodotSharp` references (`AC-1`).
- `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree` — verifies binary `.glb` validity and humanoid `Skeleton3D` joint names, `BoneMap` `SkeletonProfileHumanoid` retarget resource, `.fbx` / `AnimationLibrary` `idle` and `move` clips, `StandardMaterial3D` `.tres` uniform materials, `PROVENANCE.md`, removal of `CapsuleMesh_soldier`/`CapsuleMesh_patrol`, `CharacterRig` + `AnimationTree` wiring in `SoldierActor.tscn` and `PatrolActor.tscn`, and preservation of `SelectionBody` and `PresenceArea` (`AC-2`, `AC-3`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind`, verifies UK squad and Russian patrol humanoid visuals, per-soldier squad colour identification, `idle` <-> `move` blending, movement yaw orientation, selection rings, and cutaway roof triggering (`AC-4`).

## Files

- `src/StayBehind/Assets/Characters/` (humanoid `.glb` model(s), `SkeletonProfileHumanoid` `BoneMap` `.tres`, Mixamo "In Place" `.fbx` / `AnimationLibrary` `.tres` animations, squad/patrol `StandardMaterial3D` `.tres` materials, and `PROVENANCE.md`)
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Actors/PatrolActor.tscn`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`

## Out of scope

Crouched `cover`, `fire`, and `downed` animations and `HpRatio` limp speed scaling (`Epic 02`), `BoneAttachment3D` rifles and muzzle tracer origins (`Epic 03`), and carried/dropped bergen meshes (`Epic 04`).

## Notes

- **Architecture seam ([ADR 0001](../../adr/0001-fsharp-core-sensor-snapshot.md)):** Do not modify any file under `src/StayBehind.Core/`. Compute movement velocity / direction in `ActorPresenter.cs` by tracking each actor's previous XZ position across `Present(...)` calls (and/or comparing `soldier.Position` to `soldier.MoveTarget` / `patrol.CurrentWaypoint`).
- **Offline Mixamo `.fbx` + `SkeletonProfileHumanoid` pipeline:** Because sandbox execution has no network access to download from mixamo.com, generate deterministic Mixamo-schema "In Place" `.fbx` animation files (`idle.fbx`, `move.fbx`) alongside the rigged humanoid `.glb` and `BoneMap` `.tres` (`profile = SubResource("SkeletonProfileHumanoid_...")`), and run `godot --headless --path src/StayBehind --import`. If headless `.fbx` scene/animation extraction needs an explicit `AnimationLibrary` `.tres` for direct `AnimationPlayer` sub-resource binding in `.tscn`, generate the matching `AnimationLibrary` `.tres` from the same humanoid keyframe curves and record the setup in the build note.
- **Preserving `RuralEnvironmentTests` compatibility:** In `SoldierActor.tscn`, keep `[node name="PresenceArea" type="Area3D" parent="."]` followed by `[node name="PresenceShape" type="CollisionShape3D" parent="PresenceArea"]` and `[node name="Label3D" ...]` so `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway` continues to match.
