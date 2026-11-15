# Epic 03 — `BoneAttachment3D` Service Rifles and Muzzle Shot Tracers

**Phase:** 06 Rigged Soldiers and Gear
**Goal:** Add low-poly `.glb` squad and patrol service rifles attached to each humanoid rig's `"RightHand"` bone via `BoneAttachment3D`, and spawn combat `ShotFired` tracers from each rifle's `MuzzlePoint`.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, every stay-behind squadmate and Russian patrol member carries a 3D rifle attached to their right hand via Godot's `BoneAttachment3D` (`bone_name = "RightHand"`). Stay-behind squadmates carry a low-poly UK service rifle (`uk_service_rifle.glb`) and Russian patrol members carry a distinct patrol rifle (`patrol_ak_rifle.glb`), each styled with external `StandardMaterial3D` `.tres` materials under `src/StayBehind/Assets/Gear/`. Because the rifles are parented to `BoneAttachment3D` on the `SkeletonProfileHumanoid` rig, they move naturally with the character's right hand through `idle`, `move` (including the `25%`-HP limp), `cover`, `fire`, and `downed` poses. When any actor fires (`SimEventKind.ShotFired`), `ActorPresenter.SpawnShotTracer` originates the tracer beam from the shooter's `MuzzlePoint` node at the tip of the rifle barrel (falling back to `groundY + 1.1f` only if no `MuzzlePoint` exists).

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Gear/`, when inspected by automated tests, then valid binary glTF 2.0 (`.glb`) rifle assets (`uk_service_rifle.glb` and `patrol_ak_rifle.glb`), external `StandardMaterial3D` `.tres` weapon materials (`mat_gunmetal_steel.tres`, `mat_rifle_polymer_olive.tres`, `mat_ak_timber_furniture.tres`), `.glb.import` external material remappings, and provenance documentation exist on disk.
- **AC-2** — Given `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and `src/StayBehind/Scenes/Actors/PatrolActor.tscn`, when inspected by automated tests, then each scene configures a `BoneAttachment3D` node (`RifleAttachment`) bound to `bone_name = "RightHand"` on the humanoid `Skeleton3D`, instances the corresponding `.glb` rifle mesh (`uk_service_rifle.glb` on `SoldierActor`, `patrol_ak_rifle.glb` on `PatrolActor`), and includes a `MuzzlePoint` `Node3D` marker at the barrel tip.
- **AC-3** — Given `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`, when `SimEventKind.ShotFired` is presented for a shooter node containing `MuzzlePoint`, then `SpawnShotTracer` starts the tracer beam at `MuzzlePoint.GlobalPosition` (with zero modifications to `StayBehind.Core` or `Interop.fs`).
- **AC-4** — Given `FarmsteadSlice1` running in Godot, when squadmates and spotted patrol troops transition across `idle`, `move`, `cover`, `fire`, and `downed` states, then each actor's `RifleAttachment` world transform tracks the `"RightHand"` bone pose on `Skeleton3D` and combat tracers originate from `MuzzlePoint.GlobalPosition`.

## Tests

