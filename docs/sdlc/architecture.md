# Architecture — Stay-Behind UK (Slice 2C)

## Goals

- Extend Slice 2B's pure-F# `OperationState` → `SimulationState` core ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)) and config-stitched chunk host ([ADR 0002](file:///Users/will/projects/stay-behind/docs/adr/0002-config-driven-chunk-assembly.md), [ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md)) with explicit per-soldier loadouts, a selected-soldier kit UI, three-tier weapon acoustics, corpse-discovery alert windows, quiet entry breaches, two-mode sabotage (delayed exterior PE8 vs. silent interior thermite), visual smoke grenades, and command/tripwire Claymores.
- Keep acoustic propagation, body-discovery and check-in windows, `.22 LR` vs. body-armour lethality, quiet breaching, timed/silent sabotage, smoke sightline severing, and directional Claymore arcs deterministic and testable in milliseconds via `dotnet test` without launching Godot.
- Enforce the `< 750`-line file cap and existing reflection/partial-file test contracts by splitting near-cap F# modules and C# scripts on first touch and widening `PlayerCommandKind` once (`15 → 16` for `UseKitItem`).

## Constraints

- Solo developer on macOS Arm64; keep `net10.0` (SDK `10.0.404` in `global.json`), Godot `4.7.2-stable` .NET, Jolt Physics 3D, zero `GodotSharp` in `StayBehind.Core`, zero `BoxMesh` across scenes/presenters, and zero new NuGet packages.
- Keep every `.fs` and `.cs` file `< 750` lines: split `SimulationPatrol.fs` (`723L`), `Simulation.fs` (`706L`), and `SimulationSoldiers.fs` (`702L`) before adding covert logic, and place new C# UI/input/VFX code in partial files (`ActorPresenter.CovertOrdnance.cs`, `CommandController.KitActions.cs`, `TacticalHud.KitBar.cs`, `HideoutScreenController.Loadouts.cs`) without disturbing regex-scanned methods in base `.cs` files.
- Preserve exact partial-file counts asserted by tests (`AmbienceAndUiAudioPresenter*.cs` = `3` files; `ThreatAudioPresenter*.cs` = `2` files), keep `SupplyStock` struct fields unchanged by storing covert stockpile counts in a companion `ArmouryStock` struct on `OperationState`, and keep non-button HUD controls at `mouse_filter = 2` (`Ignore`) with interactive kit buttons at `mouse_filter = 0` (`Stop`).
- Widen `PlayerCommandKind` once (`15 → 16`, adding `UseKitItem = 15`), updating the 10 command-count test suites and `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey` together in Phase 01 rather than churning the enum across multiple phases.

## Approaches considered

1. **Pure-F# Stealth/Smoke/Sabotage Core + Explicit `SoldierLoadout` + Single `UseKitItem` Command + Runtime Navmesh Re-Bake on Breach:**
   Persist explicit per-operator `SoldierLoadout` on `PersistentSoldier` (seeded with Day-1 role presets and editable on `HideoutScreen`), add pure F# modules (`Loadout.fs`, `Acoustics.fs`, `Sabotage.fs`, `AmbushOrdnance.fs`), mask `SensorSnapshot.Sightlines` in F# against active smoke circles (plus clearing C#'s `4.0s` pursuit hold), disable `ObstacleLayer` wire/door colliders and re-run `RaidHost`'s `~12 ms` `NavigationRegion3D.BakeNavigationMesh(false)` on `BreachOpened`, and route kit-bar weapon/smoke/Claymore actions through `UseKitItem = 15` alongside `Interact = 11` for world fixtures.
   - *Trade-off:* Updates the `15 → 16` command contract once and triggers a `~12 ms` navmesh re-bake on 1–3 breaches per raid, *but* keeps 100% of stealth, smoke LOS, sabotage, and Claymore rules deterministic in pure F# without Jolt smoke colliders or string-stuffed `Interact` hacks.
