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

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Verified all 9 files under `src/StayBehind.Core/` (including `Interop.fs` and `StayBehind.Core.fsproj`) remain untouched against their Phase 04 SHA-256 digests with zero `GodotSharp` references (`AC-1`).
- Generated CC0 low-poly rigged humanoid assets under `src/StayBehind/Assets/Characters/`:
  - `uk_soldier.glb` (+ `uk_soldier.glb.import`) and `patrol_soldier.glb` (+ `patrol_soldier.glb.import`) containing `Skeleton3D` with all 18 `SkeletonProfileHumanoid` bones (`Hips`, `Spine`, `Chest`, `UpperChest`, `Neck`, `Head`, `LeftUpperArm`, `LeftLowerArm`, `LeftHand`, `RightUpperArm`, `RightLowerArm`, `RightHand`, `LeftUpperLeg`, `LeftLowerLeg`, `LeftFoot`, `RightUpperLeg`, `RightLowerLeg`, `RightFoot`) and `retarget/bone_map` bound to `humanoid_bonemap.tres` (`BoneMap` referencing `SkeletonProfileHumanoid`).
  - `idle.fbx` (+ `idle.fbx.import`) and `move.fbx` (+ `move.fbx.import`) Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 animation clips imported cleanly via `Godot --headless --path src/StayBehind --import --quit`.
  - `humanoid_locomotion.tres` (`AnimationLibrary` containing `idle` `2.0s` and `move` `0.8s` tracks targeting `Model/GeneralSkeleton:<Bone>` transformed by `SkeletonProfileHumanoid` rest poses).
  - External `StandardMaterial3D` `.tres` materials (`mat_uk_uniform.tres`, `mat_uk_accent.tres`, `mat_patrol_uniform.tres`, `mat_patrol_accent.tres`, `mat_skin_tone.tres`, `mat_boots_leather.tres`) and `PROVENANCE.md` (`AC-2`).
- Replaced `CapsuleMesh_soldier` and `CapsuleMesh_patrol` in `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and `src/StayBehind/Scenes/Actors/PatrolActor.tscn` with `CharacterRig` (`Model` instancing `uk_soldier.glb` / `patrol_soldier.glb`, `AnimationPlayer` wired to `humanoid_locomotion.tres`, and active `AnimationTree` using `AnimationNodeStateMachine` with `idle` and `move`), preserving `SelectionBody`, `PresenceArea` followed by `PresenceShape` and `Label3D`, `SelectionRing`, `FocusReticle`, and `CoverIndicator` (`AC-3`).
- Updated `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` to apply per-soldier `SquadColors` accent material overrides on surface 1, smoothly rotate `CharacterRig` yaw (`Rotation.Y`) toward horizontal movement, transition `AnimationTree` `parameters/playback` between `idle` and `move`, and preserve `GroundY` terrain snapping, `SelectionRing`, `FogOfWarRenderer` visibility, and `PresenceArea` cutaway roof triggering (`AC-4`).

### Tests added

- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj` (registered `RiggedSoldiersGearTests.fs`)
- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`:
  - `StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06`
  - `Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree`

### Suite result

- Updated `src/StayBehind/Assets/Characters/PROVENANCE.md` to document the imported `Model/GeneralSkeleton:<Bone>` track target path used by `humanoid_locomotion.tres`.
- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:    63, Skipped:     0, Total:    63, Duration: 83 ms - StayBehind.Core.Tests.dll (net10.0)`
- Rendered desktop Godot 4.7.2 walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --quit-after 1500 --script /Users/will/.gemini/antigravity/brain/1ca8cc64-15b1-489b-98ac-af4b2a19694c/scratch/verify_epic01_desktop.gd`, Metal 4.0 `Forward+` on Apple M4) -> exit code `0`, visually inspected `epic01_squad_idle.png`, `epic01_squad_move.png`, and `epic01_patrol_spotted.png`:
  - `PASS_1_IDLE_SQUAD: 4 rigged UK squadmates in idle, distinct squad colours, SelectionRing active` (confirmed distinct green/blue/gold/rose accents, `SelectionRing` around `soldier-1`, and `CoverIndicator` bars)
  - `PASS_2_LOCOMOTION: move_state=true patrol_move=true yaw_changed=true bone_motion=true idle_return=true` (confirmed mid-stride leg/arm pose and movement yaw rotation on `soldier-1` transitioning `idle` -> `move` -> `idle`)
  - `PASS_3_PATROL_SPOTTED: visible rigged Russian patrol captured` (confirmed dark tunic/SSh-68 helmet with crimson accents on `patrol-1` once spotted by drone)
  - `PASS_4_CUTAWAY_ROOF: RoofVisual hidden when soldier PresenceArea enters BarnOutbuilding`
  - `ALL_DESKTOP_GODOT_CHECKS_PASSED`
- Prior headless Godot 4.7.2 simulation (`/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --fixed-fps 60 --quit-after 600 --script /Users/will/.gemini/antigravity/brain/8b7c71f6-3c64-41b9-874a-e2644a035521/scratch/verify_farmstead_rigs.gd`) -> exit code `0` (`ALL_HEADLESS_GODOT_CHECKS_PASSED`).

### Deviations from the plan

- **Explicit `humanoid_locomotion.tres` `AnimationLibrary` alongside `.fbx`:** While `idle.fbx` and `move.fbx` were generated and imported via Godot (`ufbx`), an explicit `AnimationLibrary` resource (`src/StayBehind/Assets/Characters/humanoid_locomotion.tres`) with matching `SkeletonProfileHumanoid`-retargeted tracks (`Model/GeneralSkeleton:<Bone>`) was bound to `AnimationPlayer` in `SoldierActor.tscn` and `PatrolActor.tscn` as anticipated in the epic Notes so `.tscn` scenes reference a portable, runtime-verified library directly.
- **Automated rendered desktop walkthrough:** Executed `Godot --resolution 1280x720 --path src/StayBehind` driven by `verify_epic01_desktop.gd` (simulating mouse click selection, move order, drone spotting, and building entry) and visually inspected the captured `1280x720` PNG screenshots instead of manual mouse clicks.

### Follow-ups

- Epic 02 (`epic-02-combat-wounds-animation`): add `cover`, `fire`, and `downed` animations plus `HpRatio` limp speed scaling.
- Epic 03 (`epic-03-bone-attached-rifles`): add `RightHand` `BoneAttachment3D` rifles and muzzle tracer origins.
- Epic 04 (`epic-04-droppable-bergen-meshes`): add carried/dropped bergen `.glb` meshes.

---

## Review — 2026-11-13

**Verdict:** fail

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RiggedSoldiersGearTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06` |
| AC-2 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree` |
| AC-3 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree` |
| AC-4 | no | `test-plan.md` marks `DC-2` (`AC-4`) as `manual` (`godot --path src/StayBehind` rendered desktop walkthrough), and the build note states that interactive desktop GUI launch was omitted in favour of headless `verify_farmstead_rigs.gd`. |

