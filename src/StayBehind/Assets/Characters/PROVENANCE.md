# Character Asset Provenance (CC0 / Procedural Repository Assets)

All rigged character meshes, `BoneMap` retarget profiles, Mixamo-schema "In Place" `.fbx` locomotion clips, `AnimationLibrary` curves, and `StandardMaterial3D` uniform materials in `src/StayBehind/Assets/Characters/` were generated procedurally inside the repository (zero external third-party meshes or textures) and are dedicated to the public domain (CC0 1.0):

- `uk_soldier.glb` — low-poly rigged UK stay-behind humanoid soldier (`18` `SkeletonProfileHumanoid` bones from `Hips` to `RightFoot`, Mk6-style helmet, DPM smock skirt, shoulder squad-colour flashes, and webbing).
- `patrol_soldier.glb` — low-poly rigged Russian patrol humanoid soldier (`18` `SkeletonProfileHumanoid` bones from `Hips` to `RightFoot`, flared SSh-68 helmet, field tunic, crimson collar/shoulder accents, and jackboots).
- `humanoid_bonemap.tres` — Godot 4.7 `BoneMap` mapping the 18 humanoid joints to `SkeletonProfileHumanoid`.
- `idle.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `idle` breathing/ready stance clip (`2.0s` loop).
- `move.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `move` tactical walk/jog clip (`0.8s` loop, zero root XZ translation).
- `cover.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `cover` crouched/kneeling posture clip (`2.0s` loop, zero root XZ translation).
- `fire.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `fire` aimed rifle firing and recoil clip (`0.6s` loop).
- `downed.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `downed` prone casualty clip (`1.6s` loop, skeleton-driven ground pose with zero rig tilt).
- `prone.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `prone` firing/overwatch clip (`2.0s` loop, low on elbows with zero rig tilt).
- `crawl.fbx` — Mixamo-schema (`mixamorig:*`) "In Place" binary FBX 7.4 `crawl` alternating contralateral leopard-crawl clip (`0.8s` loop, zero root XZ translation).
- `humanoid_locomotion.tres` — Godot `AnimationLibrary` containing `idle`, `move`, `cover`, `fire`, `downed`, `prone`, and `crawl` `Animation` resources targeting `Model/GeneralSkeleton:<Bone>` for `AnimationPlayer` and `AnimationTree` (`AnimationNodeStateMachine`) playback.
- `mat_uk_uniform.tres`, `mat_uk_accent.tres`, `mat_patrol_uniform.tres`, `mat_patrol_accent.tres`, `mat_skin_tone.tres`, `mat_boots_leather.tres` — procedural `StandardMaterial3D` resources bound via `.glb.import` `_subresources`.