2. **Jolt Physics Smoke Colliders + Pre-Cut `NavigationLink3D` Doors + Per-Action `PlayerCommandKind` Expansion (`15 → 22`):**
   Spawn temporary Jolt collider volumes for smoke raycast blocking, pre-cut gaps in fence/door colliders bridged by runtime-toggled `NavigationLink3D` nodes, and add a new `PlayerCommandKind` enum value for each weapon/tool/ordnance action across phases.
   - *Trade-off:* Uses Godot spatial nodes directly for smoke and doors, *but* prevents pure-F# unit tests from proving smoke sightline breaks, reintroduces ADR 0003's `NavigationLink3D` point-funneling and closed-door sightline leaks, and breaks 10 test files on every phase.
3. **Auto-Distributed Role Loadouts + Unchanged `PlayerCommandKind = 15` String Packing:**
   Keep `PersistentSoldier` limited to `EquippedCalibre`, auto-deal covert tools and ordnance across slots `0..3` at raid launch, and multiplex weapon switches, smoke, and Claymores into `ThrowGrenade`/`Interact` `TargetId` strings.
   - *Trade-off:* Minimises `HideoutScreen` and `Interop` edits, *but* strips player control over who carries scarce `.22 LR`, entry tools, thermite, and Claymores and turns the C# ↔ F# bridge into brittle string parsing.

## Recommended approach

**Approach 1 — Pure-F# Stealth/Smoke/Sabotage Core + Explicit `SoldierLoadout` + `UseKitItem` (`15 → 16`) + Runtime Navmesh Re-Bake on Breach.** The deciding factor is keeping ADR 0001's millisecond pure-F# testability across every new tactical rule (smoke sightline severing, three-tier acoustics, corpse-discovery windows, timed vs. silent sabotage, and Claymore cones) while giving the player explicit Hideout-to-HUD control over each soldier's kit.

