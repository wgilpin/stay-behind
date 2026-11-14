# Gear Asset Provenance (CC0 / Procedural Repository Assets)

All low-poly weapon and field-gear `.glb` meshes and `StandardMaterial3D` `.tres` materials in `src/StayBehind/Assets/Gear/` were generated procedurally inside the repository (zero external third-party meshes or textures) and are dedicated to the public domain (CC0 1.0):

- `uk_service_rifle.glb` — low-poly L85A1/SA80-inspired UK bullpup service rifle (`~0.76m` overall length, rear-mounted curved magazine, olive polymer chassis/handguard, gunmetal receiver/SUSAT optic block/barrel/flash suppressor) bound to external materials via `uk_service_rifle.glb.import`.
- `patrol_ak_rifle.glb` — low-poly AK-74-inspired patrol rifle (`~0.92m` overall length, angled timber buttstock and forend, forward curved bakelite magazine, stamped gunmetal receiver, gas block, and muzzle brake) bound to external materials via `patrol_ak_rifle.glb.import`.
- `uk_bergen_pack.glb` — low-poly British PLCE-inspired olive-drab bergen rucksack (`~0.44m` tall pack body, side rocket pouches, rear map pouch, top valise & rolled bivvy mat, and dark webbing compression/shoulder straps) bound to external materials via `uk_bergen_pack.glb.import`.
- `uk_bergen_stash.glb` — low-poly grounded tactical cache cluster of four UK bergen rucksacks resting on `y >= 0` (`~0.95m x 0.78m` footprint) bound to external materials via `uk_bergen_stash.glb.import`.
- `mat_gunmetal_steel.tres`, `mat_rifle_polymer_olive.tres`, `mat_ak_timber_furniture.tres`, `mat_uk_bergen_canvas.tres`, `mat_uk_webbing_strap.tres` — procedural `StandardMaterial3D` weapon and bergen finish resources bound via `.glb.import` `_subresources/materials`.
