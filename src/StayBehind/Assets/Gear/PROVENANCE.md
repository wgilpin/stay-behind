# Gear Asset Provenance (CC0 / Procedural Repository Assets)

All low-poly weapon `.glb` meshes and `StandardMaterial3D` `.tres` materials in `src/StayBehind/Assets/Gear/` were generated procedurally inside the repository (zero external third-party meshes or textures) and are dedicated to the public domain (CC0 1.0):

- `uk_service_rifle.glb` — low-poly L85A1/SA80-inspired UK bullpup service rifle (`~0.76m` overall length, rear-mounted curved magazine, olive polymer chassis/handguard, gunmetal receiver/SUSAT optic block/barrel/flash suppressor) bound to external materials via `uk_service_rifle.glb.import`.
- `patrol_ak_rifle.glb` — low-poly AK-74-inspired patrol rifle (`~0.92m` overall length, angled timber buttstock and forend, forward curved bakelite magazine, stamped gunmetal receiver, gas block, and muzzle brake) bound to external materials via `patrol_ak_rifle.glb.import`.
- `mat_gunmetal_steel.tres`, `mat_rifle_polymer_olive.tres`, `mat_ak_timber_furniture.tres` — procedural `StandardMaterial3D` weapon finish resources bound via `.glb.import` `_subresources/materials`.
