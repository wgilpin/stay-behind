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