- `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint` — verifies binary `.glb` headers for `uk_service_rifle.glb` and `patrol_ak_rifle.glb`, external `StandardMaterial3D` `.tres` bindings in `.glb.import`, `BoneAttachment3D` (`bone_name = "RightHand"`) and `MuzzlePoint` nodes in `SoldierActor.tscn` and `PatrolActor.tscn`, and `MuzzlePoint` lookup in `ActorPresenter.SpawnShotTracer` (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind`, zooms in on squadmates and spotted patrol troops across all animation poses, and confirms right-hand rifle tracking and muzzle-origin shot tracers (`AC-4`).

## Files

- `src/StayBehind/Assets/Gear/` (`uk_service_rifle.glb`, `patrol_ak_rifle.glb`, `mat_gunmetal_steel.tres`, `mat_rifle_polymer_olive.tres`, `mat_ak_timber_furniture.tres`, `.glb.import` files, and `PROVENANCE.md`)
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Actors/PatrolActor.tscn`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`

## Out of scope

Carried squad bergen attachments and `BergenStashActor.tscn` `.glb` replacement (`Epic 04`), and shaders/particles (Phase 07).

## Notes

- Depends on `Epic 01`; can be built before or after `Epic 02`.
- **`BoneAttachment3D` external skeleton binding:** When attaching to a `Skeleton3D` inside an instanced `.glb` child (`CharacterRig/HumanoidModel/.../Skeleton3D`), set `use_external_skeleton = true` and `external_skeleton = NodePath(...)` on `RifleAttachment` in `.tscn` (and/or verify binding in `ActorPresenter.SpawnActorNode` via `FindChild("Skeleton3D", recursive: true, owned: false)`) so `RifleAttachment` resolves `"RightHand"` reliably in both `.tscn` inspection and runtime instantiation.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Generated procedural CC0 low-poly binary glTF 2.0 (`.glb`) service rifles and external `StandardMaterial3D` `.tres` materials under `src/StayBehind/Assets/Gear/` (`AC-1`):
  - `uk_service_rifle.glb` (+ `uk_service_rifle.glb.import` remapping `mat_rifle_polymer_olive.tres` and `mat_gunmetal_steel.tres`) — L85A1/SA80-inspired bullpup silhouette (`~0.76m`, rear curved magazine, SUSAT optic block, olive polymer chassis/handguard, gunmetal barrel & flash suppressor).
  - `patrol_ak_rifle.glb` (+ `patrol_ak_rifle.glb.import` remapping `mat_ak_timber_furniture.tres` and `mat_gunmetal_steel.tres`) — AK-74-inspired patrol rifle silhouette (`~0.92m`, angled timber buttstock & forend, forward curved bakelite magazine, stamped gunmetal receiver, gas block, and muzzle brake).
  - `mat_gunmetal_steel.tres`, `mat_rifle_polymer_olive.tres`, `mat_ak_timber_furniture.tres`, and `src/StayBehind/Assets/Gear/PROVENANCE.md`.
  - Imported cleanly via `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --import --quit`.
- Wired `RifleAttachment` (`BoneAttachment3D`, `bone_name = "RightHand"`, `use_external_skeleton = true`, `external_skeleton = NodePath("../Model/GeneralSkeleton")`), instanced `RifleMesh` (`uk_service_rifle.glb` / `patrol_ak_rifle.glb`), and `MuzzlePoint` (`Node3D` at barrel tip) in `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and `src/StayBehind/Scenes/Actors/PatrolActor.tscn` (`AC-2`).
- Updated `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` (`AC-3`):
  - `SpawnActorNode` defensively resolves `Skeleton3D` via `FindSkeleton3D` and binds `RifleAttachment` (`UseExternalSkeleton = true`, `ExternalSkeleton`, `BoneName = "RightHand"`).
  - `Present` queues `SimEventKind.ShotFired` tracers until after soldier/patrol positions, yaw, and animation states update, and `ApplyActorStateVisuals` advances `AnimationTree` (`0.1s`) when `firedThisTick` transitions into `"fire"`.
  - `SpawnShotTracer` locates `MuzzlePoint` on the shooter node and starts the tracer beam at `muzzle.GlobalPosition` (falling back to `SampleGroundY(...) + 1.1f` only when no `MuzzlePoint` exists).
- Verified zero modifications to `src/StayBehind.Core/` (all 9 files match Phase 04 SHA-256 digests).

### Tests added

- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`:
  - `Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint` (`AC-1`, `AC-2`, `AC-3`)

### Suite result

- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:    65, Skipped:     0, Total:    65, Duration: 61 ms - StayBehind.Core.Tests.dll (net10.0)`
- Rendered desktop Godot 4.7.2 walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --quit-after 3000 --script /Users/will/.gemini/antigravity/brain/1ca8cc64-15b1-489b-98ac-af4b2a19694c/scratch/verify_epic03_desktop.gd`, Metal 4.0 `Forward+` on Apple M4) -> exit code `0`, `ALL_EPIC03_DESKTOP_CHECKS_PASSED (tracers_verified=15)`, visually inspected `epic03_squad_idle.png`, `epic03_squad_cover.png`, `epic03_squad_move.png`, `epic03_patrol_ak.png`, `epic03_fire_and_tracer.png`, and `epic03_downed.png`:
  - `PASS_IDLE`: `soldier-2` in `idle` holding `uk_service_rifle.glb` at side (`pos_err=0.00000`, `basis_err=0.00000`).
  - `PASS_COVER`: `soldier-1` in crouched `cover` holding `uk_service_rifle.glb` (`pos_err=0.00000`, `basis_err=0.00000`).
  - `PASS_MOVE`: `soldier-1` in `move` holding `uk_service_rifle.glb` (`pos_err=0.00000`, `basis_err=0.00000`).
  - `PASS_PATROL_AK`: `patrol-1` spotted carrying `patrol_ak_rifle.glb` (`pos_err=0.00000`).
  - `PASS_FIRE` & `PASS_TRACER`: `15` `ShotFired` tracers verified originating from `MuzzlePoint.GlobalPosition` (`dist_from_muzzle=0.0032m` / `0.0087m` in steady fire, `<0.18m` across transition frames).
  - `PASS_DOWNED`: `patrol-1` prone `downed` pose with `RifleAttachment` tracking `RightHand` (`pos_err=0.00000`).

### Deviations from the plan

- **Automated rendered desktop walkthrough:** Executed `Godot --resolution 1280x720 --path src/StayBehind` driven by `verify_epic03_desktop.gd` and visually inspected the captured `1280x720` PNG screenshots in place of manual mouse/keyboard clicks.

### Follow-ups

- Epic 04 (`epic-04-droppable-bergen-meshes`): add carried `BoneAttachment3D` bergens and replace the `BergenStashActor` greybox box with a `.glb` rucksack cache.

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint` |
| AC-2 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint` |
| AC-3 | yes | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint`, `StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06`, and `verify_epic03_desktop.gd` (`tracers_verified=15`) |
| AC-4 | yes | Rendered desktop Godot 4.7.2 (`1280x720`, Metal 4.0 `Forward+`) walkthrough (`verify_epic03_desktop.gd`: `PASS_IDLE`, `PASS_COVER`, `PASS_MOVE`, `PASS_PATROL_AK`, `PASS_FIRE`, `PASS_TRACER`, `PASS_DOWNED`) and visually inspected screenshots (`epic03_squad_idle.png`, `epic03_squad_cover.png`, `epic03_squad_move.png`, `epic03_patrol_ak.png`, `epic03_fire_and_tracer.png`, `epic03_downed.png`) |

### Drift

None.

### Findings

None (non-blocking observations: `.NET` tests inspect `ActorPresenter.cs` tokens while runtime `MuzzlePoint` tracer origin and `"RightHand"` tracking are verified in Godot; on immediate transition frames when `RightHand` is still blending toward raised fire pose, tracers faithfully originate from the current `MuzzlePoint.GlobalPosition`).

### Follow-ups

- Proceed with Epic 04 (`epic-04-droppable-bergen-meshes`).