- **Keep:** `OperationSession` autoload and `SensorSnapshot` push boundary ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)), `SiteManifest` + `MapRecipe` → `RaidMapDefinition` ([ADR 0002](file:///Users/will/projects/stay-behind/docs/adr/0002-config-driven-chunk-assembly.md)), unified runtime `NavigationRegion3D.BakeNavigationMesh(false)` ([ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md)), Slice 2A/2B readiness, suppression, frag grenades, QRF wave pursuit, woodland extraction exposure, and standalone Slice 1/2A fallback scenes.
- **Change / Split (`< 750` lines):**
  - Split `SimulationPatrol.fs` (`723L` → extract `SimulationPatrolAlert.fs`), `SimulationSoldiers.fs` (`702L` → extract `SimulationInteractions.fs`), and `Simulation.fs` (`706L` → extract covert step helpers) before adding new features.
  - Extend `PersistentSoldier` and `SoldierState` with `SoldierLoadout` (seeded on Day 1 with 4 role presets: Point/Breacher, `.22 LR` Marksman, Saboteur, Overwatch) backed by `ArmouryStock` on `OperationState` and per-soldier loadout selectors on `HideoutScreen` (`HideoutScreenController.Loadouts.cs`).
  - Add an interactive kit strip inside `SelectedSoldierCard` (`TacticalHud.tscn` / `TacticalHud.KitBar.cs`) and unified kit-slot dispatch/targeting in `CommandController.KitActions.cs`, resolving `ISS-2` (`G` key priority when a hover-locked drone is aloft).
  - Update `SpatialSensorService.TryGetLootNodePosition` so `Interact(nodeId)` navigates soldiers to empty breach/sabotage fixtures within `2.2m`, and clear `_patrolPursuitExpiries` when an active smoke cloud occludes the pair.
  - Upgrade `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` with wire-fence and locked-door breach anchors, mixed unarmoured lookouts vs. body-armoured regulars, locked-room covert resupply containers, and exterior PE8 vs. interior thermite sabotage fixtures.
- **Replace:** Replace `Simulation.step`'s unconditional map-wide gunshot alert and `QrfWave.fs`'s unconditional `ShotFired` QRF trigger with `AcousticTier`-driven propagation (`LoudUnsuppressed | SuppressedSupersonic | SubsonicSilent | MeleeSilent`) and replace single-mode instant-QRF relay rigging with two-mode sabotage (`DelayPe8` ghost countdown vs. `SilentThermite` interior burn).

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState` and `SimulationState`; static JSON `MapRecipe` files)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── src/
│   ├── StayBehind.Core/                 # Pure F# (zero GodotSharp refs, <750L/file)
│   │   ├── Primitives.fs, Domain.fs, Loadout.fs, SiteManifest.fs, Readiness.fs, Weather.fs
│   │   ├── Logistics.fs, Combat.fs, Acoustics.fs, Suppression.fs
│   │   ├── Grenades.fs, AmbushOrdnance.fs, Sabotage.fs, Ai.fs, QrfWave.fs
│   │   ├── SimulationCommands.fs, SimulationSoldiers.fs, SimulationInteractions.fs
│   │   ├── SimulationPatrolAlert.fs, SimulationPatrol.fs, Simulation.fs
│   │   ├── OperationHideout.fs, OperationRaidFold.fs, Operation.fs
│   │   └── Interop*.fs                  # Blittable DTOs + UseKitItem (16 PlayerCommandKinds)
│   └── StayBehind/                      # Godot 4.7.2 C# host (<750L/file)
│       ├── Scenes/Chunks/*.tscn         # Upgraded Farmstead & RoadsideRelay POI chunks
│       ├── Scenes/Ui/                   # TacticalHud.tscn (kit strip) & HideoutScreen.tscn
│       └── Scripts/
│           ├── World/                   # ChunkAnchorNode (breach/sabotage anchors), RaidSceneAssembler
│           ├── CoreBridge/              # OperationSession, SimulationHost (re-bake hook on BreachOpened)
│           ├── Sensors/                 # SpatialSensorService (+ fixture nav lookup & smoke pursuit reset)
│           ├── Input/                   # CommandController + .KitActions.cs (fixes ISS-2)
│           └── Presentation/            # TacticalHud.KitBar.cs, HideoutScreenController.Loadouts.cs,
│                                        # ActorPresenter.CovertOrdnance.cs, LootInteractablePresenter
└── tests/
    └── StayBehind.Core.Tests/           # Pure F# unit tests + StayBehindAssemblyContext reflection tests
```

- **Hideout armoury → raid kit UI seam (`Loadout.fs` → `TacticalHud.KitBar.cs` → `UseKitItem`):** `HideoutScreen` edits `PersistentSoldier.Loadout` against `OperationState.Armoury` (starting from 4 Day-1 role presets). `Operation.beginRaid` hydrates `SoldierState` weapon slots, ammo reserves (`5.56mm`, `5.45mm`, `.22 LR`, `9mm`), entry tool, and carried ordnance. Clicking a living squadmate populates `SelectedSoldierCard`'s kit strip with clickable buttons (`1..N` or mouse click): selecting a weapon dispatches `UseKitItem(actorId, "weapon:<slot>")`; selecting smoke or Claymore enters world-targeting mode in `CommandController.KitActions.cs`; selecting `Clacker` immediately dispatches `UseKitItem(actorId, "claymore:detonate")`; clicking a world breach/sabotage fixture dispatches `Interact(actorId, nodeId)` checked against the soldier's carried tool/charge.
- **Acoustics & corpse-discovery seam (`Acoustics.fs` → `SimulationPatrolAlert.fs` → `QrfWave.fs`):** Deliberate unseen ambush shots against `Patrolling` (`< 0.25` awareness) blind sentries deal `100` lethal damage across all active weapons (including `.22 LR` vs. armoured guards, within a `0.4s` opening-volley window). Every shot or melee strike emits an `AcousticTier`: `LoudUnsuppressed` triggers QRF countdown immediately, putting hit/in-LOS/`<= 14m` mates into `Engaging` with contact shock and distant unseen patrols into sector `Investigating` (`±15m`). `SuppressedSupersonic` (`L403A1`) puts patrols within `~32m` into `Investigating` around a `±12m` masked origin without starting QRF until visual LOS or surviving-target impact. `SubsonicSilent` (`.22 LR` up to `75m`; `9mm` up to `12m`) and `MeleeSilent` (`F-S` dagger `<= 2.2m`) have `<= 4m` / `<= 1.5m` audio radii, silence unspotted `Investigating` witnesses (`9mm`, unarmoured `.22 LR`, dagger), and leave undiscovered `Corpse` nodes with a `~40s` missed-check-in timer and `6s` witness radio window.
- **Breach, two-mode sabotage & smoke/Claymore seam (`Sabotage.fs`, `AmbushOrdnance.fs`):**
  - *Quiet breach:* Completing `Breaching` (`~2.0s` with `BoltCutters` on wire or `PryBar` on locked doors) marks the fixture open and emits `BreachOpened(actorId, nodeId)`; `RaidHost` disables the obstacle `CollisionShape3D` and calls `NavigationRegion3D.BakeNavigationMesh(false)` (`~12 ms`).
  - *Sabotage:* Exterior structures (`relay-comms` mast) accept `DelayPe8` (`~60s` ghost timer: if the squad extracts at `BaseEntranceZone` before `0.0s`, `OperationRaidFold` resolves the blast off-map for victory/sabotage credit + post-blast Parish Alert without an in-raid QRF fight). Interior enclosed equipment (locked relay server rack, site generator, patrol vehicle) accepts `SilentThermite` (`~8s` silent burn: destroys target with zero blast alarm and zero automatic QRF unless a patrol gains LOS to the burning/wrecked fixture; destroying a site generator/vehicle degrades site QRF arrival speed).
  - *Smoke & Claymores:* Active smoke clouds (`5.5m` radius, `14s`) mask `SensorSnapshot.Sightlines` in F# before combat, detection, drone spotting, and `BaseExposure` LOS checks run. Emplaced Claymores (`Command` or `Tripwire`, `60°` forward arc, `14m` shrapnel cone) detonate on tripwire crossing (`5m` after `1.5s` arming) or clacker command.

## Data

- **`ArmouryStock` & `SoldierLoadout`:**
  - `PrimaryWeaponKind = Unsuppressed556 = 0 | Suppressed556 = 1 | Suppressed22Lr = 2 | Ru545 = 3`
  - `ActiveWeaponSlot = Primary = 0 | Sidearm9mm = 1 | DaggerFs = 2`
  - `EntryToolKind = None = 0 | BoltCutters = 1 | PryBar = 2`
  - `ArmouryStock` (`[<Struct>]` on `OperationState`): `{ Suppressed556Rifles: int; Varmint22LrRifles: int; Ammo22Lr: int; Suppressed9mmPistols: int; Ammo9mm: int; FsDaggers: int; BoltCutters: int; PryBars: int; DelayPe8Charges: int; ThermiteCharges: int; SmokeGrenades: int; ClaymoreMines: int }`.
  - `SoldierLoadout`: `{ PrimaryWeapon: PrimaryWeaponKind; HasSuppressed9mm: bool; HasFsDagger: bool; EntryTool: EntryToolKind; FragGrenades: int; SmokeGrenades: int; DelayPe8Charges: int; ThermiteCharges: int; ClaymoreMines: int }`.
- **Acoustics, Armour & Corpse Discovery:**
  - `AcousticTier = LoudUnsuppressed = 0 | SuppressedSupersonic = 1 | SubsonicSilent = 2 | MeleeSilent = 3`.
  - `PatrolMemberState` adds `IsArmoured: bool`, `PostAnchor: Vec3`, and `InvestigateTarget: (Vec3 * float32) option` (`PatrolPosture.Investigating`); `.22 LR` deals full lethal damage (`100`) on unseen ambush headshots regardless of `IsArmoured` (and on unspotted unarmoured `Investigating` witnesses), `5` chip damage against alerted/seen `IsArmoured = true` regulars, and `20` damage against combat-alerted/seen unarmoured targets.
  - `LootNode` (`Corpse`) adds `IsCorpseDiscovered: bool` and `CheckInRemainingSeconds: float32 option`.
- **Breach, Sabotage, Smoke & Claymore Entities:**
  - `TacticalFixtureKind = WireFenceBreach = 0 | LockedDoorBreach = 1 | ExteriorPe8Target = 2 | InteriorThermiteTarget = 3` with `TacticalFixtureState` (`Locked | Open | Intact | DelayArmed of remainingSeconds: float32 | BurningThermite of remainingSeconds: float32 | DestroyedSilent | DestroyedBlast`).
  - `ActiveSmokeCloud = { Id: int; Center: Vec3; Radius: float32; RemainingSeconds: float32 }`.
  - `ClaymoreTriggerMode = Command = 0 | Tripwire = 1`; `EmplacedClaymore = { Id: int; OwnerId: ActorId; Position: Vec3; Facing: Vec3; Mode: ClaymoreTriggerMode; ArmingRemainingSeconds: float32 }`.

## Key decisions

- **Mask `SensorSnapshot.Sightlines` in pure F# for visual smoke (and drop C# pursuit hold):** Guarantees deterministic millisecond `dotnet test` coverage across soldier combat, patrol awareness, drone feeds, and woodland `BaseExposure` without spawning moving Jolt physics colliders.
- **Disable obstacle collider + re-run `RaidHost`'s `~12 ms` runtime `BakeNavigationMesh(false)` on `BreachOpened`:** Reuses [ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md) so closed doors/fences genuinely block pathing and LOS before breaching and open cleanly afterward without `NavigationLink3D` funneling.
- **Explicit per-soldier `SoldierLoadout` + Day-1 role presets + companion `ArmouryStock` struct:** Gives full Hideout-to-HUD kit ownership while keeping `SupplyStock` binary/source compatible with all Slice 2A/2B tests.
- **Widen `PlayerCommandKind` once (`15 → 16` via `UseKitItem`) and fix `ISS-2`:** Prevents repeated test churn across 10 command-count suites while keeping kit-slot actions clean and decoupling drone grounding from grenade/ordnance targeting.
- **Scale & failure handling:** Designed for 1 local player, 4 squadmates, `<= 14` active enemies, and `< 10` active smoke/mine/fixture records (`< 0.05 ms/tick`). If an operator carrying a breach tool or thermite is left KIA outside `BaseEntranceZone`, unrecovered kit is forfeited on raid fold without soft-locking the campaign (exterior PE8, loud assault, and withdrawal remain available).

## Risks and spikes

- **No pre-phase spike required:** [ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md) already benchmarked synchronous `NavigationRegion3D.BakeNavigationMesh(false)` at `12.06 ms` inside `RaidHost.tscn`. Headless GDScript verification in the quiet-breach epic will assert that disabling a breach `CollisionShape3D` and re-baking opens a valid `NavigationServer3D.MapGetPath` route across the breached doorway/fence while preserving `>= 2.35m × >= 1.4m` doorway clearances (`ISS-4`).
- **750-line ceiling on `SimulationPatrol.fs` (`723L`), `Simulation.fs` (`706L`), `SimulationSoldiers.fs` (`702L`), and `ActorPresenter.cs` (`738L`):** Mitigated by scheduling module/partial extraction in the very first epic that touches each subsystem.

## Open questions

None.

## Exposure

Local only — no network or auth surface.
