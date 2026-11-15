# Test plan — Phase 06 Rigged Soldiers and Gear

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `RiggedSoldiersGearTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06` and `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Inspect the four stay-behind squadmates in the southern sunken lane and pan/scout the six northern patrol members; confirm both groups render as low-poly rigged humanoid soldiers with distinct UK vs Russian uniform materials and per-soldier squad colour accents instead of capsules. 3. Left-click `soldier-1` and right-click up the sunken lane onto the pasture; confirm `SelectionRing` highlights `soldier-1`, the soldier smoothly rotates to face the travel direction while blending from `idle` to `move`, returns to `idle` on `Hold`, and triggers the cutaway outbuilding roof when walking inside `BarnOutbuilding`. | manual |
| DC-3 | `RiggedSoldiersGearTests.Humanoid_animation_library_and_ActorPresenter_drive_cover_fire_downed_and_HpRatio_limp_states` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind`, select a squadmate beside a sunken-lane bank or dry-stone wall (`[COV]`), and press `C` to toggle `Kneeling` / `Standing`; confirm the humanoid rig transitions into and out of the crouched `cover` pose without squashing its mesh scale. 2. Move into sight of a Russian patrol to trigger a firefight; confirm stationary soldiers and patrol troops orient toward their target and play the `fire` animation when shooting, and any `0`-HP casualty collapses into the prone `downed` pose. 3. Right-click a downed squadmate with a healthy teammate (`FirstAidKits > 0`) to revive them to `25/25` HP (`HpRatio = 0.25`), then order the revived soldier to move alongside a healthy/sprinting teammate and confirm the revived soldier visibly limps at quarter animation speed. | manual |
| DC-5 | `RiggedSoldiersGearTests.Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind` and zoom in (`MinOrthoSize`) on the squad and a spotted patrol member; confirm squadmates hold `uk_service_rifle.glb` and patrol troops hold `patrol_ak_rifle.glb` in their right hands. 2. Order squadmates through `Hold`, `MoveTo`, `Kneeling` (`C`), cover, combat fire, and downed states; confirm the attached rifle follows the right-hand bone throughout every animation and combat shot tracers originate from the rifle muzzle (`MuzzlePoint`). | manual |
| DC-7 | `RiggedSoldiersGearTests.Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash` | automated |
| DC-8 | Manual step: 1. Run `godot --path src/StayBehind` and confirm all four squadmates start in the sunken lane wearing 3D `.glb` bergens on their backs. 2. Select `soldier-1` and press `B` (`CacheBergens`); confirm the worn bergen meshes disappear from all four squadmates' backs and `BergenStashActor` spawns on the ground as a 3D `.glb` rucksack cache (`BERGENS [CACHED]`). 3. Complete a full Slice 1 run — scout with the quadcopter (`Q`), fight and rout >50% of the Russian patrol, revive any downed teammate (`25%`-HP limp), and press `E` (or right-click the 3D bergen stash) to rally and finish at `MISSION COMPLETE — EXTRACTED`. | manual |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

Headless automated tests in `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs` inspect the repository files directly (`src/StayBehind.Core/*.fs` SHA-256 baseline digests, compiled `StayBehind.Core` assembly references, binary glTF 2.0 `.glb` headers and `Skeleton3D`/mesh/animation chunks under `src/StayBehind/Assets/Characters/` and `src/StayBehind/Assets/Gear/`, `BoneMap` `SkeletonProfileHumanoid` `.tres` retarget profiles, `.fbx`/`AnimationLibrary` resources, `StandardMaterial3D` `.tres` materials, `.tscn` hierarchy and `BoneAttachment3D` / `AnimationTree` bindings in `SoldierActor.tscn`, `PatrolActor.tscn`, and `BergenStashActor.tscn`, and `ActorPresenter.cs` state/limp/muzzle/bergen wiring) without launching Godot.