### Drift

None.

### Findings

1. **Medium (`AC-4` / `DC-2` rendered desktop walkthrough not recorded):** `verify_farmstead_rigs.gd` verified headless `AnimationTree` `idle`/`move` transitions, yaw rotation, bone motion, selection, and roof cutaway, but `DC-2` (`AC-4`) requires a rendered `godot --path src/StayBehind` desktop verification (such as `--resolution 1280x720` Metal `Forward+` run with screenshot capture & inspection of rigged squad/patrol models, squad colours, `idle`->`move`->`idle` poses, and yaw orientation).
2. **Low (`src/StayBehind/Assets/Characters/PROVENANCE.md:10`):** Documents `humanoid_locomotion.tres` tracks as `Model/Skeleton3D:<Bone>`, whereas the imported rig renames `Skeleton3D` to `Model/GeneralSkeleton:<Bone>` (as used by `humanoid_locomotion.tres` itself).

### Follow-ups

- Run a rendered `1280x720` desktop Godot verification (`godot --path src/StayBehind`) with screenshot capture confirming rigged UK squad and Russian patrol humanoid visuals, per-soldier accent colours, `idle` <-> `move` transitions, yaw facing, selection ring, and cutaway roof, and fix the `Model/GeneralSkeleton:<Bone>` path note in `PROVENANCE.md`.

---

## Review — 2026-11-13 (re-review)

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RiggedSoldiersGearTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06` |
| AC-2 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree` |
| AC-3 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree` |
| AC-4 | yes | Rendered desktop Godot 4.7.2 (`1280x720`, Metal 4.0 `Forward+`) walkthrough (`verify_epic01_desktop.gd`, `ALL_DESKTOP_GODOT_CHECKS_PASSED`) and visually inspected screenshots (`epic01_squad_idle.png`, `epic01_squad_move.png`, `epic01_patrol_spotted.png`) |

### Drift

None.

### Findings

None (`AC-4` / `DC-2` desktop walkthrough completed and `PROVENANCE.md:10` updated to `Model/GeneralSkeleton:<Bone>`).

### Follow-ups

None for Epic 01.
